float4 color;

float4 main(float4 input : COLOR0) : SV_TARGET
{
    float v = input.g;
    float glow = pow(saturate(1.0 - v), 2.5);
    return float4(color.rgb * glow, glow);
}
