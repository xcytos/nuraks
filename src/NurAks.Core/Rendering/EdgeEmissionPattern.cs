using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

/// <summary>
/// Procedural edge-emission pattern using gradient-based falloff.
/// Produces a smooth light emission that fades from the screen edge outward
/// with a controllable exponential curve.
/// </summary>
public sealed class EdgeEmissionPattern : IPattern
{
    public string Name => "Edge Emission";

    /// <summary>HLSL source reserved for future PixelShaderEffect pipeline.</summary>
    public string ShaderSource => @"
float4 color;
float intensity;
float falloff;
float opacity;
float time;

float4 main(float4 input : COLOR0) : COLOR0
{
    float v = input.g;
    float edgeFade = saturate(1.0 - v);
    float glow = pow(edgeFade, 2.0 + falloff * 4.0);
    return float4(color.rgb * glow * intensity, glow * opacity);
}
";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        float falloffNorm = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f);

        return new Dictionary<string, float>
        {
            ["exponent"] = 2.0f + falloffNorm * 4.0f,
            ["falloff"] = falloffNorm,
            ["opacity"] = ctx.Opacity,
            ["intensity"] = ctx.Intensity,
            ["time"] = ctx.Time
        };
    }
}
