using NurAks.Common;
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper;

/// <summary>
/// Manages desktop wallpaper attachment via the Progman/WorkerW mechanism.
/// Based on FeatherWall architecture.md findings.
///
/// On Windows 11 24H2+ (Raised topology):
/// - Send 0x052C to Progman to spawn WorkerW
/// - SetParent(hwnd, Progman) directly (Progman has WS_EX_NOREDIRECTIONBITMAP)
///
/// On classic Windows (Classic topology):
/// - Send 0x052C to Progman to spawn WorkerW
/// - Find the empty WorkerW (no SHELLDLL_DefView child)
/// - SetParent(hwnd, WorkerW)
///
/// Evidence: FeatherWall architecture.md for 0x052C + topology detection
/// Evidence: Phase B PoC validation on Win11 24H2+ (ExStyle: 0x00200080)
/// </summary>
public class DesktopLayerHost : IDisposable
{
    private WallpaperNativeWindow _window;
    private DesktopTopology _topology;
    private bool _isAttached;
    private bool _disposed;

    public DesktopTopology Topology => _topology;
    public IntPtr WindowHandle => _window.Hwnd;
    public bool IsAttached => _isAttached;

    public DesktopLayerHost(int width, int height, string title = "NurAks.WallpaperHost")
    {
        _topology = DetectDesktopTopology();
        _window = new WallpaperNativeWindow(width, height, title);
        _isAttached = AttachToDesktop();

        DebugLog.Log($"[DesktopLayerHost] Topology={_topology}, Attached={_isAttached}, HWND={_window.Hwnd.ToInt64():X}");
    }

    private static DesktopTopology DetectDesktopTopology()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return DesktopTopology.Classic;

