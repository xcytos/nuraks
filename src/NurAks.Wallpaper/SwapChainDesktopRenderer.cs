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
    private long _presentSeq;

    public bool IsInitialized => _targets.Count > 0;

    /// <summary>
    /// F8: true when every target's swap chain is bound to a live host HWND, i.e. Present()
    /// actually reaches the desktop. False => the engine must stay on the legacy SPI path.
    /// The device-only CanvasSwapChain ctor produces a composition swap chain that is never
    /// attached to anything, so before this flag existed Desktop mode always fell through to
    /// GetPixelBytes -> BMP -> SPI_SETDESKWALLPAPER (measured 0.4-6.0 Hz, CPU readback/frame)
    /// and the GPU path plus the Phase C render_scale lever were unreachable.
    /// </summary>
    public bool IsPresentable => _targets.Count > 0 && _targets.All(t => t.Bound);

    /// <summary>
    /// Phase A (A1): healable host layers, one per monitor HWND.
    /// The SelfHealingSupervisor watches these and re-runs the DA010 attach
    /// sequence through DesktopLayerHost.Reattach() when a target goes unhealthy.
    /// </summary>
    public IReadOnlyList<DesktopLayerHost> Layers =>
        _targets.Select(t => t.DesktopLayer).ToList();

    private class MonitorTarget : IDisposable
    {
        public DesktopLayerHost DesktopLayer;
        public CanvasSwapChain SwapChain;
        public DesktopMonitor Monitor;
        public int Width;
        public int Height;

        // Phase C render_scale: offscreen buffer at reduced resolution (GPU-side).
        public CanvasRenderTarget? ScaleTarget;
        public int ScaleW;
        public int ScaleH;

        // F8: swap chain bound to the host HWND via CreateForWindowId. Bound=false means the
        // binding attempt for BoundHwnd failed and the engine must stay on the legacy SPI path.
        public bool Bound;
        public IntPtr BoundHwnd;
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
            ScaleTarget?.Dispose();
            ScaleTarget = null;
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

            // F8: bind the flip-model swap chain to the host HWND. The device-only ctor makes a
            // COMPOSITION swap chain that is never attached to anything, so Present() wrote into
            // the void and Desktop mode always fell through to GetPixelBytes -> BMP -> SPI.
            CanvasSwapChain swapChain;
            bool bound;
            try
            {
                var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(layer.HostHwnd);
                swapChain = CanvasSwapChain.CreateForWindowId(_device, windowId, w, h, 96f);
                bound = true;
                DebugLog.Log($"[SwapChainDesktop] swap chain bound to host HWND 0x{layer.HostHwnd.ToInt64():X}");
            }
            catch (Exception ex)
            {
                DebugLog.Log($"[SwapChainDesktop] WARNING: CreateForWindowId failed " +
                             $"({ex.GetType().Name}: {ex.Message}) — unbound, engine keeps the legacy path");
                swapChain = new CanvasSwapChain(_device, w, h, 96f);
                bound = false;
            }

            var target = new MonitorTarget(layer, swapChain, monitor, w, h)
            {
                Bound = bound,
                BoundHwnd = layer.HostHwnd
            };
            _targets.Add(target);
            DebugLog.Log($"[SwapChainDesktop] Monitor {monitor.MonitorID} ({w}x{h}) — topology: {layer.Topology} bound={bound}");
        }

        DebugLog.Log($"[SwapChainDesktop] Initialized {_targets.Count}/{monitors.Count} monitors");
    }

    /// <summary>
    /// Capability contract read-out: whether the live wallpaper is provably behind the icon
    /// layer on every attached monitor. This is what the Dashboard shows, so an update that
    /// reorganises the shell is VISIBLE rather than silently wrong.
    /// </summary>
    public string LayerStatus
    {
        get
        {
            if (_targets.Count == 0) return "Not attached";
            string? first = null;
            bool mixed = false;
            foreach (var target in _targets)
            {
                string s = target.DesktopLayer.LayerStatus;
                if (first is null) first = s;
                else if (!string.Equals(s, first, StringComparison.Ordinal)) mixed = true;
            }
            return mixed ? first + " · mixed" : first ?? "Not attached";
        }
    }

    /// <summary>
    /// F8: (re)bind the swap chain when the host HWND changes. A4 explorer recovery recreates
    /// the host window, which invalidates the WindowId the chain was created for. One attempt
    /// per HWND, so a failing bind never turns into an exception every frame.
    /// </summary>
    private void EnsureBound(MonitorTarget target)
    {
        IntPtr hwnd = target.DesktopLayer.HostHwnd;
        if (hwnd == IntPtr.Zero || hwnd == target.BoundHwnd) return;

        try
        {
            var windowId = Microsoft.UI.Win32Interop.GetWindowIdFromWindow(hwnd);
            var fresh = CanvasSwapChain.CreateForWindowId(_device!, windowId, target.Width, target.Height, 96f);
            var old = target.SwapChain;
            target.SwapChain = fresh;
            target.Bound = true;
            target.BoundHwnd = hwnd;
            try { old?.Dispose(); } catch { /* the window it was bound to is gone anyway */ }
            DebugLog.Log($"[SwapChainDesktop] swap chain rebound to host HWND 0x{hwnd.ToInt64():X}");
        }
        catch (Exception ex)
        {
            target.Bound = false;
            target.BoundHwnd = hwnd;
            DebugLog.Log($"[SwapChainDesktop] WARNING: rebind failed ({ex.GetType().Name}: {ex.Message})");
        }
    }

    /// <summary>
    /// Renders one frame to all monitor swap chains via GPU.
    /// Replaces RenderFrameDesktop() — NO GetPixelBytes, NO BmpExporter, NO SetWallpaper.
    ///
    /// Phase C: renderScale &lt; 1 draws the shader into an offscreen target at reduced
    /// resolution and GPU-blits it to the swap chain — pixel cost scales quadratically
    /// (the governor's biggest lever) while the invariant "0 CPU frame readbacks"
    /// (spec section 4) still holds.
    /// </summary>
    public void RenderFrame(IWallpaperPattern pattern, float elapsedSeconds, float renderScale = 1f)
    {
        if (_targets.Count == 0) return;
        renderScale = Math.Clamp(renderScale, 0.25f, 1f);

        foreach (var target in _targets)
        {
            EnsureBound(target);
            if (!target.Bound) continue;   // binding failed for this HWND — engine falls back

            if (renderScale >= 0.999f)
            {
                // Full-resolution path (unchanged): GPU to GPU, zero CPU readback.
                var ctx = pattern.BuildContext(_controller.Config, elapsedSeconds,
                    target.Width, target.Height);

                using var ds = target.SwapChain.CreateDrawingSession(
                    Color.FromArgb(255, 0, 0, 0));

                // Reuses the SAME WallpaperRenderer.Render() method — just different target.
                _renderer.Render(pattern, ds, ctx, target.Width, target.Height);
                target.SwapChain.Present();
            }
            else
            {
                // Phase C: shader work at (w*scale, h*scale), one GPU blit to output.
                int sw = Math.Max(1, (int)(target.Width * renderScale));
                int sh = Math.Max(1, (int)(target.Height * renderScale));
                EnsureScaleTarget(target, sw, sh);

                var sctx = pattern.BuildContext(_controller.Config, elapsedSeconds, sw, sh);
                using (var sds = target.ScaleTarget!.CreateDrawingSession())
                {
                    sds.Clear(Color.FromArgb(255, 0, 0, 0));
                    _renderer.Render(pattern, sds, sctx, sw, sh);
                }

                using var ds2 = target.SwapChain.CreateDrawingSession(Color.FromArgb(255, 0, 0, 0));
                ds2.DrawImage(target.ScaleTarget,
                    new Windows.Foundation.Rect(0, 0, target.Width, target.Height),
                    new Windows.Foundation.Rect(0, 0, sw, sh));
                target.SwapChain.Present();
            }
        }

        // Throttled observability so the real-desktop harness can count applied frames on the
        // GPU path (the legacy path logs "SetWallpaper:" instead). The first present is logged
        // unconditionally — it is the proof that F8 actually presented a frame.
        _presentSeq++;
        if (_presentSeq == 1)
            DebugLog.Log("[SwapChainDesktop] first present — GPU path active (F8)");
        else if (_presentSeq % 30 == 0)
            DebugLog.Log($"[SwapChainDesktop] present frame={_presentSeq} scale={renderScale:0.##} " +
                         $"bound={_targets.Count(t => t.Bound)}/{_targets.Count}");
    }

    private void EnsureScaleTarget(MonitorTarget target, int sw, int sh)
    {
        if (target.ScaleTarget != null && target.ScaleW == sw && target.ScaleH == sh) return;
        target.ScaleTarget?.Dispose();
        var device = _device ?? CanvasDevice.GetSharedDevice();
        target.ScaleTarget = new CanvasRenderTarget(device, sw, sh, 96f);
        target.ScaleW = sw;
        target.ScaleH = sh;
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
