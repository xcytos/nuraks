using System.Numerics;

namespace NurAks.Common.Models;

/// <summary>
/// Root configuration for wallpaper mode. Stores all user-facing settings
/// that determine what renders on screen.
/// </summary>
public class WallpaperConfig
{
    public int Version { get; set; } = 1;

    public bool IsEnabled { get; set; } = false;

    public string PatternId { get; set; } = string.Empty;

    /// <summary>Render mode: Overlay (HWND layered window) or Desktop (real Windows wallpaper).</summary>
    public WallpaperRenderMode RenderMode { get; set; } = WallpaperRenderMode.Overlay;

    /// <summary>Opacity 0-100.</summary>
    public int Opacity { get; set; } = 100;

    /// <summary>Intensity 0-100 (drives shader emission multiplier).</summary>
    public int Intensity { get; set; } = 100;

    /// <summary>RGB device sync mode.</summary>
    public RgbMode RgbMode { get; set; } = RgbMode.Accent;

    /// <summary>Phase speed multiplier for RGB animations (0.1-5.0).</summary>
    public float RgbPhaseSpeed { get; set; } = 0.5f;

    /// <summary>Hardware theme accent color override. If null, uses system accent.</summary>
    public Vector3? HardwareAccent { get; set; }

    /// <summary>Background color for wallpaper rendering (RGB, 0-1 range). Default is black.</summary>
    public Vector3 BackgroundColor { get; set; } = new Vector3(0, 0, 0);

    /// <summary>Per-monitor override: when true, each monitor renders independently.</summary>
    public bool MultiMonitorIndependent { get; set; } = false;

    /// <summary>Target frame rate (30, 60, or 120). Higher = smoother but more GPU.</summary>
    public int TargetFps { get; set; } = 60;

    /// <summary>Quality preset: Low (30fps, 720p), Medium (60fps, 1080p), High (60fps, native).</summary>
    public WallpaperQuality Quality { get; set; } = WallpaperQuality.High;

    /// <summary>
    /// Phase C governor control (Adaptive Glass): Auto (roam by CPU/power),
    /// Eco (pinned 0.75x/30fps), Quality (pinned full), Always (user knobs above).
    /// Consumed by the engine's AdaptiveGovernor; persisted with the rest of the config.
    /// </summary>
    public WallpaperGovernorMode GovernorMode { get; set; } = WallpaperGovernorMode.Auto;

    public Dictionary<string, float> PatternParams { get; set; } = new();
}

/// <summary>
/// How the wallpaper is rendered on the desktop.
/// </summary>
public enum WallpaperRenderMode
{
    /// <summary>Floating HWND overlay above the desktop (transparent, click-through).</summary>
    Overlay = 0,

    /// <summary>Real Windows desktop wallpaper via IDesktopWallpaper COM API.</summary>
    Desktop = 1,
}

public enum RgbMode
{
    Off = 0,
    Accent = 1,
    Gradient = 2,
    FullSync = 3
}

public enum WallpaperQuality
{
    Low = 0,
    Medium = 1,
    High = 2
}

/// <summary>
/// Phase C single-point governor control (spec 718bd008 section 5):
/// Auto | Eco | Quality | Always. Persisted in WallpaperConfig.
/// </summary>
public enum WallpaperGovernorMode
{
    /// <summary>Governor roams Quality/Eco/Legacy by CPU, power and memory.</summary>
    Auto = 0,

    /// <summary>Pinned to Eco: 0.75x render scale, 30fps.</summary>
    Eco = 1,

    /// <summary>Pinned to Quality: full resolution and iterations.</summary>
    Quality = 2,

    /// <summary>User knobs (Quality preset + TargetFps) always applied.</summary>
    Always = 3
}
