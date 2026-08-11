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
float density;
float scale;


// ============================================================
// Noise System
// ============================================================

float hash(float2 p)
{
    return frac(
        sin(dot(p, float2(127.1, 311.7))) *
        43758.5453123
    );
}


float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);

    f = f * f * (3.0 - 2.0 * f);

    float a = hash(i);
    float b = hash(i + float2(1.0, 0.0));
    float c = hash(i + float2(0.0, 1.0));
    float d = hash(i + float2(1.0, 1.0));

    return lerp(
        lerp(a, b, f.x),
        lerp(c, d, f.x),
        f.y
    );
}


// Fractal Brownian motion, 4 octaves.
float fbm(float2 p)
{
    float value = 0.0;
    float amp = 0.5;
    float2 shift = float2(100.0, 100.0);

    [unroll]
    for (int i = 0; i < 4; i++)
    {
        value += amp * noise(p);
        p = p * 2.02 + shift;
        amp *= 0.5;
    }
    return value;
}


// ============================================================
// Curl-Like Flow Field
// ============================================================

float2 curlNoise(float2 p)
{
    float eps = 0.1;

    float dx =
        noise(p + float2(eps, 0.0)) -
        noise(p - float2(eps, 0.0));

    float dy =
        noise(p + float2(0.0, eps)) -
        noise(p - float2(0.0, eps));

    float2 curl = float2(dy, -dx);

    float len = length(curl);
    return len < 1e-4 ? float2(0.0, 0.0) : curl / len;
}


// ============================================================
// Vortices (three, slow majestic swirls)
// ============================================================

float2 vortexCenter(int index, float t)
{
    float phase = float(index) * 2.0944;

    float u =
        0.2 +
        0.6 * (0.5 + 0.5 * sin(t * 0.16 + phase * 1.7));

    float v =
        0.15 +
        0.3 * (0.5 + 0.5 * noise(float2(t * 0.12 + phase, float(index))));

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


// ============================================================
// Flow Field
//
// Outward base flow (V direction) + curl turbulence + vortices.
// ============================================================

float2 flowField(float2 p, float t)
{
    float2 outward = float2(0.0, 1.0) * 0.5;

    float2 curl = curlNoise(p * 1.2 + t * 0.09) * 0.55 * turbulence;

    float2 vortex = vortexField(p, t) * 0.30 * vortexStrength;

    return outward + curl + vortex;
}


// ============================================================
// Domain Warping (the "molten marble" material)
//
// Two nested warps of fbm produce the liquid-metal stretching
// that makes the fluid read as a material, not smoke.
// ============================================================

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


// ============================================================
// Advection Approximation (2-step backward trace)
// ============================================================

float2 advect(float2 p, float t)
{
    float step = 0.10 * flowSpeed;

    float2 v1 = flowField(p, t);
    float2 p1 = p - v1 * step;

    float2 v2 = flowField(p1, t);
    float2 p2 = p1 - v2 * step;

    return p2;
}


// ============================================================
// Fluid Density (nested domain warps = liquid metal stretch)
// ============================================================

float fluidField(float2 p, float t)
{
    float2 wp = warpP(p, t);

    float large = fbm(wp * scale * 1.0 + float2(t * 0.08, 0.0));
    float medium = fbm(wp * scale * 2.0 + float2(3.1, t * 0.07));
    float fine = fbm(wp * scale * 4.0 + float2(7.7, -t * 0.06));

    return
        large * 0.5 +
        medium * 0.32 +
        fine * 0.18;
}


// ============================================================
// Main
//
// U = along the edge
// V = away from the edge (origin of the fluid)
//
// Materialistic liquid-metal:
//   1. heavily domain-warped fbm -> stretched marble-like veins
//   2. ridged filaments with glossy specular highlights on the
//      streak edges (polished metal look)
//   3. slow swirling vortex cores that stretch the material
// Motion is fluid, not frantic; structure carries the material.
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time * flowSpeed;

    float2 P = float2(u, v);


    // ========================================================
    // Advected, warped sampling position
    // ========================================================

    float2 PA = advect(P, t);
    PA = warpP(PA, t);


    // ========================================================
    // MARBLE DENSITY FIELD
    // ========================================================

    float field = fluidField(PA, t);

    // Ridged banding -> thin bright veins inside the flow.
    float veins =
        pow(
            abs(2.0 * frac(field * 2.0) - 1.0),
            3.0
        ) * 0.8;


    // ========================================================
    // GLOSSY FILAMENTS
    //
    // Streak highlight: bright where the density changes fastest
    // along V (the polished edge of each vein). Reads as a
    // metallic specular rather than flat glow.
    // ========================================================

    float fieldV = fluidField(PA + float2(0.0, 0.015), t);
    float gloss = saturate(1.0 - abs(fieldV - field) * 12.0);
    gloss = pow(gloss, 2.0) * 0.9;


    // ========================================================
    // SHAPING (soft threshold keeps veins, kills fog)
    // ========================================================

    float shaped =
        smoothstep(
            0.34,
            0.58,
            field
        );

    shaped = pow(shaped, 2.0) * (0.4 + 0.3 * veins);


    // ========================================================
    // VORTEX CORES
    // ========================================================

    float vortexGlow = 0.0;

    [unroll]
    for (int i = 0; i < 3; i++)
    {
        float2 c = vortexCenter(i, t);
        vortexGlow += exp(-length(P - c) * 7.0) * 0.5;
    }


    // ========================================================
    // Edge bias + gentle dissipation
    // ========================================================

    float sourceBias =
        lerp(0.75, 1.0, exp(-v * (2.0 + density * 2.0)));

    float fade =
        pow(
            saturate(1.0 - v),
            lerp(1.0, 1.8, saturate(falloff))
        );

    float fluid = (shaped * 0.5 + gloss * 0.7 + veins * 0.4 + vortexGlow * 0.2) * sourceBias * fade;

    fluid *= 0.6;


    // ========================================================
    // BRIGHTNESS SHAPING
    // ========================================================

    float emission = saturate(fluid * intensity);
    float alpha = saturate(fluid * opacity);

    float boundaryFade = pow(saturate(1.0 - v), 1.2);
    emission *= boundaryFade;
    alpha *= boundaryFade;


    // ========================================================
    // Output
    // ========================================================

    return float4(
        color.rgb * emission,
        alpha
    );
}
