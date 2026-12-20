using NurAks.Common;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace NurAks.Wallpaper;

/// <summary>Outcome of one bake: the exact file handed to IDesktopWallpaper plus timings.</summary>
public sealed class BakeResult
{
    public required string Path { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int MonitorIndex { get; init; }
    public required string MonitorId { get; init; }
    public required long ElapsedMs { get; init; }
    public required string FitMode { get; init; }
}

/// <summary>
/// §3 Rendering &amp; Baking Pipeline.
///
/// Windows cannot natively apply pan / zoom / rotation / ambient blur, so any non-trivial
/// framing is baked into an EXACT monitor-resolution lossless PNG before it is handed to
/// the shell. The geometry comes from <see cref="WallpaperFramer"/> — the same functions the
/// UI preview calls — which is what makes the desktop match the preview pixel-for-pixel.
///
/// Guardrails honoured here (§6): EXIF auto-orient before dimensions are read, blur runs on
/// a ~360px buffer instead of a 4K one, output is PNG (never JPEG, which Windows re-encodes
/// at ~85%), every bake gets a unique filename so the shell cannot cache on path, and the
/// file handle is closed BEFORE IDesktopWallpaper is called.
/// </summary>
public static class WallpaperBaker
{
    /// <summary>§3.5 cache root: %LOCALAPPDATA%\NurAks\wallpapers</summary>
    public static string CacheDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "NurAks", "wallpapers");

    /// <summary>§3.3 the background copy is reduced to ~360px wide before blurring.</summary>
    private const int BlurSourceWidth = 360;

    /// <summary>§3.3 blurStrength 0-100 maps onto the documented 8-14px small-buffer radius.</summary>
    private const int BlurRadiusMin = 8;
    private const int BlurRadiusMax = 14;

    /// <summary>§3.5 how many baked files survive per monitor.</summary>
    private const int FilesToKeepPerMonitor = 3;

    // NOTE: the earlier IMemoryBufferByteAccess route (cast a SoftwareBitmap buffer reference
    // to a [ComImport] interface) fails at RUNTIME on CsWinRT with
    //   Invalid cast from 'WinRT.IInspectable' to 'IMemoryBufferByteAccess'
    // because a projected wrapper does not answer QI for arbitrary IIDs. Pixels are now read
    // through SoftwareBitmap.CopyToBuffer + DataWriter, which are plain projected APIs.
    private readonly record struct RenderedFrame(byte[] Pixels, int Width, int Height, int ImageW, int ImageH);

    /// <summary>
    /// §3 decode + composite ONLY — no disk IO. This is the single implementation shared by
    /// the desktop bake and the on-screen preview, so the preview is not "similar maths":
    /// it is the very same code that produces the wallpaper file, run at viewport size.
    /// </summary>
    private static async Task<RenderedFrame> RenderAsync(
        WallpaperFraming framing, int viewW, int viewH, CancellationToken ct)
    {
        framing.Clamp();

        if (string.IsNullOrWhiteSpace(framing.SourcePath) || !File.Exists(framing.SourcePath))
            throw new FileNotFoundException("Source picture not found", framing.SourcePath);
        if (viewW <= 0 || viewH <= 0)
            throw new ArgumentOutOfRangeException(nameof(viewW), $"invalid monitor size {viewW}x{viewH}");

        // ---- §3.1/§3.2 decode (EXIF auto-orient + user rotation + flip in one native pass).
        // Cached: without it every slider tick re-decodes the source JPEG, which measured
        // 734 ms cold and made dragging the zoom slider unusable.
        var (source, imageW, imageH) = await DecodeOrientedAsync(framing, ct);

        ct.ThrowIfCancellationRequested();

        // ---- composite
        byte[] output = framing.FitMode == WallpaperFitMode.BlurFill
            ? await BakeBlurFillAsync(source, imageW, imageH, framing, viewW, viewH, ct)
            : BakeStandard(source, imageW, imageH, framing, viewW, viewH);

        ct.ThrowIfCancellationRequested();

        return new RenderedFrame(output, viewW, viewH, imageW, imageH);
    }

