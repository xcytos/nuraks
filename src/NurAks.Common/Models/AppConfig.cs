namespace NurAks.Common.Models;

/// <summary>
/// Root application configuration.
/// </summary>
public class AppConfig
{
    /// <summary>Configuration version.</summary>
    public int Version { get; set; } = 1;

    /// <summary>Application settings.</summary>
    public AppSettings Settings { get; set; } = new();

    /// <summary>Edge lighting configurations.</summary>
    public EdgeLightingConfig EdgeLighting { get; set; } = new();
}

/// <summary>
/// General application settings.
/// </summary>
public class AppSettings
{
    /// <summary>Start with Windows.</summary>
    public bool StartWithWindows { get; set; } = false;

    /// <summary>Start minimized to tray.</summary>
    public bool StartMinimized { get; set; } = false;

    /// <summary>Minimize to tray on close.</summary>
    public bool MinimizeToTray { get; set; } = true;

    /// <summary>Enable notifications.</summary>
    public bool EnableNotifications { get; set; } = true;

    /// <summary>Theme (Light, Dark, System).</summary>
    public string Theme { get; set; } = "System";

    /// <summary>Check for updates on startup.</summary>
    public bool CheckForUpdates { get; set; } = true;

    /// <summary>Enable hardware acceleration.</summary>
    public bool HardwareAcceleration { get; set; } = true;
}

/// <summary>
/// Edge lighting configuration.
/// </summary>
public class EdgeLightingConfig
{
    /// <summary>Whether edge lighting is enabled globally.</summary>
    public bool IsEnabled { get; set; } = false;

    /// <summary>
    /// Whether the hardware theme (HCR) accent color overrides manual colors
    /// on all enabled edges when connected.
    /// </summary>
    public bool HcrEnabled { get; set; } = false;

    /// <summary>Library of reusable gradients.</summary>
    public List<GradientConfig> Gradients { get; set; } = CreateDefaultGradients();

    /// <summary>Per-pattern stored slider values (Thickness, Opacity, Falloff, Softness, BlurRadius). Keyed by pattern ID.</summary>
    public Dictionary<string, PatternPreset> PatternPresets { get; set; } = new();

    /// <summary>Build the default gradient library shown on first run.</summary>
    public static List<GradientConfig> CreateDefaultGradients()
    {
        return new List<GradientConfig>
        {
            new GradientConfig
            {
                Id = "grad-sunset",
                Name = "Sunset",
                Stops = new List<GradientStop>
                {
                    new() { Red = 255, Green = 94, Blue = 58, Offset = 0f },
                    new() { Red = 255, Green = 161, Blue = 42, Offset = 0.5f },
                    new() { Red = 255, Green = 214, Blue = 120, Offset = 1f }
                }
            },
            new GradientConfig
            {
                Id = "grad-ocean",
                Name = "Ocean",
                Stops = new List<GradientStop>
                {
                    new() { Red = 0, Green = 180, Blue = 255, Offset = 0f },
                    new() { Red = 0, Green = 60, Blue = 160, Offset = 1f }
                }
            },
            new GradientConfig
            {
                Id = "grad-neon",
                Name = "Neon",
                Stops = new List<GradientStop>
                {
                    new() { Red = 57, Green = 255, Blue = 20, Offset = 0f },
                    new() { Red = 255, Green = 0, Blue = 128, Offset = 1f }
                }
            }
        };
    }

    /// <summary>Top edge configuration.</summary>
    public EdgeConfig Top { get; set; } = new();

    /// <summary>Bottom edge configuration.</summary>
    public EdgeConfig Bottom { get; set; } = new();

    /// <summary>Left edge configuration.</summary>
    public EdgeConfig Left { get; set; } = new();

    /// <summary>Right edge configuration.</summary>
    public EdgeConfig Right { get; set; } = new();

    /// <summary>Get configuration for specific edge.</summary>
    public EdgeConfig GetEdge(Enums.EdgePosition position) => position switch
    {
        Enums.EdgePosition.Top => Top,
        Enums.EdgePosition.Bottom => Bottom,
        Enums.EdgePosition.Left => Left,
        Enums.EdgePosition.Right => Right,
        _ => throw new ArgumentException("Invalid edge position")
    };

    /// <summary>Get all enabled edges.</summary>
    public IEnumerable<(Enums.EdgePosition Position, EdgeConfig Config)> GetEnabledEdges()
    {
        if (Top.IsEnabled) yield return (Enums.EdgePosition.Top, Top);
        if (Bottom.IsEnabled) yield return (Enums.EdgePosition.Bottom, Bottom);
        if (Left.IsEnabled) yield return (Enums.EdgePosition.Left, Left);
        if (Right.IsEnabled) yield return (Enums.EdgePosition.Right, Right);
    }

    /// <summary>Resolve a gradient by id, or null if not found.</summary>
    public GradientConfig? GetGradient(string? gradientId)
    {
        if (string.IsNullOrEmpty(gradientId)) return null;
        return Gradients.FirstOrDefault(g => g.Id == gradientId);
    }
}
