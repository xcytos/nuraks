using System.Diagnostics;
using System.Numerics;
using System.Text.Json;
using System.Text.Json.Serialization;
using NurAks.Common.Models;

namespace NurAks.Wallpaper;

/// <summary>
/// RGB lighting mode integration service. Reuses the existing HardwareThemeClient
/// to provide 3 RGB sync modes for wallpaper rendering.
///
/// Evidence: HardwareThemeClient.cs — WebSocket JSON-RPC 2.0 at ws://localhost:9245/
/// Evidence: GA017-CP002: "20fps JSON-RPC theme.set stream with zero backpressure"
/// Evidence: EdgeLightingRenderer.cs:75-80 — HCR color override pattern
/// Evidence: HardwareThemeClient.cs:88 — SetColorAsync(byte r, byte g, byte b)
/// </summary>
public class RgbSyncService : IDisposable
{
    private readonly Core.Hardware.HardwareThemeClient _hcrClient;
    private readonly Stopwatch _syncTimer = new();
    private TimeSpan _syncInterval = TimeSpan.FromMilliseconds(50); // 20fps default (GA017-CP002)
    private bool _disposed;
    private bool _isConnected;

    public RgbMode CurrentMode { get; private set; } = RgbMode.Off;
    public HardwareThemeData CurrentTheme { get; private set; } = new();

    /// <summary>
    /// Phase C: governor tier cadence — Quality 50ms (20fps), Eco 100ms (10fps),
    /// Legacy 200ms (5fps). Throttles the stream only; the WebSocket session is
    /// never dropped when the tier degrades (spec 718bd008 DoD 6).
    /// </summary>
    public void SetTierCadence(int intervalMs) =>
        _syncInterval = TimeSpan.FromMilliseconds(Math.Clamp(intervalMs, 20, 5000));

    public event Action<HardwareThemeData>? ThemeChanged;
    public event Action<bool>? ConnectionChanged;

    public RgbSyncService(string endpoint = "ws://localhost:9245/")
    {
        _hcrClient = new Core.Hardware.HardwareThemeClient(endpoint);
        _hcrClient.ThemeChanged += OnThemeChanged;
        _hcrClient.ConnectionChanged += OnConnectionChanged;
    }

    public async Task<bool> ConnectAsync()
    {
        var connected = await _hcrClient.ConnectAsync();
        _isConnected = connected;
        if (connected)
        {
            CurrentTheme = _hcrClient.CurrentTheme;
            CurrentMode = DetermineRgbMode(CurrentTheme.Provider);
        }
        return connected;
    }

    public async Task SyncFrameAsync(WallpaperRenderResult frameResult)
    {
        if (!_isConnected || CurrentMode == RgbMode.Off) return;

        // Evidence: GA017-CP002: 20fps throttling
        if (_syncTimer.Elapsed < _syncInterval)
            return;

        _syncTimer.Restart();

        // Sample screen content based on RGB mode
        var color = await SampleColorAsync(frameResult, CurrentMode);
        if (color.HasValue)
        {
            var (r, g, b) = color.Value;
            // Evidence: HardwareThemeClient.cs:88 — SetColorAsync
            await _hcrClient.SetColorAsync(r, g, b);
        }
    }

    /// <summary>Get RGB shader uniforms based on mode and current hardware theme.</summary>
    public float GetRgbModeFloat(RgbMode mode) => mode switch
    {
        RgbMode.Off => 0f,
        RgbMode.Accent => 1f,
        RgbMode.Gradient => 2f,
        RgbMode.FullSync => 3f,
        _ => 0f
    };

    /// <summary>Get the RGB color to pass into shader uniforms.</summary>
    public Vector3 GetRgbColor(WallpaperConfig config)
    {
        return CurrentMode switch
        {
            RgbMode.Off => new Vector3(1f, 1f, 1f), // white = no tint
            RgbMode.Accent => ToVector3(CurrentTheme.GetAccentRgb()),
            RgbMode.Gradient => config.HardwareAccent ?? ToVector3(CurrentTheme.GetAccentRgb()),
            RgbMode.FullSync => ToVector3(CurrentTheme.GetAccentRgb()),
            _ => new Vector3(1f, 1f, 1f)
        };
    }

