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
float tile_scale;
float rotation_pattern;
float rotation_speed;
float curve_thickness;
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

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv /= tile_scale;

    float t = time * rotation_speed + rgbPhase;
    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;

    float rotation = hash(id + 10.0) * 6.28318;
    if (rotation_pattern < 1.0) rotation += hash(id.x + id.y * 7.0) * t;
    else if (rotation_pattern < 2.0) rotation += t;
    else rotation += (id.x + id.y) * t * 0.5;

    float s = sin(rotation);
    float c = cos(rotation);
    f = float2(c * f.x - s * f.y, s * f.x + c * f.y);

    float d1 = length(f - float2(-0.5, -0.5)) - 0.5 + curve_thickness;
    float d2 = length(f - float2(0.5, 0.5)) - 0.5 + curve_thickness;
    float arc = min(d1, d2);

    float colT = hash(id + t * 0.1) + t * 0.02;
    float3 col = palette(colT);
    col = lerp(float3(1, 1, 1), col, 0.7);

    float glow = 1.0 - saturate(arc / curve_thickness);
    glow = pow(glow, 3.0);

    float grid = 1.0 - max(abs(f.x), abs(f.y));
    grid = smoothstep(0.0, 0.02, grid);

    float emission = (glow * 0.8 + grid * 0.1) * intensity;
    float alpha = saturate(glow * opacity * 0.4);

    float3 rgb = color.rgb * col;
    rgb = lerp(rgb, rgb * rgb, 0.3);

    return float4(rgb * saturate(emission), alpha);
}
