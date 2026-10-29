using Microsoft.Graphics.Canvas;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Adapter that wraps an existing IPattern (edge lighting pattern) and exposes
/// it as an IWallpaperPattern for full-screen rendering.
///
/// This allows reusing the 6 existing shaders (sinewave, radialpulse, etc.)
/// in wallpaper mode by converting edge-local UV to full-screen UV.
///
/// Evidence: PatternRenderer.cs:166 uses uvScale/uvOffset/uvSwap from EdgeGeometry.GetUVTransform
/// For full-screen: uvScale = (1/width, 1/height), uvOffset = 0, uvSwap = 0
/// </summary>
public sealed class WallpaperCompatiblePattern : IWallpaperPattern
{
    private readonly IPattern _inner;
    private int _screenWidth = 1920;
    private int _screenHeight = 1080;

    public WallpaperCompatiblePattern(IPattern inner)
    {
        _inner = inner;
    }

    public string Name => _inner.Name + " (Wallpaper)";
    public string Description => "Full-screen adaptation of " + _inner.Name;
    public WallpaperPatternCategory Category => WallpaperPatternCategory.Geometric;
    public bool SupportsRgbSync => true;

    public string ShaderSource => _inner.ShaderSource;
    public string? CompiledShaderResource => _inner.CompiledShaderResource;

    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }

    public WallpaperPatternContext BuildContext(WallpaperConfig config, float timeSec, int screenWidth, int screenHeight)
    {
        var (r, g, b) = config.HardwareAccent.HasValue
            ? ((byte)(config.HardwareAccent.Value.X * 255),
               (byte)(config.HardwareAccent.Value.Y * 255),
               (byte)(config.HardwareAccent.Value.Z * 255))
            : ((byte)255, (byte)255, (byte)255);

        return new WallpaperPatternContext
        {
            Time = timeSec,
            ScreenWidth = screenWidth,
            ScreenHeight = screenHeight,
            DeltaTime = 1f / config.TargetFps,
            MasterOpacity = config.Opacity / 100f,
            MasterIntensity = config.Intensity / 100f,
            Resolution = new Vector2(screenWidth, screenHeight),
            AspectRatio = screenWidth / (float)screenHeight,
            RgbMode = (float)config.RgbMode,
            RgbPhase = timeSec * config.RgbPhaseSpeed,
            RgbColor = config.HardwareAccent ?? new Vector3(1, 1, 1)
        };
    }

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        // uvScale/uvOffset/uvSwap are set directly in WallpaperRenderer.ApplyUniforms
        // for full-screen rendering (using preview width/height, not screen size).
        // We only return pattern-specific scalar uniforms here.
        return _inner.GetUniforms(ctx);
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "intensity", Label = "Intensity", MinValue = 0f, MaxValue = 2f, DefaultValue = 1f },
                new() { Key = "opacity", Label = "Opacity", MinValue = 0f, MaxValue = 1f, DefaultValue = 1f }
            }
        };
    }
}
