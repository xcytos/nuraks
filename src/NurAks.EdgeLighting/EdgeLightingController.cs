using NurAks.Common.Enums;
using NurAks.Common.Models;
using NurAks.Core.Rendering;

namespace NurAks.EdgeLighting;

/// <summary>
/// Controls edge lighting based on configuration.
/// </summary>
public class EdgeLightingController : IDisposable
{
    private readonly EdgeLightingRenderer _renderer;
    private readonly AnimationEngine _animationEngine;
    private EdgeLightingState _state;
    private bool _disposed;
    private float _elapsedMs;

    public EdgeLightingState State => _state;

    public EdgeLightingController()
    {
        _renderer = new EdgeLightingRenderer();
        _animationEngine = new AnimationEngine();
        _state = new EdgeLightingState();
    }

    /// <summary>Update state from configuration.</summary>
    public void UpdateConfig(EdgeLightingConfig config)
    {
        UpdateEdge("Top", config.Top);
        UpdateEdge("Bottom", config.Bottom);
        UpdateEdge("Left", config.Left);
        UpdateEdge("Right", config.Right);
    }

    private void UpdateEdge(string edgeId, EdgeConfig edge)
    {
        if (!_state.Edges.TryGetValue(edgeId, out var state))
        {
            state = new EdgeConfigState { EdgeId = edgeId };
            _state.Edges[edgeId] = state;
        }

        state.IsEnabled = edge.IsEnabled;
        state.Style = MapStyle(edge.Style);
        state.Red = edge.Red;
        state.Green = edge.Green;
        state.Blue = edge.Blue;
        state.Thickness = edge.Thickness;
        state.Opacity = edge.Opacity;
        state.Animation = MapAnimation(edge.Animation);
        state.AnimationSpeed = edge.AnimationSpeed;
        state.AnimationIntensity = edge.AnimationIntensity;
    }

    private static EdgeStyleType MapStyle(EdgeStyle style) => style switch
    {
        EdgeStyle.Solid => EdgeStyleType.Solid,
        EdgeStyle.Border => EdgeStyleType.Border,
        EdgeStyle.Glow => EdgeStyleType.Glow,
        EdgeStyle.Ambient => EdgeStyleType.Ambient,
        _ => EdgeStyleType.Solid
    };

    private static Core.Rendering.AnimationType MapAnimation(AnimationType anim) => anim switch
    {
        AnimationType.Static => Core.Rendering.AnimationType.Static,
        AnimationType.Breathing => Core.Rendering.AnimationType.Breathing,
        AnimationType.Rainbow => Core.Rendering.AnimationType.Rainbow,
        _ => Core.Rendering.AnimationType.Static
    };

    /// <summary>Set specific edge properties.</summary>
    public void SetEdgeEnabled(string edgeId, bool enabled)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.IsEnabled = enabled;
    }

    public void SetEdgeStyle(string edgeId, EdgeStyle style)
    {
        if (_state.Edges.TryGetValue(edgeId, out var edge))
            edge.Style = MapStyle(style);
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
            edge.Animation = MapAnimation(animation);
    }

    /// <summary>Update elapsed time for animations.</summary>
    public void Update(float elapsedMs)
    {
        _elapsedMs = elapsedMs;
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed)
        {
            _renderer.Dispose();
            _disposed = true;
        }
    }

    ~EdgeLightingController()
    {
        Dispose(false);
    }
}
