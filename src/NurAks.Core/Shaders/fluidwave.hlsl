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


// Fractal Brownian motion, 2 octaves (keeps the swirls soft).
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
// Vortex Cores (three slow eddies drifting along the edge)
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

float2 baseFlow(float2 p, float t)
{
    float2 outward = float2(0.0, 1.0) * 0.5;

    float2 curl = curlNoise(p * 1.2 + t * 0.09) * 0.55 * turbulence;

    float2 vortex = vortexField(p, t) * 0.30 * vortexStrength;

    return outward + curl + vortex;
}


// ============================================================
// Vorticity & Vorticity Confinement (GPU Gems Ch. 38, 38.5.1)
//
// Numerical dissipation from coarse sampling damps out the
// fine-scale rotational detail that makes fluid feel alive. The
// chapter restores it with vorticity confinement: compute the
// curl of the velocity field, then push velocity along the
// gradient of vorticity magnitude so small swirls are re-injected.
//
//    omega   = curl of base flow (z-component in 2D)
//    N       = normalized gradient of |omega|
//    force   = epsilon * (N x omega)
//
// This adds rotational structure at natural pace - it restores
// churn instead of accelerating the fluid.
// ============================================================

// z-component of the curl of the base flow, via central differences.
float vorticity(float2 p, float t)
{
    float eps = 0.05;

    float2 vRight = baseFlow(p + float2(eps, 0.0), t);
    float2 vLeft = baseFlow(p - float2(eps, 0.0), t);
    float2 vUp = baseFlow(p + float2(0.0, eps), t);
    float2 vDown = baseFlow(p - float2(0.0, eps), t);

    // omega_z = dVy/dx - dVx/dy
    float dVydx = (vRight.y - vLeft.y) / (2.0 * eps);
    float dVxdy = (vUp.x - vDown.x) / (2.0 * eps);

    return dVydx - dVxdy;
}


// Force that re-injects the dissipated swirl.
float2 confinementForce(float2 p, float t)
{
    float eps = 0.05;

    float w = vorticity(p, t);

    float wRight = vorticity(p + float2(eps, 0.0), t);
    float wLeft = vorticity(p - float2(eps, 0.0), t);
    float wUp = vorticity(p + float2(0.0, eps), t);
    float wDown = vorticity(p - float2(0.0, eps), t);

    // Normalized gradient of |omega| - points toward higher vorticity.
    float2 gradW = float2(wRight - wLeft, wUp - wDown) / (2.0 * eps);
    float gradLen = length(gradW);
    if (gradLen < 1e-4)
        return float2(0.0, 0.0);

    float2 n = gradW / gradLen;

    // N x omega (omega is out-of-plane): rotate n by 90 degrees.
    float2 force = float2(n.y * w, -n.x * w) * confinement;

    return force;
}


// Full flow = base advection flow + restored fine-scale swirl.
float2 flowField(float2 p, float t)
{
    return baseFlow(p, t) + confinementForce(p, t);
}


// ============================================================
// Domain Warping (the "molten marble" material)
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
// Swirl Density
//
// Each vortex core emits a localized, circular swirl: spiral arms
// winding around the core, whirlpool rings, and tangential streaks
// circling the core (the material edge). The exponential core
// envelope keeps every vortex a soft blob, so the pattern reads as
// swirling eddies hugging the screen edge - never a filled
// rectangular band.
// ============================================================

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


// ============================================================
// Main
//
// U = along the edge
// V = away from the edge (origin of the fluid)
//
// Materialistic liquid-metal eddies:
//   1. localized spiral-armed swirls around drifting vortex cores
//   2. ridged veins with glossy specular highlights on streak edges
//   3. vorticity confinement churns the material where flow curls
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

    // Live vorticity at this sample - churns the material itself.
    float vort = vorticity(P, t);
    float churn = saturate(abs(vort) * 4.0);


    // ========================================================
    // SWIRL DENSITY FIELD (localized eddies, not a band)
    // ========================================================

    float swirl = swirlAt(PA, t);

    // Ridged banding -> thin bright veins inside each swirl.
    float veins =
        pow(
            abs(2.0 * frac(swirl * 3.0 + churn * 1.5) - 1.0),
            3.0
        ) * (0.8 + churn * 0.6);


    // ========================================================
    // GLOSSY FILAMENTS
    //
    // Streak highlight: bright where the swirl changes fastest
    // (the polished edge of each streak). Reads as a metallic
    // specular rather than flat glow.
    // ========================================================

    float swirlV = swirlAt(PA + float2(0.02, 0.0), t);
    float gloss = saturate(1.0 - abs(swirlV - swirl) * 8.0);
    gloss = pow(gloss, 2.0) * (0.9 + churn * 0.7);


    // ========================================================
    // LOCALIZED ENVELOPE
    //
    // The fluid exists only near the vortex cores, so the shape
    // is a cluster of eddies - no filled perpendicular band.
    // ========================================================

    float env = 0.0;

    [unroll]
    for (int j = 0; j < 3; j++)
    {
        env += exp(-length(P - vortexCenter(j, t)) * 6.0);
    }
    env = saturate(env);

    float shaped = smoothstep(0.10, 0.35, swirl) * env;
    shaped = pow(shaped, 1.5) * (0.4 + 0.3 * veins);


    // ========================================================
    // Edge bias + gentle dissipation
    // ========================================================

    float sourceBias =
        lerp(0.85, 1.15, exp(-v * (2.0 + density * 2.0)));

    // Single edge mask (same curve as Ocean Water) - no double fade.
    // Falloff strengthens the exponent so a wider falloff pulls the
    // fade inward toward the screen edge.
    float boundaryFade = pow(saturate(1.0 - v), 0.7 + saturate(falloff) * 1.5);

    float fluid = (shaped * 1.0 + gloss * 1.3 + veins * 0.9) * sourceBias;


    // ========================================================
    // BRIGHTNESS SHAPING
    // ========================================================

    float emission = saturate(fluid * intensity * boundaryFade);
    float alpha = saturate(fluid * opacity * boundaryFade);

    // Keep the chosen hue dominant; white is only a thin accent on
    // the gloss/vein highlights so the fluid reads in color.
    float3 rgb = color.rgb * (0.75 + 0.35 * saturate(gloss + veins * 0.5));
    rgb = lerp(rgb, float3(1.0, 1.0, 1.0), saturate(gloss * 0.5 + veins * 0.2));


    // ========================================================
    // Output
    // ========================================================

    return float4(
        rgb * emission,
        alpha
    );
}