        nint exStyle = GetWindowLongPtr(progman, GWL_EXSTYLE);
        return (exStyle & WS_EX_NOREDIRECTIONBITMAP) != 0
            ? DesktopTopology.Raised
            : DesktopTopology.Classic;
    }

    private bool AttachToDesktop()
    {
        try
        {
            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;

            // 0x052C spawns WorkerW behind desktop icons
            SendMessage(progman, 0x052C, new IntPtr(1), IntPtr.Zero);

            if (_topology == DesktopTopology.Classic)
            {
                IntPtr workerW = FindWallpaperWorkerW();
                if (workerW == IntPtr.Zero) return false;

                SetParent(_window.Hwnd, workerW);
                SetWindowPos(_window.Hwnd, (IntPtr)HWND_BOTTOM,
                    0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

                DebugLog.Log($"[DesktopLayerHost] Classic: attached to WorkerW={workerW.ToInt64():X}");
                return true;
            }
            else
            {
                // Raised (Win11 24H2+): attach directly to Progman
                SetParent(_window.Hwnd, progman);
                SetWindowPos(_window.Hwnd, (IntPtr)HWND_BOTTOM,
                    0, 0, 0, 0,
                    SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

                DebugLog.Log($"[DesktopLayerHost] Raised: attached to Progman={progman.ToInt64():X}");
                return true;
            }
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[DesktopLayerHost] Attach failed: {ex.Message}");
            return false;
        }
    }

    private static IntPtr FindWallpaperWorkerW()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;

        var found = new IntPtr[1];
        var gch = GCHandle.Alloc(found, GCHandleType.Pinned);

        try
        {
            EnumChildProc callback = (hWnd, lParam) =>
            {
                var sb = new System.Text.StringBuilder(256);
                GetClassName(hWnd, sb, sb.Capacity);
                if (sb.ToString() != "WorkerW") return true;

                IntPtr defView = FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (defView == IntPtr.Zero) { found[0] = hWnd; return false; }
                return true;
            };

            EnumChildWindows(progman, callback, gch.AddrOfPinnedObject());
            return found[0];
        }
        finally { gch.Free(); }
    }

    public static void Detach()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
        {
            SendMessage(progman, 0x052C, new IntPtr(0xD), IntPtr.Zero);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        if (_isAttached) Detach();
        _window?.Dispose();
        _disposed = true;
    }

    // --- Win32 P/Invoke (shared with WallpaperNativeWindow) ---

    internal const int GWL_EXSTYLE = -20;
    internal const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    internal const uint WS_CHILD = 0x40000000;
    internal const uint WS_POPUP = 0x80000000;
    internal const uint WS_VISIBLE = 0x10000000;
    internal const uint WS_CLIPSIBLINGS = 0x04000000;
    internal const uint WS_CLIPCHILDREN = 0x02000000;
    internal const uint CS_VREDRAW = 0x0001;
    internal const uint CS_HREDRAW = 0x0002;
    internal const int HWND_BOTTOM = 1;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_SHOWWINDOW = 0x0040;
    internal const uint WM_DESTROY = 0x0002;
    internal const uint WM_ERASEBKGND = 0x0014;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    internal static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter,
        [MarshalAs(UnmanagedType.LPStr)] string lpszClass, [MarshalAs(UnmanagedType.LPStr)] string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetParent(IntPtr hWnd, IntPtr hWndNewParent);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    internal static extern nint GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll")]
    internal static extern bool GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll")]
    internal static extern bool EnumChildWindows(IntPtr hWndParent, EnumChildProc lpEnum, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern ushort RegisterClassEx(ref WNDCLASSEX lpwcx);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    internal static extern IntPtr CreateWindowEx(uint dwExStyle, string lpClassName, string lpWindowName,
        uint dwStyle, int x, int y, int nWidth, int nHeight,
        IntPtr hWndParent, IntPtr hMenu, IntPtr hInstance, IntPtr lpParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool DestroyWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    internal static extern IntPtr DefWindowProc(IntPtr hWnd, uint uMsg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    internal static extern bool PostQuitMessage(int nExitCode);

    [DllImport("gdi32.dll")]
    internal static extern int GetSystemMetrics(int nIndex);

    internal delegate bool EnumChildProc(IntPtr hWnd, IntPtr lParam);
    internal delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    internal struct WNDCLASSEX
    {
        public uint cbSize;
        public uint style;
        public IntPtr lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszMenuName;
        [MarshalAs(UnmanagedType.LPWStr)] public string? lpszClassName;
        public IntPtr hIconSm;
    }
}

/// <summary>Desktop topology: classic (WorkerW) or raised (Windows 11 24H2+).</summary>
public enum DesktopTopology { Classic, Raised }

/// <summary>Win32 window for the wallpaper — child of WorkerW/Progman via SetParent.</summary>
internal class WallpaperNativeWindow : IDisposable
{
    private IntPtr _hwnd;
    private bool _disposed;
    public IntPtr Hwnd => _hwnd;

    public WallpaperNativeWindow(int width, int height, string title)
    {
        CreateWindow(width, height, title);
    }

    private void CreateWindow(int width, int height, string title)
    {
        string className = "NurAksWallpaper_" + Guid.NewGuid().ToString("N")[..8];
        IntPtr hInstance = Kernel32.GetModuleHandle(IntPtr.Zero);

        var wndClass = new DesktopLayerHost.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<DesktopLayerHost.WNDCLASSEX>(),
            style = DesktopLayerHost.CS_VREDRAW | DesktopLayerHost.CS_HREDRAW,
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProc),
            hInstance = hInstance,
            lpszClassName = className
        };
        DesktopLayerHost.RegisterClassEx(ref wndClass);

        uint style = DesktopLayerHost.WS_POPUP | DesktopLayerHost.WS_VISIBLE |
                     DesktopLayerHost.WS_CLIPSIBLINGS | DesktopLayerHost.WS_CLIPCHILDREN;

        _hwnd = DesktopLayerHost.CreateWindowEx(0, className, title, style,
            0, 0, width, height, IntPtr.Zero, IntPtr.Zero, hInstance, IntPtr.Zero);

        if (_hwnd == IntPtr.Zero)
            throw new Exception($"Failed to create wallpaper window: {Marshal.GetLastWin32Error()}");
    }

    private static readonly DesktopLayerHost.WndProcDelegate _wndProc = (hWnd, msg, wParam, lParam) =>
    {
        switch (msg)
        {
            case DesktopLayerHost.WM_DESTROY:
                DesktopLayerHost.PostQuitMessage(0);
                return IntPtr.Zero;
            case DesktopLayerHost.WM_ERASEBKGND:
                return new IntPtr(1);
        }
        return DesktopLayerHost.DefWindowProc(hWnd, msg, wParam, lParam);
    };

    public void Dispose()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        DesktopLayerHost.DestroyWindow(_hwnd);
        _hwnd = IntPtr.Zero;
        _disposed = true;
    }
}

internal static class Kernel32
{
    [DllImport("kernel32.dll")]
    public static extern IntPtr GetModuleHandle(IntPtr lpModuleName);
}
