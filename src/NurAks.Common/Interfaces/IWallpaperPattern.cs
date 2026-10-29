using System.Numerics;
using NurAks.Common.Models;

namespace NurAks.Common.Interfaces;

/// <summary>
/// A procedural full-screen wallpaper pattern. Extends IPattern with full-screen
/// coordinate support and RGB mode integration. When compiled bytecode is available,
/// the renderer uses PixelShaderEffect; otherwise it falls back to gradient rendering.
/// </summary>
public interface IWallpaperPattern : IPattern
{
    /// <summary>Human-readable description for UI catalog.</summary>
    string Description { get; }

    /// <summary>Category for browser grouping: Fractal, Geometric, Flow, Audio.</summary>
    WallpaperPatternCategory Category { get; }

    /// <summary>Whether this pattern supports RGB device sync output.</summary>
    bool SupportsRgbSync { get; }

    /// <summary>Set the target screen resolution (called on init and on resize/DPI change).</summary>
    void SetScreenSize(int width, int height);

    /// <summary>Build the full-screen context for shader uniform submission.</summary>
    WallpaperPatternContext BuildContext(WallpaperConfig config, float timeSec, int screenWidth, int screenHeight);

    /// <summary>Get the full set of uniform names and their UI-friendly parameter metadata.</summary>
    WallpaperUniformSet GetUniformParams();
}

/// <summary>Category for grouping patterns in the UI browser.</summary>
public enum WallpaperPatternCategory
{
    Fractal,
    Geometric,
    Flow,
    Audio
}

/// <summary>
/// Full-screen rendering context passed to IWallpaperPattern.GetUniforms and
/// into the shader as uniform properties. All fields are read-only.
/// </summary>
public readonly struct WallpaperPatternContext
{
    public float Time { get; init; }
    public float ScreenWidth { get; init; }
    public float ScreenHeight { get; init; }
    public float DeltaTime { get; init; }
    public float MasterOpacity { get; init; }
    public float MasterIntensity { get; init; }
    public Vector2 Resolution { get; init; }
    public float AspectRatio { get; init; }
    public Vector2 Mouse { get; init; }
    public float RgbMode { get; init; }
    public float RgbPhase { get; init; }
    public Vector3 RgbColor { get; init; }
}

/// <summary>Set of shader uniform parameters with UI metadata.</summary>
public class WallpaperUniformSet
{
    public Dictionary<string, float> Uniforms { get; set; } = new();
    public List<WallpaperUniformParam> Params { get; set; } = new();
}
