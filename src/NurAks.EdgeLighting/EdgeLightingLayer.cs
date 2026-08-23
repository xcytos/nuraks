using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Core.Rendering;

namespace NurAks.EdgeLighting;

/// <summary>
/// Edge lighting layer implementing ILayer interface.
/// </summary>
public class EdgeLightingLayer : ILayer
{
    private readonly EdgeLightingController _controller;
    private readonly EdgeLightingRenderer _renderer;
    private bool _disposed;

    public string Id => "edge-lighting";
    public string Name => "Edge Lighting";
    public bool IsEnabled { get; set; } = true;
    public float Opacity { get; set; } = 1.0f;
    public int ZIndex { get; set; }

    public EdgeLightingLayer()
    {
        _controller = new EdgeLightingController();
        _renderer = new EdgeLightingRenderer();
    }

    /// <summary>Update layer from configuration.</summary>
    public void UpdateConfig(EdgeLightingConfig config)
    {
        _controller.UpdateConfig(config);
    }

    /// <summary>Get controller for direct edge manipulation.</summary>
    public EdgeLightingController GetController() => _controller;

    public Task InitializeAsync()
    {
        return Task.CompletedTask;
    }

    public Task RenderAsync(double timestamp)
    {
        return Task.CompletedTask;
    }

    /// <summary>Render the layer with provided drawing session.</summary>
    public void Render(Microsoft.Graphics.Canvas.CanvasDrawingSession ds, float width, float height, float elapsedMs)
    {
        if (!IsEnabled) return;

        _renderer.Render(ds, _controller.State, width, height, elapsedMs);
    }

    public Task DisposeAsync()
    {
        Dispose();
        return Task.CompletedTask;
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
            _controller.Dispose();
            _disposed = true;
        }
    }

    ~EdgeLightingLayer()
    {
        Dispose(false);
    }
}
