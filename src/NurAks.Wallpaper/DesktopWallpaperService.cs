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
// F10 part 2: the real IID_IDesktopWallpaper from the Windows SDK header
// (ShObjIdl_core.h, kit 10.0.26100.0): MIDL_INTERFACE("B92B56A9-8B55-4E14-9A89-0199BBB6F93B").
// The previous C2B9FE8B-2D37-4366-AB6D-D03030CB1049 is not what the shell implements, so the
// cast failed with E_NOINTERFACE (0x80004002) even after the CLSID was corrected. The vtable
// order below matches the header exactly (SetWallpaper, GetWallpaper, GetMonitorDevicePathAt,
// GetMonitorDevicePathCount, ...).
[Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B")]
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

    // ---- §4.1/§4.2 slots appended after the four that were already in use.
    // Vtable order verified against the Windows SDK header itself
    // (ShObjIdl_core.h, kit 10.0.26100.0), not from memory:
    //   SetWallpaper(1) GetWallpaper(2) GetMonitorDevicePathAt(3) GetMonitorDevicePathCount(4)
    //   GetMonitorRECT(5) SetBackgroundColor(6) GetBackgroundColor(7) SetPosition(8) GetPosition(9)
    // Declaring only the prefix up to slot 9 is legal and keeps the working calls untouched.
    void GetMonitorRECT(
        [MarshalAs(UnmanagedType.LPWStr)] string monitorID,
        out NativeRect displayRect);

    void SetBackgroundColor(uint color);

    void GetBackgroundColor(out uint color);

    void SetPosition(DesktopWallpaperPosition position);

    void GetPosition(out DesktopWallpaperPosition position);
}

/// <summary>Win32 RECT as IDesktopWallpaper expects it (sequential, 4 ints).</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct NativeRect
{
    public int Left, Top, Right, Bottom;
    public int Width => Right - Left;
    public int Height => Bottom - Top;
}

/// <summary>
/// DESKTOP_WALLPAPER_POSITION — values copied verbatim from ShObjIdl_core.h so a wrong
/// ordinal cannot silently select "Tile" when the caller asked for "Fill".
/// </summary>
internal enum DesktopWallpaperPosition
{
    Center = 0,
    Tile = 1,
    Stretch = 2,
    Fit = 3,
    Fill = 4,
    Span = 5,
}

/// <summary>§4.2 one monitor's pre-apply state.</summary>
public sealed class SnapshotEntry
{
    public string MonitorId { get; set; } = string.Empty;
    public string? WallpaperPath { get; set; }
    /// <summary>DESKTOP_WALLPAPER_POSITION ordinal; kept as int so the public type stays public.</summary>
    public int Position { get; set; }
}

/// <summary>§4.2 desktop state captured before an apply, so Revert is a single click.</summary>
public sealed class WallpaperSnapshot
{
    public List<SnapshotEntry> Monitors { get; } = new();
    public DateTimeOffset TakenAt { get; set; } = DateTimeOffset.Now;
    public bool IsValid => Monitors.Count > 0;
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

    // F10: CLSID_DesktopWallpaper is {C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD} — HKCR\CLSID\{...}
    // reads "Desktop Wallpaper" and CoCreateInstance succeeds on this machine (verified with
    // reg query + a live Activator.CreateInstance probe returning System.__ComObject).
    // The previous GUID 05258314-D68F-4573-AEAB-702E19F90433 does not exist in the registry at
    // all, so activation always failed with 0x80040154 (REGDB_E_CLASSNOTREG) and the app
    // silently dropped to the SPI path — that log line was a wrong-GUID false alarm, not a
    // Windows edition missing the API. Evidence: RA014 F10.
    private const string DesktopWallpaperClsid = "C2CF3110-460E-4FC1-B9D0-8A1C0C9CC4BD";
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