    /// <summary>One rendered preview: PNG bytes plus the oriented source dimensions.</summary>
    public sealed record PreviewFrame(byte[] Png, int Width, int Height, int ImageWidth, int ImageHeight);

    /// <summary>
    /// §5 preview path: the same render, encoded to an IN-MEMORY PNG. Nothing touches the
    /// cache directory, so dragging a slider cannot churn files or race the prune, and the
    /// pixels on screen come from the identical code that bakes the desktop file.
    /// </summary>
    public static async Task<PreviewFrame> RenderPreviewAsync(
        WallpaperFraming framing, int viewW, int viewH, CancellationToken ct = default)
    {
        var frame = await RenderAsync(framing, viewW, viewH, ct);
        var png = await EncodePngAsync(frame.Pixels, frame.Width, frame.Height);
        return new PreviewFrame(png, frame.Width, frame.Height, frame.ImageW, frame.ImageH);
    }

    /// <summary>Bake the framing state to an exact <paramref name="viewW"/>x<paramref name="viewH"/> PNG on disk.</summary>
    public static async Task<BakeResult> BakeAsync(
        WallpaperFraming framing,
        int viewW,
        int viewH,
        int monitorIndex,
        string monitorId,
        CancellationToken ct = default)
    {
        var total = Stopwatch.StartNew();
        var frame = await RenderAsync(framing, viewW, viewH, ct);
        byte[] output = frame.Pixels;
        int imageW = frame.ImageW;
        int imageH = frame.ImageH;

        // ---- §3.5 unique filename per apply: same path twice makes Explorer skip the refresh
        string dir = CacheDirectory;
        Directory.CreateDirectory(dir);
        string hash = ShortHash(framing);
        string fileName = $"baked_{monitorIndex}_{hash}_{DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()}.png";
        string path = Path.Combine(dir, fileName);

        await SavePngAsync(output, viewW, viewH, path, ct);

        // §3.5 prune asynchronously so the apply path never waits on file IO
        _ = Task.Run(() => Prune(monitorIndex), CancellationToken.None);

        total.Stop();
        DebugLog.Log($"[NurAks-Baker] baked {path} ({viewW}x{viewH}, fit={framing.FitMode}, " +
                     $"src={imageW}x{imageH}, {total.ElapsedMilliseconds}ms)");

        return new BakeResult
        {
            Path = path,
            Width = viewW,
            Height = viewH,
            MonitorIndex = monitorIndex,
            MonitorId = monitorId,
            ElapsedMs = total.ElapsedMilliseconds,
            FitMode = framing.FitMode.ToString(),
        };
    }

    // =====================================================================
    //  Compositors
    // =====================================================================

    private static byte[] BakeStandard(byte[] src, int imageW, int imageH,
        WallpaperFraming framing, int viewW, int viewH)
    {
        var output = new byte[viewW * viewH * 4];
        FillBuffer(output, framing.ParseBgColor());

        if (framing.FitMode == WallpaperFitMode.Tile)
        {
            TileBlit(src, imageW, imageH, output, viewW, viewH);
            return output;
        }

        DrawRect rect = WallpaperFramer.Compute(
            framing.FitMode, imageW, imageH, viewW, viewH,
            framing.Zoom, framing.PanX, framing.PanY);

        int drawW = Math.Max(1, (int)Math.Ceiling(rect.W));
        int drawH = Math.Max(1, (int)Math.Ceiling(rect.H));

        // Stretch is a pure resize; everything else crops, so it keeps the high-quality kernel.
        byte[] scaled = framing.FitMode == WallpaperFitMode.Stretch
            ? ResizeBilinear(src, imageW, imageH, drawW, drawH)
            : ResizeCatmullRom(src, imageW, imageH, drawW, drawH);

        BlitWindow(scaled, drawW, drawH, output, viewW, viewH, rect.X, rect.Y);
        return output;
    }

