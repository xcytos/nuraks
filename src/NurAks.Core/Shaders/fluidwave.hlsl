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
// Vortices
// ============================================================

float2 vortexCenter(int index, float t)
{
    float phase = float(index) * 2.0944;

    float u =
        0.2 +
        0.6 * (0.5 + 0.5 * sin(t * 0.12 + phase * 1.7));

    float v =
        0.15 +
        0.25 * (0.5 + 0.5 * noise(float2(t * 0.07 + phase, float(index))));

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

        float falloff = exp(-dist * dist * 18.0);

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

    float2 curl = curlNoise(p * 1.3 + t * 0.05) * 0.35 * turbulence;

    float2 vortex = vortexField(p, t) * 0.18 * vortexStrength;

    return outward + curl + vortex;
}


// ============================================================
// Domain Warping
// ============================================================

float2 warpP(float2 p, float t)
{
    float2 q = float2(
        fbm(p * 1.0 + float2(0.0, t * 0.06)),
        fbm(p * 1.0 + float2(5.2, t * 0.05))
    );

    return p + q * distortion * 0.6;
}


// ============================================================
// Advection Approximation (2-step backward trace)
// ============================================================

float2 advect(float2 p, float t)
{
    float step = 0.06 * flowSpeed;

    float2 v1 = flowField(p, t);
    float2 p1 = p - v1 * step;

    float2 v2 = flowField(p1, t);
    float2 p2 = p1 - v2 * step;

    return p2;
}


// ============================================================
// Fluid Density
// ============================================================

float fluidField(float2 p, float t)
{
    float2 wp = warpP(p, t);

    float large = fbm(wp * scale * 1.0 + float2(t * 0.04, 0.0));
    float medium = fbm(wp * scale * 2.0 + float2(3.1, t * 0.03));
    float fine = fbm(wp * scale * 4.0 + float2(7.7, -t * 0.02));

    return
        large * 0.55 +
        medium * 0.30 +
        fine * 0.15;
}


// ============================================================
// Main
//
// U = along the edge
// V = away from the edge (origin of the fluid)
//
// The procedural structure carries the visual. A soft
// dissipation only fades it near the outer boundary so the
// field reads as flowing smoke/ink rather than a static
// edge-emission gradient.
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time;

    float2 P = float2(u, v);


    // ========================================================
    // Advected, warped sampling position
    // ========================================================

    float2 PA = advect(P, t);
    PA = warpP(PA, t);


    // ========================================================
    // Density field → coherent streams via thresholding
    // ========================================================

    float field = fluidField(PA, t);

    // Wide soft threshold so structure survives and streams
    // form, rather than the whole field becoming uniform fog.
    float shaped =
        smoothstep(
            lerp(0.30, 0.42, density),
            lerp(0.55, 0.68, density),
            field
        );

    shaped = pow(shaped, 1.3);


    // ========================================================
    // Edge bias + gentle dissipation
    //
    // The fluid originates at V=0 but the mask is subtle so the
    // structure remains visible all the way to the boundary.
    // ========================================================

    float sourceBias =
        lerp(1.0, 1.6, exp(-v * (2.0 + density * 2.0)));

    float fade =
        lerp(
            1.0,
            pow(saturate(1.0 - v), lerp(0.8, 1.6, saturate(falloff))),
            0.55
        );

    float fluid = shaped * sourceBias * fade;


    // ========================================================
    // Brightness shaping
    // ========================================================

    float emission = saturate(fluid * intensity);
    float alpha = saturate(fluid * opacity);


    // ========================================================
    // Output
    // ========================================================

    return float4(
        color.rgb * emission,
        alpha
    );
}
