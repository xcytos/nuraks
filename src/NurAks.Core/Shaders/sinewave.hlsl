float4 color;

float waveFreq;
float waveAmplitude;
float waveSpeed;
float waveLayers;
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
// Creates sinusoidal wave undulations along the edge.
// Multiple wave layers at different frequencies produce
// organic, flowing motion instead of a flat band.
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time;

    // Edge falloff — keep glow close to screen edge
    float edgeFade = saturate(1.0 - v);
    float falloffAmt = saturate(falloff);
    float exponent = lerp(1.3, 5.0, falloffAmt);
    float baseGlow = pow(edgeFade, exponent);


    // ========================================================
    // SINE WAVE LAYERS
    //
    // Each layer shifts the wave centerline in V, creating
    // visible sinusoidal undulations along the edge.
    // ========================================================

    float wave = 0.0;
    float layerAmp = waveAmplitude;

    for (int i = 0; i < 4; i++)
    {
        float fi = (float)i;
        float freq = waveFreq * (1.0 + fi * 0.7);
        float spd  = waveSpeed * (1.0 + fi * 0.3);
        float ph   = fi * 1.618;

        wave += sin(u * freq * 6.2831853 + t * spd + ph) * layerAmp;
        layerAmp *= 0.55;
    }


    // ========================================================
    // WAVE-BASED INTENSITY MODULATION
    //
    // The wave shifts where the glow is strongest along V,
    // producing visible undulations instead of a flat band.
    // ========================================================

    float waveCenter = 0.15 + wave * 0.12;
    float waveWidth  = 0.20 + abs(wave) * 0.08;

    float distFromWave = abs(v - waveCenter);
    float waveMask = 1.0 - smoothstep(0.01, waveWidth, distFromWave);


    // ========================================================
    // FLOWING BRIGHTNESS
    //
    // Slow brightness modulation along U for organic feel.
    // ========================================================

    float flow = 0.5
        + sin(u * 6.283 + t * 0.8) * 0.20
        + sin(u * 18.85 + t * 1.2 + 1.7) * 0.08;

    flow = saturate(flow);


    // ========================================================
    // NOISE DETAIL
    //
    // Adds organic texture to the wave crests.
    // ========================================================

    float detail = noise(float2(u * 8.0 + t * 0.3, v * 6.0 - t * 0.15));
    detail = lerp(0.85, 1.15, detail);


    // ========================================================
    // COMBINE
    // ========================================================

    float emission = baseGlow * 0.4
                   + waveMask * baseGlow * 0.7
                   + flow * 0.15;

    emission *= detail;
    emission *= intensity;
    emission = saturate(emission);

    float alpha = saturate(emission * opacity);

    return float4(
        color.rgb * emission,
        alpha
    );
}