    private static async Task<byte[]> BakeBlurFillAsync(byte[] src, int imageW, int imageH,
        WallpaperFraming framing, int viewW, int viewH, CancellationToken ct)
    {
        var output = new byte[viewW * viewH * 4];

        // ---- background pass: fill maths at zoom 1.05, blurred, then contrast overlay
        DrawRect bgRect = WallpaperFramer.ComputeBlurFillBackground(imageW, imageH, viewW, viewH);

        int smallW = Math.Min(BlurSourceWidth, Math.Max(1, imageW));
        int smallH = Math.Max(1, (int)Math.Round(imageH * (double)smallW / imageW));
        byte[] small = ResizeBilinear(src, imageW, imageH, smallW, smallH);

        int radius = framing.BlurStrength <= 0
            ? 0
            : BlurRadiusMin + (int)Math.Round(framing.BlurStrength / 100.0 * (BlurRadiusMax - BlurRadiusMin));
        if (radius > 0) BoxBlur(small, smallW, smallH, radius);
        ct.ThrowIfCancellationRequested();

        // §3.3 upscale bilinearly (never Catmull-Rom) — it is the fast path and the blur
        // has already removed the detail that would expose the softer kernel.
        int bgW = Math.Max(1, (int)Math.Ceiling(bgRect.W));
        int bgH = Math.Max(1, (int)Math.Ceiling(bgRect.H));
        byte[] bg = ResizeBilinear(small, smallW, smallH, bgW, bgH);

        BlitWindow(bg, bgW, bgH, output, viewW, viewH, bgRect.X, bgRect.Y);

        // semi-transparent black overlay for contrast (rgba(0,0,0,blurDim))
        ApplyBlackOverlay(output, framing.BlurDim);
        ct.ThrowIfCancellationRequested();

        // ---- foreground pass: the sharp image, fit maths
        DrawRect fgRect = WallpaperFramer.ComputeFit(imageW, imageH, viewW, viewH);
        int fgW = Math.Max(1, (int)Math.Ceiling(fgRect.W));
        int fgH = Math.Max(1, (int)Math.Ceiling(fgRect.H));
        byte[] fg = ResizeCatmullRom(src, imageW, imageH, fgW, fgH);
        BlitWindow(fg, fgW, fgH, output, viewW, viewH, fgRect.X, fgRect.Y);

        return output;
    }

    // =====================================================================
    //  Pixel primitives (all operate on premultiplied BGRA8)
    // =====================================================================

    // ---- oriented-decode cache (single staged image at a time, which is all the UI has)
    private static string? _decodeKey;
    private static byte[]? _decodePixels;
    private static int _decodeW;
    private static int _decodeH;

