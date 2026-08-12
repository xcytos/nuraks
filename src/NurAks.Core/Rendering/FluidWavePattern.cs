using NurAks.Common.Interfaces;

namespace NurAks.Core.Rendering;

public sealed class FluidWavePattern : IPattern
{
    public string Name => "Fluid Wave";

    public string ShaderSource => @"
float4 color;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float flowSpeed;
float turbulence;
float distortion;
float vortexStrength;
float confinement;
float density;
float scale;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash(i), hash(i + float2(1, 0)), f.x),
                lerp(hash(i + float2(0, 1)), hash(i + float2(1, 1)), f.x), f.y);
}

float fbm(float2 p)
{
    float value = 0.0;
    float amp = 0.5;
    float2 shift = float2(100.0, 100.0);
    [unroll]
    for (int i = 0; i < 2; i++)
    {
        value += amp * noise(p);
        p = p * 2.02 + shift;
        amp *= 0.5;
    }
    return value;
}

float2 curlNoise(float2 p)
{
    float eps = 0.1;
    float dx = noise(p + float2(eps, 0.0)) - noise(p - float2(eps, 0.0));
    float dy = noise(p + float2(0.0, eps)) - noise(p - float2(0.0, eps));
    float2 curl = float2(dy, -dx);
    float len = length(curl);
    return len < 1e-4 ? float2(0.0, 0.0) : curl / len;
}

float2 vortexCenter(int index, float t)
{
    float phase = float(index) * 2.0944;
    float u = 0.2 + 0.6 * (0.5 + 0.5 * sin(t * 0.16 + phase * 1.7));
    float v = 0.15 + 0.3 * (0.5 + 0.5 * noise(float2(t * 0.12 + phase, float(index))));
    return float2(u, v);
}

float2 vortexField(float2 p, float t)
{
    float2 acc = float2(0.0, 0.0);
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float2 center = vortexCenter(i, t);
        float2 delta = p - center;
        float dist = length(delta);
        float2 tangent = float2(-delta.y, delta.x);
        float falloff = exp(-dist * dist * 26.0);
        acc += tangent * falloff;
    }
    return acc;
}

float2 baseFlow(float2 p, float t)
{
    float2 outward = float2(0.0, 1.0) * 0.5;
    float2 curl = curlNoise(p * 1.2 + t * 0.09) * 0.55 * turbulence;
    float2 vortex = vortexField(p, t) * 0.30 * vortexStrength;
    return outward + curl + vortex;
}

float vorticity(float2 p, float t)
{
    float eps = 0.05;
    float2 vRight = baseFlow(p + float2(eps, 0.0), t);
    float2 vLeft = baseFlow(p - float2(eps, 0.0), t);
    float2 vUp = baseFlow(p + float2(0.0, eps), t);
    float2 vDown = baseFlow(p - float2(0.0, eps), t);
    return (vRight.y - vLeft.y) / (2.0 * eps) - (vUp.x - vDown.x) / (2.0 * eps);
}

float2 confinementForce(float2 p, float t)
{
    float eps = 0.05;
    float w = vorticity(p, t);
    float wRight = vorticity(p + float2(eps, 0.0), t);
    float wLeft = vorticity(p - float2(eps, 0.0), t);
    float wUp = vorticity(p + float2(0.0, eps), t);
    float wDown = vorticity(p - float2(0.0, eps), t);
    float2 gradW = float2(wRight - wLeft, wUp - wDown) / (2.0 * eps);
    float gradLen = length(gradW);
    if (gradLen < 1e-4)
        return float2(0.0, 0.0);
    float2 n = gradW / gradLen;
    return float2(n.y * w, -n.x * w) * confinement;
}

float2 flowField(float2 p, float t)
{
    return baseFlow(p, t) + confinementForce(p, t);
}

