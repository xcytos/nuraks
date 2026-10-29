float4 color;
float intensity;
float opacity;
float time;
float2 resolution;
float aspectRatio;
float2 mouse;
float rgbMode;
float rgbPhase;
float3 rgbColor;
float ring_density;
float ring_width;
float rotation_speed;
float glow_factor;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

float3 palette(float t)
{
    float3 a = float3(0.5, 0.5, 0.5);
    float3 b = float3(0.5, 0.5, 0.5);
    float3 c = float3(1.0, 1.0, 1.0);
    float3 d = float3(0.268, 0.492, 0.878);
    return a + b * cos(6.28318 * (c * t + d));
}

// Hexagonal distance from center (0 at center, integers at hex boundaries)
float hexDist(float2 p)
{
    float2 q = abs(p);
    return max(q.x, dot(q, float2(0.5, 0.8660254)));
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv *= ring_density;

    float t = time * 0.5;

    // Rotation with RGB phase
    float rot = t * rotation_speed + rgbPhase * 0.1;
    float s = sin(rot);
    float c = cos(rot);
    float2x2 R = float2x2(c, -s, s, c);
    uv = mul(R, uv);

    // Hexagonal distance from center
    float dist = hexDist(uv);
    float ringIdx = floor(dist);
    float ringPos = frac(dist);

    // Outline at hex boundaries (ringPos near 0 or 1)
    float d = min(ringPos, 1.0 - ringPos);
    float outline = 1.0 - smoothstep(0.0, ring_width, d);
    outline = pow(max(0.0, outline), 1.0 + glow_factor * 2.0);

    // RGB color: dynamic cycling based on ring index and phase
    float3 rgb;
    if (rgbMode > 0.5)
    {
        // Dynamic RGB cycling using rgbPhase
        float hue = rgbPhase * 0.15 + ringIdx * 0.333;
        rgb = palette(hue);
    }
    else
    {
        // Static: rainbow per ring
        float hue = ringIdx * 0.333;
        rgb = palette(hue);
    }

    // Apply base color and intensity
    rgb = color.rgb * rgb;
    rgb = lerp(rgb, rgb * rgb, 0.2);

    float emission = outline * intensity;
    float alpha = saturate(outline * opacity * 0.5);

    return float4(rgb * saturate(emission), alpha);
}
