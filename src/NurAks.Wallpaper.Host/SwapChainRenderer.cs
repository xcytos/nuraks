using System.Diagnostics;
using System.Numerics;
using System.Reflection;
using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;

namespace NurAks.Wallpaper.Host;

/// <summary>
/// GPU rendering via Win2D CanvasSwapChain (flip-model presentation).
/// Eliminates the GetPixelBytes() to BmpExporter to SetWallpaper bottleneck.
///
/// Reuses the same .cso shader bytecode from NurAks.Core/Shaders/
/// via LoadShader(). In Phase C, integrates with existing PixelShaderEffect.
/// </summary>
public class SwapChainRenderer : IDisposable
{
    private CanvasDevice? _device;
    private CanvasSwapChain? _swapChain;
    private PixelShaderEffect? _shader;
    private bool _disposed;
    private int _width;
    private int _height;

    public bool IsInitialized => _device != null && _swapChain != null;
    public float Dpi { get; set; } = 96f;

    public void Initialize(IntPtr hwnd, int width, int height)
    {
        _width = width;
        _height = height;

        _device = CanvasDevice.GetSharedDevice();
        _swapChain = new CanvasSwapChain(_device, width, height, Dpi);

        using var ds = _swapChain.CreateDrawingSession(Windows.UI.Color.FromArgb(255, 0, 0, 0));
        _swapChain.Present();

        Debug.WriteLine($"[SwapChainRenderer] CanvasSwapChain {width}x{height} @ {Dpi} DPI");
    }

    /// <summary>
    /// Loads a .cso shader from an assembly (same format as WallpaperRenderer.cs:107).
    /// Reuses existing NurAks.Core shaders.
    /// </summary>
    public void LoadShader(string csoResourceName, Assembly? asm = null)
    {
        asm ??= Assembly.GetExecutingAssembly();
        using var stream = asm.GetManifestResourceStream(csoResourceName)
            ?? throw new InvalidOperationException($"Shader '{csoResourceName}' not found in assembly {asm.FullName}");
        var bytes = new byte[stream.Length];
        int total = 0;
        while (total < bytes.Length)
        {
            int read = stream.Read(bytes, total, bytes.Length - total);
            if (read == 0) break;
            total += read;
        }
        _shader = new PixelShaderEffect(bytes) { CacheOutput = false };
        ApplyUniforms(0f);
        Debug.WriteLine($"[SwapChainRenderer] Shader loaded from embedded resource: {csoResourceName} ({bytes.Length} bytes)");
    }

    /// <summary>
    /// Loads a .cso shader directly from a file path.
    /// Same bytecode format as WallpaperRenderer.cs:107-130.
    /// </summary>
    public void LoadShaderFromFile(string filePath)
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Shader file not found: {filePath}");

        var bytes = File.ReadAllBytes(filePath);
        _shader = new PixelShaderEffect(bytes) { CacheOutput = false };
        ApplyUniforms(0f);
        Debug.WriteLine($"[SwapChainRenderer] Shader loaded from file: {filePath} ({bytes.Length} bytes)");
    }

    private void ApplyUniforms(float time)
    {
        if (_shader == null) return;

        _shader.Properties["color"] = new Vector4(1f, 1f, 1f, 1f);
        _shader.Properties["intensity"] = 1.0f;
        _shader.Properties["opacity"] = 1.0f;
        _shader.Properties["time"] = time;
        _shader.Properties["resolution"] = new Vector2(_width, _height);
        _shader.Properties["aspectRatio"] = _width / (float)_height;
        _shader.Properties["mouse"] = Vector2.Zero;
        _shader.Properties["rgbMode"] = 1.0f;
        _shader.Properties["rgbPhase"] = time * 0.5f;
        _shader.Properties["rgbColor"] = new Vector3(1, 1, 1);
        _shader.Properties["uvScale"] = new Vector2(1f / _width, 1f / _height);
        _shader.Properties["uvOffset"] = Vector2.Zero;
        _shader.Properties["uvSwap"] = 0f;
        _shader.Properties["ring_density"] = 8.0f;
        _shader.Properties["ring_width"] = 0.15f;
        _shader.Properties["rotation_speed"] = 0.5f;
        _shader.Properties["glow_factor"] = 0.5f;
    }

    /// <summary>
    /// Renders one frame via GPU. NO GetPixelBytes, NO BmpExporter, NO SetWallpaper.
    /// </summary>
    public void RenderFrame(float timeSeconds)
    {
        if (_swapChain == null) return;

        using var ds = _swapChain.CreateDrawingSession(Windows.UI.Color.FromArgb(255, 0, 0, 0));

        if (_shader != null)
        {
            _shader.Properties["time"] = timeSeconds;
            _shader.Properties["rgbPhase"] = timeSeconds * 0.5f;
            ds.DrawImage(_shader, new Vector2(0, 0));
        }
        else
        {
            // Fallback: CPU-computed color cycling (GPU-presented, no readback)
            float r = MathF.Sin(timeSeconds * 0.5f) * 0.5f + 0.5f;
            float g = MathF.Sin(timeSeconds * 0.7f + 2.094f) * 0.5f + 0.5f;
            float b = MathF.Sin(timeSeconds * 0.3f + 4.188f) * 0.5f + 0.5f;
            ds.Clear(Windows.UI.Color.FromArgb(255, (byte)(r * 255), (byte)(g * 255), (byte)(b * 255)));
        }

        // Flip-model present — GPU directly to composition
        _swapChain.Present();
    }

    public void Resize(int newWidth, int newHeight)
    {
        if (_swapChain == null) return;
        _width = newWidth;
        _height = newHeight;
        _swapChain.ResizeBuffers(newWidth, newHeight);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _shader?.Dispose();
        _swapChain?.Dispose();
        _device?.Dispose();
        _disposed = true;
    }
}