float2 warpP(float2 p, float t)
{
    float2 q = float2(
        fbm(p * 1.0 + float2(0.0, t * 0.12)),
        fbm(p * 1.0 + float2(5.2, t * 0.10))
    );
    float2 r = float2(
        fbm(p + 2.5 * q + float2(1.7, t * 0.14)),
        fbm(p + 2.5 * q + float2(8.3, t * 0.11))
    );
    return p + (r - 0.5) * distortion * 2.0;
}

float2 advect(float2 p, float t)
{
    float step = 0.10 * flowSpeed;
    float2 v1 = flowField(p, t);
    float2 p1 = p - v1 * step;
    float2 v2 = flowField(p1, t);
    float2 p2 = p1 - v2 * step;
    return p2;
}

float swirlAt(float2 p, float t)
{
    float swirl = 0.0;
    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float2 c = vortexCenter(i, t);
        float2 delta = p - c;
        float ang = atan2(delta.y, delta.x);
        float rad = length(delta);
        float arms = 0.5 + 0.5 * sin(ang * 3.0 + rad * 5.0 - t * 0.9);
        float rings = 0.5 + 0.5 * sin(rad * 16.0 - t * 1.3);
        float2 tangent = float2(-delta.y, delta.x);
        float streak = noise(tangent * scale * 2.0 + float2(t * 0.35, 0.0) + float(i) * 7.3);
        float env = exp(-rad * rad * 6.0);
        swirl += (arms * 0.5 + rings * 0.3 + streak * 0.4) * env;
    }
    return saturate(swirl);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time * flowSpeed;

    float2 P = float2(u, v);
    float2 PA = advect(P, t);
    PA = warpP(PA, t);

    float vort = vorticity(P, t);
    float churn = saturate(abs(vort) * 4.0);

    float swirl = swirlAt(PA, t);

    float veins = pow(abs(2.0 * frac(swirl * 3.0 + churn * 1.5) - 1.0), 3.0) * (0.8 + churn * 0.6);

    float swirlV = swirlAt(PA + float2(0.02, 0.0), t);
    float gloss = saturate(1.0 - abs(swirlV - swirl) * 8.0);
    gloss = pow(gloss, 2.0) * (0.9 + churn * 0.7);

    float env = 0.0;
    [unroll]
    for (int j = 0; j < 3; j++)
    {
        env += exp(-length(P - vortexCenter(j, t)) * 6.0);
    }
    env = saturate(env);

    float shaped = smoothstep(0.10, 0.35, swirl) * env;
    shaped = pow(shaped, 1.5) * (0.4 + 0.3 * veins);

    float sourceBias = lerp(0.85, 1.15, exp(-v * (2.0 + density * 2.0)));

    float boundaryFade = pow(saturate(1.0 - v), 0.7 + saturate(falloff) * 1.5);

    float fluid = (shaped * 1.0 + gloss * 1.3 + veins * 0.9) * sourceBias;

    float emission = saturate(fluid * intensity * boundaryFade);
    float alpha = saturate(fluid * opacity * boundaryFade);

    float3 rgb = color.rgb * (0.75 + 0.35 * saturate(gloss + veins * 0.5));
    rgb = lerp(rgb, float3(1.0, 1.0, 1.0), saturate(gloss * 0.5 + veins * 0.2));

    return float4(rgb * emission, alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.fluidwave.cso";

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        float falloffNorm = ctx.FalloffDist / Math.Max(ctx.TotalExtent, 1f);

        return new Dictionary<string, float>
        {
            ["flowSpeed"] = 1.0f,
            ["turbulence"] = 0.9f,
            ["distortion"] = 0.8f,
            ["vortexStrength"] = 0.8f,
            ["confinement"] = 0.6f,
            ["density"] = 0.6f,
            ["scale"] = 1.2f,
            ["falloff"] = falloffNorm,
            ["opacity"] = ctx.Opacity,
            ["intensity"] = ctx.Intensity,
            ["time"] = ctx.Time
        };
    }
}
