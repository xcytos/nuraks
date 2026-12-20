using Microsoft.Graphics.Canvas;
using Microsoft.Graphics.Canvas.Effects;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using System.Collections.Concurrent;
using System.Numerics;
using System.Runtime.InteropServices;
using Color = Windows.UI.Color;

namespace NurAks.Wallpaper;

/// <summary>
/// Renders full-screen shaders via Win2D PixelShaderEffect into a cached
/// CanvasRenderTarget. Extends the existing PatternRenderer caching strategy
/// from edge-local targets to full-screen targets (one per screen size).
///
/// Evidence: PatternRenderer.cs:21 uses ConcurrentDictionary for shader cache.
/// Evidence: GA017-CP004: "GetPixelBytes must reuse buffer (8MB/frame at 60fps)"
/// Evidence: PatternRenderer.cs:271 — PixelShaderEffect with CacheOutput=false for animated shaders
/// Evidence: PatternRenderer.cs:247-280 — shader loading with stream.Read loop
/// </summary>
public class WallpaperRenderer : IDisposable
{
    private static readonly ConcurrentDictionary<string, byte[]> _shaderBytecodeCache = new();

    // Thread-local PixelShaderEffect cache: Win2D PixelShaderEffect is bound to the
    // CanvasDevice/device-context of the thread that first uses it. Sharing the same
    // instance across the UI thread (preview timer) and background thread (overlay
    // render loop) causes COMException on DrawImage. Each thread gets its own effect.
    // Evidence: GA017-CP010 — COMException "WinRT.ExceptionHelpers" in DrawImage when
    //   both RenderPreviewFrame (UI thread) and RenderFrame overlay (bg thread) ran
    //   concurrently with a shared static pixelShader cache.
    [ThreadStatic]
    private static ConcurrentDictionary<string, PixelShaderEffect>? _threadShaderCache;

    private CanvasRenderTarget? _target;
    private int _cachedWidth;
    private int _cachedHeight;
    private bool _disposed;

    /// <summary>
    /// Phase C: per-shader quality knob (0..1) driven by the AdaptiveGovernor.
    /// Shaders that declare u_quality scale their iteration/step budgets with it;
    /// shaders without it are unaffected (TrySetProperty skips missing properties).
    /// </summary>
    public float ShaderQuality { get; set; } = 1f;

    /// <summary>Render a wallpaper pattern full-screen into the drawing session.</summary>
    public void Render(IWallpaperPattern pattern, CanvasDrawingSession ds,
                       WallpaperPatternContext ctx, int screenWidth, int screenHeight)
    {
        var shader = GetOrCreateShader(pattern);
        ApplyUniforms(shader, pattern, ctx, screenWidth, screenHeight);

         // Full-screen draw — no boundary mask, no edge clipping
         ds.DrawImage(shader, new Vector2(0, 0));
    }

    /// <summary>
    /// Pre-load all pattern shaders into the cache during initialization.
    /// This prevents blocking on first render when GetOrCreateShader reads
    /// embedded .cso resources synchronously.
    ///
    /// Evidence: GA017-CP004 — first RenderFrame blocks on shader load
    /// </summary>
    public void PreloadShaders(IEnumerable<IWallpaperPattern> patterns)
    {
        foreach (var pattern in patterns)
        {
            try
            {
                GetOrCreateShader(pattern);
                DebugLog.Log($"[NurAks-Wallpaper] Preloaded shader for '{pattern.Name}'");
            }
            catch (Exception ex)
            {
                DebugLog.Log($"[NurAks-Wallpaper] Preload shader failed for '{pattern.Name}': {ex.Message}");
            }
        }
    }

    /// <summary>Ensure a render target exists at the correct resolution (for offscreen rendering).</summary>
    public void EnsureRenderTarget(CanvasDevice device, int width, int height)
    {
        if (_target != null && _cachedWidth == width && _cachedHeight == height)
            return;

        _target?.Dispose();
        _target = new CanvasRenderTarget(device, width, height, 96.0f);
        _cachedWidth = width;
        _cachedHeight = height;
    }

    private static PixelShaderEffect GetOrCreateShader(IPattern pattern)
    {
        var resourceName = pattern.CompiledShaderResource;
        if (string.IsNullOrWhiteSpace(resourceName))
            throw new InvalidOperationException($"Pattern '{pattern.Name}' has no compiled shader.");

        var cache = _threadShaderCache ??= new ConcurrentDictionary<string, PixelShaderEffect>();

        return cache.GetOrAdd(resourceName, name =>
        {
            // Bytecode is cached globally (raw bytes are thread-safe to read)
            var bytes = _shaderBytecodeCache.GetOrAdd(name, n => LoadBytecode(n));

            // Evidence: PatternRenderer.cs:271
            // CacheOutput must be false for time-dependent shaders
            try
            {
                return new PixelShaderEffect(bytes) { CacheOutput = false };
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException)
            {
                DebugLog.Log($"[NurAks-Wallpaper] Pre-compiled .cso failed ({ex.Message}), falling back to runtime compilation");

                // Phase D fix: runtime compilation from ShaderSource when .cso bytecode fails.
                // Happens on Win11 24H2+ with shaders compiled for mismatched shader model.
                if (pattern is IWallpaperPattern wp && !string.IsNullOrEmpty(wp.ShaderSource))
                {
                    var recompiled = CompileFromSource(wp.ShaderSource, "main", "ps_4_0");
                    return new PixelShaderEffect(recompiled) { CacheOutput = false };
                }

                throw;
            }
        });
    }

