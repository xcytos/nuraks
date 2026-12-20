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
public class DesktopLayerHost : IDisposable, IHealTarget
{
    private WallpaperNativeWindow _window;
    private DesktopTopology _topology;
    private bool _isAttached;
    private bool _disposed;
    private readonly int _width;      // kept so a dead host HWND can be recreated (A4)
    private readonly int _height;
    private readonly string _title;

    public DesktopTopology Topology => _topology;
    public IntPtr WindowHandle => _window.Hwnd;
    public bool IsAttached => _isAttached;

    /// <summary>IHealTarget: host HWND the supervisor watches (Phase A A1).</summary>
    public IntPtr HostHwnd => _window.Hwnd;

    /// <summary>
    /// Phase A A1: true when the host HWND still hangs under Progman (Raised) or a
    /// WorkerW (Classic) as a WS_CHILD. This is the integrity check the re-parent
    /// watcher runs on every EVENT_OBJECT_REORDER / 500ms probe.
    /// Evidence: DA009 six z-order root causes (lost SetParent, style reversion).
    /// </summary>
    public bool IsHealthy()
    {
        if (_disposed || _window == null) return false;
        IntPtr hwnd = _window.Hwnd;
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;

        IntPtr parent = GetParent(hwnd);
        if (parent == IntPtr.Zero) return false;

        // WS_POPUP without WS_CHILD = SetParent was undone by the shell.
        int style = (int)GetWindowLongPtr(hwnd, GWL_STYLE);
        if ((style & (int)WS_CHILD) == 0) return false;

        var sb = new System.Text.StringBuilder(64);
        if (!GetClassName(parent, sb, sb.Capacity)) return false;
        string cls = sb.ToString();
        if (cls != "Progman" && cls != "WorkerW") return false;

        // Z-order is part of health: a host that is correctly parented but has been raised
        // ABOVE the icon layer covers the desktop. The supervisor's EVENT_OBJECT_REORDER
        // hook and its 500ms probe both run this, so a shell re-order re-asserts placement.
        if (_topology == DesktopTopology.Raised && !IsBehindIcons(hwnd)) return false;
        return true;
    }

    /// <summary>
    /// The proof lite-wallpaper calls is_behind_defview: walk GW_HWNDPREV from our host and
    /// require SHELLDLL_DefView to appear before any unrelated window does. Anything between
    /// us and the icon layer could paint over us, so it does not count as proven.
    /// </summary>
    private static bool IsBehindIcons(IntPtr hwnd)
    {
        IntPtr defView = FindDefView();
        if (defView == IntPtr.Zero) return false;

        IntPtr cursor = GetWindow(hwnd, GW_HWNDPREV);
        for (int hop = 0; cursor != IntPtr.Zero && hop < 32; hop++)
        {
            if (cursor == defView) return true;
            cursor = GetWindow(cursor, GW_HWNDPREV);
        }
        return false;
    }

    /// <summary>
    /// Phase A A1/A3: re-run the full DA010 attach sequence after a desktop reorder,
    /// explorer restart, unlock or resume. Hardened beyond the one-shot constructor
    /// path: WS_POPUP->WS_CHILD, drop WS_EX_LAYERED, HWND_BOTTOM re-insertion
    /// (DA011 5-layer slot re-insertion happens at the Z level).
    /// </summary>
    public bool Reattach()
    {
        if (_disposed) return false;

        // RA014 live evidence (explorer kill): the host is a WS_CHILD of the shell, so it is
        // destroyed together with explorer. A dead HWND can never be re-parented, the ladder
        // exhausted to DEGRADED and no host window was left at all (hosts=0). Recreate the
        // window first and run the full DA010 attach from scratch. The supervisor thread owns
        // the new window and it pumps messages, so the WndProc stays serviced.
        if (_window == null || _window.Hwnd == IntPtr.Zero || !IsWindow(_window.Hwnd))
        {
            long dead = _window?.Hwnd.ToInt64() ?? 0;
            try { _window?.Dispose(); } catch { /* already gone */ }
            _window = new WallpaperNativeWindow(_width, _height, _title);
            _isAttached = false;
            DebugLog.Log($"[DesktopLayerHost] Reattach: host HWND dead (0x{dead:X}) — recreated as 0x{_window.Hwnd.ToInt64():X}");
        }
        else if (IsHealthy())
        {
            return true;
        }

        _topology = DetectDesktopTopology(); // topology may have changed (e.g. explorer restart)
        bool ok = AttachToDesktop();
        if (ok)
        {
            FixStylesForChildHosting(_window.Hwnd);
            PositionBehindIcons(_window.Hwnd);
            _isAttached = IsHealthy();
            ok = _isAttached;
        }
        else
        {
            _isAttached = false;
        }

        DebugLog.Log($"[DesktopLayerHost] Reattach: ok={ok} topology={_topology} " +
                     $"hwnd={_window.Hwnd.ToInt64():X} lastError={Marshal.GetLastWin32Error()}");
        return ok;
    }

