using Microsoft.Graphics.Canvas;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper.Host;

/// <summary>
/// Manages desktop wallpaper attachment via the Progman/WorkerW mechanism.
/// Based on FeatherWall architecture.md findings.
///
/// Key insight: The swap chain HWND is parented into the desktop wallpaper
/// layer (WorkerW on classic, Progman on Win11 24H2+). Win2D CanvasSwapChain
/// uses flip-model presentation, which bypasses the blt-model restrictions
/// that make UpdateLayeredWindow dead on Windows 11 24H2+.
///
/// Note: Full Windows 11 24H2+ compatibility requires DirectComposition
/// (see CompositionHost in Phase C). This PoC uses flip-model window
/// presentation as the primary path.
/// </summary>
public class DesktopLayerHost : IDisposable
{
    private readonly WallpaperWindow _window;
    private readonly DesktopTopology _topology;
    private bool _isAttached;
    private bool _disposed;

    public DesktopTopology Topology => _topology;
    public IntPtr WindowHandle => _window.Hwnd;
    public bool IsAttached => _isAttached;

    public DesktopLayerHost(int width, int height, string title = "NurAks.WallpaperHost")
    {
        _topology = DetectDesktopTopology();
        _window = new WallpaperWindow(width, height, title, _topology);
        _isAttached = AttachToDesktop();

        Debug.WriteLine($"[DesktopLayerHost] Topology={_topology}, Attached={_isAttached}, HWND={_window.Hwnd.ToInt64():X}");
    }

    /// <summary>
    /// Detects desktop topology via WS_EX_NOREDIRECTIONBITMAP on Progman.
    /// FeatherWall method: classic (WorkerW) vs raised (Win11 24H2+).
    /// </summary>
    private static DesktopTopology DetectDesktopTopology()
    {
        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return DesktopTopology.Classic;

        nint exStyle = NativeMethods.GetWindowLongPtr(progman, NativeMethods.GWL_EXSTYLE);
        return (exStyle & NativeMethods.WS_EX_NOREDIRECTIONBITMAP) != 0
            ? DesktopTopology.Raised
            : DesktopTopology.Classic;
    }

    /// <summary>
    /// Attaches the wallpaper window to the desktop behind icons.
    /// Method: 0x052C message to Progman → find WorkerW → SetParent.
    /// </summary>
    private bool AttachToDesktop()
    {
        try
        {
            IntPtr progman = NativeMethods.FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;

            // 0x052C spawns WorkerW behind desktop icons
            NativeMethods.SendMessage(progman, 0x052C, new IntPtr(1), IntPtr.Zero);

            if (_topology == DesktopTopology.Classic)
            {
                IntPtr workerW = FindWallpaperWorkerW();
                if (workerW == IntPtr.Zero) return false;

                NativeMethods.SetParent(_window.Hwnd, workerW);
                NativeMethods.SetWindowPos(_window.Hwnd, (IntPtr)NativeMethods.HWND_BOTTOM,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE |
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

                Debug.WriteLine($"[DesktopLayerHost] Classic: attached to WorkerW={workerW.ToInt64():X}");
                return true;
            }
            else
            {
                // Win11 24H2+: attach directly to Progman
                NativeMethods.SetParent(_window.Hwnd, progman);
                NativeMethods.SetWindowPos(_window.Hwnd, (IntPtr)NativeMethods.HWND_BOTTOM,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE |
                    NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW);

                Debug.WriteLine($"[DesktopLayerHost] Raised: attached to Progman={progman.ToInt64():X}");
                return true;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"[DesktopLayerHost] Attach failed: {ex.Message}");
            return false;
        }
    }

    private static IntPtr FindWallpaperWorkerW()
    {
        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;

        var found = new IntPtr[1];
        var gch = GCHandle.Alloc(found, GCHandleType.Pinned);

        try
        {
            NativeMethods.EnumChildProc callback = (hWnd, lParam) =>
            {
                var sb = new System.Text.StringBuilder(256);
                NativeMethods.GetClassName(hWnd, sb, sb.Capacity);
                if (sb.ToString() != "WorkerW") return true;

                IntPtr defView = NativeMethods.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView == IntPtr.Zero) { found[0] = hWnd; return false; }
                return true;
            };

            NativeMethods.EnumChildWindows(progman, callback, gch.AddrOfPinnedObject());
            return found[0];
        }
        finally { gch.Free(); }
    }

    public static void Detach()
    {
        IntPtr progman = NativeMethods.FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            // Cleanup: 0x052C wParam=0xD lParam=0x0
            NativeMethods.SendMessage(progman, 0x052C, new IntPtr(0xD), IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        DetachFromDesktop();
        _window?.Dispose();
        _disposed = true;
    }

    private void DetachFromDesktop()
    {
        if (!_isAttached) return;
        Detach();
        _isAttached = false;
        Debug.WriteLine("[DesktopLayerHost] Detached from desktop");
    }
}

public enum DesktopTopology { Classic, Raised }

/// <summary>
/// Win32 window for the wallpaper — child of WorkerW/Progman.
/// Uses WS_CHILD on Win11 24H2+, WS_POPUP on classic (re-parented).
/// </summary>
internal class WallpaperWindow : IDisposable
{
    private IntPtr _hwnd;
    private bool _disposed;
    public IntPtr Hwnd => _hwnd;

    public WallpaperWindow(int width, int height, string title, DesktopTopology topology)
    {
        CreateWindow(width, height, title, topology);
    }

    private void CreateWindow(int width, int height, string title, DesktopTopology topology)
    {
        string className = "NurAksWallpaper_" + Guid.NewGuid().ToString("N")[..8];
        IntPtr hInstance = GetModuleHandle();

        var wndClass = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            style = NativeMethods.CS_VREDRAW | NativeMethods.CS_HREDRAW,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = className
        };
        ushort atom = NativeMethods.RegisterClassEx(ref wndClass);
        if (atom == 0)
        {
            Debug.WriteLine($"[WallpaperWindow] RegisterClassEx failed: {Marshal.GetLastWin32Error()}");
            throw new Exception($"Failed to register window class: {Marshal.GetLastWin32Error()}");
        }

        // Create with WS_POPUP first — WS_CHILD requires a parent at creation time.
        // AttachToDesktop() will SetParent(hwnd, progman/WorkerW), and for the
        // raised topology we switch to WS_CHILD via SetWindowLong afterwards.
        uint style = NativeMethods.WS_POPUP | NativeMethods.WS_VISIBLE |
                     NativeMethods.WS_CLIPSIBLINGS | NativeMethods.WS_CLIPCHILDREN;

        _hwnd = NativeMethods.CreateWindowEx(0, className, title, style,
            0, 0, width, height, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
            throw new Exception($"Failed to create wallpaper window: {Marshal.GetLastWin32Error()}");
    }

    [DllImport("kernel32.dll")]
    private static extern IntPtr GetModuleHandle();

    private static readonly NativeMethods.WndProcDelegate _wndProc = (hWnd, msg, wParam, lParam) =>
    {
        switch (msg)
        {
            case NativeMethods.WM_DESTROY:
                NativeMethods.PostQuitMessage(0);
                return IntPtr.Zero;
            case NativeMethods.WM_ERASEBKGND:
                return new IntPtr(1);
        }
        return NativeMethods.DefWindowProc(hWnd, msg, wParam, lParam);
    };

    public void Dispose()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        NativeMethods.DestroyWindow(_hwnd);
        _hwnd = IntPtr.Zero;
        _disposed = true;
    }
}