    private static byte[] LoadBytecode(string resourceName)
    {
        // Evidence: GA017-CP004: "stream.Read does not guarantee full read"
        // Try the Wallpaper assembly first, then fall back to NurAks.Core
        // where existing shaders are embedded (NurAks.Core.csproj embeds Shaders\*.cso)
        var wallpaperAsm = typeof(WallpaperRenderer).Assembly;
        var coreAsm = typeof(Core.Rendering.PatternRenderer).Assembly;

        using var stream = wallpaperAsm.GetManifestResourceStream(resourceName)
            ?? coreAsm.GetManifestResourceStream(resourceName)
            ?? throw new InvalidOperationException($"Resource '{resourceName}' not found in any assembly.");

        var bytes = new byte[stream.Length];
        int total = 0;
        while (total < bytes.Length)
        {
            int read = stream.Read(bytes, total, bytes.Length - total);
            if (read == 0) break;
            total += read;
        }
        return bytes;
    }

    private void ApplyUniforms(PixelShaderEffect shader, IWallpaperPattern pattern,
                                    WallpaperPatternContext ctx, int w, int h)
    {
        // Common uniforms shared across all wallpaper shaders.
        // Edge-compatible patterns (wrapped via WallpaperCompatiblePattern) may not
        // declare all of these — e.g. oceanwater.cso has no 'resolution'/'aspectRatio'
        // — so we catch the ArgumentException per-property and skip silently.
        TrySetProperty(shader, "color", new Vector4(ctx.RgbColor.X, ctx.RgbColor.Y, ctx.RgbColor.Z, 1f));

        // Phase C: governor quality knob (0..1). Shaders declaring u_quality scale
        // iteration/step budgets; the rest skip it silently via TrySetProperty.
        TrySetProperty(shader, "u_quality", ShaderQuality);
        TrySetProperty(shader, "intensity", ctx.MasterIntensity);
        TrySetProperty(shader, "opacity", ctx.MasterOpacity);
        TrySetProperty(shader, "time", ctx.Time);
        TrySetProperty(shader, "resolution", new Vector2(w, h));
        TrySetProperty(shader, "aspectRatio", ctx.AspectRatio);
        TrySetProperty(shader, "mouse", ctx.Mouse);
        TrySetProperty(shader, "rgbMode", ctx.RgbMode);
        TrySetProperty(shader, "rgbPhase", ctx.RgbPhase);
        TrySetProperty(shader, "rgbColor", ctx.RgbColor);

        // Full-screen UV transform for edge-compatible patterns (ocean water, fluid wave, etc.)
        // These shaders use: float2 uv = (pos.xy + uvOffset) * uvScale;
        // For wallpaper: uvScale = (1/w, 1/h), uvOffset = 0, uvSwap = 0
        // Wallpaper-only patterns (hex-rings, mandelbrot) declare but don't use these.
        TrySetProperty(shader, "uvScale", new Vector2(1f / w, 1f / h));
        TrySetProperty(shader, "uvOffset", Vector2.Zero);
        TrySetProperty(shader, "uvSwap", 0f);

        // Pattern-specific uniforms from IPattern.GetUniforms(PatternContext)
        // The PatternContext is adapted to carry wallpaper-relevant values
        var edgeCtx = new PatternContext
        {
            Time = ctx.Time,
            R = (byte)(ctx.RgbColor.X * 255),
            G = (byte)(ctx.RgbColor.Y * 255),
            B = (byte)(ctx.RgbColor.Z * 255),
            Opacity = ctx.MasterOpacity,
            Intensity = ctx.MasterIntensity,
            Thickness = Math.Max(ctx.ScreenWidth, ctx.ScreenHeight),
            FalloffDist = 0,
            TotalExtent = 1
        };

        foreach (var kv in pattern.GetUniforms(edgeCtx))
            TrySetProperty(shader, kv.Key, kv.Value);
    }

    private static void TrySetProperty(PixelShaderEffect shader, string key, object value)
    {
        try { shader.Properties[key] = value; }
        catch (ArgumentException) { }
    }

