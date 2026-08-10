namespace NurAks.Common.Interfaces;

/// <summary>
/// A procedural edge-lighting pattern. Provides optional HLSL shader source
/// and pre-compiled bytecode. When compiled bytecode is available, the
/// renderer uses PixelShaderEffect; otherwise, it falls back to gradient rendering.
/// </summary>
public interface IPattern
{
    string Name { get; }

    /// <summary>HLSL source text (for reference/documentation).</summary>
    string ShaderSource { get; }

    /// <summary>
    /// Embedded-resource name of the pre-compiled .cso file, or null if no compiled shader exists.
    /// Example: "NurAks.Core.Shaders.emission.cso"
    /// </summary>
    string? CompiledShaderResource { get; }

    /// <summary>Per-frame uniform values passed into the shader or gradient renderer.</summary>
    IReadOnlyDictionary<string, float> GetUniforms(PatternContext ctx);
}

/// <summary>
/// Per-frame values passed to a pattern's GetUniforms and into the shader.
/// </summary>
public readonly struct PatternContext
{
    public float Time { get; init; }
    public byte R { get; init; }
    public byte G { get; init; }
    public byte B { get; init; }
    public float Opacity { get; init; }
    public float Intensity { get; init; }
    public float Thickness { get; init; }
    public float FalloffDist { get; init; }
    public float TotalExtent { get; init; }
}
