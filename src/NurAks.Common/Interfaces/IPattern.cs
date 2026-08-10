namespace NurAks.Common.Interfaces;

/// <summary>
/// A procedural edge-lighting pattern. Provides an HLSL shader source
/// and per-frame uniform values. The rendering backend is responsible
/// for compiling the shader and drawing the output.
/// </summary>
public interface IPattern
{
    string Name { get; }
    string ShaderSource { get; }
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
