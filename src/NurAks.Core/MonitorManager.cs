using System.Runtime.InteropServices;
using NurAks.Core.Interop;

namespace NurAks.Core;

/// <summary>
/// Manages display monitor enumeration and information.
/// </summary>
public class MonitorManager
{
    private readonly List<MonitorInfo> _monitors = new();

    /// <summary>List of all connected monitors.</summary>
    public IReadOnlyList<MonitorInfo> Monitors => _monitors.AsReadOnly();

    /// <summary>Primary monitor.</summary>
    public MonitorInfo? PrimaryMonitor => _monitors.FirstOrDefault(m => m.IsPrimary);

    /// <summary>Number of connected monitors.</summary>
    public int Count => _monitors.Count;

    /// <summary>Refresh the list of monitors.</summary>
    public void Refresh()
    {
        _monitors.Clear();
        Win32.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, MonitorEnumCallback, IntPtr.Zero);
    }

    private bool MonitorEnumCallback(IntPtr hMonitor, IntPtr hdcMonitor, ref Win32.RECT lprcMonitor, IntPtr dwData)
    {
        var info = new Win32.MONITORINFO { cbSize = Marshal.SizeOf<Win32.MONITORINFO>() };

        if (Win32.GetMonitorInfo(hMonitor, ref info))
        {
            Win32.GetDpiForMonitor(hMonitor, Win32.MonitorDpiType.MDT_EFFECTIVE_DPI, out uint dpiX, out uint dpiY);

            var monitor = new MonitorInfo
            {
                Handle = hMonitor,
                Bounds = info.rcMonitor,
                WorkArea = info.rcWork,
                IsPrimary = (info.dwFlags & 1) != 0,
                DpiX = dpiX,
                DpiY = dpiY
            };

            _monitors.Add(monitor);
        }

        return true;
    }

    /// <summary>Get monitor containing a point.</summary>
    public MonitorInfo? GetMonitorFromPoint(int x, int y)
    {
        var pt = new Win32.POINT { X = x, Y = y };
        IntPtr hMonitor = Win32.MonitorFromPoint(pt, Win32.MONITOR_DEFAULTTONEAREST);
        return _monitors.FirstOrDefault(m => m.Handle == hMonitor);
    }

    /// <summary>Get monitor containing a window.</summary>
    public MonitorInfo? GetMonitorFromWindow(IntPtr hwnd)
    {
        IntPtr hMonitor = Win32.MonitorFromWindow(hwnd, Win32.MONITOR_DEFAULTTONEAREST);
        return _monitors.FirstOrDefault(m => m.Handle == hMonitor);
    }
}
