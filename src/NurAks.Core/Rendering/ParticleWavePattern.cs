using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

/// <summary>
/// Procedural particle-wave pattern. GPU-generated flowing waveform field
/// with organic noise-modulated displacement along the edge.
///
/// Parameters: density, particleSize, amplitude, frequency, speed,
/// randomness, intensity, falloff, opacity, time.
/// </summary>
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

float hash(float2 p)
{
    return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
}

float waveField(float u, float t)
{
    float n = hash(float2(floor(u * 10.0), floor(t * 3.0)));
    float w = sin(u * frequency * 6.283 + t * speed + n * randomness) * amplitude;
    w += sin(u * frequency * 12.566 + t * speed * 1.7 + n * 2.0) * amplitude * 0.35 * randomness;
    return w;
}

float4 main(float4 input : COLOR0) : SV_TARGET
{
    float u = input.r;
    float v = input.g;

    float wave = waveField(u, time) * 0.3 + 0.05;
    float distV = (v - wave) / max(particleSize, 0.001);
    float glow = exp(-distV * distV);

    float vFalloff = pow(saturate(1.0 - v), 2.0 + falloff * 4.0);
    float result = glow * intensity * vFalloff;

    return float4(color.rgb * result, result * opacity * glow);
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
