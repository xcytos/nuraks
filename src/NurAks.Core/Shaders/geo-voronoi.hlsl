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
float cell_density;
float animation_speed;
float edge_width;
float flow_strength;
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

float2 hash2(float2 p)
{
    return frac(sin(float2(dot(p, float2(127.1, 311.7)), dot(p, float2(17.13, 7.71)))) * 43758.5453123);
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    uv -= 0.5;
    uv.x *= aspectRatio;
    uv *= cell_density;

    float t = time * animation_speed;

    float2 id = floor(uv);
    float2 f = frac(uv) - 0.5;

    float minDist = 1e10;
    float2 minPt = float2(0, 0);

    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbor = id + float2(x, y);
            float2 cellPt = neighbor + hash2(neighbor + t * 0.1);
            cellPt += float2(sin(t * 0.3 + cellPt.x), cos(t * 0.4 + cellPt.y)) * flow_strength;

            float2 diff = neighbor + cellPt - uv;
            float dist = length(diff);

            if (dist < minDist)
            {
                minDist = dist;
                minPt = cellPt;
            }
        }
    }

    // Manual derivative approximation (ps_4_0 lacks dFdx/dFdy)
    float2 dU = float2(
        length(minPt - (uv + float2(1.0/resolution.x, 0))) - length(minPt - uv),
        length(minPt - (uv + float2(0, 1.0/resolution.y))) - length(minPt - uv)
    );
    float edge = length(dU);
    float edgeMask = pow(smoothstep(0.0, 0.02, edge), 1.0 / max(edge_width, 0.01));

    float3 cellColor = palette(hash(id + t * 0.05));

    float2 toCenter = normalize(minPt + 0.01);
    float flowAngle = atan2(toCenter.y, toCenter.x);
    float flowLines = 0.5 + 0.5 * sin(flowAngle * 8.0 + t * 3.0);
    flowLines = pow(flowLines, 4.0);

    float cell = 1.0 - minDist;
    float emission = (cell * 0.6 + flowLines * 0.3 + edgeMask * 0.2) * intensity;
    float alpha = saturate(emission * opacity * 0.5);

    float3 rgb = color.rgb * cellColor;
    rgb = lerp(rgb, rgb * rgb, 0.2);

    return float4(rgb * saturate(emission), alpha);
}
