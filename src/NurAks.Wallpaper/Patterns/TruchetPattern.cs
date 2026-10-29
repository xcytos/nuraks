using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Truchet Tiling — procedural Truchet tiles with dynamic rotation,
/// color cycling, and animated arc flow.
///
/// Evidence: All shaders use SV_POSITION generative pattern (sinewave.hlsl:53)
/// </summary>
public sealed class TruchetPattern : IWallpaperPattern
{
    public string Name => "Truchet Tiling";
    public string Description => "Procedural Truchet tiles with animated rotation and color cycling";
    public WallpaperPatternCategory Category => WallpaperPatternCategory.Geometric;
    public bool SupportsRgbSync => true;

    private int _screenWidth;
    private int _screenHeight;

    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }

    public string ShaderSource => @"
float4 color;
float intensity;
float opacity;
float time;
float2 resolution;
float aspectRatio;
float2 mouse;
float rgbMode;
float rgbPhase;
float3 rgbColor;
float tile_scale;
float rotation_pattern;
float rotation_speed;
float curve_thickness;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }
float hash1(float n) { return frac(sin(n) * 43758.5453123); }

float3 palette(float t)
{
    float3 a = float3(0.5, 0.5, 0.5);
    float3 b = float3(0.5, 0.5, 0.5);
    float3 c = float3(1.0, 1.0, 1.0);
    float3 d = float3(0.268, 0.492, 0.878);
    return a + b * cos(6.28318 * (c * t + d));
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv /= tile_scale;

    float t = time * rotation_speed;

    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;

    // Tile rotation pattern
    float rotation = hash(id + 10.0) * 6.28318;

    // Pattern-based rotation
    if (rotation_pattern < 1.0)
    {
        rotation += hash1(id.x + id.y * 7.0) * t;
    }
    else if (rotation_pattern < 2.0)
    {
        rotation += t;
    }
    else
    {
        rotation += (id.x + id.y) * t * 0.5;
    }

    // Rotate within tile
    float s = sin(rotation);
    float c = cos(rotation);
    float2x2 R = float2x2(c, -s, s, c);
    f = mul(R, f);

    // Truchet arc: quarter-circle in each tile corner
    // Distance to arc from each of the 2 active corners
    float d1 = length(f - float2(-0.5, -0.5)) - 0.5 + curve_thickness;
    float d2 = length(f - float2(0.5, 0.5)) - 0.5 + curve_thickness;

    // Blend between the 2 possible arcs
    float arc = min(d1, d2);

    // Color by position and time
    float colT = hash(id + t * 0.1) + t * 0.02 + rgbPhase;
    float3 col = palette(colT);
    col = lerp(float3(1, 1, 1), col, 0.7);

    // Soft arc
    float glow = 1.0 - saturate(arc / curve_thickness);
    glow = pow(glow, 3.0);

    // Add grid structure
    float grid = 1.0 - max(abs(f.x), abs(f.y));
    grid = smoothstep(0.0, 0.02, grid);

    float emission = (glow * 0.8 + grid * 0.1) * intensity;
    float alpha = saturate(glow * opacity * 0.4);

    float3 rgb = color.rgb * col;
    rgb = lerp(rgb, rgb * rgb, 0.3);

    return float4(rgb * saturate(emission), alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-truchet.cso";

    public WallpaperPatternContext BuildContext(WallpaperConfig config, float timeSec, int screenWidth, int screenHeight)
    {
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
        return new Dictionary<string, float>
        {
            ["tile_scale"] = 0.1f,
            ["rotation_pattern"] = 0.0f,
            ["rotation_speed"] = 0.5f,
            ["curve_thickness"] = 0.1f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["tile_scale"] = 0.1f,
                ["rotation_pattern"] = 0.0f,
                ["rotation_speed"] = 0.5f,
                ["curve_thickness"] = 0.1f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "tile_scale", Label = "Tile Scale", MinValue = 0.02f, MaxValue = 0.5f, DefaultValue = 0.1f },
                new() { Key = "rotation_pattern", Label = "Rotation", MinValue = 0, MaxValue = 3, DefaultValue = 0, IsInteger = true },
                new() { Key = "rotation_speed", Label = "Speed", MinValue = 0f, MaxValue = 3f, DefaultValue = 0.5f },
                new() { Key = "curve_thickness", Label = "Curve Thickness", MinValue = 0.02f, MaxValue = 0.3f, DefaultValue = 0.1f }
            }
        };
    }
}
