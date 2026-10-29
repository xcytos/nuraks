using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Hexagonal Rings wallpaper pattern — concentric hexagonal ring outlines
/// with dynamic RGB color cycling. Reuses the same RGB sync logic as
/// the edge lighting system (RgbMode, RgbPhase, RgbColor uniforms).
///
/// Evidence: PatternContext carries R, G, B, Time, Opacity, Intensity
/// Evidence: WallpaperPatternContext carries RgbMode (0-3), RgbPhase (time-based),
///           RgbColor (Vector3 from hardware accent or white)
/// Evidence: RgbSyncService.cs:82-98 — GetRgbColor / GetRgbPhase patterns
/// Evidence: Existing shaders (VoronoiPattern.cs, TruchetPattern.cs) follow the
///           same uniform naming: color, intensity, opacity, time, resolution,
///           aspectRatio, rgbMode, rgbPhase, rgbColor
/// </summary>
public sealed class HexRingPattern : IWallpaperPattern
{
    public string Name => "Hexagonal Rings";
    public string Description => "Concentric hexagonal rings with dynamic RGB color cycling, reusing edge lighting RGB sync logic";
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
float ring_density;
float ring_width;
float rotation_speed;
float glow_factor;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

float3 palette(float t)
{
    float3 a = float3(0.5, 0.5, 0.5);
    float3 b = float3(0.5, 0.5, 0.5);
    float3 c = float3(1.0, 1.0, 1.0);
    float3 d = float3(0.268, 0.492, 0.878);
    return a + b * cos(6.28318 * (c * t + d));
}

float hexDist(float2 p)
{
    float2 q = abs(p);
    return max(q.x, dot(q, float2(0.5, 0.8660254)));
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv *= ring_density;

    float t = time * 0.5;
    float rot = t * rotation_speed + rgbPhase * 0.1;
    float s = sin(rot);
    float c = cos(rot);
    float2x2 R = float2x2(c, -s, s, c);
    uv = mul(R, uv);

    float dist = hexDist(uv);
    float ringIdx = floor(dist);
    float ringPos = frac(dist);

    float d = min(ringPos, 1.0 - ringPos);
    float outline = 1.0 - smoothstep(0.0, ring_width, d);
    outline = pow(max(0.0, outline), 1.0 + glow_factor * 2.0);

    float3 rgb;
    if (rgbMode > 0.5)
    {
        float hue = rgbPhase * 0.15 + ringIdx * 0.333;
        rgb = palette(hue);
    }
    else
    {
        float hue = ringIdx * 0.333;
        rgb = palette(hue);
    }

    rgb = color.rgb * rgb;
    rgb = lerp(rgb, rgb * rgb, 0.2);

    float emission = outline * intensity;
    float alpha = saturate(outline * opacity * 0.5);

    return float4(rgb * saturate(emission), alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-hexring.cso";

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
            ["ring_density"] = 8.0f,
            ["ring_width"] = 0.15f,
            ["rotation_speed"] = 0.5f,
            ["glow_factor"] = 0.5f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["ring_density"] = 8.0f,
                ["ring_width"] = 0.15f,
                ["rotation_speed"] = 0.5f,
                ["glow_factor"] = 0.5f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "ring_density", Label = "Ring Density", MinValue = 1, MaxValue = 20, DefaultValue = 8, IsInteger = true },
                new() { Key = "ring_width", Label = "Ring Width", MinValue = 0.01f, MaxValue = 0.5f, DefaultValue = 0.15f },
                new() { Key = "rotation_speed", Label = "Rotation Speed", MinValue = 0f, MaxValue = 3f, DefaultValue = 0.5f },
                new() { Key = "glow_factor", Label = "Glow", MinValue = 0f, MaxValue = 2f, DefaultValue = 0.5f }
            }
        };
    }
}
