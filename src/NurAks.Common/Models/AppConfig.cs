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

    /// <summary>Library of reusable gradients.</summary>
    public List<GradientConfig> Gradients { get; set; } = new();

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
