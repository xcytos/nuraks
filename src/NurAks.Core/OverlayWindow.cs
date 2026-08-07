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
    private bool _isVisible;
    private bool _disposed;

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
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = WndProc,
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
            Win32.WS_EX_LAYERED | Win32.WS_EX_TRANSPARENT | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE,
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

        Win32.SetLayeredWindowAttributes(_hwnd, 0, 255, Win32.LWA_ALPHA);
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

    public float GetScaleFactor()
    {
        return 1.0f;
    }

    private IntPtr WndProc(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam)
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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEX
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
