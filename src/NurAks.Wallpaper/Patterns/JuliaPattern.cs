using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Julia Set Animator — animated Julia fractals with parameter morphing
/// through the connectedness locus.
///
/// Evidence: All shaders use SV_POSITION generative pattern (sinewave.hlsl:53)
/// </summary>
public sealed class JuliaPattern : IWallpaperPattern
{
    public string Name => "Julia Set Animator";
    public string Description => "Animated Julia sets with parameter morphing through the connectedness locus";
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
float julia_c_re;
float julia_c_im;
float c_morph_speed;
float color_spectrum;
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

float juliaIterations(float2 z, float2 c, out float2 lastZ)
{
    lastZ = z;
    int iterBudget = max(16, (int)(128 * u_quality));
    [loop]
    for (int i = 0; i < iterBudget; i++)
    {
        float2 z2 = float2(z.x*z.x - z.y*z.y, 2.0*z.x*z.y) + c;
        if (dot(z2, z2) > 256.0)
        {
            lastZ = z2;
            return (float)i;
        }
        z = z2;
    }
    lastZ = z;
    return 128.0;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;

    float t = time * c_morph_speed;

    // Morph C parameter along the connectedness locus boundary
    float angle = t * 0.3 + rgbPhase;
    float c_re = julia_c_re + 0.3889 * sin(t * 0.1);
    float c_im = julia_c_im + 0.192 * cos(t * 0.1);

    // Create a pulsing effect
    float pulse = 0.5 + 0.5 * sin(t * 0.7);
    float2 c = float2(c_re + pulse * 0.1, c_im + pulse * 0.05);

    float2 z, lastZ;
    float iter = juliaIterations(uv * 1.5, c, lastZ);

    float log_z = log(dot(lastZ, lastZ)) * 0.5;
    float nu = log(log_z / log(256.0)) / log(2.0);
    float smoothIter = iter + 1.0 - nu;
    float normIter = smoothIter / 128.0;

    float3 rgb = palette(normIter * color_spectrum + t * 0.01);

    // Field lines for geometric emphasis
    float2 z2 = lastZ;
    float arg = atan2(z2.y, z2.x);
    float fieldLine = frac(arg * 8.0 / 6.28318);
    fieldLine = smoothstep(0.45, 0.55, fieldLine) * 2.0 - 1.0;
    rgb *= 1.0 + 0.3 * fieldLine;

    float glow = saturate(1.0 - normIter);
    glow = pow(glow, 1.5);

    float emission = glow * intensity * (0.5 + 0.5 * pulse);
    float alpha = saturate(glow * opacity * 0.4);

    return float4(rgb * color.rgb * emission, alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-julia.cso";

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
            ["julia_c_re"] = -0.7f,
            ["julia_c_im"] = 0.27015f,
            ["c_morph_speed"] = 0.5f,
            ["color_spectrum"] = 1.0f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["julia_c_re"] = -0.7f,
                ["julia_c_im"] = 0.27015f,
                ["c_morph_speed"] = 0.5f,
                ["color_spectrum"] = 1.0f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "julia_c_re", Label = "C (Real)", MinValue = -2f, MaxValue = 2f, DefaultValue = -0.7f },
                new() { Key = "julia_c_im", Label = "C (Imaginary)", MinValue = -2f, MaxValue = 2f, DefaultValue = 0.27015f },
                new() { Key = "c_morph_speed", Label = "Morph Speed", MinValue = 0f, MaxValue = 2f, DefaultValue = 0.5f },
                new() { Key = "color_spectrum", Label = "Color Spectrum", MinValue = 0.1f, MaxValue = 3f, DefaultValue = 1f }
            }
        };
    }
}
