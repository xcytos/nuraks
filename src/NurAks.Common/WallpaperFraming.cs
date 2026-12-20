using System.Text.Json;
using System.Text.Json.Serialization;

namespace NurAks.Common;

/// <summary>
/// Fit modes from docs/wallpaper/next-ticket-set.txt §1.
/// Tile is part of the state contract but deliberately NOT part of the UI segmented
/// control (§5 lists only Fill, Blur Fill, Fit, Stretch, Center).
/// </summary>
[JsonConverter(typeof(WallpaperFitModeConverter))]
public enum WallpaperFitMode
{
    Fill,
    BlurFill,
    Fit,
    Stretch,
    Center,
    Tile,
}

/// <summary>
/// §1 Shared State Contract — the SINGLE SOURCE OF TRUTH for framing.
///
/// Every value here is RESOLUTION-INDEPENDENT (normalised pan, unit zoom, degrees of
/// rotation). Nothing about a specific canvas or monitor size is stored, so the UI preview
/// and the backend baker can both run the identical formula from §2 and produce identical
/// crops. Pixel offsets are never passed to the backend.
/// </summary>
public sealed class WallpaperFraming
{
    public const string MonitorAll = "ALL";
    public const string MonitorSpan = "SPAN";

    /// <summary>Absolute Win32 path of the source picture (never a \\?\ extended path).</summary>
    public string SourcePath { get; set; } = string.Empty;

    /// <summary>ALL | SPAN | an IDesktopWallpaper device path.</summary>
    public string TargetMonitorId { get; set; } = MonitorAll;

    public WallpaperFitMode FitMode { get; set; } = WallpaperFitMode.Fill;

    /// <summary>Clamped to [1.0, 3.0] for Fill; locked to 1.0 for Stretch and Tile.</summary>
    public double Zoom { get; set; } = 1.0;

    /// <summary>Clamped to [-1.0, 1.0]. 0 = centred, -1 = top/left aligned, +1 = bottom/right.</summary>
    public double PanX { get; set; }

    /// <summary>Clamped to [-1.0, 1.0]. Snapped by the Quick Align buttons to -1 / 0 / +1.</summary>
    public double PanY { get; set; }

    /// <summary>Restricted to 0 | 90 | 180 | 270.</summary>
    public int Rotation { get; set; }

    public bool FlipH { get; set; }

    /// <summary>Solid backdrop for Fit / Center (and the letterbox areas of every mode).</summary>
    public string BgColor { get; set; } = "#0E0E10";

    /// <summary>0-100; mapped to the 8-14px small-buffer blur radius of §3.3.</summary>
    public int BlurStrength { get; set; } = 35;

    /// <summary>0-1; alpha of the contrast overlay drawn over the blurred background pass.</summary>
    public double BlurDim { get; set; } = 0.25;

    public WallpaperFraming Clone() => (WallpaperFraming)MemberwiseClone();

