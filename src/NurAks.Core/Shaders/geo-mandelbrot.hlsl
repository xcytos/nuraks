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
float zoom;
float center_x;
float center_y;
float max_iter;
float palette_offset;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;
float u_quality; // Phase C: 0..1 iteration budget multiplier (AdaptiveGovernor)

float3 palette(float t)
{
    float3 a = float3(0.5, 0.5, 0.5);
    float3 b = float3(0.5, 0.5, 0.5);
    float3 c = float3(1.0, 1.0, 1.0);
    float3 d = float3(0.268, 0.492, 0.878);
    return a + b * cos(6.28318 * (c * t + d));
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;

    float t = time * 0.1 + rgbPhase;
    float autoZoom = pow(2.0, 2.0 + sin(t * 0.05) * 0.5);
    float2 c = uv * autoZoom + float2(sin(t * 0.037) * 0.5, cos(t * 0.011) * 0.5);

    float2 z = float2(0.0, 0.0);
    float2 dz = float2(0.0, 0.0);
    float2 lastZ = float2(0.0, 0.0);
    float trapDist = 1e10;

    int iterBudget = max(16, (int)(max_iter * u_quality));
    [loop]
    for (int i = 0; i < iterBudget; i++)
    {
        float dist = length(z);
        if (dist < trapDist) { trapDist = dist; lastZ = z; }

        float2 tmp = float2(z.x * z.x - z.y * z.y + c.x, 2.0 * z.x * z.y + c.y);
        dz = 2.0 * z * dz;
        z = tmp;

        if (dot(z, z) > 256.0)
        {
            float log_z = log(dot(z, z)) * 0.5;
            float nu = log(log_z / log(256.0)) / log(2.0);
            float iter = i + 1.0 - nu;

            float3 col = palette(iter / max_iter + palette_offset + atan2(lastZ.y, lastZ.x) * 0.1);
            col *= 1.0 + 0.5 * trapDist;

            float glow = length(col);
            float emission = saturate(glow * intensity);
            float alpha = saturate(glow * opacity * 0.3);

            col = lerp(col, col * col * 0.8, 0.3);
            return float4(col * color.rgb * emission, alpha);
        }
    }
    return float4(0, 0, 0, 0);
}
