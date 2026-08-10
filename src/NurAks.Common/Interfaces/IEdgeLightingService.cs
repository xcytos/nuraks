using NurAks.Common.Models;

namespace NurAks.Common.Interfaces;

/// <summary>
/// Interface for edge lighting service.
/// </summary>
public interface IEdgeLightingService : IDisposable
{
    Task InitializeAsync();
    void ApplyConfig(EdgeLightingConfig config);
    void Start();
    void Stop();

    /// <summary>Apply the latest hardware theme, or null to clear it (fall back to manual colors).</summary>
    void ApplyHardwareTheme(HardwareThemeData? theme);

    /// <summary>List of registered procedural patterns.</summary>
    IReadOnlyList<PatternInfo> GetAvailablePatterns();

    /// <summary>Set the active pattern by ID, or null/empty for manual mode.</summary>
    void SetActivePattern(string? patternId);
}