    /// <summary>
    /// §1 clamps. Every producer (UI slider, JSON load, API caller) runs this before the
    /// value is used, so out-of-range input can never reach the framer or the baker.
    /// </summary>
    public void Clamp()
    {
        PanX = Math.Clamp(PanX, -1.0, 1.0);
        PanY = Math.Clamp(PanY, -1.0, 1.0);

        Zoom = FitMode is WallpaperFitMode.Stretch or WallpaperFitMode.Tile
            ? 1.0
            : Math.Clamp(Zoom, 1.0, 3.0);

        Rotation = ((Rotation % 360) + 360) % 360;
        if (Rotation is not (0 or 90 or 180 or 270)) Rotation = 0;

        BlurStrength = Math.Clamp(BlurStrength, 0, 100);
        BlurDim = Math.Clamp(BlurDim, 0.0, 1.0);

        if (string.IsNullOrWhiteSpace(TargetMonitorId)) TargetMonitorId = MonitorAll;
        // Guardrail §6: never hand IDesktopWallpaper an extended-length path.
        if (SourcePath.StartsWith(@"\\?\", StringComparison.Ordinal))
            SourcePath = SourcePath.Substring(4);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = false,
        DefaultIgnoreCondition = JsonIgnoreCondition.Never,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static WallpaperFraming FromJson(string json)
    {
        var framing = JsonSerializer.Deserialize<WallpaperFraming>(json, JsonOptions) ?? new WallpaperFraming();
        framing.Clamp();
        return framing;
    }

    /// <summary>#RRGGBB (or #RGB) → 0xAARRGGBB. Falls back to black on malformed input.</summary>
    public uint ParseBgColor()
    {
        var s = (BgColor ?? string.Empty).Trim().TrimStart('#');
        try
        {
            if (s.Length == 3)
                s = $"{s[0]}{s[0]}{s[1]}{s[1]}{s[2]}{s[2]}";
            if (s.Length != 6) return 0xFF000000;
            uint rgb = Convert.ToUInt32(s, 16);
            return 0xFF000000u | rgb;
        }
        catch
        {
            return 0xFF000000;
        }
    }
}

/// <summary>
/// §2 Exact Framing &amp; Coordinate Math — THE WYSIWYG GUARANTEE.
///
/// Both the UI preview (canvas W_c x H_c) and the backend baker (monitor W_m x H_m) call
/// these functions with their own viewport size and the SAME resolution-independent framing
/// state. Geometry is therefore identical by construction; only the resampling kernel may
/// differ, which is sub-pixel.
///
/// (W_i, H_i) are always POST-rotation dimensions — see <see cref="RotatedSize"/>.
/// </summary>
public static class WallpaperFramer
{
    public const double PanMin = -1.0;
    public const double PanMax = 1.0;
    public const double ZoomMin = 1.0;
    public const double ZoomMax = 3.0;

    /// <summary>§2: (W_i, H_i) after user rotation. EXIF orientation is applied before this.</summary>
    public static (int W, int H) RotatedSize(int width, int height, int rotation)
        => rotation is 90 or 270 ? (height, width) : (width, height);

    /// <summary>§2 fill (Cover + pan/zoom) — the exact published formula, not an approximation.</summary>
    public static DrawRect ComputeFill(double imageW, double imageH, double viewW, double viewH,
        double zoom, double panX, double panY)
    {
        if (imageW <= 0 || imageH <= 0 || viewW <= 0 || viewH <= 0)
            return new DrawRect(0, 0, Math.Max(viewW, 0), Math.Max(viewH, 0), 0, 0);

        double scale = Math.Max(viewW / imageW, viewH / imageH) * zoom;
        double drawW = imageW * scale;
        double drawH = imageH * scale;
        double overflowX = Math.Max(0, drawW - viewW);
        double overflowY = Math.Max(0, drawH - viewH);
        double drawX = -(overflowX / 2) * (1 + panX);
        double drawY = -(overflowY / 2) * (1 + panY);
        return new DrawRect(drawX, drawY, drawW, drawH, overflowX, overflowY);
    }

    /// <summary>§2 fit (Contain + solid background) — centred, no pan applied.</summary>
    public static DrawRect ComputeFit(double imageW, double imageH, double viewW, double viewH)
    {
        if (imageW <= 0 || imageH <= 0 || viewW <= 0 || viewH <= 0)
            return new DrawRect(0, 0, Math.Max(viewW, 0), Math.Max(viewH, 0), 0, 0);

        double scale = Math.Min(viewW / imageW, viewH / imageH);
        double drawW = imageW * scale;
        double drawH = imageH * scale;
        return new DrawRect((viewW - drawW) / 2, (viewH - drawH) / 2, drawW, drawH, 0, 0);
    }

    /// <summary>
    /// §2 centre (natural size, centred, pan only acts when the image overflows) — this is
    /// what Windows' "Center" position does, and it is why Align Top is meaningful here too.
    /// </summary>
    public static DrawRect ComputeCenter(double imageW, double imageH, double viewW, double viewH,
        double panX, double panY)
    {
        if (imageW <= 0 || imageH <= 0 || viewW <= 0 || viewH <= 0)
            return new DrawRect(0, 0, Math.Max(viewW, 0), Math.Max(viewH, 0), 0, 0);

        double drawW = imageW;
        double drawH = imageH;
        double overflowX = Math.Max(0, drawW - viewW);
        double overflowY = Math.Max(0, drawH - viewH);
        double drawX = overflowX > 0 ? -(overflowX / 2) * (1 + panX) : (viewW - drawW) / 2;
        double drawY = overflowY > 0 ? -(overflowY / 2) * (1 + panY) : (viewH - drawH) / 2;
        return new DrawRect(drawX, drawY, drawW, drawH, overflowX, overflowY);
    }

    /// <summary>§2 stretch — the image is forced to the viewport, pan/zoom are meaningless.</summary>
    public static DrawRect ComputeStretch(double viewW, double viewH)
        => new(0, 0, viewW, viewH, 0, 0);

    /// <summary>
    /// §2 blur_fill background pass: fill math at a fixed 1.05 zoom so the blurred layer
    /// always reaches past the viewport edges (never a seam).
    /// </summary>
    public static DrawRect ComputeBlurFillBackground(double imageW, double imageH, double viewW, double viewH)
        => ComputeFill(imageW, imageH, viewW, viewH, 1.05, 0, 0);

    /// <summary>
    /// The single entry point both renderers use. BlurFill returns the FOREGROUND rect
    /// (fit maths) — callers ask for <see cref="ComputeBlurFillBackground"/> separately for
    /// the ambient layer, exactly as §2 defines the two passes.
    /// </summary>
    public static DrawRect Compute(WallpaperFitMode mode, double imageW, double imageH,
        double viewW, double viewH, double zoom, double panX, double panY)
        => mode switch
        {
            WallpaperFitMode.Fit => ComputeFit(imageW, imageH, viewW, viewH),
            WallpaperFitMode.Stretch => ComputeStretch(viewW, viewH),
            WallpaperFitMode.Center => ComputeCenter(imageW, imageH, viewW, viewH, panX, panY),
            WallpaperFitMode.BlurFill => ComputeFit(imageW, imageH, viewW, viewH),
            WallpaperFitMode.Tile => ComputeCenter(imageW, imageH, viewW, viewH, 0, 0),
            _ => ComputeFill(imageW, imageH, viewW, viewH, zoom, panX, panY),
        };

    /// <summary>
    /// §2 pointer drag delta → normalised pan. Because drawX = -overflowX/2 * (1 + panX),
    /// moving the image by +deltaX pixels means panX must DECREASE by 2*deltaX/overflowX.
    /// An axis with no overflow cannot be panned, so it is left untouched rather than
    /// accumulating a meaningless value.
    /// </summary>
    public static (double PanX, double PanY) PanFromDrag(double panX, double panY,
        double deltaX, double deltaY, double overflowX, double overflowY)
    {
        double nx = panX;
        double ny = panY;
        if (overflowX > 0) nx = Math.Clamp(panX - (2 * deltaX / overflowX), PanMin, PanMax);
        if (overflowY > 0) ny = Math.Clamp(panY - (2 * deltaY / overflowY), PanMin, PanMax);
        return (nx, ny);
    }

    /// <summary>§5 metadata strip: portrait/landscape judged against the image's own axes.</summary>
    public static string OrientationLabel(int width, int height)
        => height > width ? "Portrait" : width > height ? "Landscape" : "Square";

    /// <summary>§5 suggestion pill — image orientation opposes the display orientation.</summary>
    public static bool NeedsOrientationHint(int imageW, int imageH, int viewW, int viewH)
        => viewW > 0 && viewH > 0 && imageW > 0 && imageH > 0 &&
           ((imageH > imageW) != (viewH > viewW));
}

/// <summary>A viewport-relative rectangle produced by <see cref="WallpaperFramer"/>.</summary>
public readonly record struct DrawRect(double X, double Y, double W, double H, double OverflowX, double OverflowY)
{
    public double Right => X + W;
    public double Bottom => Y + H;
    public bool IsEmpty => W <= 0 || H <= 0;
}

/// <summary>Serialises <see cref="WallpaperFitMode"/> with the exact tokens of the §1 contract.</summary>
public sealed class WallpaperFitModeConverter : JsonConverter<WallpaperFitMode>
{
    public override WallpaperFitMode Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        var token = reader.GetString()?.Trim().ToLowerInvariant() ?? string.Empty;
        return token switch
        {
            "fill" => WallpaperFitMode.Fill,
            "blur_fill" or "blurfill" or "blur-fill" => WallpaperFitMode.BlurFill,
            "fit" => WallpaperFitMode.Fit,
            "stretch" => WallpaperFitMode.Stretch,
            "center" or "centre" => WallpaperFitMode.Center,
            "tile" => WallpaperFitMode.Tile,
            _ => WallpaperFitMode.Fill,
        };
    }

    public override void Write(Utf8JsonWriter writer, WallpaperFitMode value, JsonSerializerOptions options)
        => writer.WriteStringValue(value switch
        {
            WallpaperFitMode.BlurFill => "blur_fill",
            WallpaperFitMode.Center => "center",
            _ => value.ToString().ToLowerInvariant(),
        });
}
