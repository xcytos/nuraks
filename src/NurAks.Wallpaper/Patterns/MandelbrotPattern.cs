using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Mandelbrot Explorer — deep zoom into fractal geometry with orbit trap coloring.
/// Full-screen shader using SV_POSITION generative pattern (0-input).
///
/// Evidence: Existing shaders (sinewave.hlsl:53, oceanwater.hlsl:86) all use
/// float4 main(float4 pos : SV_POSITION) : SV_TARGET for 0-input generative pattern.
/// Evidence: pattern-pipeline-status.md:10 — "All HLSL shaders now use a generative (0-input) pattern"
/// </summary>
public sealed class MandelbrotPattern : IWallpaperPattern
{
    public string Name => "Mandelbrot Explorer";
    public string Description => "Deep zoom into fractal geometry with orbit trap coloring";
    public WallpaperPatternCategory Category => WallpaperPatternCategory.Fractal;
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
float zoom;
float center_x;
float center_y;
float max_iter;
float palette_offset;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;
float u_quality; // Phase C: 0..1 iteration budget multiplier (AdaptiveGovernor)

float3 palette(float t)
{
    float3 a = float3(0.5, 0.5, 0.5);
    float3 b = float3(0.5, 0.5, 0.5);
    float3 c = float3(1.0, 1.0, 1.0);
    float3 d = float3(0.268, 0.492, 0.878);
    return a + b * cos(6.28318 * (c * t + d));
}

float2 mandelbrot(float2 c)
{
    float2 z = float2(0.0, 0.0);
    float2 dz = float2(0.0, 0.0);
    float2 zPrev = float2(0.0, 0.0);
    float trap = 1e10;
    float2 trapPoint = float2(0.0, 0.0);

    int iterBudget = max(16, (int)(max_iter * u_quality));
    [loop]
    for (int i = 0; i < iterBudget; i++)
    {
        // Orbit trap — track closest approach to origin
        float dist = length(z);
        if (dist < trap)
        {
            trap = dist;
            trapPoint = z;
        }

        // dz = 2 * z * dz + 1 (distance estimation derivative)
        float2 tmp = (float2)(z.x * z.x - z.y * z.y, 2.0 * z.x * z.y);
        dz = 2.0 * z * dz;

        zPrev = z;
        z = (float2)(tmp.x + c.x, tmp.y + c.y);

        if (dot(z, z) > 256.0)
        {
            // Smooth iteration count with orbit trap coloring
            float log_z = log(dot(z, z)) * 0.5;
            float nu = log(log_z / log(256.0)) / log(2.0);
            float iter = i + 1.0 - nu;

            // Orbit trap color based on closest approach point
            float trapDist = length(trapPoint);
            float trapAngle = atan2(trapPoint.y, trapPoint.x);

            float3 col = palette(iter / max_iter + palette_offset + trapAngle * 0.1);
            col *= 1.0 + 0.5 * trapDist;
            return col;
        }
    }
    return float3(0, 0, 0);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;

    float2 c = uv * zoom + float2(center_x, center_y);

    // Auto-zoom animation
    float t = time * 0.1 + rgbPhase;
    float autoZoom = pow(2.0, 2.0 + sin(t * 0.05) * 0.5);
    c = uv * autoZoom + float2(sin(t * 0.037) * 0.5, cos(t * 0.011) * 0.5);

    float3 rgb = float3(mandelbrot(c), 0.0); // helper returns float2 — widen (was an implicit float2->float3 error)

    float glow = length(rgb);
    float alpha = saturate(glow * opacity * 0.3);

    rgb *= color.rgb * intensity;
    rgb = lerp(rgb, rgb * rgb * 0.8, 0.3);

    return float4(rgb * saturate(glow), alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-mandelbrot.cso";

    public WallpaperPatternContext BuildContext(WallpaperConfig config, float timeSec, int screenWidth, int screenHeight)
    {
        var (r, g, b) = config.HardwareAccent.HasValue
            ? ((byte)(config.HardwareAccent.Value.X * 255), (byte)(config.HardwareAccent.Value.Y * 255), (byte)(config.HardwareAccent.Value.Z * 255))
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
        return new Dictionary<string, float>
        {
            ["zoom"] = 2.0f,
            ["center_x"] = -0.5f,
            ["center_y"] = 0.0f,
            ["max_iter"] = 128.0f,
            ["palette_offset"] = ctx.Time * 0.02f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["zoom"] = 2.0f,
                ["center_x"] = -0.5f,
                ["center_y"] = 0.0f,
                ["max_iter"] = 128.0f,
                ["palette_offset"] = 0f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "zoom", Label = "Zoom", MinValue = 0.001f, MaxValue = 10f, DefaultValue = 2f },
                new() { Key = "max_iter", Label = "Iterations", MinValue = 16, MaxValue = 512, DefaultValue = 128, IsInteger = true },
                new() { Key = "palette_offset", Label = "Palette Shift", MinValue = 0f, MaxValue = 1f, DefaultValue = 0f }
            }
        };
    }
}
