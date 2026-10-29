using System.Runtime.InteropServices;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Core.Interop;

namespace NurAks.Core;

/// <summary>
/// Transparent overlay window for rendering above the desktop.
/// Uses Win32 layered window for click-through and transparency.
/// Single monitor support.
/// </summary>
public class OverlayWindow : IOverlay
{
    private IntPtr _hwnd;
    private volatile bool _isVisible;
    private bool _disposed;
    private readonly WndProcDelegate _wndProcDelegate = WndProc;
    private bool _isUnderlay;
    private bool _loggedFirstUpdate;

    private const string WINDOW_CLASS = "NurAksOverlay";
    private const string WINDOW_TITLE = "NurAks";

    public bool IsVisible => _isVisible;
    public bool IsUnderlay => _isUnderlay;
    public IntPtr WindowHandle => _hwnd;

    /// <summary>
    /// Create the overlay window. If isUnderlay is true, the window is placed BEHIND
    /// desktop icons (below Progman) so it functions as live wallpaper rather than
    /// an overlay above all windows.
    /// </summary>
    public Task CreateAsync(bool isUnderlay = false)
    {
        _isUnderlay = isUnderlay;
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

    private delegate IntPtr WndProcDelegate(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);

    private void CreateWindow()
    {
        IntPtr hInstance = Marshal.GetHINSTANCE(typeof(OverlayWindow).Module);

        int screenW = Win32.GetSystemMetrics(Win32.SM_CXSCREEN);
        int screenH = Win32.GetSystemMetrics(Win32.SM_CYSCREEN);

        _hwnd = Win32Ex.CreateWindowEx(
            // Underlay (live wallpaper): WS_EX_LAYERED enables UpdateLayeredWindow.
            // NO WS_EX_TOPMOST — allows window to be placed below icon layer via HWND_BOTTOM.
            // NO WS_EX_TRANSPARENT — needed so the window receives paint messages and
            // BitBlt/UpdateLayeredWindow can render content onto it.
            // Overlay (floating): WS_EX_LAYERED + WS_EX_TRANSPARENT + WS_EX_TOPMOST.
            (_isUnderlay
                ? Win32.WS_EX_LAYERED | Win32.WS_EX_NOACTIVATE
                : Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT
                | Win32.WS_EX_NOACTIVATE
                | Win32.WS_EX_TOPMOST | Win32.WS_EX_TOOLWINDOW),
            WINDOW_CLASS,
            WINDOW_TITLE,
            // WS_POPUP: allows window to stay visible when parent app is minimized.
            // DO NOT switch to WS_CHILD for underlay — UpdateLayeredWindow requires
            // a layered (popup) window, and child windows cannot be layered.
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
            Win32.ShowWindow(_hwnd, 0);
            _isVisible = false;
        }
    }

    public void Show()
    {
        if (_hwnd != IntPtr.Zero)
        {
            _isVisible = true;

            if (_isUnderlay)
            {
                // Position window BEHIND desktop icons BEFORE showing.
                // WorkerW without SHELLDLL_DefView = wallpaper layer (behind icons)
                // WorkerW with SHELLDLL_DefView = icon layer (above wallpaper)
                var progman = Win32.FindWindow("Progman", null!);
                DebugLog.Log($"[OverlayWindow] Underlay: progman={progman.ToInt64():X}");

                if (progman != IntPtr.Zero)
                {
                    // 0x052C spawns WorkerW behind desktop icons
                    Win32.SendMessage(progman, 0x052C, new IntPtr(1), IntPtr.Zero);

                    // Find all WorkerW windows and pick the one WITHOUT SHELLDLL_DefView
                    // (the wallpaper layer, not the icon layer)
                    var found = new IntPtr[1];
                    var gch = GCHandle.Alloc(found, GCHandleType.Pinned);
                    try
                    {
                        Win32.EnumChildProc callback = (hWnd, lParam) =>
                        {
                            var sb = new System.Text.StringBuilder(256);
                            Win32.GetClassName(hWnd, sb, sb.Capacity);
                            string cls = sb.ToString().TrimEnd('\0');
                            if (cls != "WorkerW") return true; // skip non-WorkerW

                            // Check if this WorkerW has SHELLDLL_DefView (icon layer)
                            IntPtr defView = Win32.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null!);
                            DebugLog.Log($"[OverlayWindow] Underlay: WorkerW hwnd={hWnd.ToInt64():X}, hasDefView={defView != IntPtr.Zero}");
                            if (defView == IntPtr.Zero)
                            {
                                // No SHELLDLL_DefView = wallpaper layer (behind icons)
                                found[0] = hWnd;
                                return false; // stop — found the wallpaper layer
                            }
                            return true; // icon layer, keep looking
                        };

                        // Try EnumChildWindows on Progman first (correct approach per DesktopLayerHost)
                        Win32.EnumChildWindows(progman, callback, gch.AddrOfPinnedObject());
                        DebugLog.Log($"[OverlayWindow] Underlay: EnumChildWindows result={found[0].ToInt64():X}");

                        // If not found as child, try EnumWindows (top-level) to find WorkerW layers
                        if (found[0] == IntPtr.Zero)
                        {
                            Win32.EnumWindowsProc topCallback = (hWnd, lParam) =>
                            {
                                var sb = new System.Text.StringBuilder(256);
                                Win32.GetClassName(hWnd, sb, sb.Capacity);
                                string cls = sb.ToString().TrimEnd('\0');
                                if (cls != "WorkerW") return true;

                                IntPtr defView = Win32.FindWindowEx(hWnd, IntPtr.Zero, "SHELLDLL_DefView", null!);
                                DebugLog.Log($"[OverlayWindow] Underlay: top-level WorkerW hwnd={hWnd.ToInt64():X}, hasDefView={defView != IntPtr.Zero}");
                                if (defView == IntPtr.Zero)
                                {
                                    found[0] = hWnd;
                                    return false;
                                }
                                return true;
                            };

                            Win32.EnumWindows(topCallback, IntPtr.Zero);
                            DebugLog.Log($"[OverlayWindow] Underlay: EnumWindows result={found[0].ToInt64():X}");
                        }
                    }
                    finally { gch.Free(); }

                    if (found[0] != IntPtr.Zero)
                    {
                        // CORRECT APPROACH (from DesktopLayerHost.cs):
                        // SetParent makes us a CHILD of WorkerW — this is the ONLY way
                        // to render behind desktop icons. WorkerW is the wallpaper layer,
                        // and anything parented to it appears below Progman (icons).
                        //
                        // UpdateLayeredWindow does NOT work for child windows (blt-model
                        // restriction). DesktopLayerHost uses CanvasSwapChain (flip-model)
                        // which DOES work for child windows.
                        IntPtr prevParent = Win32.SetParent(_hwnd, found[0]);
                        int setParentError = Marshal.GetLastWin32Error();
                        DebugLog.Log($"[OverlayWindow] Underlay: SetParent returned=0x{prevParent.ToInt64():X}, error={setParentError}, target WorkerW=0x{found[0].ToInt64():X}");

                        // Switch from WS_POPUP to WS_CHILD: this makes the window a true
                        // child of WorkerW's client area, composited ON TOP of WorkerW's
                        // wallpaper surface.
                        // Evidence: DesktopLayerHost.cs:196 — "switch to WS_CHILD via SetWindowLong"
                        int style = Win32.GetWindowLong(_hwnd, Win32.GWL_STYLE);
                        int newStyle = unchecked((style & ~(int)Win32.WS_POPUP)) | (int)Win32.WS_CHILD | (int)Win32.WS_VISIBLE;
                        Win32.SetWindowLong(_hwnd, Win32.GWL_STYLE, newStyle);
                        DebugLog.Log($"[OverlayWindow] Underlay: switched style 0x{style:X} → 0x{newStyle:X} (WS_POPUP→WS_CHILD)");

                        // Place overlay at the BOTTOM of WorkerW's child Z-order.
                        // WorkerW renders wallpaper on its OWN surface (below children).
                        // HWND_BOTTOM ensures the overlay is below the wallpaper surface
                        // but still above the parent Progman layer (icons are in a separate layer).
                        Win32.SetWindowPos(_hwnd, new IntPtr(Win32.HWND_BOTTOM),
                            0, 0, 0, 0,
                            Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
                        // Explicitly show the child window
                        Win32.ShowWindow(_hwnd, 5); // SW_SHOW
                        Win32.UpdateWindow(_hwnd);
                        DebugLog.Log($"[OverlayWindow] Underlay: SetWindowPos HWND_BOTTOM + ShowWindow done");

                        // Verify
                        IntPtr parent = Win32.GetParent(_hwnd);
                        DebugLog.Log($"[OverlayWindow] Underlay: verified parent=0x{parent.ToInt64():X}");
                    }
                    else
                    {
                        DebugLog.Log("[OverlayWindow] Underlay: wallpaper-layer WorkerW not found — window will not be shown");
                    }
                }
                else
                {
                    DebugLog.Log("[OverlayWindow] Underlay: Progman not found — window will not be shown");
                }
            }
            else
            {
                // Non-underlay (floating overlay): show normally
                Win32.ShowWindow(_hwnd, 8);
            }
        }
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
        if (_hwnd != IntPtr.Zero)
        {
            Win32.SetWindowPos(_hwnd, (IntPtr)Win32.HWND_TOPMOST, 0, 0, 0, 0,
                Win32.SWP_NOMOVE | Win32.SWP_NOSIZE | Win32.SWP_NOACTIVATE | Win32.SWP_SHOWWINDOW);
        }
    }

    public void SetOpacity(byte opacity)
    {
        if (_hwnd != IntPtr.Zero)
        {
            Win32.SetLayeredWindowAttributes(_hwnd, 0, opacity, Win32.LWA_ALPHA);
        }
    }

    /// <summary>
    /// Present premultiplied BGRA pixels to the overlay window.
    /// Underlay (child) mode: uses GDI BitBlt — UpdateLayeredWindow does NOT work for child windows.
    /// Overlay (top-level) mode: uses UpdateLayeredWindow with alpha blending.
    /// </summary>
    public void Update(byte[] bgrabits, int width, int height)
    {
        if (_hwnd == IntPtr.Zero || bgrabits == null) return;

        if (_isUnderlay)
        {
            // Child window: use GDI BitBlt. UpdateLayeredWindow fails with error 87
            // (ERROR_INVALID_PARAMETER) because it requires WS_EX_LAYERED which
            // child windows cannot have.
            IntPtr hdcWnd = IntPtr.Zero;
            IntPtr hdcMem = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            try
            {
                hdcWnd = Win32Ex.GetDC(_hwnd);
                hdcMem = Win32Ex.CreateCompatibleDC(hdcWnd);

                var bmi = new Win32Ex.BITMAPINFO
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

                IntPtr bits;
                hBitmap = Win32Ex.CreateDIBSection(hdcWnd, ref bmi, Win32Ex.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
                if (hBitmap != IntPtr.Zero && bits != IntPtr.Zero)
                {
                    Marshal.Copy(bgrabits, 0, bits, Math.Min(bgrabits.Length, width * height * 4));
                    IntPtr hOld = Win32Ex.SelectObject(hdcMem, hBitmap);
                    Win32Ex.BitBlt(hdcWnd, 0, 0, width, height, hdcMem, 0, 0, Win32Ex.SRCCOPY);
                    Win32Ex.SelectObject(hdcMem, hOld);

                    if (!_loggedFirstUpdate)
                    {
                        _loggedFirstUpdate = true;
                        DebugLog.Log($"[OverlayWindow] First BitBlt (underlay): hdcWnd={hdcWnd != IntPtr.Zero}, hBitmap={hBitmap != IntPtr.Zero}, width={width}, height={height}");
                    }
                }
            }
            finally
            {
                if (hBitmap != IntPtr.Zero) Win32Ex.DeleteObject(hBitmap);
                if (hdcMem != IntPtr.Zero) Win32Ex.DeleteDC(hdcMem);
                if (hdcWnd != IntPtr.Zero) Win32Ex.ReleaseDC(_hwnd, hdcWnd);
            }
            return;
        }

        // Overlay (top-level) mode: UpdateLayeredWindow with alpha blending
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

    private static IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        switch (msg)
        {
            case 0x0014: // WM_ERASEBKGND
                return new IntPtr(1);

            case 0x0005: // WM_SIZE
                // Do NOT hide when parent is minimized — live wallpaper must stay visible
                return IntPtr.Zero;

            case 0x0044: // WM_WINDOWPOSCHANGING
                // Do NOT force Z-order here — SetWindowPos in Show() already places
                // us above WorkerW (behind desktop icons). Forcing HWND_BOTTOM would
                // push us behind the wallpaper. Just block activation.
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
                return new IntPtr(1);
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

