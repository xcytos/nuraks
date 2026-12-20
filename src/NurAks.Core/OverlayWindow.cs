using System.Runtime.InteropServices;
using System.Collections.Generic;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Core.Interop;

namespace NurAks.Core;

/// <summary>
/// Transparent overlay window for rendering above the desktop (overlay mode)
/// or behind desktop icons (underlay mode).
///
/// Overlay mode: WS_POPUP + WS_EX_LAYERED + UpdateLayeredWindow — floating
/// transparent click-through window above all other windows.
///
/// Underlay mode: SetParent to Progman/WorkerW + WS_CHILD (no WS_EX_LAYERED) +
/// BitBlt — live wallpaper behind desktop icons.
///
/// Evidence from DA010-CP002:
/// - UpdateLayeredWindow fails with ERROR_INVALID_PARAMETER (87) when the window
///   has WS_CHILD, because child windows cannot be layered (WS_EX_LAYERED).
/// - The top-level EnumWindows approach finds a tiny invisible WorkerW (133x38)
///   and never finds the icon WorkerW (SHELLDLL_DefView present) — EnumChildWindows(Progman)
///   is required to discover children of Progman.
/// - DesktopLayerHost.cs uses SetParent + WS_CHILD + SetWindowPos(HWND_BOTTOM) as the
///   reference pattern; we follow the same host-selection logic.
///
/// On Windows 11 24H2+ (raised topology, Progman has WS_EX_NOREDIRECTIONBITMAP),
///   SetParent directly to Progman.
/// On classic topology (no NOREDIRECTIONBITMAP), SetParent to the wallpaper
///   WorkerW (a child of Progman that has no SHELLDLL_DefView child).
/// </summary>
public class OverlayWindow : IOverlay
{
    private IntPtr _hwnd;
    private volatile bool _isVisible;
    private bool _disposed;
    private readonly WndProcDelegate _wndProcDelegate;
    private bool _isUnderlay;

    /// <summary>True after SetParent + WS_CHILD + style switch for underlay mode.</summary>
    private volatile bool _isAttached;

    private bool _loggedFirstUpdate;

    private const string WINDOW_CLASS = "NurAksOverlay";
    private const string WINDOW_TITLE = "NurAks";

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    public bool IsVisible => _isVisible;
    public bool IsUnderlay => _isUnderlay;
    public bool IsAttached => _isAttached;
    public IntPtr WindowHandle => _hwnd;

    public OverlayWindow()
    {
        _wndProcDelegate = WndProc;
    }

    public Task CreateAsync(bool isUnderlay = false)
    {
        _isUnderlay = isUnderlay;
        DebugLog.Log($"[OverlayWindow] CreateAsync(isUnderlay={isUnderlay}), this={this.GetHashCode():X}");
        RegisterWindowClass();
        CreateWindow();
        return Task.CompletedTask;
    }

    private void RegisterWindowClass()
    {
        var wc = new Win32.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(_wndProcDelegate),
            hInstance = Marshal.GetHINSTANCE(typeof(OverlayWindow).Module),
            lpszClassName = WINDOW_CLASS
        };

