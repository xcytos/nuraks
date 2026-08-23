using System.Runtime.InteropServices;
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

    private const string WINDOW_CLASS = "NurAksOverlay";
    private const string WINDOW_TITLE = "NurAks";

    public bool IsVisible => _isVisible;
    public IntPtr WindowHandle => _hwnd;

    public Task CreateAsync()
    {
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
            Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE | Win32.WS_EX_TOPMOST,
            WINDOW_CLASS,
            WINDOW_TITLE,
            0,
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
            Win32.ShowWindow(_hwnd, 8);
            _isVisible = true;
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
    /// Present premultiplied BGRA pixels to the layered window.
    /// </summary>
    public void Update(byte[] bgrabits, int width, int height)
    {
        if (_hwnd == IntPtr.Zero || bgrabits == null) return;

        IntPtr hdcScreen = IntPtr.Zero;
        IntPtr hdcMem = IntPtr.Zero;
        IntPtr hBitmap = IntPtr.Zero;
        try
        {
            hdcScreen = Win32Ex.GetDC(IntPtr.Zero);
            hdcMem = Win32Ex.CreateCompatibleDC(hdcScreen);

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
            hBitmap = Win32Ex.CreateDIBSection(hdcScreen, ref bmi, Win32Ex.DIB_RGB_COLORS, out bits, IntPtr.Zero, 0);
            if (hBitmap != IntPtr.Zero && bits != IntPtr.Zero)
            {
                Marshal.Copy(bgrabits, 0, bits, Math.Min(bgrabits.Length, width * height * 4));
                IntPtr hOld = Win32Ex.SelectObject(hdcMem, hBitmap);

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

                Win32.UpdateLayeredWindow(_hwnd, hdcScreen, ref ptDst, ref size, hdcMem, ref ptSrc, 0, ref blend, Win32.ULW_ALPHA);

                Win32Ex.SelectObject(hdcMem, hOld);
            }
        }
        finally
        {
            if (hBitmap != IntPtr.Zero) Win32Ex.DeleteObject(hBitmap);
            if (hdcMem != IntPtr.Zero) Win32Ex.DeleteDC(hdcMem);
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
