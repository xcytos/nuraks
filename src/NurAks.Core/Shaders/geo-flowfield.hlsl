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
float field_density;
float particle_count;
float advection_speed;
float curl_strength;
float vortex_count;
float2 uvScale;
float2 uvOffset;
float uvSwap;
float falloff;
float u_quality; // Phase C: 0..1 integration-step budget multiplier (AdaptiveGovernor)

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453123); }

float noise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(hash(i), hash(i+float2(1,0)), f.x),
                lerp(hash(i+float2(0,1)), hash(i+float2(0,1)+float2(1,0)), f.x), f.y);
}

float2 curlNoise(float2 p, float t)
{
    float eps = 0.1;
    float dx = noise(p + float2(eps, 0.0) + float2(t * 0.05, 0.0)) - noise(p - float2(eps, 0.0) + float2(t * 0.05, 0.0));
    float dy = noise(p + float2(0.0, eps) + float2(0.0, t * 0.05)) - noise(p - float2(0.0, eps) + float2(0.0, t * 0.05));
    float2 curl = float2(dy, -dx);
    float len = length(curl);
    return len < 1e-4 ? float2(0.0, 0.0) : curl / len;
}

float2 vortexCenter(int index, float t)
{
    float phase = float(index) * 6.28318 / vortex_count;
    float r = 0.3 + 0.2 * hash(float2(index, 1.0));
    return float2(0.5 + r * cos(phase + t * 0.15), 0.5 + r * sin(phase + t * 0.15));
}

float2 vortexField(float2 p, float t)
{
    float2 acc = float2(0.0, 0.0);
    for (int i = 0; i < (int)vortex_count; i++)
    {
        float2 center = vortexCenter(i, t);
        float2 delta = p - center;
        float dist = length(delta);
        float2 tangent = float2(-delta.y, delta.x) / max(dist, 0.001);
        acc += tangent * exp(-dist * dist * 26.0);
    }
    return acc;
}

float2 flowField(float2 p, float t)
{
    float2 curl = curlNoise(p * field_density, t) * curl_strength;
    float2 vortex = vortexField(p, t) * 0.4;
    return (curl + vortex) * advection_speed;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float2 uv = pos.xy / resolution;
    float2 p = uv;
    p.x *= aspectRatio;
    float t = time;

    float2 cur = p * field_density;
    float particleDensity = 0.0;

    int steps = max(4, (int)(16 * u_quality));
    for (int i = 0; i < steps; i++)
    {
        float2 flow = flowField(cur, t);
        cur += flow * 0.02;
        float n = noise(cur + float2(t * 0.05, 0.0));
        float age = 1.0 - (float)i / (float)steps;
        particleDensity += n * age * 0.3;
    }

    float eps = 0.05;
    float2 vR = flowField(p * field_density + float2(eps, 0), t);
    float2 vL = flowField(p * field_density - float2(eps, 0), t);
    float2 vU = flowField(p * field_density + float2(0, eps), t);
    float2 vD = flowField(p * field_density - float2(0, eps), t);
    float vorticity = saturate(abs((vR.y - vL.y) / (2*eps) - (vU.x - vD.x) / (2*eps)) * 0.3);

    float2 flowDir = normalize(flowField(p * field_density, t) + float2(0.01, 0.01));
    float hue = atan2(flowDir.y, flowDir.x) / 6.28318 + 0.5;
    float3 rgb = float3(sin(hue * 6.28318), sin(hue * 6.28318 - 2.094), sin(hue * 6.28318 - 4.18879)) * 0.5 + 0.5;

    float emission = (particleDensity * 0.3 + vorticity * 0.5) * intensity;
    float alpha = saturate(emission * opacity * 0.4);

    rgb = lerp(rgb, color.rgb, 0.3);
    rgb = lerp(rgb, rgb * rgb, 0.2);

    return float4(rgb * saturate(emission), alpha);
}
