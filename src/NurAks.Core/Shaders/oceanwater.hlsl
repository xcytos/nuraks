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


// Fractal Brownian motion, 2 octaves (open-ocean swell detail).
float fbm(float2 p)
{
    float value = 0.0;
    float amp = 0.5;
    float2 shift = float2(37.4, 91.7);

    [unroll]
    for (int i = 0; i < 2; i++)
    {
        value += amp * noise(p);
        p = p * 2.1 + shift;
        amp *= 0.5;
    }
    return value;
}


// ============================================================
// Wave Profile
//
// The wave's ACTUAL SHAPE: a travelling crest line along U that
// undulates in V. v - waveY < 0 is the water mass (toward the
// screen edge), v - waveY ~ 0 is the rolling crest.
// ============================================================

float waveY(float u, float t)
{
    float y = 0.48;
    y += sin(u * frequency * 2.2 + t * 1.3) * 0.16 * amplitude;
    y += sin(u * frequency * 4.5 + 1.3 - t * 1.7) * 0.085 * amplitude;
    y += sin(u * frequency * 9.0 + 3.7 + t * 0.9) * 0.035 * amplitude;
    return y;
}


float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = (pos.xy + uvOffset) * uvScale;
    float u = saturate(uvSwap > 0.5 ? uv.y : uv.x);
    float v = saturate(uvSwap > 0.5 ? uv.x : uv.y);

    float t = time * speed;

    // Undulating crest line - the wave's silhouette.
    float crestY = waveY(u, t);

    // Signed distance from the crest. Negative = inside the water
    // mass (between the screen edge and the crest), positive = air.
    float waveDist = v - crestY;

    // Water body fills from the screen edge up to the crest line.
    float water = 1.0 - smoothstep(-0.02, 0.04, waveDist);

    // White foam hugging the crest; brighter at the leading curl.
    float curl = 0.5 + 0.5 * sin(u * frequency * 6.0 + t * 1.1);
    float foam = exp(-pow(waveDist * 16.0, 2.0));
    foam *= 0.25 + 0.75 * curl;

    // Fine spray/glitter on the foam and wet face.
    float sprayY = noise(float2(u * density * 2.5 + t * 0.6, v * 8.0 - t * 0.4));
    float spray = pow(max(sprayY, 0.0), 8.0) * water * (0.18 + 0.5 * curl);

    // Caustic shimmer inside the water mass near the surface.
    float2 cp = float2(u * density * 1.6 + t * 0.12, v * 4.0 - t * 0.1);
    float cx = 0.5 + 0.5 * sin(cp.x * 3.0 + 1.3 * sin(cp.y * 2.0 + t * 0.2));
    float cy = 0.5 + 0.5 * sin(cp.y * 3.0 + 1.3 * sin(cp.x * 2.0 - t * 0.25));
    float caustic = pow(cx * cy, 6.0);
    caustic *= water * smoothstep(0.0, 0.5, 1.0 - waveDist) * 0.5;

    // ========================================================
    // COMBINE
    //
    // The wave shape is a water plane with a bright crest edge.
    // Keep alpha light - translucency, not a solid fill.
    // ========================================================

    float glow = water * 0.85 + foam * 1.4 + spray * 1.3 + caustic * 1.4;
    glow *= 1.0;

    float3 bodyColor = color.rgb;

    // Keep the chosen hue dominant; white is only a thin accent on
    // caustic lines and foam crests, so the pattern reads in color.
    float3 waterColor = lerp(bodyColor, float3(1.0, 1.0, 1.0), 0.10);
    float3 causticColor = lerp(bodyColor, float3(1.0, 1.0, 1.0), 0.30);
    float3 foamColor = lerp(bodyColor, float3(1.0, 1.0, 1.0), 0.55);

    float3 rgb = lerp(bodyColor, waterColor, water);
    rgb = lerp(rgb, causticColor, saturate(caustic * 0.9));
    rgb = lerp(rgb, foamColor, saturate(foam * 0.9 + spray * 0.8));

    // Fade so the pattern reaches alpha 0 at the inner zone
    // boundary - never a hard-edged box. Falloff strengthens the
    // exponent so a wider falloff pulls the fade inward.
    float boundaryFade = pow(saturate(1.0 - v), 0.7 + saturate(falloff) * 1.5);

    float emission = saturate(glow * intensity * boundaryFade);
    float alpha = saturate(glow * opacity * boundaryFade);

    // Luminance floor so the water body never falls into near-black.
    emission = max(emission, water * 0.5 * intensity * boundaryFade);

    return float4(
        rgb * emission,
        alpha
    );
}