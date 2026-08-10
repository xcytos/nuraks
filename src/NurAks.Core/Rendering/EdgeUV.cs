namespace NurAks.Core.Rendering;

/// <summary>
/// Normalized edge-local coordinates.
/// U = position along the edge (0..1).
/// V = distance away from the edge (0 = at screen edge, 1 = max extent).
/// </summary>
public struct EdgeUV
{
    public float U;
    public float V;
}