        // IDesktopWallpaper keeps the PATH and re-reads it when the shell recomposes (logon,
        // resolution change), so the file it points at must survive. Deleting the file that was
        // just installed (the old behaviour) left Windows referencing a path that no longer
        // exists — delete the PREVIOUS frame instead, mirroring the SPI branch above.
        if (_lastTempWallpaperPath != null && _lastTempWallpaperPath != tempPath2)
        {
            try { File.Delete(_lastTempWallpaperPath); } catch { }
        }
        _lastTempWallpaperPath = tempPath2;
    }

    /// <summary>
    /// Set the wallpaper for all monitors using a file path.
    /// Returns true only when the shell reports the new path back — the same read-back
    /// verification lite-wallpaper performs. SPI_GETDESKWALLPAPER is NOT used as proof:
    /// Windows applies IDesktopWallpaper changes asynchronously and may point the SPI value
    /// at its own transcoded copy, so it lags or disagrees with what was set.
    /// </summary>
    public bool SetWallpaperForAllMonitors(string wallpaperPath)
    {
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            return NativeMethods.SystemParametersInfo(
                NativeMethods.SPI_SETDESKWALLPAPER,
                0,
                wallpaperPath,
                NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);
        }

        if (_desktopWallpaper == null) return false;

        _desktopWallpaper.GetMonitorDevicePathCount(out uint monitorCount);
        if (monitorCount == 0) return false;

        for (uint i = 0; i < monitorCount; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr monitorIdPtr);
            string monitorID = Marshal.PtrToStringUni(monitorIdPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(monitorIdPtr);

            _desktopWallpaper.SetWallpaper(monitorID, wallpaperPath);
        }

        // Read-back verification: ask the shell what it thinks is set on the first monitor.
        _desktopWallpaper.GetMonitorDevicePathCount(out uint checkCount);
        for (uint i = 0; i < checkCount; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr idPtr);
            string id = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(idPtr);

            _desktopWallpaper.GetWallpaper(id, out IntPtr currentPtr);
            if (currentPtr == IntPtr.Zero) continue;
            string current = Marshal.PtrToStringUni(currentPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(currentPtr);

            if (string.Equals(current, wallpaperPath, StringComparison.OrdinalIgnoreCase))
            {
                DebugLog.Log($"[NurAks-Wallpaper] wallpaper verified on monitor {id}: {current}");
                return true;
            }
            DebugLog.Log($"[NurAks-Wallpaper] wallpaper read-back mismatch on {id}: expected '{wallpaperPath}', shell reports '{current}'");
        }
        return false;
    }

    /// <summary>
    /// §4.1 monitors sized in PHYSICAL pixels straight from IDesktopWallpaper::GetMonitorRECT.
    /// The Dashboard manifest is already PerMonitorV2, so this returns 1920x1080 at 150% scale
    /// rather than the logical 1280x720 (§6 guardrail #1) — which is what stops a blurry bake.
    /// Falls back to the MonitorManager cross-reference when COM cannot answer.
    /// </summary>
    public List<DesktopMonitor> EnumerateMonitorsWithRect()
    {
        var monitors = GetDesktopMonitors();
        if (_apiMode == WallpaperApiMode.SystemParametersInfo || _desktopWallpaper == null)
            return monitors;

        for (int i = 0; i < monitors.Count; i++)
        {
            var m = monitors[i];
            if (string.IsNullOrEmpty(m.MonitorID)) continue;
            try
            {
                _desktopWallpaper.GetMonitorRECT(m.MonitorID, out NativeRect rect);
                if (rect.Width > 0 && rect.Height > 0)
                {
                    m.Width = rect.Width;
                    m.Height = rect.Height;
                }
            }
            catch (Exception ex)
            {
                // Keep the MonitorManager size rather than failing the enumeration.
                DebugLog.Log($"[NurAks-Wallpaper] GetMonitorRECT failed for {m.MonitorID}: {ex.Message}");
            }
        }
        return monitors;
    }

    /// <summary>
    /// The picture Windows is showing RIGHT NOW, as a real file path when one exists.
    /// The current desktop background is an image too, so it is surfaced in the
    /// "Recent wallpapers" strip and can be re-applied like any picked picture (P-017).
    /// </summary>
    public string? GetCurrentWallpaperPath()
    {
        try
        {
            if (_apiMode == WallpaperApiMode.DesktopWallpaperCom && _desktopWallpaper != null)
            {
                _desktopWallpaper.GetMonitorDevicePathCount(out uint count);
                for (uint i = 0; i < count; i++)
                {
                    _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr idPtr);
                    string id = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
                    Marshal.FreeCoTaskMem(idPtr);

                    _desktopWallpaper.GetWallpaper(id, out IntPtr wpPtr);
                    if (wpPtr == IntPtr.Zero) continue;
                    string path = Marshal.PtrToStringUni(wpPtr) ?? string.Empty;
                    Marshal.FreeCoTaskMem(wpPtr);

                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path) && IsImagePath(path))
                        return path;
                }
                return null;
            }

            // SPI fallback returns the transcoded copy, which has no extension — skip it
            // rather than putting a system cache file into the user's recents.
            string spi = GetOriginalWallpaperPath() ?? string.Empty;
            return IsImagePath(spi) && File.Exists(spi) ? spi : null;
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[NurAks-Wallpaper] GetCurrentWallpaperPath failed: {ex.Message}");
            return null;
        }
    }

    private static bool IsImagePath(string path)
    {
        string ext = Path.GetExtension(path).ToLowerInvariant();
        return ext is ".jpg" or ".jpeg" or ".png" or ".bmp" or ".webp" or ".gif" or ".tif" or ".tiff";
    }

    /// <summary>
    /// §4.2 read the CURRENT wallpaper path and position for every monitor, immediately
    /// before an apply, so Revert restores exactly what the user had — not what the app
    /// saw at startup (the shell may have been changed since).
    /// </summary>
    public WallpaperSnapshot TakeSnapshot()
    {
        var snapshot = new WallpaperSnapshot();
        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            snapshot.Monitors.Add(new SnapshotEntry
            {
                MonitorId = string.Empty,
                WallpaperPath = GetOriginalWallpaperPath(),
                Position = (int)DesktopWallpaperPosition.Fill,
            });
            return snapshot;
        }

        if (_desktopWallpaper == null) return snapshot;

        _desktopWallpaper.GetMonitorDevicePathCount(out uint count);
        for (uint i = 0; i < count; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr idPtr);
            string id = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(idPtr);

            string? path = null;
            try
            {
                _desktopWallpaper.GetWallpaper(id, out IntPtr wpPtr);
                if (wpPtr != IntPtr.Zero)
                {
                    path = Marshal.PtrToStringUni(wpPtr);
                    Marshal.FreeCoTaskMem(wpPtr);
                }
            }
            catch { /* leave null */ }

            int position = (int)DesktopWallpaperPosition.Fill;
            try { _desktopWallpaper.GetPosition(out var p); position = (int)p; } catch { /* keep default */ }

            snapshot.Monitors.Add(new SnapshotEntry { MonitorId = id, WallpaperPath = path, Position = position });
        }
        return snapshot;
    }

    /// <summary>
    /// §4.3 hand a baked PNG to the shell.
    /// targetMonitorId: ALL (every monitor), SPAN (combined virtual desktop) or one
    /// IDesktopWallpaper device path. Returns true only when the shell reads the path back —
    /// the same read-back proof used by SetWallpaperForAllMonitors.
    /// </summary>
    public bool ApplyBakedWallpaper(string pngPath, string targetMonitorId)
    {
        if (string.IsNullOrWhiteSpace(pngPath) || !File.Exists(pngPath)) return false;

        // §6 guardrail: an extended-length \\?\ path makes SetWallpaper fail silently.
        string path = pngPath.StartsWith(@"\\?\", StringComparison.Ordinal)
            ? pngPath.Substring(4)
            : pngPath;
        try { path = Path.GetFullPath(path); } catch { /* keep as given */ }

        bool span = string.Equals(targetMonitorId, WallpaperFraming.MonitorSpan, StringComparison.OrdinalIgnoreCase);
        bool all = span ||
                   string.IsNullOrWhiteSpace(targetMonitorId) ||
                   string.Equals(targetMonitorId, WallpaperFraming.MonitorAll, StringComparison.OrdinalIgnoreCase);

        if (_apiMode == WallpaperApiMode.SystemParametersInfo)
        {
            // SPI has no per-monitor or span concept — it stretches to the primary surface.
            return NativeMethods.SystemParametersInfo(
                NativeMethods.SPI_SETDESKWALLPAPER,
                0,
                path,
                NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);
        }

        if (_desktopWallpaper == null) return false;

        // NULL monitor id == every monitor (§4.3). File handle is already closed by the baker.
        _desktopWallpaper.SetWallpaper(all ? null! : targetMonitorId, path);
        _desktopWallpaper.SetPosition(span ? DesktopWallpaperPosition.Span : DesktopWallpaperPosition.Fill);

        DebugLog.Log($"[NurAks-Wallpaper] ApplyBaked: target={targetMonitorId} span={span} path={path}");

        // Read-back verification against the shell, not against our own argument.
        _desktopWallpaper.GetMonitorDevicePathCount(out uint checkCount);
        for (uint i = 0; i < checkCount; i++)
        {
            _desktopWallpaper.GetMonitorDevicePathAt(i, out IntPtr idPtr);
            string id = Marshal.PtrToStringUni(idPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(idPtr);

            _desktopWallpaper.GetWallpaper(id, out IntPtr currentPtr);
            if (currentPtr == IntPtr.Zero) continue;
            string current = Marshal.PtrToStringUni(currentPtr) ?? string.Empty;
            Marshal.FreeCoTaskMem(currentPtr);

            if (string.Equals(current, path, StringComparison.OrdinalIgnoreCase))
            {
                DebugLog.Log($"[NurAks-Wallpaper] baked wallpaper verified on {id}");
                return true;
            }
            DebugLog.Log($"[NurAks-Wallpaper] baked read-back mismatch on {id}: wanted '{path}', shell says '{current}'");
        }
        return false;
    }

    /// <summary>§4.2/§5 Revert: put back the exact paths and positions from a snapshot.</summary>
    public bool RevertTo(WallpaperSnapshot? snapshot)
    {
        if (snapshot is null || !snapshot.IsValid) return false;

        try
        {
            if (_apiMode == WallpaperApiMode.SystemParametersInfo)
            {
                var entry = snapshot.Monitors[0];
                if (string.IsNullOrEmpty(entry.WallpaperPath)) return false;
                return NativeMethods.SystemParametersInfo(
                    NativeMethods.SPI_SETDESKWALLPAPER,
                    0,
                    entry.WallpaperPath,
                    NativeMethods.SPIF_UPDATEINIFILE | NativeMethods.SPIF_SENDWININCHANGE);
            }

            if (_desktopWallpaper == null) return false;

            foreach (var entry in snapshot.Monitors)
            {
                _desktopWallpaper.SetWallpaper(entry.MonitorId, entry.WallpaperPath ?? string.Empty);
            }
            try { _desktopWallpaper.SetPosition((DesktopWallpaperPosition)snapshot.Monitors[0].Position); }
            catch (Exception ex) { DebugLog.Log($"[NurAks-Wallpaper] revert position failed: {ex.Message}"); }

            if (_lastTempWallpaperPath != null)
                try { File.Delete(_lastTempWallpaperPath); } catch { }

            DebugLog.Log($"[NurAks-Wallpaper] reverted {snapshot.Monitors.Count} monitor(s) to their pre-apply state");
            return true;
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "RevertTo");
            return false;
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
