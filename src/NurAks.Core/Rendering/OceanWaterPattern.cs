using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class OceanWaterPattern : IPattern
{
    public string Name => "Ocean Water";

    public string ShaderSource => @"
float4 color;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float density;
float amplitude;
float frequency;
float speed;
float randomness;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
}

float waveCrest(float x, float phase)
{
    return exp(sin(x + phase) - 1.0);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);
    float t = time * speed;

    float w1 = waveCrest(u * frequency * 3.0, -t * 1.0);
    float w2 = waveCrest(u * frequency * 5.0 + 1.7, -t * 1.4);
    float w3 = waveCrest(u * frequency * 8.0 + 4.1, -t * 0.9);
    float waves = (w1 * 0.5 + w2 * 0.3 + w3 * 0.2) * amplitude;

    float bandV = 0.35 + 0.45 * (0.5 + 0.5 * sin(u * frequency * 3.0 - t * 1.0));

    float band = exp(-pow((v - bandV) * 7.0, 2.0));
    float band2 = exp(-pow((v - frac(bandV + 0.6)) * 9.0, 2.0)) * 0.6;
    float foam = band * (0.6 + 0.4 * waves) + band2 * (0.4 + 0.3 * waves);

    float exponent = lerp(1.4, 3.0, saturate(falloff));
    float edge = saturate(1.0 - v);
    float deep = pow(edge, exponent) * 0.35;

    float shimmer = noise(float2(u * density * 4.0 + t * 0.6, v * 8.0 - t * 0.4));
    shimmer = pow(shimmer, 2.0) * 0.5;

    float glow = foam * 1.5 + deep + shimmer;
    glow *= 1.0 + waves * 0.6;

    float3 bodyColor = color.rgb;
    float3 foamColor = lerp(bodyColor, float3(1.0, 1.0, 1.0), 0.7);
    float3 rgb = lerp(bodyColor, foamColor, saturate(foam * 1.4));

    float emission = saturate(glow * intensity);
    float alpha = saturate(glow * opacity);

    return float4(rgb * emission, alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.oceanwater.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        float falloffNorm = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f);

        return new Dictionary<string, float>
        {
            ["density"] = 4.0f,
            ["amplitude"] = 0.7f,
            ["frequency"] = 1.2f,
            ["speed"] = 1.0f,
            ["randomness"] = 1.2f,
            ["falloff"] = falloffNorm,
            ["opacity"] = ctx.Opacity,
            ["intensity"] = ctx.Intensity,
            ["time"] = ctx.Time
        };
    }
}