    /// <summary>
    /// §3.1 + §3.2: EXIF auto-orient, then user rotation and flip, in ONE native transform.
    /// Dims come from the RESULT, so (W_i, H_i) are correct by construction and a portrait
    /// phone photo can never be baked sideways.
    ///
    /// The result is memoised on (path, rotation, flip, mtime) because the preview calls this
    /// on every slider tick — re-decoding a JPEG each time measured 734 ms cold.
    /// </summary>
    private static async Task<(byte[] Pixels, int W, int H)> DecodeOrientedAsync(
        WallpaperFraming framing, CancellationToken ct)
    {
        string key;
        try
        {
            key = $"{framing.SourcePath}|{framing.Rotation}|{framing.FlipH}|" +
                  File.GetLastWriteTimeUtc(framing.SourcePath).Ticks;
        }
        catch
        {
            key = $"{framing.SourcePath}|{framing.Rotation}|{framing.FlipH}|0";
        }

        if (_decodeKey == key && _decodePixels is not null)
            return (_decodePixels, _decodeW, _decodeH);

        var fileBytes = File.ReadAllBytes(framing.SourcePath);
        using var ras = new InMemoryRandomAccessStream();
        var writer = new DataWriter(ras);
        writer.WriteBytes(fileBytes);
        await writer.StoreAsync();
        // Deliberately NOT disposed: DataWriter.Dispose() closes the underlying stream, which
        // the decoder still needs. The writer owns no OS handle of its own.
        ras.Seek(0);

        var decoder = await BitmapDecoder.CreateAsync(ras);
        var transform = new BitmapTransform
        {
            InterpolationMode = BitmapInterpolationMode.Fant,
            Rotation = ToBitmapRotation(framing.Rotation),
            Flip = framing.FlipH ? BitmapFlip.Horizontal : BitmapFlip.None,
        };

        using SoftwareBitmap oriented = await decoder.GetSoftwareBitmapAsync(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            transform,
            ExifOrientationMode.RespectExifOrientation,
            ColorManagementMode.ColorManageToSRgb);

        int w = (int)oriented.PixelWidth;
        int h = (int)oriented.PixelHeight;
        byte[] pixels = await ReadPixelsAsync(oriented);
        ct.ThrowIfCancellationRequested();

        _decodeKey = key;
        _decodePixels = pixels;
        _decodeW = w;
        _decodeH = h;
        return (pixels, w, h);
    }

    /// <summary>
    /// Read BGRA8 pixels out of a SoftwareBitmap with no COM casting.
    ///
    /// Evidence (RA014 P-017): casting the buffer reference to IMemoryBufferByteAccess threw
    /// "Invalid cast from 'WinRT.IInspectable' to 'IMemoryBufferByteAccess'" on CsWinRT, which
    /// blocked EVERY wallpaper apply. CopyToBuffer + DataWriter uses only projected APIs.
    /// </summary>
    private static async Task<byte[]> ReadPixelsAsync(SoftwareBitmap bitmap)
    {
        int w = (int)bitmap.PixelWidth;
        int h = (int)bitmap.PixelHeight;
        int len = w * h * 4;

        // Buffer is a plain projected byte container here (not IDisposable in this projection)
        // and holds no OS handle, so it needs no using.
        var raw = new Windows.Storage.Streams.Buffer((uint)len);
        bitmap.CopyToBuffer(raw);
        if (raw.Length < (uint)len)
            throw new InvalidOperationException($"pixel buffer too small: {raw.Length} < {len}");

        using var ras = new InMemoryRandomAccessStream();
        var writer = new DataWriter(ras);
        writer.WriteBuffer(raw);
        await writer.StoreAsync();
        // Deliberately NOT disposed: DataWriter.Dispose() closes the underlying stream, which
        // the reader below still needs (evidence: ObjectDisposedException on ras.Seek(0)).
        // The writer owns no OS handle of its own; `using ras` releases everything.
        ras.Seek(0);

        var result = new byte[len];
        var reader = new DataReader(ras);
        int loaded = (int)await reader.LoadAsync((uint)len);
        if (loaded < len)
            throw new InvalidOperationException($"short pixel read: {loaded} < {len}");
        reader.ReadBytes(result);
        reader.Dispose();
        return result;
    }

    private static void FillBuffer(byte[] dst, uint argb)
    {
        byte b = (byte)argb, g = (byte)(argb >> 8), r = (byte)(argb >> 16), a = (byte)(argb >> 24);
        for (int i = 0; i < dst.Length; i += 4)
        {
            dst[i] = b; dst[i + 1] = g; dst[i + 2] = r; dst[i + 3] = a;
        }
    }

