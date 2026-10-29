using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class RadialPulsePattern : IPattern
{
    public string Name => "Radial Pulse";

    public string ShaderSource => @"
float4 color;
float ringFreq;
float ringSpeed;
float ringWidth;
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
    float ring1 = sin(v*ringFreq*6.283 - time*ringSpeed)*0.5+0.5;
    float ring2 = sin(v*ringFreq*12.566 + time*ringSpeed*0.7+1.3)*0.5+0.5;
    float ring3 = sin(v*ringFreq*25.133 - time*ringSpeed*1.3+2.7)*0.5+0.5;
    float rings = ring1*0.55 + ring2*0.30 + ring3*0.15;
    float ringMask = pow(rings, lerp(0.6, 2.5, ringWidth));
    float hMod = saturate(0.5 + sin(u*6.283+time*0.5)*0.15 + sin(u*15.71-time*0.8+2.1)*0.08);
    float detail = noise(float2(u*6.0+time*0.2, v*10.0+time*0.15));
    detail = lerp(0.88, 1.12, detail);
    float pulse = 1.0 + sin(time*1.1)*0.06;
    float emission = (baseGlow*0.3 + ringMask*baseGlow*0.8 + hMod*0.12) * detail * pulse * intensity;
    emission = saturate(emission);
    return float4(color.rgb * emission, saturate(emission * opacity));
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.radialpulse.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        return new Dictionary<string, float>
        {
            ["ringFreq"] = 3.0f,
            ["ringSpeed"] = 1.2f,
            ["ringWidth"] = 0.5f,
            ["intensity"] = ctx.Intensity,
            ["falloff"] = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f),
            ["opacity"] = ctx.Opacity,
            ["time"] = ctx.Time
        };
    }
}