        Win32Ex.RegisterClassEx(ref wc);
    }

    private void CreateWindow()
    {
        IntPtr hInstance = Marshal.GetHINSTANCE(typeof(OverlayWindow).Module);

        int screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
        int screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);

        _hwnd = Win32Ex.CreateWindowEx(
            // Underlay starts as top-level layered popup. ShowUnderlay() will
            // SetParent and switch to WS_CHILD + remove WS_EX_LAYERED.
            // Overlay (floating): WS_EX_LAYERED enables UpdateLayeredWindow + click-through.
            // WS_EX_TRANSPARENT + WS_EX_TOPMOST for overlay-on-top behavior.
            (uint)(_isUnderlay
                ? Win32.WS_EX_LAYERED | Win32.WS_EX_NOACTIVATE
                : Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT
                | Win32.WS_EX_NOACTIVATE
                | Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW),
            WINDOW_CLASS,
            WINDOW_TITLE,
            Win32.WS_POPUP | Win32.WS_CLIPSIBLINGS | Win32.WS_CLIPCHILDREN,
            0, 0, screenW, screenH,
            IntPtr.Zero,
            IntPtr.Zero,
            hInstance,
            IntPtr.Zero
        );

        if (_hwnd == IntPtr.Zero)
            throw new InvalidOperationException("Failed to create overlay window");
    }

    public void Hide()
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32.ShowWindow(_hwnd, 0); // SW_HIDE
            _isVisible = false;
        }
    }

    public void Show()
    {
        if (_hwnd == IntPtr.Zero) return;

        _isVisible = true;

        if (_isUnderlay)
        {
            if (!_isAttached)
            {
                ShowUnderlay();
            }
            else
            {
                Win32.ShowWindow(_hwnd, 5); // SW_SHOW
                Win32.UpdateWindow(_hwnd);
            }
        }
        else
        {
            Win32.ShowWindow(_hwnd, 8); // SW_SHOWNA
        }
    }

    /// <summary>
    /// Show the window behind desktop icons (underlay mode).
    /// Detects desktop topology, finds the correct host window (Progman or WorkerW),
    /// reparents via SetParent, switches to WS_CHILD, and positions at HWND_BOTTOM.
    /// </summary>
    private void ShowUnderlay()
    {
        DebugLog.Log("[OverlayWindow] ShowUnderlay: START");

        // Step 0: Capture full desktop hierarchy BEFORE making changes.
        LogDesktopHierarchy();

        var progman = Win32.FindWindow("Progman", null!);
        DebugLog.Log($"[OverlayWindow] Underlay: progman=0x{progman.ToInt64():X}");

        if (progman == IntPtr.Zero)
        {
            DebugLog.Log("[OverlayWindow] Underlay: Progman not found — cannot attach");
            return;
        }

        // Step 1: Spawn WorkerW via 0x052C to ensure wallpaper layer exists.
        Win32.SendMessage(progman, 0x052C, new IntPtr(1), IntPtr.Zero);

        // Step 2: Detect desktop topology via WS_EX_NOREDIRECTIONBITMAP on Progman.
        nint progmanExStyle = Win32Ex.GetWindowLongPtr(progman, Win32.GWL_EXSTYLE);
        bool isRaised = (progmanExStyle & (nint)Win32.WS_EX_NOREDIRECTIONBITMAP) != 0;
        DebugLog.Log($"[OverlayWindow] Topology: {(isRaised ? "Raised (Win11 24H2+)" : "Classic")}, Progman exStyle=0x{progmanExStyle:X}");

        // Step 3: Identify the host window to parent into.
        IntPtr hostWnd;
        if (isRaised)
        {
            // Raised topology: Progman IS the wallpaper layer. Parent to it directly.
            hostWnd = progman;
            DebugLog.Log("[OverlayWindow] Raised topology: host = Progman");
        }
        else
        {
            // Classic topology: find wallpaper WorkerW (child of Progman, no SHELLDLL_DefView).
            hostWnd = FindWallpaperWorkerW(progman);
            if (hostWnd == IntPtr.Zero)
            {
                DebugLog.Log("[OverlayWindow] Classic: wallpaper WorkerW not found via EnumChildWindows(Progman) — aborting");
                return;
            }
            DebugLog.Log($"[OverlayWindow] Classic: wallpaper WorkerW=0x{hostWnd.ToInt64():X}");
        }

        // Step 4: SetParent — reparent the overlay into the desktop wallpaper layer.
        IntPtr prevParent = Win32.SetParent(_hwnd, hostWnd);
        int setParentError = Marshal.GetLastWin32Error();
        DebugLog.Log($"[OverlayWindow] SetParent(0x{_hwnd.ToInt64():X}, 0x{hostWnd.ToInt64():X}) → prevParent=0x{prevParent.ToInt64():X}, error={setParentError}");

        // Step 5: Switch WS_POPUP → WS_CHILD. Child windows cannot be layered, so this
        // is why UpdateLayeredWindow fails with error 87 — we will use BitBlt instead.
        nint oldStyle = Win32Ex.GetWindowLongPtr(_hwnd, Win32.GWL_STYLE);
        nint newStyle = unchecked((oldStyle & ~(nint)Win32.WS_POPUP) | (nint)Win32.WS_CHILD);
        nint styleRet = Win32Ex.SetWindowLongPtr(_hwnd, Win32.GWL_STYLE, newStyle);
        DebugLog.Log($"[OverlayWindow] GWL_STYLE: 0x{oldStyle:X} → 0x{newStyle:X} (ret=0x{styleRet:X})");

        // Step 6: Remove WS_EX_LAYERED. Child windows cannot use UpdateLayeredWindow.
        // We will render via BitBlt instead.
        nint oldExStyle = Win32Ex.GetWindowLongPtr(_hwnd, Win32.GWL_EXSTYLE);
        nint newExStyle = unchecked(oldExStyle & ~(nint)Win32.WS_EX_LAYERED);
        nint exStyleRet = Win32Ex.SetWindowLongPtr(_hwnd, Win32.GWL_EXSTYLE, newExStyle);
        DebugLog.Log($"[OverlayWindow] GWL_EXSTYLE: 0x{oldExStyle:X} → 0x{newExStyle:X} (ret=0x{exStyleRet:X})");

        // Step 7: Z-order. On Raised (Win11 24H2+) the wallpaper is drawn by a sibling further
        // down Progman's child list, so HWND_BOTTOM puts this window BEHIND it and nothing ever
        // appears — insert IMMEDIATELY BELOW the icon layer (SHELLDLL_DefView) instead, which is
        // what lite-wallpaper does (SetWindowPos(insert_after = DefView), then prove it).
        // Classic keeps HWND_BOTTOM: there the parent IS the wallpaper WorkerW.
        int screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
        int screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);
        IntPtr insertAfter = (IntPtr)Win32.HWND_BOTTOM;
        if (isRaised)
        {
            IntPtr defView = Win32.FindWindowEx(progman, IntPtr.Zero, "SHELLDLL_DefView", null!);
            if (defView != IntPtr.Zero) insertAfter = defView;
        }
        bool swpResult = Win32.SetWindowPos(_hwnd, insertAfter,
            0, 0, screenW, screenH,
            Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        int swpError = Marshal.GetLastWin32Error();
        DebugLog.Log($"[OverlayWindow] SetWindowPos insertAfter={(insertAfter == (IntPtr)Win32.HWND_BOTTOM ? "HWND_BOTTOM" : $"DefView 0x{insertAfter.ToInt64():X}")} result={swpResult}, error={swpError}, size={screenW}x{screenH}");

        // Step 8: Force show and initial paint.
        Win32.ShowWindow(_hwnd, 5); // SW_SHOW
        Win32.UpdateWindow(_hwnd);
        _isAttached = true;
        DebugLog.Log("[OverlayWindow] Underlay: ShowWindow + UpdateWindow done, _isAttached=true");

        // Verify parent after SetParent.
        IntPtr actualParent = Win32.GetParent(_hwnd);
        DebugLog.Log($"[OverlayWindow] Verified parent=0x{actualParent.ToInt64():X} (expected 0x{hostWnd.ToInt64():X})");
    }

    /// <summary>
    /// Find the wallpaper WorkerW (no SHELLDLL_DefView child) among children of Progman.
    /// Uses EnumChildWindows, NOT EnumWindows — the wallpaper/icon WorkerW windows
    /// are children of Progman on classic topology.
    /// </summary>
    private static IntPtr FindWallpaperWorkerW(IntPtr progman)
    {
        var found = new IntPtr[1];
        var gch = GCHandle.Alloc(found, GCHandleType.Pinned);
        try
        {
            Win32.EnumChildProc callback = (hWnd, lParam) =>
            {
                var sb = new System.Text.StringBuilder(256);
                Win32.GetClassName(hWnd, sb, sb.Capacity);
                if (sb.ToString() != "WorkerW") return true;

                IntPtr defView = Win32.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null!);
                if (defView == IntPtr.Zero && found[0] == IntPtr.Zero)
                {
                    found[0] = hWnd;
                    DebugLog.Log($"[OverlayWindow] Found wallpaper WorkerW (no SHELLDLL_DefView) child of Progman = 0x{hWnd.ToInt64():X}");
                    return false; // stop enumeration
                }
                return true;
            };

            Win32.EnumChildWindows(progman, callback, gch.AddrOfPinnedObject());
            return found[0];
        }
        finally
        {
            gch.Free();
        }
    }

    /// <summary>
    /// Log the complete relevant desktop HWND hierarchy for diagnostics.
    /// Captures: top-level windows, Progman + children, WorkerW windows,
    /// SHELLDLL_DefView, SysListView32, styles, bounds, visibility, PID/TID.
    /// </summary>
    private void LogDesktopHierarchy()
    {
        DebugLog.Log("[Hierarchy] === Desktop Hierarchy Diagnostics ===");

        // Enumerate all top-level windows.
        Win32.EnumWindows((hWnd, lParam) =>
        {
            var sb = new System.Text.StringBuilder(256);
            Win32.GetClassName(hWnd, sb, sb.Capacity);
            string cls = sb.ToString().TrimEnd('\0');

            int len = Win32Ex.GetWindowTextLength(hWnd);
            string text = "";
            if (len > 0)
            {
                var sbText = new System.Text.StringBuilder(len + 1);
                Win32Ex.GetWindowText(hWnd, sbText, len + 1);
                text = sbText.ToString();
            }

            int style = Win32.GetWindowLong(hWnd, Win32.GWL_STYLE);
            nint exStyle = Win32Ex.GetWindowLongPtr(hWnd, Win32.GWL_EXSTYLE);
            Win32.GetWindowRect(hWnd, out var rect);
            bool visible = Win32.IsWindowVisible(hWnd);
            uint pidVal;
            uint tid = Win32Ex.GetWindowThreadProcessId(hWnd, out pidVal);
            IntPtr parent = Win32.GetParent(hWnd);

            // Only log interesting windows (not every app window).
            if (cls.Contains("WorkerW") || cls == "Progman" || cls == "Shell_TrayWnd" ||
                cls == "Shell_HWND" || cls == "NotifyIconOverflowWindow" ||
                cls == "ProgramManager" || cls == "NurAksOverlay" || cls == "Shell_SecondaryDisplayHost")
            {
                DebugLog.Log($"[Hierarchy] TOP HWND=0x{hWnd.ToInt64():X} class='{cls}' text='{text}' style=0x{style:X} exStyle=0x{(int)exStyle:X} visible={visible} rect={rect.Left},{rect.Top},{rect.Width}x{rect.Height} parent=0x{parent.ToInt64():X} tid={tid} pid={pidVal}");
            }
            return true;
        }, IntPtr.Zero);

        // Progman and its children.
        var progman = Win32.FindWindow("Progman", null!);
        if (progman != IntPtr.Zero)
        {
            int progmanStyle = Win32.GetWindowLong(progman, Win32.GWL_STYLE);
            nint progmanExStyle = Win32Ex.GetWindowLongPtr(progman, Win32.GWL_EXSTYLE);
            bool hasNoRedir = (progmanExStyle & (nint)Win32.WS_EX_NOREDIRECTIONBITMAP) != 0;
            Win32.GetWindowRect(progman, out var progmanRect);
            DebugLog.Log($"[Hierarchy] Progman=0x{progman.ToInt64():X} style=0x{progmanStyle:X} exStyle=0x{(int)progmanExStyle:X} NOREDIR={hasNoRedir} rect={progmanRect.Left},{progmanRect.Top},{progmanRect.Width}x{progmanRect.Height}");

            // Enumerate ALL children of Progman. Callback captures list via closure.
            var children = new List<IntPtr>();
            Win32.EnumChildProc cb = (hWnd, lParam) =>
            {
                children.Add(hWnd);
                var sb = new System.Text.StringBuilder(256);
                Win32.GetClassName(hWnd, sb, sb.Capacity);
                string cls = sb.ToString().TrimEnd('\0');
                int style = Win32.GetWindowLong(hWnd, Win32.GWL_STYLE);
                nint exStyle = Win32Ex.GetWindowLongPtr(hWnd, Win32.GWL_EXSTYLE);
                Win32.GetWindowRect(hWnd, out var rect);
                bool visible = Win32.IsWindowVisible(hWnd);
                IntPtr defView = Win32.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null!);

                DebugLog.Log($"[Hierarchy]   CHILD HWND=0x{hWnd.ToInt64():X} class='{cls}' style=0x{style:X} exStyle=0x{(int)exStyle:X} visible={visible} rect={rect.Left},{rect.Top},{rect.Width}x{rect.Height} HasDefView={defView != IntPtr.Zero}");

                if (defView != IntPtr.Zero)
                {
                    var defViewChildren = new List<IntPtr>();
                    Win32.EnumChildProc cb2 = (hWnd2, lParam2) =>
                    {
                        defViewChildren.Add(hWnd2);
                        var sb2 = new System.Text.StringBuilder(256);
                        Win32.GetClassName(hWnd2, sb2, sb2.Capacity);
                        Win32.GetWindowRect(hWnd2, out var rect2);
                        DebugLog.Log($"[Hierarchy]     DefViewChild HWND=0x{hWnd2.ToInt64():X} class='{sb2.ToString().TrimEnd('\0')}' rect={rect2.Left},{rect2.Top},{rect2.Width}x{rect2.Height}");
                        return true;
                    };
                    Win32.EnumChildWindows(defView, cb2, IntPtr.Zero);
                    DebugLog.Log($"[Hierarchy]     SHELLDLL_DefView=0x{defView.ToInt64():X} has {defViewChildren.Count} children");
                }
                return true;
            };
            Win32.EnumChildWindows(progman, cb, IntPtr.Zero);
            DebugLog.Log($"[Hierarchy] Progman has {children.Count} children total");
        }
        else
        {
            DebugLog.Log("[Hierarchy] Progman NOT FOUND");
        }

        // All top-level WorkerW windows (for comparison with EnumChildWindows results).
        DebugLog.Log("[Hierarchy] Top-level WorkerW windows (EnumWindows):");
        int workerWCount = 0;
        Win32.EnumWindows((hWnd, lParam) =>
        {
            var sb = new System.Text.StringBuilder(256);
            Win32.GetClassName(hWnd, sb, sb.Capacity);
            if (sb.ToString() == "WorkerW")
            {
                workerWCount++;
                Win32.GetWindowRect(hWnd, out var rect);
                bool visible = Win32.IsWindowVisible(hWnd);
                int style = Win32.GetWindowLong(hWnd, Win32.GWL_STYLE);
                nint exStyle = Win32Ex.GetWindowLongPtr(hWnd, Win32.GWL_EXSTYLE);
                IntPtr defView = Win32.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null!);
                DebugLog.Log($"[Hierarchy]   WorkerW=0x{hWnd.ToInt64():X} visible={visible} rect={rect.Left},{rect.Top},{rect.Width}x{rect.Height} style=0x{style:X} exStyle=0x{(int)exStyle:X} HasDefView={defView != IntPtr.Zero}");
            }
            return true;
        }, IntPtr.Zero);
        if (workerWCount == 0) DebugLog.Log("[Hierarchy]   (none found)");

        // Active overlay context.
        DebugLog.Log($"[Hierarchy] Active overlay HWND=0x{_hwnd.ToInt64():X}, IsUnderlay={_isUnderlay}, IsAttached={_isAttached}");
        DebugLog.Log("[Hierarchy] === End Desktop Hierarchy ===");
    }

    public void Resize(int x, int y, int width, int height)
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32.SetWindowPos(_hwnd, IntPtr.Zero, x, y, width, height,
                Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        }
    }

    public void BringToFront()
    {
        if (_hwnd != IntPtr.Zero && !_isUnderlay)
        {
            Win32.SetWindowPos(_hwnd, (IntPtr)Win32.HWND_TOPMOST, 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        }
    }

    public void SetOpacity(byte opacity)
    {
        // WS_EX_LAYERED (required for SetLayeredWindowAttributes) is only present
        // on the overlay (top-level) window. The underlay child window has it removed.
        if (_hwnd != IntPtr.Zero && !_isUnderlay)
        {
            Win32.SetLayeredWindowAttributes(_hwnd, 0, opacity, Win32.LWA_ALPHA);
        }
    }

    /// <summary>
    /// Present premultiplied BGRA pixels to the overlay window.
    /// Underlay (child window): uses GDI BitBlt — UpdateLayeredWindow fails with
    /// ERROR_INVALID_PARAMETER (87) on WS_CHILD windows.
    /// Overlay (top-level): uses UpdateLayeredWindow for per-pixel alpha blending.
    /// </summary>
    public void Update(byte[] bgrabits, int width, int height)
    {
        if (_hwnd == IntPtr.Zero || bgrabits == null) return;

        if (_isUnderlay && _isAttached)
        {
            UpdateViaBitBlt(bgrabits, width, height);
        }
        else
        {
            UpdateViaLayeredWindow(bgrabits, width, height);
        }
    }

    /// <summary>
    /// BitBlt render path for underlay (WS_CHILD, no WS_EX_LAYERED).
    /// Copies premultiplied BGRA pixels from a DIB section into the child window's DC.
    /// </summary>
    private void UpdateViaBitBlt(byte[] bgrabits, int width, int height)
    {
        IntPtr hdcWindow = Win32Ex.GetDC(_hwnd);
        IntPtr hdcMem = Win32Ex.CreateCompatibleDC(hdcWindow);
        IntPtr hBitmap = IntPtr.Zero;

        try
        {
            var bmi = new Win32Ex.BITMAPINFO
            {
                bmiHeader = new Win32Ex.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<Win32Ex.BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height, // top-down DIB
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = Win32Ex.BI_RGB,
                    biSizeImage = (uint)(width * height * 4)
                }
            };

            IntPtr bits;
            hBitmap = Win32Ex.CreateDIBSection(hdcWindow, ref bmi, Win32Ex.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
            if (hBitmap != IntPtr.Zero && bits != IntPtr.Zero)
            {
                int byteCount = Math.Min(bgrabits.Length, width * height * 4);
                Marshal.Copy(bgrabits, 0, bits, byteCount);
                IntPtr hOld = Win32Ex.SelectObject(hdcMem, hBitmap);

                bool bltResult = Win32Ex.BitBlt(hdcWindow, 0, 0, width, height, hdcMem, 0, 0, Win32Ex.SRCCOPY);
                int lastError = Marshal.GetLastWin32Error();

                if (!_loggedFirstUpdate)
                {
                    _loggedFirstUpdate = true;
                    DebugLog.Log($"[OverlayWindow] First BitBlt: result={bltResult}, lastError={lastError}, width={width}, height={height}, byteCount={byteCount}");
                }

                Win32Ex.SelectObject(hdcMem, hOld);
            }
            else
            {
                DebugLog.Log($"[OverlayWindow] BitBlt: CreateDIBSection failed, hBitmap={hBitmap == IntPtr.Zero}, bits={bits == IntPtr.Zero}");
            }
        }
        finally
        {
            if (hBitmap != IntPtr.Zero) Win32Ex.DeleteObject(hBitmap);
            if (hdcMem != IntPtr.Zero) Win32Ex.DeleteDC(hdcMem);
            Win32Ex.ReleaseDC(_hwnd, hdcWindow);
        }
    }

    /// <summary>
    /// UpdateLayeredWindow render path for overlay (top-level WS_POPUP + WS_EX_LAYERED).
    /// </summary>
    private void UpdateViaLayeredWindow(byte[] bgrabits, int width, int height)
    {
        IntPtr hdcScreen = IntPtr.Zero;
        IntPtr hdcMem2 = IntPtr.Zero;
        IntPtr hBitmap2 = IntPtr.Zero;
        try
        {
            hdcScreen = Win32Ex.GetDC(IntPtr.Zero);
            hdcMem2 = Win32Ex.CreateCompatibleDC(hdcScreen);

            var bmi2 = new Win32Ex.BITMAPINFO
            {
                bmiHeader = new Win32Ex.BITMAPINFOHEADER
                {
                    biSize = (uint)Marshal.SizeOf<Win32Ex.BITMAPINFOHEADER>(),
                    biWidth = width,
                    biHeight = -height,
                    biPlanes = 1,
                    biBitCount = 32,
                    biCompression = Win32Ex.BI_RGB,
                    biSizeImage = (uint)(width * height * 4)
                }
            };

            IntPtr bits2;
            hBitmap2 = Win32Ex.CreateDIBSection(hdcScreen, ref bmi2, Win32Ex.DIB_RGB_COLORS, out bits2, IntPtr.Zero, 0);
            if (hBitmap2 != IntPtr.Zero && bits2 != IntPtr.Zero)
            {
                Marshal.Copy(bgrabits, 0, bits2, Math.Min(bgrabits.Length, width * height * 4));
                IntPtr hOld2 = Win32Ex.SelectObject(hdcMem2, hBitmap2);

                var ptDst = new Win32.POINT { X = 0, Y = 0 };
                var ptSrc = new Win32.POINT { X = 0, Y = 0 };
                var size = new Win32.SIZE { cx = width, cy = height };
                var blend = new Win32.BLENDFUNCTION
                {
                    BlendOp = Win32.BLENDFUNCTION.AC_SRC_OVER,
                    BlendFlags = 0,
                    SourceConstantAlpha = 255,
                    AlphaFormat = Win32.BLENDFUNCTION.AC_SRC_ALPHA
                };

                bool ulwResult = Win32.UpdateLayeredWindow(_hwnd, hdcScreen, ref ptDst, ref size, hdcMem2, ref ptSrc, 0, ref blend, Win32.ULW_ALPHA);
                int lastError = Marshal.GetLastWin32Error();
                if (!_loggedFirstUpdate)
                {
                    _loggedFirstUpdate = true;
                    DebugLog.Log($"[OverlayWindow] First UpdateLayeredWindow: result={ulwResult}, lastError={lastError}, hBitmap={hBitmap2 != IntPtr.Zero}, width={width}, height={height}");
                }

                Win32Ex.SelectObject(hdcMem2, hOld2);
            }
        }
        finally
        {
            if (hBitmap2 != IntPtr.Zero) Win32Ex.DeleteObject(hBitmap2);
            if (hdcMem2 != IntPtr.Zero) Win32Ex.DeleteDC(hdcMem2);
            if (hdcScreen != IntPtr.Zero) Win32Ex.ReleaseDC(IntPtr.Zero, hdcScreen);
        }
    }

    public float GetScaleFactor()
    {
        if (_hwnd == IntPtr.Zero) return 1.0f;
        IntPtr hdc = Win32Ex.GetDC(IntPtr.Zero);
        if (hdc == IntPtr.Zero) return 1.0f;
        try
        {
            int dpi = Win32Ex.GetDeviceCaps(hdc, 88);
            return dpi > 0 ? dpi / 96.0f : 1.0f;
        }
        finally
        {
            Win32Ex.ReleaseDC(IntPtr.Zero, hdc);
        }
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case 0x0014: // WM_ERASEBKGND
                return new IntPtr(1);

            case 0x0005: // WM_SIZE
                // Do NOT hide when parent is minimized — live wallpaper must stay visible
                return IntPtr.Zero;

            case 0x0044: // WM_WINDOWPOSCHANGING
                if (lParam != IntPtr.Zero)
                {
                    var pos = Marshal.PtrToStructure<Win32.WINDOWPOS>(lParam);
                    pos.flags |= Win32.SWP_NOACTIVATE;
                    Marshal.StructureToPtr(pos, lParam, true);
                }
                return new IntPtr(1); // TRUE — allow the position change

            case 0x0083: // WM_NCCALCSIZE
                return IntPtr.Zero;

            case 0x0084: // WM_NCHITTEST
                if (_isUnderlay)
                    return new IntPtr(-1); // HTTRANSPARENT — let clicks pass through to desktop icons
                return new IntPtr(1); // HTCLIENT
        }

        return Win32Ex.DefWindowProc(hWnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            if (_hwnd != IntPtr.Zero)
            {
                DebugLog.Log($"[OverlayWindow] Dispose: destroying HWND=0x{_hwnd.ToInt64():X}");
                Win32Ex.DestroyWindow(_hwnd);
                _hwnd = IntPtr.Zero;
            }
            _disposed = true;
        }
    }

    ~OverlayWindow()
    {
        Dispose(false);
    }
}