    /// <summary>Blit a scaled layer into the viewport at a possibly-negative offset, clipping both sides.</summary>
    private static void BlitWindow(byte[] src, int sw, int sh, byte[] dst, int dw, int dh,
        double offsetX, double offsetY)
    {
        int ox = (int)Math.Round(offsetX);
        int oy = (int)Math.Round(offsetY);
        int srcX = Math.Max(0, -ox);
        int srcY = Math.Max(0, -oy);
        int dstX = Math.Max(0, ox);
        int dstY = Math.Max(0, oy);
        int copyW = Math.Min(sw - srcX, dw - dstX);
        int copyH = Math.Min(sh - srcY, dh - dstY);
        if (copyW <= 0 || copyH <= 0) return;

        int rowBytes = copyW * 4;
        for (int y = 0; y < copyH; y++)
        {
            int s = ((srcY + y) * sw + srcX) * 4;
            int d = ((dstY + y) * dw + dstX) * 4;
            System.Buffer.BlockCopy(src, s, dst, d, rowBytes);
        }
    }

    private static void TileBlit(byte[] src, int sw, int sh, byte[] dst, int dw, int dh)
    {
        for (int y = 0; y < dh; y += sh)
        {
            for (int x = 0; x < dw; x += sw)
            {
                BlitWindow(src, sw, sh, dst, dw, dh, x, y);
            }
        }
    }

    private static void ApplyBlackOverlay(byte[] px, double alpha)
    {
        if (alpha <= 0) return;
        int a = (int)Math.Clamp(alpha * 255.0, 0, 255);
        int keep = 255 - a;
        for (int i = 0; i < px.Length; i += 4)
        {
            px[i] = (byte)(px[i] * keep / 255);
            px[i + 1] = (byte)(px[i + 1] * keep / 255);
            px[i + 2] = (byte)(px[i + 2] * keep / 255);
            px[i + 3] = (byte)(px[i + 3] * keep / 255 + a);
        }
    }

    // =====================================================================
    //  Resampling
    // =====================================================================

    /// <summary>Separable Catmull-Rom (the §3.4 "high quality" kernel) — 4 taps per axis.</summary>
    private static byte[] ResizeCatmullRom(byte[] src, int sw, int sh, int dw, int dh)
    {
        if (dw == sw && dh == sh) return (byte[])src.Clone();

        byte[] horizontal = new byte[dw * sh * 4];
        var sxF = new float[4];
        for (int y = 0; y < sh; y++)
        {
            int row = y * sw * 4;
            int outRow = y * dw * 4;
            for (int x = 0; x < dw; x++)
            {
                double srcX = (x + 0.5) * sw / (double)dw - 0.5;
                int i = (int)Math.Floor(srcX);
                double t = srcX - i;
                CatmullRomWeights(t, sxF);
                for (int c = 0; c < 4; c++)
                {
                    float sum = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int sx = Math.Clamp(i + k - 1, 0, sw - 1);
                        sum += src[row + sx * 4 + c] * sxF[k];
                    }
                    horizontal[outRow + x * 4 + c] = ClampByte(sum);
                }
            }
        }

