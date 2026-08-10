float4 color;
float intensity;
float falloff;
float opacity;
float time;
float2 uvScale;

float4 main(float4 pos : SV_POSITION) : SV_TARGET
{
    float u = pos.x * uvScale.x;
    float v = pos.y * uvScale.y;
    float edgeFade = saturate(1.0 - v);
    float exponent = 2.0 + falloff * 4.0;
    float glow = pow(edgeFade, exponent);
    float pulse = 1.0 + sin(time * 1.5 + u * 6.283) * 0.15;
    return float4(color.rgb * glow * intensity * pulse, glow * opacity * saturate(pulse));
}
