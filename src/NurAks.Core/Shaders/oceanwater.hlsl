float4 color;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;
float2 uvOffset;
float uvSwap;

float density;
float amplitude;
float frequency;
float speed;
float randomness;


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

    return lerp(
        lerp(a, b, f.x),
        lerp(c, d, f.x),
        f.y
    );
}


// Gerstner-style wave crest, 0..1 (1 at the crest).
float waveCrest(float x, float phase)
{
    return exp(sin(x + phase) - 1.0);
}


// ============================================================
// Main
//
// U = along the edge
// V = distance from the edge
//
// Ocean-water edge:
//   1. travelling wave crests (foam bands) that move along U
//      and undulate in V
//   2. the crest structure dominates; deep body is a soft
//      background so the pattern never reads as a static glow
//   3. fine caustic shimmer on top
//   4. two-tone color: body takes the source color, foam
//      brightens toward white
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time * speed;


    // ========================================================
    // TRAVELLING WAVE FIELD
    //
    // Three octaves moving along U. The result drives both the
    // foam bands (V undulation) and the brightness so the
    // structure itself moves, not just the brightness.
    // ========================================================

    float w1 = waveCrest(u * frequency * 3.0, -t * 1.0);
    float w2 = waveCrest(u * frequency * 5.0 + 1.7, -t * 1.4);
    float w3 = waveCrest(u * frequency * 8.0 + 4.1, -t * 0.9);

    float waves = (w1 * 0.5 + w2 * 0.3 + w3 * 0.2) * amplitude;

    // Normalized undulation: where the foam band sits in V.
    float bandV = 0.35 + 0.45 * (0.5 + 0.5 * sin(u * frequency * 3.0 - t * 1.0));


    // ========================================================
    // FOAM BANDS
    //
    // Bright travelling strips that follow the wave. The band
    // position in V oscillates, so it visibly rolls outward and
    // inward rather than sitting as a static gradient.
    // ========================================================

    float band =
        exp(-pow((v - bandV) * 7.0, 2.0));

    float band2 =
        exp(-pow((v - frac(bandV + 0.6)) * 9.0, 2.0)) * 0.6;

    float foam =
        band * (0.6 + 0.4 * waves) +
        band2 * (0.4 + 0.3 * waves);


    // ========================================================
    // DEEP WATER BODY (soft background, not the main visual)
    // ========================================================

    float exponent = lerp(1.4, 3.0, saturate(falloff));
    float edge = saturate(1.0 - v);
    float deep = pow(edge, exponent) * 0.35;


    // ========================================================
    // CAUSTIC SHIMMER
    // ========================================================

    float shimmer =
        noise(
            float2(
                u * density * 4.0 + t * 0.6,
                v * 8.0 - t * 0.4
            )
        );

    shimmer = pow(shimmer, 2.0) * 0.5;


    // ========================================================
    // COMBINE — structure dominates
    // ========================================================

    float glow =
        foam * 1.5 +
        deep +
        shimmer;

    glow *= 1.0 + waves * 0.6;


    // ========================================================
    // COLOR
    //
    // Two-tone: the body takes the source color, the foam
    // brightens toward white for a wet break look.
    // ========================================================

    float3 bodyColor = color.rgb;

    float3 foamColor =
        lerp(
            bodyColor,
            float3(1.0, 1.0, 1.0),
            0.7
        );

    float3 rgb =
        lerp(
            bodyColor,
            foamColor,
            saturate(foam * 1.4)
        );


    // ========================================================
    // EMISSION / ALPHA
    // ========================================================

    float emission =
        saturate(glow * intensity);

    float alpha =
        saturate(glow * opacity);


    return float4(
        rgb * emission,
        alpha
    );
}
