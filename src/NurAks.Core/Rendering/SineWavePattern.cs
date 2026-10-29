using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class SineWavePattern : IPattern
{
    public string Name => "Sine Wave";

    public string ShaderSource => @"
float4 color;
float waveFreq;
float waveAmplitude;
float waveSpeed;
float waveLayers;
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
    float2 i = floor(p); float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x),
                lerp(hash(i+float2(0,1)), hash(i+float2(1,1)), f.x), f.y);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);
    float edgeFade = saturate(1.0 - v);
    float exponent = lerp(1.3, 5.0, saturate(falloff));
    float baseGlow = pow(edgeFade, exponent);
    float wave = 0.0;
    float amp = waveAmplitude;
    for (int i = 0; i < 4; i++) {
        float fi = (float)i;
        wave += sin(u * waveFreq * (1.0+fi*0.7) * 6.283 + time * waveSpeed * (1.0+fi*0.3) + fi*1.618) * amp;
        amp *= 0.55;
    }
    float waveCenter = 0.15 + wave * 0.12;
    float waveWidth = 0.20 + abs(wave) * 0.08;
    float waveMask = 1.0 - smoothstep(0.01, waveWidth, abs(v - waveCenter));
    float flow = saturate(0.5 + sin(u*6.283+time*0.8)*0.2 + sin(u*18.85+time*1.2+1.7)*0.08);
    float detail = noise(float2(u*8.0+time*0.3, v*6.0-time*0.15));
    detail = lerp(0.85, 1.15, detail);
    float emission = (baseGlow*0.4 + waveMask*baseGlow*0.7 + flow*0.15) * detail * intensity;
    emission = saturate(emission);
    return float4(color.rgb * emission, saturate(emission * opacity));
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.sinewave.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        return new Dictionary<string, float>
        {
            ["waveFreq"] = 2.0f,
            ["waveAmplitude"] = 0.8f,
            ["waveSpeed"] = 1.5f,
            ["waveLayers"] = 4.0f,
            ["intensity"] = ctx.Intensity,
            ["falloff"] = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f),
            ["opacity"] = ctx.Opacity,
            ["time"] = ctx.Time
        };
    }
}
