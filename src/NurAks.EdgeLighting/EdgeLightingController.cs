using NurAks.Common.Enums;
using NurAks.Common.Models;
using NurAks.Core.Rendering;

namespace NurAks.EdgeLighting;

/// <summary>
/// Controls edge lighting based on configuration.
/// </summary>
public class EdgeLightingController : IDisposable
{
    private readonly EdgeLightingState _state;
    private bool _disposed;

    public EdgeLightingState State => _state;

    public EdgeLightingController()
    {
        _state = new EdgeLightingState();
    }

    /// <summary>Update state from configuration.</summary>
    public void UpdateConfig(EdgeLightingConfig config)
    {
        _state.HcrEnabled = config.HcrEnabled;
        _state.Gradients = (config.Gradients ?? new List<GradientConfig>())
            .Select(g => g.Clone())
            .ToList();
        UpdateEdge("Top", config.Top);
        UpdateEdge("Bottom", config.Bottom);
        UpdateEdge("Left", config.Left);
        UpdateEdge("Right", config.Right);
    }

    /// <summary>Apply the latest hardware theme, or clear it (null) to fall back to manual colors.</summary>
    public void ApplyHardwareTheme(HardwareThemeData? theme)
    {
        _state.HardwareTheme = theme;
    }

    private void UpdateEdge(string edgeId, EdgeConfig edge)
    {
        if (!_state.Edges.TryGetValue(edgeId, out var state))
        {
            state = new EdgeConfigState { EdgeId = edgeId };
            _state.Edges[edgeId] = state;
        }

        state.IsEnabled = edge.IsEnabled;
        state.Style = edge.Style;
        state.Red = edge.Red;
        state.Green = edge.Green;
        state.Blue = edge.Blue;
        state.GradientId = edge.GradientId;
        state.Thickness = edge.Thickness;
        state.Opacity = edge.Opacity;
        state.Falloff = edge.Falloff;
        state.Softness = edge.Softness;
        state.BlurRadius = edge.BlurRadius;
        state.BlendMode = edge.BlendMode;
        state.Animation = edge.Animation;
        state.AnimationSpeed = edge.AnimationSpeed;
        state.AnimationIntensity = edge.AnimationIntensity;
        state.Offset = edge.Offset;
    }

    /// <summary>Set specific edge properties.</summary>
    public void SetEdgeEnabled(string edgeId, bool enabled)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.IsEnabled = enabled;
    }

    public void SetEdgeStyle(string edgeId, EdgeStyle style)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.Style = style;
    }

    public void SetEdgeColor(string edgeId, byte r, byte g, byte b)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
        {
            edge.Red = r;
            edge.Green = g;
            edge.Blue = b;
        }
    }

    public void SetEdgeThickness(string edgeId, int thickness)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.Thickness = Math.Clamp(thickness, 1, 100);
    }

    public void SetEdgeOpacity(string edgeId, int opacity)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.Opacity = Math.Clamp(opacity, 0, 100);
    }

    public void SetEdgeAnimation(string edgeId, AnimationType animation)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.Animation = animation;
    }

    // Reserved for future per-frame animation state ticking.
    public void Update(float elapsedMs) { }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _disposed = true;
        }
    }

    ~EdgeLightingController()
    {
        Dispose(false);
    }
}
