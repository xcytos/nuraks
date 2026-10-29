using System.Collections.ObjectModel;
using NurAks.Common.Interfaces;

namespace NurAks.Common.Models;

/// <summary>
/// Metadata for a wallpaper pattern shown in the UI catalog.
/// </summary>
public class WallpaperPatternInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public WallpaperPatternCategory Category { get; set; }
    public bool SupportsRgbSync { get; set; }

    public ObservableCollection<WallpaperUniformParam> UniformParams { get; set; } = new();
}

/// <summary>
/// A single shader uniform parameter exposed to the UI.
/// </summary>
public class WallpaperUniformParam
{
    public string Key { get; set; } = string.Empty;
    public string Label { get; set; } = string.Empty;
    public float MinValue { get; set; } = 0f;
    public float MaxValue { get; set; } = 1f;
    public float DefaultValue { get; set; } = 0.5f;
    public bool IsInteger { get; set; } = false;
}
