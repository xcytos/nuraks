using NurAks.Common;
using NurAks.Common.Models;
using NurAks.Core;
using NurAks.Wallpaper.Utils;
using System.Runtime.InteropServices;

namespace NurAks.Wallpaper;

/// <summary>
/// Win32 P/Invoke wrappers used as a fallback when the IDesktopWallpaper
/// COM class is not registered (e.g. Windows 11 Home, containers, Server Core).
/// SystemParametersInfo with SPI_SETDESKWALLPAPER supports static wallpaper
/// on all Windows editions — for "live" wallpaper we periodically write a new
/// BMP and re-call SPI_SETDESKWALLPAPER (classic live-wallpaper technique).
/// </summary>
internal static class NativeMethods
{
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam,
        string pvParam, uint fWinIni);

    /// <summary>
    /// GET overload (SPI_GETDESKWALLPAPER): the system WRITES up to uiParam
    /// characters into pvParam, so the buffer must be writable. Passing a string
    /// here (the only signature that existed before) handed user32 a pointer to
    /// immutable GC-heap string data and let it overwrite ~520 bytes past a short
    /// path — heap corruption that later surfaced as a native ACCESS_VIOLATION
    /// (0xC0000005) inside Win2D/CsWinRT during the very next WinRT call.
    /// Evidence: desktest initstage 3/4 + warm/render1 fatal "Internal CLR error
    /// (0x80131506)" with exit 0xC0000005, isolated to GetOriginalWallpaperPath().
    /// </summary>
    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode,
        EntryPoint = "SystemParametersInfo")]
    public static extern bool SystemParametersInfo(uint uiAction, uint uiParam,
        System.Text.StringBuilder pvParam, uint fWinIni);

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg,
        IntPtr wParam, string? lParam, uint fuFlags, uint uTimeoutMs,
        out IntPtr lpdwResult);

    public const uint SPI_SETDESKWALLPAPER = 0x0014;
    public const uint SPI_GETDESKWALLPAPER = 0x0073;
    public const uint SPIF_UPDATEINIFILE = 0x01;
    public const uint SPIF_SENDWININCHANGE = 0x02;
    public const uint WM_SETTINGCHANGE = 0x001A;
    public const uint SMTO_ABORTIFHUNG = 0x0002;
}

