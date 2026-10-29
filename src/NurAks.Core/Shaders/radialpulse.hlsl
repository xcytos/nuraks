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


// ============================================================
// Utility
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
    return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
}


// ============================================================
// Main
//
// U = along the edge
// V = distance from the edge
//
// Creates concentric ring/pulse effects. The rings expand
// outward from the screen edge, producing a ripple-like
// visual that wraps around all four edges.
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time;

    // Edge falloff
    float edgeFade = saturate(1.0 - v);
    float falloffAmt = saturate(falloff);
    float exponent = lerp(1.3, 5.0, falloffAmt);
    float baseGlow = pow(edgeFade, exponent);


    // ========================================================
    // CONCENTRIC RINGS
    //
    // Multiple sine waves at different frequencies create
    // ring-like patterns that expand outward from the edge.
    // ========================================================

    float ring1 = sin(v * ringFreq * 6.2831853 - t * ringSpeed) * 0.5 + 0.5;
    float ring2 = sin(v * ringFreq * 12.566 + t * ringSpeed * 0.7 + 1.3) * 0.5 + 0.5;
    float ring3 = sin(v * ringFreq * 25.133 - t * ringSpeed * 1.3 + 2.7) * 0.5 + 0.5;

    float rings = ring1 * 0.55 + ring2 * 0.30 + ring3 * 0.15;


    // ========================================================
    // RING SHARPENING
    //
    // Make the rings more defined instead of pure sine.
    // ========================================================

    float ringMask = pow(rings, lerp(0.6, 2.5, ringWidth));


    // ========================================================
    // HORIZONTAL MODULATION
    //
    // Slow variation along U so rings aren't perfectly uniform.
    // ========================================================

    float hMod = 0.5
        + sin(u * 6.283 + t * 0.5) * 0.15
        + sin(u * 15.71 - t * 0.8 + 2.1) * 0.08;

    hMod = saturate(hMod);


    // ========================================================
    // NOISE DETAIL
    //
    // Organic texture on the ring crests.
    // ========================================================

    float detail = noise(float2(u * 6.0 + t * 0.2, v * 10.0 + t * 0.15));
    detail = lerp(0.88, 1.12, detail);


    // ========================================================
    // PULSE BREATHING
    //
    // Subtle overall brightness pulse for life.
    // ========================================================

    float pulse = 1.0 + sin(t * 1.1) * 0.06;


    // ========================================================
    // COMBINE
    // ========================================================

    float emission = baseGlow * 0.3
                   + ringMask * baseGlow * 0.8
                   + hMod * 0.12;

    emission *= detail * pulse;
    emission *= intensity;
    emission = saturate(emission);

    float alpha = saturate(emission * opacity);

    return float4(
        color.rgb * emission,
        alpha
    );
}
