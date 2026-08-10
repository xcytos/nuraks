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

float hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

float waveField(float u, float t)
{
    float n = hash(float2(floor(u * 10.0), floor(t * 3.0)));
    float w = sin(u * frequency * 6.283 + t * speed + n * randomness) * amplitude;
    w += sin(u * frequency * 12.566 + t * speed * 1.7 + n * 2.0) * amplitude * 0.35 * randomness;
    return w;
}

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float u = pos.x * uvScale.x;
    float v = pos.y * uvScale.y;
    float wave = waveField(u, time) * 0.5 + 0.25;
    float distV = (v - wave) / max(particleSize, 0.001);
    float glow = exp(-distV * distV);
    float vFalloff = pow(saturate(1.0 - v), 2.0 + falloff * 4.0);
    float result = glow * intensity * vFalloff;
    return float4(color.rgb * result, result * opacity * glow);
}

