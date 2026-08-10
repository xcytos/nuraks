using NurAks.Common.Interfaces;
using System.Numerics;

namespace NurAks.Core.Rendering;

/// <summary>
/// Procedural edge-emission pattern using HLSL.
/// Produces a smooth light emission that fades from the screen edge outward.
/// </summary>
public sealed class EdgeEmissionPattern : IPattern
{
    public string Name => "Edge Emission";

    public string ShaderSource => @"
float4 color;
float intensity;
float falloff;
float opacity;
float time;

float4 main(float4 input : COLOR0) : COLOR0
{
    float u = input.r;
    float v = input.g;

    float edgeFade = saturate(1.0 - v);
    float exponent = 2.0 + falloff * 4.0;
    float glow = pow(edgeFade, exponent);

    float pulse = 1.0 + sin(time * 1.5 + u * 6.283) * 0.15;

    return float4(color.rgb * glow * intensity * pulse, glow * opacity * saturate(pulse));
}
";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        return new Dictionary<string, float>
        {
            ["intensity"] = ctx.Intensity,
            ["falloff"] = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f),
            ["opacity"] = ctx.Opacity,
            ["time"] = ctx.Time
        };
    }

    /// <summary>Build the color vector for shader uniforms.</summary>
    public static Vector4 MakeColor(PatternContext ctx)
    {
        return new Vector4(ctx.R / 255f, ctx.G / 255f, ctx.B / 255f, 1f);
    }
}
