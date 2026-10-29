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
float tile_size;
float shape_type;
float rotation_speed;
float morph_speed;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;

float sdCircle(float2 p, float r) { return length(p) - r; }
float sdBox(float2 p, float2 b) { return length(max(abs(p) - b, 0)); }
float sdHexagon(float2 p, float r)
{
    float2 k = float2(-0.866, 0.5);
    float3 d = abs(float3(p, 0)) * float3(k.x, k.y, 1.0);
    d.xy += r;
    return length(max(d.xy + d.zz, d.yx)) - r;
}
float sdOctagon(float2 p, float r)
{
    float2 k = tan(float2(0.19635, 0.7854)) * r;
    float2 d = abs(p) - float2(min(k.x, k.y), max(k.x, k.y));
    return length(max(d, 0)) + min(max(d.x, d.y), 0);
}
float sdStar(float2 p, float r1, float r2, float n)
{
    float an = 3.141593 / n;
    float en = 6.283185 / n;
    float2 p1 = (float2)(length(p), atan2(p.y, p.x) - en);
    return length(p) - r1 - r2 * cos(frac(p1.y / 6.28318 * n) * en - en / 2.0);
}

float opSmoothUnion(float d1, float d2, float k)
{
    float h = clamp(0.5 + 0.5*(d2-d1)/k, 0, 1);
    return lerp(d2, d1, h) - k*h*(1-h);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv /= tile_size;

    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;
    float t = time * rotation_speed + rgbPhase;

    float rotation = t + id.x * 0.3 + id.y * 0.7;
    float s = sin(rotation);
    float c = cos(rotation);
    f = float2(c * f.x - s * f.y, s * f.x + c * f.y);

    float morphT = frac(t * morph_speed * 0.3 + id.x * 0.3 + id.y * 0.7);
    float d;

    if (shape_type < 1.0) d = sdCircle(f, 0.45);
    else if (shape_type < 2.0) d = sdBox(f, float2(0.35, 0.35));
    else if (shape_type < 3.0) d = sdHexagon(f, 0.4);
    else if (shape_type < 4.0) d = sdOctagon(f, 0.45);
    else d = sdStar(f, 0.3, 0.45, 5);

    float glow = 1.0 - saturate(d * 8.0);
    glow = pow(glow, 2.0 + saturate(abs(sin(t + id.x + id.y))) * 3.0);

    float emission = glow * intensity;
    float alpha = saturate(glow * opacity);

    float3 rgb = color.rgb;
    rgb = lerp(rgb, rgb * rgb, 0.3);

    return float4(rgb * saturate(emission), alpha);
}