        byte[] dst = new byte[dw * dh * 4];
        var syF = new float[4];
        for (int y = 0; y < dh; y++)
        {
            double srcY = (y + 0.5) * sh / (double)dh - 0.5;
            int i = (int)Math.Floor(srcY);
            double t = srcY - i;
            CatmullRomWeights(t, syF);
            int outRow = y * dw * 4;
            for (int x = 0; x < dw; x++)
            {
                for (int c = 0; c < 4; c++)
                {
                    float sum = 0;
                    for (int k = 0; k < 4; k++)
                    {
                        int sy = Math.Clamp(i + k - 1, 0, sh - 1);
                        sum += horizontal[(sy * dw + x) * 4 + c] * syF[k];
                    }
                    dst[outRow + x * 4 + c] = ClampByte(sum);
                }
            }
        }
        return dst;
    }

    private static void CatmullRomWeights(double t, float[] w)
    {
        double t2 = t * t;
        double t3 = t2 * t;
        w[0] = (float)(-0.5 * t3 + t2 - 0.5 * t);
        w[1] = (float)(1.5 * t3 - 2.5 * t2 + 1.0);
        w[2] = (float)(-1.5 * t3 + 2.0 * t2 + 0.5 * t);
        w[3] = (float)(0.5 * t3 - 0.5 * t2);
    }

    /// <summary>Bilinear — used for stretch and for the blurred background upscale (§3.3).</summary>
    private static byte[] ResizeBilinear(byte[] src, int sw, int sh, int dw, int dh)
    {
        if (dw == sw && dh == sh) return (byte[])src.Clone();
        var dst = new byte[dw * dh * 4];
        double sxRatio = sw / (double)dw;
        double syRatio = sh / (double)dh;

        for (int y = 0; y < dh; y++)
        {
            double sy = (y + 0.5) * syRatio - 0.5;
            int y0 = (int)Math.Floor(sy);
            double fy = sy - y0;
            int y1 = Math.Clamp(y0 + 1, 0, sh - 1);
            y0 = Math.Clamp(y0, 0, sh - 1);

            int outRow = y * dw * 4;
            for (int x = 0; x < dw; x++)
            {
                double sx = (x + 0.5) * sxRatio - 0.5;
                int x0 = (int)Math.Floor(sx);
                double fx = sx - x0;
                int x1 = Math.Clamp(x0 + 1, 0, sw - 1);
                x0 = Math.Clamp(x0, 0, sw - 1);

                int i00 = (y0 * sw + x0) * 4;
                int i01 = (y0 * sw + x1) * 4;
                int i10 = (y1 * sw + x0) * 4;
                int i11 = (y1 * sw + x1) * 4;
                int o = outRow + x * 4;

                for (int c = 0; c < 4; c++)
                {
                    double top = src[i00 + c] * (1 - fx) + src[i01 + c] * fx;
                    double bot = src[i10 + c] * (1 - fx) + src[i11 + c] * fx;
                    dst[o + c] = (byte)Math.Clamp(top * (1 - fy) + bot * fy + 0.5, 0, 255);
                }
            }
        }
        return dst;
    }

    /// <summary>
    /// §3.3 three sliding-window box passes ≈ a Gaussian, on the ~360px buffer only.
    /// Running this directly on a 1920x1080 or 3840x2160 buffer is the mistake the spec
    /// calls out — this is what keeps blur_fill under the 300ms budget.
    /// </summary>
    private static void BoxBlur(byte[] px, int w, int h, int radius)
    {
        if (radius <= 0 || w <= 0 || h <= 0) return;
        var tmp = new byte[px.Length];
        for (int pass = 0; pass < 3; pass++)
        {
            BlurHorizontal(px, tmp, w, h, radius);
            BlurVertical(tmp, px, w, h, radius);
        }
    }

    private static void BlurHorizontal(byte[] src, byte[] dst, int w, int h, int r)
    {
        int window = r * 2 + 1;
        for (int y = 0; y < h; y++)
        {
            int row = y * w * 4;
            for (int c = 0; c < 4; c++)
            {
                int sum = 0;
                for (int x = -r; x <= r; x++)
                    sum += src[row + Math.Clamp(x, 0, w - 1) * 4 + c];
                for (int x = 0; x < w; x++)
                {
                    dst[row + x * 4 + c] = (byte)(sum / window);
                    int outIdx = Math.Clamp(x - r, 0, w - 1);
                    int inIdx = Math.Clamp(x + r + 1, 0, w - 1);
                    sum += src[row + inIdx * 4 + c] - src[row + outIdx * 4 + c];
                }
            }
        }
    }

    private static void BlurVertical(byte[] src, byte[] dst, int w, int h, int r)
    {
        int window = r * 2 + 1;
        for (int x = 0; x < w; x++)
        {
            int col = x * 4;
            for (int c = 0; c < 4; c++)
            {
                int sum = 0;
                for (int y = -r; y <= r; y++)
                    sum += src[Math.Clamp(y, 0, h - 1) * w * 4 + col + c];
                for (int y = 0; y < h; y++)
                {
                    dst[y * w * 4 + col + c] = (byte)(sum / window);
                    int outIdx = Math.Clamp(y - r, 0, h - 1);
                    int inIdx = Math.Clamp(y + r + 1, 0, h - 1);
                    sum += src[inIdx * w * 4 + col + c] - src[outIdx * w * 4 + col + c];
                }
            }
        }
    }

    private static byte ClampByte(float v) => (byte)Math.Clamp(v + 0.5f, 0f, 255f);

    // =====================================================================
    //  Output + cache
    // =====================================================================

    /// <summary>
    /// §3.5 lossless PNG. The stream is fully flushed and closed here — before the caller
    /// ever reaches IDesktopWallpaper — because applying while the writer is open causes a
    /// sharing violation or a black wallpaper (§6).
    /// </summary>
    private static async Task<byte[]> EncodePngAsync(byte[] pixels, int w, int h)
    {
        using var ras = new InMemoryRandomAccessStream();
        var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, ras);
        encoder.SetPixelData(
            BitmapPixelFormat.Bgra8,
            BitmapAlphaMode.Premultiplied,
            (uint)w, (uint)h, 96, 96,
            pixels);
        await encoder.FlushAsync();

        ras.Seek(0);
        var buffer = new byte[(int)ras.Size];
        var reader = new DataReader(ras);
        await reader.LoadAsync((uint)ras.Size);
        reader.ReadBytes(buffer);
        reader.Dispose();
        return buffer;
    }

    private static async Task SavePngAsync(byte[] pixels, int w, int h, string path, CancellationToken ct)
    {
        byte[] buffer = await EncodePngAsync(pixels, w, h);
        // WriteAllBytes opens, writes and closes — no handle survives this call, so the file
        // is complete and unlocked before IDesktopWallpaper is ever given the path (§6).
        File.WriteAllBytes(path, buffer);
    }

    /// <summary>§3.5 keep the newest <see cref="FilesToKeepPerMonitor"/> bakes per monitor.</summary>
    private static void Prune(int monitorIndex)
    {
        try
        {
            string prefix = $"baked_{monitorIndex}_";
            var files = Directory.Exists(CacheDirectory)
                ? Directory.GetFiles(CacheDirectory, "baked_*.png")
                    .Where(f => Path.GetFileName(f).StartsWith(prefix, StringComparison.Ordinal))
                    .Select(f => (Path: f, Time: File.GetLastWriteTimeUtc(f)))
                    .OrderByDescending(x => x.Time)
                    .ToList()
                : new List<(string Path, DateTime Time)>();

            for (int i = FilesToKeepPerMonitor; i < files.Count; i++)
            {
                try { File.Delete(files[i].Path); } catch { /* in use — retried next prune */ }
            }
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "WallpaperBaker.Prune");
        }
    }

    /// <summary>Stable 8-hex-char digest of the source + framing, so identical framing reuses a name.</summary>
    private static string ShortHash(WallpaperFraming framing)
    {
        string key = $"{framing.SourcePath}|{framing.FitMode}|{framing.Zoom:0.###}|" +
                     $"{framing.PanX:0.###}|{framing.PanY:0.###}|{framing.Rotation}|" +
                     $"{framing.FlipH}|{framing.BgColor}|{framing.BlurStrength}|{framing.BlurDim:0.###}";
        byte[] digest = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(digest, 0, 4).ToLowerInvariant();
    }

    private static BitmapRotation ToBitmapRotation(int rotation) => rotation switch
    {
        90 => BitmapRotation.Clockwise90Degrees,
        180 => BitmapRotation.Clockwise180Degrees,
        270 => BitmapRotation.Clockwise270Degrees,
        _ => BitmapRotation.None,
    };
}