/// <summary>
/// COM interface for IDesktopWallpaper (Windows 11 / Windows 8+ desktop wallpaper API).
/// Allows setting wallpaper per-monitor via the system wallpaper service.
/// </summary>
[ComImport]
[Guid("C2B9FE8B-2D37-4366-AB6D-D03030CB1049")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IDesktopWallpaper
{
    void SetWallpaper(
        [MarshalAs(UnmanagedType.LPWStr)] string monitorID,
        [MarshalAs(UnmanagedType.LPWStr)] string wallpaper);

    void GetWallpaper(
        [MarshalAs(UnmanagedType.LPWStr)] string monitorID,
        out IntPtr wallpaper);

    void GetMonitorDevicePathAt(
        uint monitorIndex,
        out IntPtr monitorID);

    void GetMonitorDevicePathCount(
        out uint count);
}

/// <summary>
/// Describes a single desktop monitor for wallpaper rendering.
/// </summary>
public class DesktopMonitor
{
    public string MonitorID { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }
    public bool IsPrimary { get; set; }
}

/// <summary>
    /// Manages setting the HexRingPattern (or any wallpaper pattern) as the actual
    /// Windows desktop wallpaper via IDesktopWallpaper, instead of using an overlay
    /// window. Saves original wallpaper paths for restoration on disable.
///
/// Evidence: IWallpaperEngine interface (IWallpaperEngine.cs:10) — engine manages
/// render loop and config; desktop mode delegates wallpaper-setting to this service.
/// Evidence: RgbSyncService.cs:151 — System.Drawing.Common available on Windows for BMP export
/// Evidence: WallpaperRenderer.cs:121 — GetPixelBytes() returns BGRA8 pixels from CanvasRenderTarget
/// </summary>
public enum WallpaperApiMode
{
    /// <summary>Real IDesktopWallpaper COM interface (Windows 8+ full desktop editions).</summary>
    DesktopWallpaperCom,
    /// <summary>SystemParametersInfo fallback (works on Windows Home / containers / Server Core).</summary>
    SystemParametersInfo,
}

public class DesktopWallpaperService : IDisposable
{
    private IDesktopWallpaper? _desktopWallpaper;
    private readonly Dictionary<string, string?> _originalWallpapers = new();
    private WallpaperApiMode _apiMode;
    private string? _originalWallpaperPath;
    private bool _disposed;

    // CLSID_DesktopWallpaper = 05258314-D68F-4573-AEAB-702E19F90433
    private const string DesktopWallpaperClsid = "05258314-D68F-4573-AEAB-702E19F90433";
    private string TempWallpaperPath =>
        Path.Combine(Path.GetTempPath(), $"NurAksWallpaper_{Guid.NewGuid():N}.bmp");
    private string? _lastTempWallpaperPath;

    public WallpaperApiMode ApiMode => _apiMode;
    public bool IsComAvailable => _apiMode == WallpaperApiMode.DesktopWallpaperCom;

    public async Task InitializeAsync()
    {
        // Attempt IDesktopWallpaper COM activation first — it supports per-monitor
        // wallpaper which is the preferred path for multi-monitor systems.
        try
        {
            var type = Type.GetTypeFromCLSID(new Guid(DesktopWallpaperClsid));
            if (type != null)
            {
                var instance = Activator.CreateInstance(type);
                if (instance != null)
                {
                    _desktopWallpaper = (IDesktopWallpaper)instance;
                    _apiMode = WallpaperApiMode.DesktopWallpaperCom;
                    DebugLog.Log("[NurAks-Wallpaper] DesktopWallpaperService: using IDesktopWallpaper COM API");

                    // Save original wallpaper paths per monitor for restoration
                    _desktopWallpaper.GetMonitorDevicePathCount(out uint monitorCount);
                    for (uint i = 0; i < monitorCount; i++)
                    {
                        _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr monitorIdPtr);
                        string monitorID = Marshal.PtrToStringUni(monitorIdPtr) ?? string.Empty;
                        Marshal.FreeCoTaskMem(monitorIdPtr);

                        try
                        {
                            _desktopWallpaper.GetWallpaper(monitorID, out IntPtr wallpaperPtr);
                            if (wallpaperPtr != IntPtr.Zero)
                            {
                                _originalWallpapers[monitorID] = Marshal.PtrToStringUni(wallpaperPtr);
                                Marshal.FreeCoTaskMem(wallpaperPtr);
                            }
                            else
                            {
                                _originalWallpapers[monitorID] = null;
                            }
                        }
                        catch
                        {
                            _originalWallpapers[monitorID] = null;
                        }
                    }

                    await Task.CompletedTask;
                    return;
                }
            }
        }
        catch (COMException ex) when (ex.HResult == unchecked((int)0x80040154))
        {
            DebugLog.Log($"[NurAks-Wallpaper] DesktopWallpaperService: IDesktopWallpaper COM not registered (0x80040154), falling back to SystemParametersInfo");
        }

        // Fallback: SystemParametersInfo — works on all Windows editions including Home/Core
        _apiMode = WallpaperApiMode.SystemParametersInfo;
        _originalWallpaperPath = GetOriginalWallpaperPath();
        DebugLog.Log($"[NurAks-Wallpaper] DesktopWallpaperService: using SystemParametersInfo fallback, original wallpaper: {_originalWallpaperPath ?? "(none)"}");
        await Task.CompletedTask;
    }

    private static string? GetOriginalWallpaperPath()
    {
        // SPI_GETDESKWALLPAPER writes INTO pvParam — must be a writable buffer.
        var sb = new System.Text.StringBuilder(1024);
        bool ok = NativeMethods.SystemParametersInfo(
            NativeMethods.SPI_GETDESKWALLPAPER,
            (uint)sb.Capacity,
            sb,
            0);
        if (!ok || sb.Length == 0)
            return null;
        return sb.ToString();
    }

    /// <summary>
    /// Get all monitors with their device paths and dimensions.
    /// Cross-references IDesktopWallpaper device paths with MonitorManager
    /// (both enumerate monitors in primary-first order so indices align).
    /// </summary>
    /// <summary>
    /// Get all monitors with their device paths and dimensions.
    /// In SysParam fallback mode (single wallpaper for all monitors), returns
    /// a single entry representing the primary monitor.
    /// </summary>
    public List<DesktopMonitor> GetDesktopMonitors()
    {
        var result = new List<DesktopMonitor>();
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            var monitors = new MonitorManager();
            monitors.Refresh();
            var primary = monitors.PrimaryMonitor;
            if (primary != null)
            {
                result.Add(new DesktopMonitor
                {
                    MonitorID = string.Empty, // SysParam applies to all monitors
                    Width = primary.Width,
                    Height = primary.Height,
                    IsPrimary = true
                });
            }
            return result;
        }

        if (_desktopWallpaper == null) return result;

        var monitors2 = new MonitorManager();
        monitors2.Refresh();
        var monitorList = monitors2.Monitors.ToList();

        _desktopWallpaper.GetMonitorDevicePathCount(out uint count);
        for (uint i = 0; i < count && i < (uint)monitorList.Count; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr monitorIdPtr);
            string monitorID = Marshal.PtrToStringUni(monitorIdPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(monitorIdPtr);

            var monitor = monitorList[(int)i];
            result.Add(new DesktopMonitor
            {
                MonitorID = monitorID,
                Width = monitor.Width,
                Height = monitor.Height,
                IsPrimary = monitor.IsPrimary
            });
        }

        return result;
    }

    /// <summary>
    /// Set the wallpaper for a single monitor from BGRA8 pixel data.
    /// In SysParam fallback mode, this sets the single global wallpaper for all monitors.
    /// </summary>
    public void SetWallpaperForMonitor(string monitorID, byte[] bgraPixels, int width, int height)
    {
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            SetWallpaperForAllMonitors(bgraPixels, width, height);
            return;
        }

        if (_desktopWallpaper == null) return;

        var tempPath = Path.Combine(Path.GetTempPath(), $"NurAksWallpaper_{Guid.NewGuid():N}.bmp");
        BmpExporter.SaveBmp(tempPath, bgraPixels, width, height);
        _desktopWallpaper.SetWallpaper(monitorID, tempPath);
        try { File.Delete(tempPath); } catch { }
    }

    /// <summary>
    /// Set the wallpaper for all monitors from BGRA8 pixel data.
    /// Creates a temp BMP file and calls IDesktopWallpaper::SetWallpaper for each monitor,
    /// or uses SystemParametersInfo(SPI_SETDESKWALLPAPER) in fallback mode.
    /// </summary>
    public void SetWallpaperForAllMonitors(byte[] bgraPixels, int width, int height)
    {
        DebugLog.Log($"[NurAks-Wallpaper] SetWallpaper: {width}x{height}, {bgraPixels?.Length ?? 0} bytes, apiMode={_apiMode}");
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            // Use unique file path per call — SystemParametersInfo caches wallpaper by
            // file path, so same path = no update. Unique paths force re-read for animation.
            var tempPath = TempWallpaperPath;
            BmpExporter.SaveBmp(tempPath, bgraPixels, width, height);
            NativeMethods.SystemParametersInfo(
                NativeMethods.SPI_SETDESKWALLPAPER,
                0,
                tempPath,
                NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);

            // Clean up previous temp file
            if (_lastTempWallpaperPath != null && _lastTempWallpaperPath != tempPath)
            {
                try { File.Delete(_lastTempWallpaperPath); } catch { }
            }
            _lastTempWallpaperPath = tempPath;
            return;
        }

        if (_desktopWallpaper == null) return;

        var tempPath2 = TempWallpaperPath;
        BmpExporter.SaveBmp(tempPath2, bgraPixels, width, height);

        _desktopWallpaper.GetMonitorDevicePathCount(out uint monitorCount);
        for (uint i = 0; i < monitorCount; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr monitorIdPtr);
            string monitorID = Marshal.PtrToStringUni(monitorIdPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(monitorIdPtr);

            _desktopWallpaper.SetWallpaper(monitorID, tempPath2);
        }
        try { File.Delete(tempPath2); } catch { }
    }

    /// <summary>
    /// Set the wallpaper for all monitors using a file path.
    /// </summary>
    public void SetWallpaperForAllMonitors(string wallpaperPath)
    {
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            NativeMethods.SystemParametersInfo(
                NativeMethods.SPI_SETDESKWALLPAPER,
                0,
                wallpaperPath,
                NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);
            return;
        }

        if (_desktopWallpaper == null) return;

        _desktopWallpaper.GetMonitorDevicePathCount(out uint monitorCount);
        for (uint i = 0; i < monitorCount; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr monitorIdPtr);
            string monitorID = Marshal.PtrToStringUni(monitorIdPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(monitorIdPtr);

            _desktopWallpaper.SetWallpaper(monitorID, wallpaperPath);
        }
    }

    /// <summary>
    /// Restore the original wallpaper for all monitors.
    /// </summary>
    public void RestoreOriginal()
    {
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            if (!string.IsNullOrEmpty(_originalWallpaperPath))
            {
                NativeMethods.SystemParametersInfo(
                    NativeMethods.SPI_SETDESKWALLPAPER,
                    0,
                    _originalWallpaperPath,
                    NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);
            }
            if (_lastTempWallpaperPath != null)
                try { File.Delete(_lastTempWallpaperPath); } catch { }
            return;
        }

        if (_desktopWallpaper == null) return;

        foreach (var kvp in _originalWallpapers)
        {
            _desktopWallpaper.SetWallpaper(kvp.Key, kvp.Value ?? string.Empty);
        }
        if (_lastTempWallpaperPath != null)
            try { File.Delete(_lastTempWallpaperPath); } catch { }
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            if (_desktopWallpaper != null)
            {
                System.Runtime.InteropServices.Marshal.ReleaseComObject(_desktopWallpaper);
                _desktopWallpaper = null;
            }
            _originalWallpapers.Clear();
            _disposed = true;
        }
    }

    ~DesktopWallpaperService() => Dispose(false);
}