    /// <summary>
    /// Phase D fallback: compile HLSL source at runtime when .cso bytecode fails.
    /// Uses D3DCompile (d3dcompiler_47.dll from Windows SDK) to produce DXBC
    /// bytecode at SM 4.0 for maximum Win2D PixelShaderEffect compatibility.
    /// The existing .cso files are compiled with dxc (DXIL format) which Win2D
    /// cannot load; D3DCompile produces legacy DXBC bytecode that PixelShaderEffect accepts.
    /// Evidence: ShaderSource property in each Pattern class contains full HLSL
    /// Evidence: PatternRenderer.cs:248-273 uses same compile-from-source pattern
    /// </summary>
    private static byte[] CompileFromSource(string hlslSource, string entryPoint, string profile)
    {
        var sourceBytes = System.Text.Encoding.UTF8.GetBytes(hlslSource);

        int hr = D3DCompilerNative.D3DCompile(
            sourceBytes,
            (IntPtr)sourceBytes.Length,
            null,
            IntPtr.Zero,
            IntPtr.Zero,
            entryPoint,
            profile,
            0,
            0,
            out IntPtr codeBlob,
            out IntPtr errorBlob);

        if (hr != 0)
        {
            string errorMsg = $"Shader compilation failed (target: {profile}), HRESULT: 0x{hr:X8}";
            if (errorBlob != IntPtr.Zero)
            {
                errorMsg = ReadBlobString(errorBlob) ?? errorMsg;
                ReleaseUnknown(errorBlob);
            }
            throw new InvalidOperationException(errorMsg);
        }

        try
        {
            return ReadBlobToByteArray(codeBlob);
        }
        finally
        {
            ReleaseUnknown(codeBlob);
        }
    }

    /// <summary>
    /// P/Invoke declarations for d3dcompiler_47.dll — Vortice.Windows is unavailable
    /// (not on nuget.org in this environment). These provide the D3DCompile function
    /// and ID3DBlob interface for runtime shader compilation (Phase D fix).
    /// Uses vtable dispatch (no ComImport) to avoid GUID mismatch issues.
    /// </summary>
    private delegate IntPtr BlobMethodDelegate(IntPtr thisPtr);

    private static void ReleaseUnknown(IntPtr pInterface)
    {
        if (pInterface == IntPtr.Zero) return;
        // IUnknown::Release is vtable[2]
        IntPtr vTable = Marshal.ReadIntPtr(pInterface);
        IntPtr fnRelease = Marshal.ReadIntPtr(vTable, 2 * IntPtr.Size);
        Marshal.GetDelegateForFunctionPointer<BlobMethodDelegate>(fnRelease)(pInterface);
    }

    private static string? ReadBlobString(IntPtr blob)
    {
        // GetBufferPointer is vtable[3], returns char*
        IntPtr vTable = Marshal.ReadIntPtr(blob);
        IntPtr fn = Marshal.ReadIntPtr(vTable, 3 * IntPtr.Size);
        IntPtr strPtr = Marshal.GetDelegateForFunctionPointer<BlobMethodDelegate>(fn)(blob);
        return strPtr != IntPtr.Zero ? Marshal.PtrToStringAnsi(strPtr) : null;
    }

    private static byte[] ReadBlobToByteArray(IntPtr blob)
    {
        // GetBufferPointer is vtable[3], GetBufferSize is vtable[4]
        IntPtr vTable = Marshal.ReadIntPtr(blob);
        IntPtr fnPtr = Marshal.ReadIntPtr(vTable, 3 * IntPtr.Size);
        IntPtr fnSize = Marshal.ReadIntPtr(vTable, 4 * IntPtr.Size);

        IntPtr dataPtr = Marshal.GetDelegateForFunctionPointer<BlobMethodDelegate>(fnPtr)(blob);
        IntPtr dataSize = Marshal.GetDelegateForFunctionPointer<BlobMethodDelegate>(fnSize)(blob);

        var bytes = new byte[(int)dataSize];
        Marshal.Copy(dataPtr, bytes, 0, bytes.Length);
        return bytes;
    }

    private static class D3DCompilerNative
    {
        [DllImport("d3dcompiler_47.dll",
            EntryPoint = "D3DCompile",
            CallingConvention = CallingConvention.StdCall,
            SetLastError = true)]
        public static extern int D3DCompile(
            [In, MarshalAs(UnmanagedType.LPArray, ArraySubType = UnmanagedType.U1)] byte[] pSrcData,
            IntPtr SrcDataSize,
            [MarshalAs(UnmanagedType.LPStr)] string? pSourceName,
            IntPtr pDefines,
            IntPtr pInclude,
            [MarshalAs(UnmanagedType.LPStr)] string pEntryPoint,
            [MarshalAs(UnmanagedType.LPStr)] string pTarget,
            uint Flags1,
            uint Flags2,
            out IntPtr ppCode,
            out IntPtr ppErrorMsgs);
    }

    public byte[]? GetPixelBytes()
    {
        return _target?.GetPixelBytes();
    }

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (!_disposed && disposing)
        {
            _target?.Dispose();
            _disposed = true;
        }
    }

    ~WallpaperRenderer() => Dispose(false);
}
