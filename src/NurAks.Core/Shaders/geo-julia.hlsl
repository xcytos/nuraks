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
float julia_c_re;
float julia_c_im;
float c_morph_speed;
float color_spectrum;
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
    uv *= 1.5;

    float t = time * c_morph_speed;

    float c_re = julia_c_re + 0.3889 * sin(t * 0.1);
    float c_im = julia_c_im + 0.192 * cos(t * 0.1);
    float pulse = 0.5 + 0.5 * sin(t * 0.7);
    float2 c = float2(c_re + pulse * 0.1, c_im + pulse * 0.05);

    float2 z = uv;
    float2 lastZ = z;
    float iter = 0.0;

    int iterBudget = max(16, (int)(128 * u_quality));
    [loop]
    for (int i = 0; i < iterBudget; i++)
    {
        float2 z2 = float2(z.x*z.x - z.y*z.y + c.x, 2.0*z.x*z.y + c.y);
        lastZ = z;
        z = z2;

        if (dot(z, z) > 256.0)
        {
            iter = (float)i;
            break;
        }
    }

    float log_z = log(max(dot(lastZ, lastZ), 1.0)) * 0.5;
    float nu = log(log_z / log(256.0)) / log(2.0);
    float smoothIter = iter + 1.0 - nu;
    float normIter = smoothIter / 128.0;

    float3 rgb = palette(normIter * color_spectrum + t * 0.01);

    float2 toCenter = normalize(lastZ + 0.01);
    float flowAngle = atan2(toCenter.y, toCenter.x);
    float fieldLine = frac(flowAngle * 8.0 + t * 3.0);
    fieldLine = (smoothstep(0.45, 0.55, fieldLine) * 2.0 - 1.0);
    rgb *= 1.0 + 0.3 * fieldLine;

    float glow = saturate(1.0 - normIter);
    glow = pow(glow, 1.5);

    float emission = glow * intensity * (0.5 + 0.5 * pulse);
    float alpha = saturate(glow * opacity * 0.4);

    return float4(rgb * color.rgb * emission, alpha);
}
