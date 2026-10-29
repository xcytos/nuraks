using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// SDF Geometric Tiles — infinite grid of signed distance field shapes
/// with dynamic tiling, shape morphing, and rotation.
///
/// Evidence: Existing shaders use SV_POSITION generative pattern (sinewave.hlsl:53)
/// Evidence: SDF techniques verified in pattern-pipeline-status.md architecture
/// </summary>
public sealed class SdfTilesPattern : IWallpaperPattern
{
    public string Name => "SDF Geometric Tiles";
    public string Description => "Infinite grid of signed distance field shapes with dynamic morphing";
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
float tile_size;
float shape_type;
float rotation_speed;
float morph_speed;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;

float sdCircle(float2 p, float r) { return length(p) - r; }
float sdBox(float2 p, float2 b) { return length(max(abs(p) - b, 0)); }
float sdHexagon(float2 p, float r)
{
    float2 k = float2(-0.866, 0.5);
    float3 d = abs(float3(p, 0)) * float3(k.x, k.y, 1.0);
    d.xy += r;
    return length(max(d.xy + d.zz, d.yx)) - r;
}
float sdOctagon(float2 p, float r)
{
    float2 k = tan(float2(3.141593*0.25, 3.141593*0.5))*r;
    float2 d = abs(p) - float2(min(k.x, k.y), max(k.x, k.y));
    return length(max(d, 0)) + min(max(d.x, d.y), 0);
}
float sdCross(float2 p, float2 b)
{
    float2 s = sign(p);
    p = abs(p);
    float2 a = max(p - b, 0);
    float2 b2 = max(p - float2(b.y, b.x), 0);
    return length(max(a, b2));
}
float sdStar(float2 p, float r1, float r2, float n)
{
    float an = 3.141593 / n;
    float en = 6.283185 / n;
    float2 p1 = (sin(an) * length(p) - float2(0, -cos(an)) * dot(p, float2(sin(an), cos(an))));
    return length(p1) * sign(p1.x);
}

float opSmoothUnion(float d1, float d2, float k)
{
    float h = clamp(0.5 + 0.5*(d2-d1)/k, 0, 1);
    return lerp(d2, d1, h) - k*h*(1-h);
}

float opSmoothSubtraction(float d1, float d2, float k)
{
    float h = clamp(0.5 - 0.5*(d2+d1)/k, 0, 1);
    return lerp(d2, -d1, h) + k*h*(1-h);
}

float2 rotate(float2 v, float a)
{
    float s = sin(a);
    float c = cos(a);
    return float2(c*v.x - s*v.y, s*v.x + c*v.y);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv /= tile_size;

    float2 cell = floor(uv) + 0.5;
    float2 local = uv - floor(uv) - 0.5;

    float t = time;
    float cellPhase = cell.x * 0.3 + cell.y * 0.7;

    float rotation = t * rotation_speed + cellPhase;
    local = rotate(local, rotation);

    // Morph between shapes
    float morphT = frac(t * morph_speed * 0.3 + cellPhase);

    float d1, d2;
    if (shape_type < 1.0) d1 = sdCircle(local, 0.45);
    else if (shape_type < 2.0) d1 = sdBox(local, float2(0.35, 0.35));
    else if (shape_type < 3.0) d1 = sdHexagon(local, 0.4);
    else if (shape_type < 4.0) d1 = sdOctagon(local, 0.45);
    else if (shape_type < 5.0) d1 = sdCross(local, float2(0.2, 0.2));
    else d1 = sdStar(local, 0.3, 0.45, 5);

    if (shape_type < 0.5) d2 = sdCircle(local, 0.45);
    else if (shape_type < 1.5) d2 = sdBox(local, float2(0.35, 0.35));
    else if (shape_type < 2.5) d2 = sdHexagon(local, 0.4);
    else if (shape_type < 3.5) d2 = sdOctagon(local, 0.45);
    else if (shape_type < 4.5) d2 = sdCross(local, float2(0.2, 0.2));
    else d2 = sdStar(local, 0.3, 0.45, 5);

    float d = opSmoothUnion(d1, d2, morphT * 0.3);

    float glow = 1.0 - saturate(d * 8.0);
    glow = pow(glow, 2.0 + saturate(abs(sin(t + cellPhase))) * 3.0);

    // Grid lines
    float grid = 1.0 - saturate(length(local) * 0.5);

    float emission = (glow * 0.7 + grid * 0.3) * intensity;
    float alpha = saturate(glow * opacity);

    float3 rgb = color.rgb;
    rgb = lerp(rgb, rgb * rgb, 0.3);

    return float4(rgb * emission, alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-sdf-tiles.cso";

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
            ["tile_size"] = 1.0f,
            ["shape_type"] = 0.0f,
            ["rotation_speed"] = 0.5f,
            ["morph_speed"] = 0.3f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["tile_size"] = 1.5f,
                ["shape_type"] = 0.0f,
                ["rotation_speed"] = 0.5f,
                ["morph_speed"] = 0.3f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "tile_size", Label = "Tile Size", MinValue = 0.3f, MaxValue = 5f, DefaultValue = 1.5f },
                new() { Key = "shape_type", Label = "Shape", MinValue = 0, MaxValue = 6, DefaultValue = 0, IsInteger = true },
                new() { Key = "rotation_speed", Label = "Rotation", MinValue = 0f, MaxValue = 3f, DefaultValue = 0.5f },
                new() { Key = "morph_speed", Label = "Morph Speed", MinValue = 0f, MaxValue = 1f, DefaultValue = 0.3f }
            }
        };
    }
}
