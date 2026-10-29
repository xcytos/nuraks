using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Numerics;

namespace NurAks.Wallpaper;

/// <summary>
/// Voronoi Diagram Flow — animated Voronoi cells with cellular flow,
/// distance-based coloring, and organic movement.
///
/// Evidence: All shaders use SV_POSITION generative pattern (sinewave.hlsl:53)
/// </summary>
public sealed class VoronoiPattern : IWallpaperPattern
{
    public string Name => "Voronoi Flow";
    public string Description => "Animated Voronoi diagram with cellular flow and organic movement";
    public WallpaperPatternCategory Category => WallpaperPatternCategory.Geometric;
    public bool SupportsRgbSync => true;

    private int _screenWidth;
    private int _screenHeight;

    public void SetScreenSize(int width, int height)
    {
        _screenWidth = width;
        _screenHeight = height;
    }

    public string ShaderSource => @"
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
    float2 f = frac(uv);

    float3 col = float3(0, 0, 0);
    float minDist = 1e10;
    float2 minPoint = float2(0, 0);
    float minId = 0;

    // 3x3 neighbor search for closest cell point
    for (int y = -1; y <= 1; y++)
    {
        for (int x = -1; x <= 1; x++)
        {
            float2 neighbor = id + float2(x, y);
            float2 point = neighbor + hash2(neighbor + t * 0.1);

            // Animate cell points with flow
            float2 flow = float2(
                sin(t * 0.3 + point.x * 1.3 + point.y * 0.7),
                cos(t * 0.4 + point.x * 0.7 + point.y * 1.1)
            ) * flow_strength;
            point += flow;

            float2 diff = neighbor + point - uv;
            float dist = length(diff);

            if (dist < minDist)
            {
                minDist = dist;
                minPoint = point;
                minId = hash(neighbor + 0.1) * 100.0;
            }
        }
    }

    // Edge detection
    float2 d = float2(dFdx(minDist), dFdy(minDist));
    float edge = length(d);
    float edgeMask = smoothstep(0.0, 0.02, edge);
    edgeMask = pow(edgeMask, 1.0 / max(edge_width, 0.01));

    // Voronoi cell coloring
    float3 cellColor = palette(hash(id + t * 0.05));

    // Flow lines emanating from cell center
    float2 toCenter = normalize(minPoint);
    float flowAngle = atan2(toCenter.y, toCenter.x);
    float flowLines = 0.5 + 0.5 * sin(flowAngle * 8.0 + t * 3.0);
    flowLines = pow(flowLines, 4.0);

    // Combine
    float cell = 1.0 - minDist;
    float emission = (cell * 0.6 + flowLines * 0.3 + edgeMask * 0.2) * intensity;
    float alpha = saturate(emission * opacity * 0.5);

    float3 rgb = color.rgb * cellColor;
    rgb = lerp(rgb, rgb * rgb, 0.2);

    return float4(rgb * saturate(emission), alpha);
}
";

    public string? CompiledShaderResource => "NurAks.Core.Shaders.geo-voronoi.cso";

    public WallpaperPatternContext BuildContext(WallpaperConfig config, float timeSec, int screenWidth, int screenHeight)
    {
        return new WallpaperPatternContext
        {
            Time = timeSec,
            ScreenWidth = screenWidth,
            ScreenHeight = screenHeight,
            DeltaTime = 1f / config.TargetFps,
            MasterOpacity = config.Opacity / 100f,
            MasterIntensity = config.Intensity / 100f,
            Resolution = new Vector2(screenWidth, screenHeight),
            AspectRatio = screenWidth / (float)screenHeight,
            RgbMode = (float)config.RgbMode,
            RgbPhase = timeSec * config.RgbPhaseSpeed,
            RgbColor = config.HardwareAccent ?? new Vector3(1, 1, 1)
        };
    }

    public IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx)
    {
        return new Dictionary<string, float>
        {
            ["cell_density"] = 6.0f,
            ["animation_speed"] = 0.5f,
            ["edge_width"] = 4.0f,
            ["flow_strength"] = 0.15f
        };
    }

    public WallpaperUniformSet GetUniformParams()
    {
        return new WallpaperUniformSet
        {
            Uniforms = new Dictionary<string, float>
            {
                ["cell_density"] = 6.0f,
                ["animation_speed"] = 0.5f,
                ["edge_width"] = 4.0f,
                ["flow_strength"] = 0.15f
            },
            Params = new List<WallpaperUniformParam>
            {
                new() { Key = "cell_density", Label = "Cell Density", MinValue = 1, MaxValue = 20, DefaultValue = 6, IsInteger = true },
                new() { Key = "animation_speed", Label = "Animation Speed", MinValue = 0f, MaxValue = 2f, DefaultValue = 0.5f },
                new() { Key = "edge_width", Label = "Edge Width", MinValue = 0.1f, MaxValue = 10f, DefaultValue = 4f },
                new() { Key = "flow_strength", Label = "Flow Strength", MinValue = 0f, MaxValue = 0.5f, DefaultValue = 0.15f }
            }
        };
    }
}
