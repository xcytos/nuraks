using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class ParticleWavePattern : IPattern
{
    public string Name => "Particle Wave";

    public string ShaderSource => @"
float4 color;
float density;
float particleSize;
float amplitude;
float frequency;
float speed;
float randomness;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;
float2 uvOffset;
float uvSwap;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x),
                lerp(hash(i+float2(0,1)), hash(i+float2(1,1)), f.x), f.y);
}

float waveField(float u, float t)
{
    float n = noise(float2(u * density, t * 0.3));
    float w = sin(u * frequency * 6.283 + t * speed + n * randomness) * amplitude;
    w += sin(u * frequency * 12.566 + t * speed + n * 2.0) * amplitude * 0.35;
    return w;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float wave = waveField(u, time * 0.7);
    float particle = noise(float2(u * density * 3.0 + wave * 2.0, v * density + time * 0.3));
    particle = pow(particle, 2.0) * 1.5;
    float baseEmit = pow(saturate(1.0 - v), 2.0 + falloff * 4.0);
    float result = (baseEmit * 0.25 + particle * 0.9) * intensity;

    return float4(color.rgb * result, result * opacity);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.particlewave.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        return new Dictionary<string, float>
        {
            ["density"] = 6.0f,
            ["particleSize"] = 0.12f,
            ["amplitude"] = 0.6f,
            ["frequency"] = 1.5f,
            ["speed"] = 2.0f,
            ["randomness"] = 1.5f,
            ["intensity"] = ctx.Intensity,
            ["falloff"] = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f),
            ["opacity"] = ctx.Opacity,
            ["time"] = ctx.Time
        };
    }
}
