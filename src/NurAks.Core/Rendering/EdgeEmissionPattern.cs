using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class EdgeEmissionPattern : IPattern
{
    public string Name => "Edge Emission";

    public string ShaderSource => @"
float4 color;

float4 main(float4 input : COLOR0) : SV_TARGET
{
    float v = input.g;
    float glow = pow(saturate(1.0 - v), 2.5);
    return float4(color.rgb * glow, glow);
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
