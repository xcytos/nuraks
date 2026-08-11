float4 color;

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

    return lerp(
        lerp(a, b, f.x),
        lerp(c, d, f.x),
        f.y
    );
}


// ============================================================
// Main
//
// U = along the edge
// V = distance from the edge
//
// The shader creates:
//   1. soft outer atmospheric halo
//   2. broad emission field
//   3. concentrated inner glow
//   4. bright edge core
//   5. subtle flowing variation
// ============================================================

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time;


    // ========================================================
    // FALLoff
    //
    // Higher falloff = tighter emission.
    // Keep a useful minimum so falloff=0 still produces
    // an actual ambient field rather than a hard line.
    // ========================================================

    float falloffAmount = saturate(falloff);

    float exponent =
        lerp(
            1.35,
            5.5,
            falloffAmount
        );

    float edge = saturate(1.0 - v);


    // ========================================================
    // OUTER ATMOSPHERIC HALO
    //
    // Very soft low-frequency light.
    // ========================================================

    float outerHalo =
        pow(edge, exponent * 0.45);


    // ========================================================
    // MAIN LIGHT FIELD
    //
    // This is the primary emission body.
    // ========================================================

    float body =
        pow(edge, exponent);


    // ========================================================
    // INNER GLOW
    //
    // Concentrated toward the physical edge.
    // ========================================================

    float inner =
        pow(
            edge,
            exponent * 1.8
        );


    // ========================================================
    // EDGE CORE
    //
    // Gives the physical screen boundary a bright source.
    // ========================================================

    float core =
        pow(
            edge,
            exponent * 3.5
        );


    // ========================================================
    // FLOWING LIGHT VARIATION
    //
    // The light should not be perfectly uniform along U.
    // Multiple frequencies create a subtle organic movement.
    // ========================================================

    float wave1 =
        sin(
            u * 6.2831853 +
            t * 0.9
        );

    float wave2 =
        sin(
            u * 18.849556 +
            t * 1.35 +
            1.7
        );

    float wave3 =
        sin(
            u * 43.9823 -
            t * 1.8 +
            2.4
        );


    // Normalize the combined wave to approximately 0..1.

    float flowing =
        0.5 +
        wave1 * 0.18 +
        wave2 * 0.08 +
        wave3 * 0.035;


    flowing = saturate(flowing);


    // ========================================================
    // LOW-FREQUENCY ATMOSPHERIC VARIATION
    //
    // Prevents the edge from looking mathematically flat.
    // ========================================================

    float atmospheric =
        noise(
            float2(
                u * 7.0 + t * 0.12,
                t * 0.08
            )
        );

    atmospheric =
        lerp(
            0.88,
            1.12,
            atmospheric
        );


    // ========================================================
    // DISTANCE-DEPENDENT VARIATION
    //
    // Variation is strongest around the emission body and
    // decreases toward complete transparency.
    // ========================================================

    float fieldVariation =
        lerp(
            0.92,
            1.08,
            flowing
        );

    fieldVariation *= atmospheric;


    // ========================================================
    // COMBINE EMISSION LAYERS
    //
    // Outer halo is intentionally subtle.
    // Body carries most of the visual mass.
    // Inner/core create the luminous source.
    // ========================================================

    float glow =
        outerHalo * 0.18 +
        body      * 0.62 +
        inner     * 0.42 +
        core      * 0.32;


    // Apply subtle spatial variation.

    glow *= fieldVariation;


    // ========================================================
    // MOVING PULSE
    //
    // Very subtle. The objective is breathing light, not
    // an obvious blinking effect.
    // ========================================================

    float pulse =
        1.0 +
        sin(
            t * 1.15 +
            u * 9.0
        ) * 0.055;


    glow *= pulse;


    // ========================================================
    // COLOR / INTENSITY
    // ========================================================

    float emission =
        glow * intensity;


    emission =
        saturate(emission);


    // ========================================================
    // ALPHA
    //
    // Alpha follows the actual emission field so the light
    // naturally disappears into the desktop.
    // ========================================================

    float alpha =
        saturate(
            glow * opacity
        );


    // ========================================================
    // OUTPUT
    // ========================================================

    return float4(
        color.rgb * emission,
        alpha
    );
}