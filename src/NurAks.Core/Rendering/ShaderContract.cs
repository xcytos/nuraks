namespace NurAks.Core.Rendering;

/// <summary>
/// Locked input contract between PatternRenderer and every IPattern shader.
///
/// Every HLSL shader receives these values through the UV-encoded source image:
///
///   U (source.r) — normalized position along the edge (0..1, left-to-right or top-to-bottom)
///   V (source.g) — normalized distance from the screen edge (0 = at edge, 1 = max extent)
///
/// Every HLSL shader receives these uniform properties via PixelShaderEffect.Properties:
///
///   float4 color    — RGB + alpha from the active Color Source (manual or HCR accent)
///   float  intensity — overall brightness multiplier (0..1, from UI or preset)
///   float  falloff   — normalized falloff distance (FalloffDist / TotalExtent)
///   float  opacity   — edge opacity (0..1, from UI slider * animation OpacityFactor)
///   float  time      — accumulated elapsed seconds (for GPU-driven animation)
///
/// Additional uniforms are set per-pattern via IPattern.GetUniforms(PatternContext).
/// Common additional uniforms: density, particleSize, amplitude, frequency, speed, randomness.
///
/// The shader runs on a (edgeLength × totalExtent) pixel image. The U axis spans the
/// edge direction; the V axis spans the outward distance. The shader author should work
/// entirely in normalized (U,V) space — the renderer handles screen-to-edge mapping.
///
/// Output: float4 (RGBA premultiplied). The compositing pipeline applies blur and blend
/// after the shader returns.
/// </summary>
public static class ShaderContract
{
    /// <summary>Pixel channels in the UV-encoded source image.</summary>
    public const int ChannelU = 0; // Red
    public const int ChannelV = 1; // Green

    /// <summary>Uniform names guaranteed by PatternRenderer for every shader invocation.</summary>
    public const string UniformColor = "color";
    public const string UniformIntensity = "intensity";
    public const string UniformFalloff = "falloff";
    public const string UniformOpacity = "opacity";
    public const string UniformTime = "time";

    /// <summary>HLSL shader profile target for fxc compilation.</summary>
    public const string ShaderProfile = "ps_4_0";

    /// <summary>Entry-point function name.</summary>
    public const string ShaderEntryPoint = "main";

    /// <summary>Output semantic.</summary>
    public const string ShaderOutputSemantic = "SV_TARGET";

    /// <summary>Generates the fxc command line for a given .hlsl source and .cso output path.</summary>
    public static string BuildFxcCommand(string hlslPath, string csoPath)
    {
        return $"/T {ShaderProfile} /E {ShaderEntryPoint} /Fo \"{csoPath}\" \"{hlslPath}\"";
    }
}