    /// <summary>
    /// DA010 recipe hardening: the window is created WS_POPUP; after SetParent the
    /// shell expects WS_CHILD, and WS_EX_LAYERED on a child window breaks DWM
    /// composition of the swap chain (DA009 root cause class).
    /// </summary>
    private static void FixStylesForChildHosting(IntPtr hwnd)
    {
        int style = (int)GetWindowLongPtr(hwnd, GWL_STYLE);
        int exStyle = (int)GetWindowLongPtr(hwnd, GWL_EXSTYLE);
        style = (style & ~unchecked((int)WS_POPUP)) | (int)WS_CHILD;
        // WS_EX_LAYERED on a child breaks DWM composition of the swap chain (DA009).
        exStyle &= ~WS_EX_LAYERED;
        // Reference host styles: never take activation, and let input fall through so the
        // wallpaper can never swallow a click meant for the desktop or its icons.
        exStyle |= WS_EX_NOACTIVATE | WS_EX_TRANSPARENT;
        SetWindowLongPtr(hwnd, GWL_STYLE, (IntPtr)style);
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, (IntPtr)exStyle);
    }

    public DesktopLayerHost(int width, int height, string title = "NurAks.WallpaperHost")
    {
        _width = width;
        _height = height;
        _title = title;
        _topology = DetectDesktopTopology();
        _window = new WallpaperNativeWindow(width, height, title);
        _isAttached = AttachToDesktop();

        DebugLog.Log($"[DesktopLayerHost] Topology={_topology}, Attached={_isAttached}, HWND={_window.Hwnd.ToInt64():X}");
    }

    /// <summary>
    /// Classify the shell structure — the same test lite-wallpaper's inspect_topology runs,
    /// because an update that reorganises Progman/WorkerW must be DETECTED, not assumed.
    ///
    /// Raised (Win11 24H2+): Progman carries WS_EX_NOREDIRECTIONBITMAP and SHELLDLL_DefView
    /// is a DIRECT child of it, so the wallpaper painter is a sibling further down the list.
    /// Classic: DefView lives under a WorkerW and a wallpaper WorkerW exists.
    /// Unsupported: neither holds — report it rather than attaching somewhere wrong.
    /// </summary>
    private static DesktopTopology DetectDesktopTopology()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero)
        {
            DebugLog.Log("[DesktopLayerHost] topology=Unsupported (no Progman window)");
            return DesktopTopology.Unsupported;
        }

        IntPtr defView = FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
        nint exStyle = GetWindowLongPtr(progman, GWL_EXSTYLE);

        if ((exStyle & WS_EX_NOREDIRECTIONBITMAP) != 0 && defView != IntPtr.Zero)
        {
            // Reference also reports whether DefView is layered and covers the virtual screen;
            // both are logged as capability detail rather than fatal, so a build that drops one
            // of them still gets a working wallpaper instead of a false Unsupported.
            nint defEx = GetWindowLongPtr(defView, GWL_EXSTYLE);
            bool layered = (defEx & WS_EX_LAYERED) != 0;
            DebugLog.Log($"[DesktopLayerHost] topology=Raised (Progman noredirect, DefView " +
                         $"0x{defView.ToInt64():X} layered={layered})");
            return DesktopTopology.Raised;
        }

        if (FindWallpaperWorkerW() != IntPtr.Zero)
        {
            DebugLog.Log("[DesktopLayerHost] topology=Classic (wallpaper WorkerW present)");
            return DesktopTopology.Classic;
        }

        DebugLog.Log("[DesktopLayerHost] topology=Unsupported (neither Raised nor Classic holds)");
        return DesktopTopology.Unsupported;
    }

    private bool AttachToDesktop()
    {
        try
        {
            // Capability contract: an unidentified shell structure means we do not know where
            // the icon layer is, so we refuse to attach rather than render over the desktop.
            if (_topology == DesktopTopology.Unsupported)
            {
                DebugLog.Log("[DesktopLayerHost] attach refused - topology Unsupported (capability contract)");
                return false;
            }

            IntPtr progman = FindWindow("Progman", null);
            if (progman == IntPtr.Zero) return false;

            // 0x052C spawns WorkerW behind desktop icons
            SendMessage(progman, 0x052C, new IntPtr(1), IntPtr.Zero);

            if (_topology == DesktopTopology.Classic)
            {
                IntPtr workerW = FindWallpaperWorkerW();
                if (workerW == IntPtr.Zero) return false;

                SetParent(_window.Hwnd, workerW);
                PositionBehindIcons(_window.Hwnd);

                DebugLog.Log($"[DesktopLayerHost] Classic: attached to WorkerW={workerW.ToInt64():X}");
                return true;
            }
            else
            {
                // Raised (Win11 24H2+): attach directly to Progman
                SetParent(_window.Hwnd, progman);
                PositionBehindIcons(_window.Hwnd);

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

    /// <summary>The icon layer (SHELLDLL_DefView) of the shell — lite-wallpaper's z-order anchor.</summary>
    private static IntPtr FindDefView()
    {
        IntPtr progman = FindWindow("Progman", null);
        if (progman == IntPtr.Zero) return IntPtr.Zero;
        return FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null);
    }

    /// <summary>
    /// Z-order the host window.
    /// Raised (Win11 24H2+): insert IMMEDIATELY BELOW the icon layer (SHELLDLL_DefView) —
    /// the wallpaper itself is drawn by a sibling further down Progman's child list, so
    /// HWND_BOTTOM puts the host BEHIND it and nothing ever appears. lite-wallpaper does
    /// exactly this: SetWindowPos(insert_after = DefView) and then proves is_behind_defview().
    /// Classic: HWND_BOTTOM, because there the parent IS the wallpaper WorkerW.
    /// Evidence: RA014 live symptom "desktop isn't getting applied at all".
    /// </summary>
    private void PositionBehindIcons(IntPtr hwnd)
    {
        IntPtr insertAfter = (IntPtr)HWND_BOTTOM;
        if (_topology == DesktopTopology.Raised)
        {
            IntPtr defView = FindDefView();
            if (defView != IntPtr.Zero) insertAfter = defView;
        }

        bool proven = false;
        for (int attempt = 0; attempt < 3 && !proven; attempt++)
        {
            SetWindowPos(hwnd, insertAfter, 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);

            // Reference behaviour: never trust the SetWindowPos return — PROVE the neighbour
            // chain reaches the icon layer, and re-assert if it does not (a shell reorder can
            // land between our SetWindowPos and the check).
            proven = insertAfter == (IntPtr)HWND_BOTTOM || IsBehindIcons(hwnd);
            if (!proven)
            {
                DebugLog.Log($"[DesktopLayerHost] z-order attempt {attempt + 1} not proven — re-asserting");
                System.Threading.Thread.Sleep(15);
            }
        }

        IntPtr prev = GetWindow(hwnd, GW_HWNDPREV);
        DebugLog.Log($"[DesktopLayerHost] z-order: topology={_topology} " +
                     $"insertAfter={(insertAfter == (IntPtr)HWND_BOTTOM ? "HWND_BOTTOM" : $"DefView 0x{insertAfter.ToInt64():X}")} " +
                     $"prev=0x{prev.ToInt64():X} proven={proven}");
        _lastZOrderProven = proven;
    }

    /// <summary>Capability read-out for the Dashboard status strip (the visible contract).</summary>
    public string LayerStatus => _topology switch
    {
        DesktopTopology.Raised => _lastZOrderProven
            ? "Raised · behind icons ✓"
            : "Raised · z-order unproven",
        DesktopTopology.Classic => "Classic · WorkerW",
        _ => "Unsupported · live wallpaper unavailable",
    };

    private volatile bool _lastZOrderProven;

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
    internal const int GWL_STYLE = -16;
    internal const int WS_EX_NOREDIRECTIONBITMAP = 0x00200000;
    internal const int WS_EX_LAYERED = 0x00080000;
    internal const int WS_EX_TRANSPARENT = 0x00000020;
    internal const int WS_EX_NOACTIVATE = 0x08000000;
    internal const int WM_NCHITTEST = 0x0084;
    internal const int HTTRANSPARENT = -1;
    internal const uint WS_CHILD = 0x40000000;
    internal const uint WS_POPUP = 0x80000000;
    internal const uint WS_VISIBLE = 0x10000000;
    internal const uint WS_CLIPSIBLINGS = 0x04000000;
    internal const uint WS_CLIPCHILDREN = 0x02000000;
    internal const uint CS_VREDRAW = 0x0001;
    internal const uint CS_HREDRAW = 0x0002;
    internal const int HWND_BOTTOM = 1;
    internal const uint GW_HWNDPREV = 3;
    internal const uint SWP_NOMOVE = 0x0002;
    internal const uint SWP_NOSIZE = 0x0001;
    internal const uint SWP_NOACTIVATE = 0x0010;
    internal const uint SWP_SHOWWINDOW = 0x0040;
    internal const uint WM_DESTROY = 0x0002;
    internal const uint WM_CLOSE = 0x0010;
    internal const uint WM_ERASEBKGND = 0x0014;

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    internal static extern IntPtr FindWindow(string lpClassName, string? lpWindowName);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter,
        [MarshalAs(UnmanagedType.LPStr)] string lpszClass, [MarshalAs(UnmanagedType.LPStr)] string? lpszWindow);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SendMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SetParent(IntPtr hWnd, IntPtr hWndNewParent);

    // Phase A A1: integrity check + style repair (Reattach path).
    [DllImport("user32.dll")]
    internal static extern IntPtr GetParent(IntPtr hWnd);

    [DllImport("user32.dll")]
    internal static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    [DllImport("user32.dll")]
    internal static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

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

    [DllImport("user32.dll", SetLastError = true)]
    internal static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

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

/// <summary>
/// Desktop topology. <see cref="Unsupported"/> is the capability-contract outcome: when the
/// shell structure cannot be identified we must NOT claim a live wallpaper — we degrade
/// instead of guessing, so a future Windows update that reorganises the shell leaves the
/// user with a working static wallpaper rather than a broken desktop.
/// Evidence: lite-wallpaper's HostBackend::{RaisedProgman,ClassicWorkerW,Unsupported}.
/// </summary>
public enum DesktopTopology { Classic, Raised, Unsupported }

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
            // Reference host_proc: HTTRANSPARENT hands the hit test to the window underneath,
            // so a wallpaper can never intercept a click meant for the desktop or its icons.
            case DesktopLayerHost.WM_NCHITTEST:
                return new IntPtr(DesktopLayerHost.HTTRANSPARENT);
        }
        return DesktopLayerHost.DefWindowProc(hWnd, msg, wParam, lParam);
    };

    public void Dispose()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        // A4 explorer recovery recreates the host on the supervisor's pumping thread, and
        // DestroyWindow only works from the owning thread. If that fails, ask the owner to
        // close it; if the owner thread is already gone the OS tears the window down with it.
        if (!DesktopLayerHost.DestroyWindow(_hwnd))
            DesktopLayerHost.PostMessage(_hwnd, DesktopLayerHost.WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        _hwnd = IntPtr.Zero;
        _disposed = true;
    }
}

internal static class Kernel32
{
    [DllImport("kernel32.dll")]
    public static extern IntPtr GetModuleHandle(IntPtr lpModuleName);
}
