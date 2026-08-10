using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class EdgeEmissionPattern : IPattern
{
    public string Name => "Edge Emission";

    public string ShaderSource => @"
float4 color;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float u = pos.x * uvScale.x;
    float v = pos.y * uvScale.y;
    float edgeFade = saturate(1.0 - v);
    float exponent = 2.0 + falloff * 4.0;
    float glow = pow(edgeFade, exponent);
    float pulse = 1.0 + sin(time * 1.5 + u * 6.283) * 0.15;
    return float4(color.rgb * glow * intensity * pulse, glow * opacity * saturate(pulse));
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.edgeglow.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        float falloffNorm = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f);

        return new Dictionary<string, float>
        {
            ["falloff"] = falloffNorm,
            ["opacity"] = ctx.Opacity,
            ["intensity"] = ctx.Intensity,
            ["time"] = ctx.Time
        };
    }
}