    /// <summary>Get the RGB phase for animated patterns.</summary>
    public float GetRgbPhase(WallpaperConfig config, float time)
    {
        return time * config.RgbPhaseSpeed;
    }

    public async Task<HardwareThemeData?> RefreshThemeAsync()
    {
        if (!_isConnected) return null;
        await _hcrClient.RefreshThemeAsync();
        CurrentTheme = _hcrClient.CurrentTheme;
        CurrentMode = DetermineRgbMode(CurrentTheme.Provider);
        return CurrentTheme;
    }

    public async Task<string?> HealthCheckAsync() =>
        await _hcrClient.HealthCheckAsync();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _syncTimer.Stop();
        _hcrClient.ThemeChanged -= OnThemeChanged;
        _hcrClient.ConnectionChanged -= OnConnectionChanged;
        _hcrClient.Dispose();
    }

    private void OnThemeChanged(HardwareThemeData theme)
    {
        CurrentTheme = theme;
        CurrentMode = DetermineRgbMode(theme.Provider);
        ThemeChanged?.Invoke(theme);
    }

    private void OnConnectionChanged(bool connected)
    {
        _isConnected = connected;
        ConnectionChanged?.Invoke(connected);
    }

    private static RgbMode DetermineRgbMode(string? provider)
    {
        return provider switch
        {
            "OpenRGB" => RgbMode.FullSync,
            "DirectRGB" => RgbMode.FullSync,
            "Windows" => RgbMode.Accent,
            _ => RgbMode.Off
        };
    }

    private static Vector3 ToVector3((byte R, byte G, byte B) rgb)
    {
        return new Vector3(rgb.R / 255f, rgb.G / 255f, rgb.B / 255f);
    }

    private Task<(byte, byte, byte)?> SampleColorAsync(WallpaperRenderResult frame, RgbMode mode)
    {
        if (mode == RgbMode.Accent)
        {
            // Evidence: HardwareThemeClient.cs:46 — RefreshThemeAsync populates current theme
            return Task.FromResult<(byte, byte, byte)?>(CurrentTheme.GetAccentRgb());
        }

        // For Gradient and FullSync modes, sample from screen content
        // Evidence: GA017-CP002 — effect frames are pure functions; sample at 20fps
        var samples = GetSamplePoints(mode, frame.ScreenWidth, frame.ScreenHeight);
        var colors = samples.Select(p => frame.SampleColorAt(p.X, p.Y)).ToList();

        if (colors.Count == 0)
            return Task.FromResult<(byte, byte, byte)?>(null);

        // Average sampled colors
        byte r = (byte)colors.Average(c => c.R);
        byte g = (byte)colors.Average(c => c.G);
        byte b = (byte)colors.Average(c => c.B);

        return Task.FromResult<(byte, byte, byte)?>((r, g, b));
    }

    private static List<(int X, int Y)> GetSamplePoints(RgbMode mode, int screenWidth, int screenHeight)
    {
        return mode switch
        {
            RgbMode.Gradient => new()
            {
                (screenWidth / 4, screenHeight / 2),   // left side
                (screenWidth / 2, screenHeight / 2),   // center
                (3 * screenWidth / 4, screenHeight / 2), // right side
            },
            RgbMode.FullSync => new()
            {
                (screenWidth / 6, screenHeight / 6),
                (5 * screenWidth / 6, screenHeight / 6),
                (screenWidth / 2, screenHeight / 2),
                (screenWidth / 6, 5 * screenHeight / 6),
                (5 * screenWidth / 6, 5 * screenHeight / 6),
            },
            _ => new() { (screenWidth / 2, screenHeight / 2) }
        };
    }
}

/// <summary>
/// Result of a wallpaper frame render, used for RGB content sampling.
/// </summary>
public interface WallpaperRenderResult
{
    int ScreenWidth { get; }
    int ScreenHeight { get; }
    byte[] PixelBytes { get; }
    (byte R, byte G, byte B) SampleColorAt(int x, int y);
}
