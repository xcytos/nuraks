float4 color;

float density;
float particleSize;
float amplitude;
float frequency;
float speed;
float randomness;
float intensity;
float falloff;
float opacity;
float time;

float2 uvScale;
float2 uvOffset;
float uvSwap;


// ------------------------------------------------------------
// Hash / Noise
// ------------------------------------------------------------

float hash(float2 p)
{
    return frac(
        sin(dot(p, float2(127.1, 311.7))) *
        43758.5453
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


// ------------------------------------------------------------
// Fractal noise
// Gives the particle field more organic variation.
// ------------------------------------------------------------

float fbm(float2 p)
{
    float value = 0.0;
    float amplitudeValue = 0.5;

    value += noise(p) * amplitudeValue;
    p = p * 2.03 + 17.17;
    amplitudeValue *= 0.5;

    value += noise(p) * amplitudeValue;
    p = p * 2.01 + 31.71;
    amplitudeValue *= 0.5;

    value += noise(p) * amplitudeValue;
    p = p * 2.02 + 47.13;

    return saturate(value);
}


// ------------------------------------------------------------
// Wave centerline
//
// U = along the edge
// V = away from the edge
//
// The wave moves through U and its center moves slightly in V.
// This creates the flowing/ribbon behavior instead of merely
// distorting the particle noise.
// ------------------------------------------------------------

float waveCenter(float u, float t)
{
    float n = noise(
        float2(
            u * max(density, 1.0) * 0.45,
            t * 0.18
        )
    );

    float phase = u * frequency * 6.2831853
                + t * speed;

    float wave =
        sin(phase) * 0.55 +
        sin(phase * 2.0 + 1.7) * 0.25 +
        (n - 0.5) * randomness * 0.35;

    // Keep the primary wave close to the physical edge.
    // 0.0 = edge, larger values = farther into desktop.
    float center =
        0.10 +
        wave * amplitude * 0.08;

    return saturate(center);
}


// ------------------------------------------------------------
// Main
// ------------------------------------------------------------

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    // --------------------------------------------------------
    // Normalized edge coordinates
    // --------------------------------------------------------

    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time * 0.7;


    // --------------------------------------------------------
    // Edge-distance falloff
    //
    // Keep a visible emission close to the edge and smoothly
    // disappear as V increases.
    // --------------------------------------------------------

    float falloffStrength =
        saturate(falloff);

    float edgeFalloff =
        pow(
            saturate(1.0 - v),
            lerp(1.6, 5.0, falloffStrength)
        );


    // --------------------------------------------------------
    // Wave centerline
    // --------------------------------------------------------

    float center = waveCenter(u, t);

    float waveDistance =
        abs(v - center);


    // --------------------------------------------------------
    // Particle ribbon width
    //
    // particleSize now actually controls the visible width.
    //
    // The UI value may be small, so clamp it to a useful
    // normalized range.
    // --------------------------------------------------------

    float size =
        clamp(
            particleSize,
            0.002,
            0.25
        );

    float ribbon =
        1.0 -
        smoothstep(
            size,
            size * 2.5,
            waveDistance
        );


    // --------------------------------------------------------
    // Secondary wisps
    //
    // Creates a few particles above/below the main wave so
    // the result feels organic instead of like one clean line.
    // --------------------------------------------------------

    float secondaryWave =
        center +
        sin(
            u * frequency * 12.566 +
            t * speed * 0.65
        ) *
        amplitude *
        0.035;

    float secondaryDistance =
        abs(v - secondaryWave);

    float secondaryRibbon =
        1.0 -
        smoothstep(
            size * 0.55,
            size * 1.5,
            secondaryDistance
        );


    // --------------------------------------------------------
    // Particle field
    //
    // High-frequency noise creates discrete bright particles.
    // The wave/ribbon mask determines WHERE they are allowed
    // to appear.
    // --------------------------------------------------------

    float2 particleCoord =
        float2(
            u * max(density, 1.0) * 4.0
                + t * speed * 0.35,

            v * max(density, 1.0) * 6.0
                - t * speed * 0.20
        );

    float particleNoise =
        fbm(particleCoord);


    // Sharpen the noise into distinct particles.
    float particles =
        smoothstep(
            0.56,
            0.78,
            particleNoise
        );


    // Additional smaller/high-frequency particles.
    float microNoise =
        noise(
            particleCoord * 2.7 +
            float2(19.3, 7.1)
        );

    float microParticles =
        smoothstep(
            0.68,
            0.86,
            microNoise
        );


    // --------------------------------------------------------
    // Combine particles with the wave.
    // --------------------------------------------------------

    float particleField =
        particles * ribbon +
        microParticles *
        secondaryRibbon *
        0.45;


    // --------------------------------------------------------
    // Occasional bright particle highlights.
    // --------------------------------------------------------

    float sparkleNoise =
        noise(
            particleCoord * 3.7 +
            float2(
                t * 0.4,
                -t * 0.25
            )
        );

    float sparkles =
        smoothstep(
            0.88,
            0.97,
            sparkleNoise
        );

    particleField +=
        sparkles *
        ribbon *
        0.8;


    // --------------------------------------------------------
    // Edge falloff applies to the PARTICLES themselves.
    //
    // This is important: the particle field must disappear
    // into transparency instead of filling the entire zone.
    // --------------------------------------------------------

    particleField *= edgeFalloff;


    // --------------------------------------------------------
    // Subtle base emission.
    //
    // Prevents the pattern from becoming completely disconnected
    // dots while keeping the particles dominant.
    // --------------------------------------------------------

    float baseEmission =
        edgeFalloff * 0.10;


    // --------------------------------------------------------
    // Final intensity
    // --------------------------------------------------------

    float result =
        (
            baseEmission +
            particleField * 1.35
        ) *
        intensity;


    result = saturate(result);


    // --------------------------------------------------------
    // Alpha
    // --------------------------------------------------------

    float alpha =
        saturate(
            result * opacity
        );


    return float4(
        color.rgb * result,
        alpha
    );
}