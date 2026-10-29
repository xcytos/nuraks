using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System;
using System.Collections.Generic;
using System.Numerics;
using Color = Windows.UI.Color;

namespace NurAks.Wallpaper;

/// <summary>
/// GPU-accelerated desktop wallpaper renderer using Win2D CanvasSwapChain (flip-model).
///
/// Replaces the legacy RenderFrameDesktop() path (WallpaperEngine.cs:348-409) which did:
///   CanvasRenderTarget --GetPixelBytes()--> CPU bytes --BmpExporter--> disk --SetWallpaper--> COM
///
/// New path (GPU to GPU, zero readback):
///   CanvasSwapChain --Present()--> DWM composition --desktop
///
/// Desktop attachment uses 0x052C to Progman (Win11 24H2+ raised) or WorkerW (classic).
///
/// Evidence: FeatherWall architecture.md for 0x052C + topology detection
/// Evidence: WallpaperRenderer.cs:107-130 for shader loading pattern (embedded resources)
/// Evidence: WallpaperRenderer.cs:132-176 for uniform application pattern
/// Evidence: WallpaperEngine.cs:430-458 for drift-compensated render loop
/// </summary>
public class SwapChainDesktopRenderer : IDisposable
{
    private readonly WallpaperController _controller;
    private readonly WallpaperRenderer _renderer;
    private CanvasDevice? _device;
    private List<MonitorTarget> _targets = new();
    private bool _disposed;

    public bool IsInitialized => _targets.Count > 0;

    private class MonitorTarget : IDisposable
    {
        public DesktopLayerHost DesktopLayer;
        public CanvasSwapChain SwapChain;
        public DesktopMonitor Monitor;
        public int Width;
        public int Height;
        private bool _disposed;

        public MonitorTarget(DesktopLayerHost layer, CanvasSwapChain swapChain, DesktopMonitor monitor, int w, int h)
        {
            DesktopLayer = layer;
            SwapChain = swapChain;
            Monitor = monitor;
            Width = w;
            Height = h;
        }

        public void Dispose()
        {
            if (_disposed) return;
            SwapChain.Dispose();
            DesktopLayer.Dispose();
            _disposed = true;
        }
    }

    public SwapChainDesktopRenderer(WallpaperController controller, WallpaperRenderer renderer)
    {
        _controller = controller;
        _renderer = renderer;
    }

    /// <summary>
    /// Initializes per-monitor swap chain targets with desktop attachment.
    /// </summary>
    public void Initialize(List<DesktopMonitor> monitors)
    {
        _device = CanvasDevice.GetSharedDevice();

        // Pre-load all shaders via existing WallpaperRenderer pattern
        // Evidence: WallpaperEngine.cs:85 — _renderer.PreloadShaders()
        _renderer.PreloadShaders(_controller.GetAllPatterns());

        foreach (var monitor in monitors)
        {
            int w = monitor.Width;
            int h = monitor.Height;

            var layer = new DesktopLayerHost(w, h, "NurAks.Wallpaper");
            if (!layer.IsAttached)
            {
                DebugLog.Log($"[SwapChainDesktop] WARNING: Failed to attach to monitor {monitor.MonitorID}");
                layer.Dispose();
                continue;
            }

            // Flip-model swap chain — GPU presentation, no CPU readback
            // Evidence: Phase B PoC: CanvasSwapChain + Present() works on Win11 24H2+
            var swapChain = new CanvasSwapChain(_device, w, h, 96f);

            _targets.Add(new MonitorTarget(layer, swapChain, monitor, w, h));
            DebugLog.Log($"[SwapChainDesktop] Monitor {monitor.MonitorID} ({w}x{h}) — topology: {layer.Topology}");
        }

        DebugLog.Log($"[SwapChainDesktop] Initialized {_targets.Count}/{monitors.Count} monitors");
    }

    /// <summary>
    /// Renders one frame to all monitor swap chains via GPU.
    /// Replaces RenderFrameDesktop() — NO GetPixelBytes, NO BmpExporter, NO SetWallpaper.
    /// </summary>
    public void RenderFrame(IWallpaperPattern pattern, float elapsedSeconds)
    {
        if (_targets.Count == 0) return;

        foreach (var target in _targets)
        {
            // Build per-monitor context (same as WallpaperEngine.cs:370)
            var ctx = pattern.BuildContext(_controller.Config, elapsedSeconds,
                target.Width, target.Height);

            // Draw directly to the swap chain — flip-model, GPU to GPU
            using var ds = target.SwapChain.CreateDrawingSession(
                Color.FromArgb(255, 0, 0, 0));

            // Reuses the SAME WallpaperRenderer.Render() method — just different target
            // Evidence: WallpaperRenderer.Render@line 42 draws to CanvasDrawingSession
            _renderer.Render(pattern, ds, ctx, target.Width, target.Height);

            // Flip-model present — GPU to DWM, zero CPU readback
            target.SwapChain.Present();
        }
    }

    public void ResizeMonitor(string monitorId, int newWidth, int newHeight)
    {
        var target = _targets.Find(t => t.Monitor.MonitorID == monitorId);
        if (target == null) return;
        target.SwapChain.ResizeBuffers(newWidth, newHeight);
        target.Width = newWidth;
        target.Height = newHeight;
        DebugLog.Log($"[SwapChainDesktop] Resized {monitorId} to {newWidth}x{newHeight}");
    }

    public void Dispose()
    {
        if (_disposed) return;
        foreach (var t in _targets) t.Dispose();
        _targets.Clear();
        _device?.Dispose();
        _disposed = true;
    }
}
