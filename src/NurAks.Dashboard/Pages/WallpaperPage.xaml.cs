using System.Runtime.InteropServices;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Microsoft.UI.Xaml.Navigation;
using NurAks.Common;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Dashboard.Controls;
using NurAks.Dashboard.ViewModels;
using NurAks.Wallpaper;
using Microsoft.UI.Xaml.Input;
using System.Runtime.InteropServices.WindowsRuntime;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace NurAks.Dashboard;

/// <summary>
/// Wallpaper browser page with live preview, pattern gallery, and quick settings.
/// Evidence: EdgeLightingPage.xaml.cs pattern for MVVM + Loaded/PropertyChanged hooks
/// Evidence: GA017-CP002 smoke-test trick: navigate in MainWindow ctor for headless XAML verification
/// </summary>
public sealed partial class WallpaperPage : Page
{
    private WallpaperViewModel ViewModel => (WallpaperViewModel)DataContext;
    private bool _loading;
    private bool _previewRendering; // Guard against overlapping timer ticks
    private string? _lastPreviewedPatternId;
    private Microsoft.UI.Xaml.Media.Imaging.BitmapSource? _previewBitmap;
    private InMemoryRandomAccessStream? _previewStream;
    private readonly DispatcherTimer _previewTimer = new() { Interval = TimeSpan.FromMilliseconds(1000.0 / 15) };
    private Border? _selectedCard;
    private DispatcherTimer? _tempTestTimer;

    // ---- §5 framing preview state
    /// <summary>Preview viewport height; width is derived from the selected monitor's aspect.</summary>
    private const double PreviewHeight = 340;
    private bool _framingRendering;
    private bool _framingDirty;
    private int _lastImageW;
    private int _lastImageH;
    private InMemoryRandomAccessStream? _framingStream;
    private bool _dragging;
    private Windows.Foundation.Point _dragLast;

    public WallpaperPage()
    {
        DebugLog.Log("[DEBUG] WallpaperPage: Constructor start");
        _loading = true;
        InitializeComponent();
        DebugLog.Log("[DEBUG] WallpaperPage: InitializeComponent done");
        DataContext = new WallpaperViewModel();
        DebugLog.Log("[DEBUG] WallpaperPage: DataContext set");
        RenderModeCombo.SelectedIndex = 0; // Default: Overlay Window (matches ViewModel default)
        GovernorModeCombo.SelectedIndex = 0; // Phase C: default Auto (matches config default)
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        _previewTimer.Tick += (s, e) => RefreshPreview();
        DebugLog.Log("[DEBUG] WallpaperPage: Constructor done");
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        DebugLog.Log("[DEBUG] WallpaperPage: OnLoaded ENTER");
        try
        {
            // Start async initialization — AvailablePatterns is set synchronously
            // inside InitializeAsync before the first await, so it is available
            // immediately for PopulatePatterns(). The hardware (WebSocket) connection
            // runs in the background and does NOT block the UI.
            DebugLog.Log("[DEBUG] WallpaperPage: starting ViewModel.InitializeAsync() (non-blocking)...");
            _ = ViewModel.InitializeAsync();

            DebugLog.Log("[DEBUG] WallpaperPage: calling PopulatePatterns()...");
            PopulatePatterns();
            DebugLog.Log("[DEBUG] WallpaperPage: PopulatePatterns done, children = " + PatternGallery.Children.Count);

            // Default: select first pattern for preview only — LIVE mode. Static mode must
            // not touch pattern state at all (no pattern data on the image page).
            if (!ViewModel.StaticMode && ViewModel.AvailablePatterns.Count > 0)
            {
                ViewModel.SelectPatternCommand.Execute(ViewModel.AvailablePatterns[0].Id);
            }

            // Preview box, 15 FPS timer and engine strip are driven by ONE mode-aware routine.
            DebugLog.Log("[DEBUG] WallpaperPage: SyncPreviewMode() ...");
            SyncPreviewMode();
            _loading = false;
            DebugLog.Log("[DEBUG] WallpaperPage: OnLoaded EXIT (hardware connecting in background)");

            _ = RefreshRecentsAsync();

            // P-017: the desktop's CURRENT background is an image too — surface it in the
            // recents strip (display only; it is not staged and does not flip the mode).
            _ = SeedCurrentWallpaperAsync();

            // Static mode on load: lock the preview to the real monitor and draw the staged
            // picture with the baker (Live mode leaves the pattern preview running instead).
            if (ViewModel.StaticMode)
            {
                ApplyFitModeUi();
                _ = ShowImagePreviewAsync(ViewModel.ImagePath ?? string.Empty);
            }
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[ERROR] WallpaperPage: OnLoaded FAILED: {ex.GetType().Name}: {ex.Message}");
            DebugLog.Log($"[ERROR] WallpaperPage: StackTrace: {ex.StackTrace}");
            StatusText.Text = $"Error: {ex.Message}";
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _previewTimer.Stop();
        _previewStream?.Dispose();
        _previewStream = null;
        _framingStream?.Dispose();
        _framingStream = null;
    }

    private void PopulatePatterns()
    {
        DebugLog.Log($"[DEBUG] PopulatePatterns: START, patterns count = {ViewModel.AvailablePatterns.Count}");
        PatternGallery.Children.Clear();
        foreach (var pattern in ViewModel.AvailablePatterns)
        {
            DebugLog.Log($"[DEBUG] PopulatePatterns: creating card for '{pattern.Name}' (id={pattern.Id})");
            Application.Current.Resources.TryGetValue("CardStrokeColorDefaultBrush", out var brushObj);
            var strokeBrush = brushObj as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);
            DebugLog.Log($"[DEBUG] PopulatePatterns: brush resolved = {strokeBrush != null}");

            var card = new Border
            {
                Width = 140,
                Height = 80,
                HorizontalAlignment = HorizontalAlignment.Left,
                CornerRadius = new CornerRadius(8),
                BorderBrush = strokeBrush,
                BorderThickness = new Thickness(2),
                IsTapEnabled = true,
                Background = new LinearGradientBrush(new Microsoft.UI.Xaml.Media.GradientStopCollection
                {
                    new Microsoft.UI.Xaml.Media.GradientStop { Offset = 0, Color = Windows.UI.Color.FromArgb(255, 40, 40, 60) },
                    new Microsoft.UI.Xaml.Media.GradientStop { Offset = 1, Color = Windows.UI.Color.FromArgb(255, 60, 60, 90) }
                }, 0)
            };
            card.Tapped += (s, e) => SelectPatternCard(pattern, card);

            var stack = new StackPanel { Spacing = 4, Padding = new Thickness(8) };
            var name = new TextBlock { Text = pattern.Name, Foreground = new SolidColorBrush(Microsoft.UI.Colors.White), FontSize = 12 };
            var category = new TextBlock { Text = pattern.Category.ToString(), Foreground = new SolidColorBrush(Microsoft.UI.Colors.LightGray), FontSize = 10, Opacity = 0.7 };
            var playButton = new Button { Content = "Edit", Tag = pattern.Id, Width = 100, Height = 24 };
            playButton.Click += (s, e) => ViewModel.NavigateToEditorCommand.Execute(pattern.Id);

            stack.Children.Add(name);
            stack.Children.Add(category);
            stack.Children.Add(playButton);
            card.Child = stack;

            PatternGallery.Children.Add(card);
            DebugLog.Log($"[DEBUG] PopulatePatterns: added card for '{pattern.Name}'");
        }
        DebugLog.Log($"[DEBUG] PopulatePatterns: END, total children = {PatternGallery.Children.Count}");
    }

    private void SelectPatternCard(WallpaperPatternInfo pattern, Border card)
    {
        // Static image page: the gallery is hidden, but never let a stray tap select a
        // pattern while the page is Static (pattern data must not reach this page).
        if (ViewModel.StaticMode) return;
        DebugLog.Log($"[DEBUG] SelectPatternCard: ENTER for '{pattern.Name}'");
        if (_selectedCard != null && _selectedCard != card)
        {
            Application.Current.Resources.TryGetValue("CardStrokeColorDefaultBrush", out var oldBrushObj);
            _selectedCard.BorderBrush = oldBrushObj as Brush ?? new SolidColorBrush(Microsoft.UI.Colors.Gray);
        }

        card.BorderBrush = new SolidColorBrush(Microsoft.UI.Colors.White);
        _selectedCard = card;

        ViewModel.SelectPatternCommand.Execute(pattern.Id);
        PreviewLoading.Visibility = Visibility.Visible;
        PreviewPlaceholder.Visibility = Visibility.Collapsed;
        DebugLog.Log($"[DEBUG] SelectPatternCard: loading={PreviewLoading?.Visibility}, placeholder={PreviewPlaceholder?.Visibility}, img={PreviewImage?.Visibility}, pattern={pattern.Id}");
        DebugLog.Log("[DEBUG] SelectPatternCard: calling RefreshPreview()");
        RefreshPreview();
        DebugLog.Log("[DEBUG] SelectPatternCard: EXIT");
    }

    /// <summary>
    /// Render one LIVE preview frame of the active pattern into the in-app Live Preview image.
    /// Uses the engine's shared Win2D device + a cached preview render target (the same
    /// WallpaperRenderer.Render path used by the full-screen overlay, just at 600x340).
    ///
    /// Fires at 15 FPS from the DispatcherTimer — each frame uses the advancing
    /// _previewClock time so shaders with time-based uniforms (Mandelbrot zoom,
    /// HexRing rotation, SDF tile morph) animate smoothly in the preview.
    ///
    /// Evidence: GA017-CP004 — GetPixelBytes GPU readback is the bottleneck; 15 FPS sufficient
    /// </summary>
    private async void RefreshPreview()
    {
        if (_previewRendering)
        {
            DebugLog.Log("[DEBUG] RefreshPreview: SKIP (already rendering)");
            return;
        }
        _previewRendering = true;
        try
        {
            DebugLog.Log($"[DEBUG] RefreshPreview: ENTER, SelectedPatternId={ViewModel.SelectedPatternId}");
            // STATIC MODE NEVER RENDERS A PATTERN — with or without a staged picture. The old
            // guard only bailed when an image was already staged, so a Static page with no image
            // kept drawing live patterns into the box: pattern data leaking onto the image page.
            if (ViewModel.StaticMode) return;

            if (string.IsNullOrEmpty(ViewModel.SelectedPatternId))
            {
                DebugLog.Log("[DEBUG] RefreshPreview: EXIT (no pattern selected)");
                return;
            }

            // Live preview: always render on each timer tick (15 FPS).
            // The time-based uniform in RenderPreviewFrame advances each frame,
            // creating smooth animation. The _previewRendering guard prevents overlap.
            _lastPreviewedPatternId = ViewModel.SelectedPatternId;

            const int w = 600, h = 340;
            DebugLog.Log($"[DEBUG] RefreshPreview: calling RenderPreview({w}, {h}) for '{ViewModel.SelectedPatternId}'...");
            var bytes = ViewModel.RenderPreview(w, h);
            DebugLog.Log($"[DEBUG] RefreshPreview: RenderPreview returned {bytes?.Length ?? 0} bytes");

            if (bytes is null || bytes.Length != w * h * 4)
            {
                DebugLog.Log("[DEBUG] RefreshPreview: EXIT (no bytes)");
                return;
            }

            DebugLog.Log($"[DEBUG] RefreshPreview: first 4 bytes = {bytes[0]},{bytes[1]},{bytes[2]},{bytes[3]}");

            var stream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                (uint)w, (uint)h,
                96, 96,
                bytes);
            await encoder.FlushAsync();
            stream.Seek(0);
            DebugLog.Log($"[DEBUG] RefreshPreview: encoded PNG, stream size = {stream.Size} bytes");

            // The switch can flip while we were awaiting the encoder — never land a pattern
            // frame on a page that has already gone Static.
            if (ViewModel.StaticMode)
            {
                stream.Dispose();
                return;
            }

            _previewStream?.Dispose();

            var bitmap = new BitmapImage();
            bitmap.SetSource(stream);
            _previewStream = stream;
            _previewBitmap = bitmap;
            PreviewImage.Source = _previewBitmap;
            PreviewLoading.Visibility = Visibility.Collapsed;
            PreviewPlaceholder.Visibility = Visibility.Collapsed;
            DebugLog.Log($"[DEBUG] RefreshPreview: EXIT (success), Pattern={ViewModel.SelectedPatternId}, ActualW={PreviewImage.ActualWidth}, ActualH={PreviewImage.ActualHeight}, SourceType={_previewBitmap?.GetType().Name}");
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[ERROR] RefreshPreview: {ex.GetType().Name}: {ex.Message}");
            DebugLog.Log($"[ERROR] RefreshPreview: StackTrace: {ex.StackTrace}");
        }
        finally
        {
            _previewRendering = false;
        }
    }

    // =====================================================================
    //  §5 MONITOR-LOCKED FRAMING PREVIEW
    //
    //  The preview is rendered by WallpaperBaker.RenderPreviewAsync at viewport size — the
    //  identical code path that produces the desktop file. Geometry therefore cannot drift:
    //  there is only one implementation of §2 in the product.
    // =====================================================================

    /// <summary>Locks the preview frame to the SELECTED monitor's aspect ratio (§5).</summary>
    private async Task SizePreviewToMonitorAsync()
    {
        if (ViewModel is null || FramingHost is null) return;

        if (ViewModel.Monitors.Count == 0)
            await ViewModel.LoadMonitorsAsync();

        PopulateMonitorCombo();
        ApplyMonitorAspect();
    }

    private void PopulateMonitorCombo()
    {
        if (MonitorCombo is null || ViewModel is null) return;

        int previous = MonitorCombo.SelectedIndex;
        MonitorCombo.Items.Clear();
        for (int i = 0; i < ViewModel.Monitors.Count; i++)
        {
            var m = ViewModel.Monitors[i];
            string label = m.Width > 0 ? $"{i + 1}: {m.Width}×{m.Height}" : $"{i + 1}";
            if (m.IsPrimary) label += " (primary)";
            MonitorCombo.Items.Add(new ComboBoxItem { Content = label, Tag = m });
        }
        if (MonitorCombo.Items.Count > 0)
            MonitorCombo.SelectedIndex =
                previous >= 0 && previous < MonitorCombo.Items.Count ? previous : 0;
    }

    private void ApplyMonitorAspect()
    {
        if (FramingHost is null) return;

        var mon = ViewModel?.SelectedMonitor;
        int mw = mon?.Width ?? 0, mh = mon?.Height ?? 0;
        if (mw <= 0 || mh <= 0) { mw = 16; mh = 9; }

        // §5 the frame's aspect is locked strictly to the monitor. Because every framing
        // value is normalised, identical ratios mean identical crops at any size — which is
        // what lets a 604x340 DIP preview represent a 1920x1080 physical bake exactly.
        double w = Math.Round(PreviewHeight * mw / (double)mh);
        FramingHost.Width = w;
        FramingHost.Height = PreviewHeight;
        PositionSafeZone();
    }

    /// <summary>§5 mock taskbar (48px) and icon column, scaled from physical to preview DIPs.</summary>
    private void PositionSafeZone()
    {
        if (SafeZoneCanvas is null || FramingHost is null) return;

        double vw = FramingHost.Width, vh = FramingHost.Height;
        SafeZoneCanvas.Width = vw;
        SafeZoneCanvas.Height = vh;

        var mon = ViewModel?.SelectedMonitor;
        int mw = mon?.Width ?? 0, mh = mon?.Height ?? 0;
        if (mw <= 0 || mh <= 0) { mw = 1920; mh = 1080; }

        double taskbarH = Math.Max(6, 48.0 * vh / mh);
        SafeTaskbar.Width = vw;
        SafeTaskbar.Height = taskbarH;
        SafeTaskbar.SetValue(Canvas.TopProperty, vh - taskbarH);

        double iconW = Math.Max(12, 96.0 * vw / mw);
        SafeIcons.Width = iconW;
        SafeIcons.Height = vh;
        SafeIcons.SetValue(Canvas.LeftProperty, 0);
        SafeIcons.SetValue(Canvas.TopProperty, 0);
    }

    /// <summary>Renders the current framing into the locked preview box.</summary>
    private async Task RenderFramingPreviewAsync()
    {
        if (ViewModel is null || FramedImage is null || FramingHost is null) return;
        if (!ViewModel.StaticMode) return;

        // Coalesce: a drag fires far faster than a bake completes.
        if (_framingRendering) { _framingDirty = true; return; }
        _framingRendering = true;
        try
        {
            var framing = ViewModel.BuildFraming();
            if (string.IsNullOrWhiteSpace(framing.SourcePath) || !File.Exists(framing.SourcePath))
            {
                FramedImage.Visibility = Visibility.Collapsed;
                PreviewHint.Visibility = Visibility.Visible;
                MetaText.Text = "No image selected";
                OrientationHint.Visibility = Visibility.Collapsed;
                return;
            }

            int vw = (int)Math.Round(FramingHost.Width);
            int vh = (int)Math.Round(FramingHost.Height);
            if (vw <= 0 || vh <= 0) return;

            var result = await WallpaperBaker.RenderPreviewAsync(framing, vw, vh);
            _lastImageW = result.ImageWidth;
            _lastImageH = result.ImageHeight;

            var stream = new InMemoryRandomAccessStream();
            var writer = new DataWriter(stream);
            writer.WriteBytes(result.Png);
            await writer.StoreAsync();
            stream.Seek(0);

            var bitmap = new BitmapImage();
            bitmap.SetSource(stream);

            _framingStream?.Dispose();
            _framingStream = stream;

            FramedImage.Source = bitmap;
            FramedImage.Visibility = Visibility.Visible;
            PreviewHint.Visibility = Visibility.Collapsed;

            UpdateMetadata(framing, result.ImageWidth, result.ImageHeight);
            PositionSafeZone();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "RenderFramingPreview");
            PreviewHint.Visibility = Visibility.Visible;
            PreviewHint.Text = $"Preview failed: {ex.Message}";
        }
        finally
        {
            _framingRendering = false;
            if (_framingDirty)
            {
                _framingDirty = false;
                _ = RenderFramingPreviewAsync();
            }
        }
    }

    /// <summary>§5 "filename • W×H • Portrait/Landscape" plus the orientation suggestion pill.</summary>
    private void UpdateMetadata(WallpaperFraming framing, int imageW, int imageH)
    {
        string name = System.IO.Path.GetFileName(framing.SourcePath);
        string orientation = WallpaperFramer.OrientationLabel(imageW, imageH);
        MetaText.Text = $"{name} • {imageW}×{imageH} • {orientation}";

        var mon = ViewModel?.SelectedMonitor;
        int mw = mon?.Width ?? 0, mh = mon?.Height ?? 0;
        bool hint = mw > 0 && mh > 0 && WallpaperFramer.NeedsOrientationHint(imageW, imageH, mw, mh);
        OrientationHint.Visibility = hint ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Keeps the Fit-segmented UI and the background-colour button in sync with the mode.</summary>
    private void ApplyFitModeUi()
    {
        if (ViewModel is null) return;

        bool contain = ViewModel.FitMode is WallpaperFitMode.Fit or WallpaperFitMode.Center;
        if (StaticBgButton is not null)
            StaticBgButton.Visibility = contain ? Visibility.Visible : Visibility.Collapsed;
        if (StaticBgPreview is not null)
            StaticBgPreview.Background = new SolidColorBrush(ViewModel.BackgroundColor);
        if (ZoomSlider is not null)
            ZoomSlider.IsEnabled = ViewModel.FitMode == WallpaperFitMode.Fill;
    }

    // ---- §5 quick controls -------------------------------------------------

    private void FitMode_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        if (sender is not ToggleButton btn || btn.Tag is not string tag) return;
        if (btn.Parent is not StackPanel row) return;

        foreach (var child in row.Children)
            if (child is ToggleButton other && !ReferenceEquals(other, btn))
                other.IsChecked = false;
        btn.IsChecked = true;

        if (!Enum.TryParse<WallpaperFitMode>(tag, out var mode)) return;
        ViewModel.FitMode = mode;
        ApplyFitModeUi();
        _ = RenderFramingPreviewAsync();
    }

    private void Align_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        if (sender is not FrameworkElement fe || fe.Tag is not string tag) return;
        if (!double.TryParse(tag, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var panY)) return;

        ViewModel.PanY = panY; // §5 snap panY to -1 / 0 / +1
        _ = RenderFramingPreviewAsync();
    }

    private void ZoomSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        ViewModel.Zoom = e.NewValue / 100.0; // slider is 100%–300%, contract wants a unit zoom
        if (ZoomLabel is not null) ZoomLabel.Text = $"{(int)e.NewValue}%";
        _ = RenderFramingPreviewAsync();
    }

    private void Rotate_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        ViewModel.Rotation = (ViewModel.Rotation + 90) % 360; // §1 restricted to 0|90|180|270
        _ = RenderFramingPreviewAsync();
    }

    // Wired to Click, not Toggled: WinUI's ToggleButton has no Toggled event.
    private void FlipToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        ViewModel.FlipH = FlipToggle?.IsChecked == true;
        _ = RenderFramingPreviewAsync();
    }

    private void SafeZone_Changed(object sender, RoutedEventArgs e)
    {
        if (SafeZoneCanvas is null) return;
        bool on = SafeZoneCheck?.IsChecked == true;
        SafeZoneCanvas.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        if (on) PositionSafeZone();
    }

    private void Monitor_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || ViewModel is null) return;
        if (MonitorCombo?.SelectedItem is not ComboBoxItem item || item.Tag is not DesktopMonitor mon)
            return;

        ViewModel.SelectedMonitor = mon;
        ViewModel.TargetMonitorId = string.IsNullOrEmpty(mon.MonitorID)
            ? WallpaperFraming.MonitorAll
            : mon.MonitorID;

        ApplyMonitorAspect();
        _ = RenderFramingPreviewAsync();
    }

    // ---- §5 drag to pan ----------------------------------------------------

    private void FramingHost_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (_loading || ViewModel is null || !ViewModel.StaticMode) return;
        if (string.IsNullOrEmpty(ViewModel.ImagePath)) return;

        _dragging = true;
        _dragLast = e.GetCurrentPoint(FramingHost).Position;
        FramingHost.CapturePointer(e.Pointer);
        e.Handled = true;
    }

    private void FramingHost_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging || ViewModel is null || FramingHost is null) return;

        var pos = e.GetCurrentPoint(FramingHost).Position;
        double dx = pos.X - _dragLast.X;
        double dy = pos.Y - _dragLast.Y;
        if (Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5) return;
        _dragLast = pos;

        var framing = ViewModel.BuildFraming();
        double vw = FramingHost.Width, vh = FramingHost.Height;
        if (vw <= 0 || vh <= 0 || _lastImageW <= 0) return;

        // The overflow that bounds the drag comes from the SAME framer the baker used.
        var rect = WallpaperFramer.Compute(framing.FitMode, _lastImageW, _lastImageH,
            vw, vh, framing.Zoom, framing.PanX, framing.PanY);
        var (panX, panY) = WallpaperFramer.PanFromDrag(
            framing.PanX, framing.PanY, dx, dy, rect.OverflowX, rect.OverflowY);

        if (panX == framing.PanX && panY == framing.PanY) return;
        ViewModel.PanX = panX;
        ViewModel.PanY = panY;
        _ = RenderFramingPreviewAsync();
        e.Handled = true;
    }

    private void FramingHost_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (!_dragging) return;
        _dragging = false;
        try { FramingHost.ReleasePointerCapture(e.Pointer); } catch { /* already released */ }
    }

    private void OpacitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading) return;
        ViewModel.Opacity = (int)e.NewValue;
    }

    private void IntensitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading) return;
        ViewModel.Intensity = (int)e.NewValue;
    }

    /// <summary>
    /// WinUI3 desktop pickers must be bound to an HWND or they fail with E_ACCESSDENIED.
    /// QI for IInitializeWithWindow (3E68D4BD-7135-4D10-8018-9FB6D9F33713) and hand over the
    /// main window handle — same pattern every WinUI3 desktop app uses.
    /// </summary>
    // IID from the Windows SDK itself — ShObjIdl_core.h line 32583 and the .idl both say
    // uuid(3E68D4BD-7135-4D10-8018-9FB6D9F33FA1). The widely copied ...33713 value is wrong:
    // QI failed with E_NOINTERFACE and the picker never opened ("Specified cast is not valid").
    [ComImport, Guid("3E68D4BD-7135-4D10-8018-9FB6D9F33FA1"),
     InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IInitializeWithWindow
    {
        void Initialize([In] IntPtr hwnd);
    }

    /// <summary>
    /// This CsWinRT build has no WinRT.WindowNative, so resolve our own top-level window by
    /// PID: visible, not a tool window (the wallpaper overlay is WS_EX_TOOLWINDOW, the IME
    /// windows are hidden), largest area wins — that is the main window.
    /// </summary>
    private const int GWL_EXSTYLE = -20;
    private const long WS_EX_TOOLWINDOW = 0x00000080L;

    [StructLayout(LayoutKind.Sequential)]
    private struct WinRect { public int Left, Top, Right, Bottom; }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lp);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr h, int idx);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out WinRect r);

    private static IntPtr FindMainWindowHandle()
    {
        IntPtr best = IntPtr.Zero;
        long bestArea = 0;
        uint self = (uint)Environment.ProcessId;
        EnumWindows((h, _) =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (pid != self || !IsWindowVisible(h)) return true;
            if ((GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64() & WS_EX_TOOLWINDOW) != 0) return true;
            if (!GetWindowRect(h, out WinRect r)) return true;
            long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
            if (area > bestArea) { bestArea = area; best = h; }
            return true;
        }, IntPtr.Zero);
        return best;
    }

    private async void PickImageButton_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            IntPtr hwnd = FindMainWindowHandle();
            if (hwnd == IntPtr.Zero)
            {
                StatusText.Text = "Could not resolve the main window handle";
                return;
            }

            var picker = new Windows.Storage.Pickers.FileOpenPicker();
            WinRT.CastExtensions.As<IInitializeWithWindow>(picker).Initialize(hwnd);

            picker.SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.PicturesLibrary;
            foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".bmp", ".webp", ".gif" })
                picker.FileTypeFilter.Add(ext);

            var file = await picker.PickSingleFileAsync();
            if (file is null)
            {
                StatusText.Text = "Image selection cancelled";
                return;
            }

            await ViewModel.SetImageCommand.ExecuteAsync(file.Path);
            await ShowImagePreviewAsync(file.Path);
            StatusText.Text = ViewModel.StatusMessage;
            await RefreshRecentsAsync();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "PickImageButton");
            StatusText.Text = $"Image picker failed: {ex.Message}";
        }
    }

    private void ClearImageButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ClearImageCommand.Execute(null);
        ImagePathText.Text = "No image selected — the desktop keeps its current background.";
        _ = RenderFramingPreviewAsync(); // back to the empty-state hint
        StatusText.Text = ViewModel.StatusMessage;
    }

    /// <summary>
    /// §5 shows a staged picture in the MONITOR-LOCKED preview. There is no second thumbnail
    /// and no hand-rolled bitmap path: the frame is rendered by WallpaperBaker at preview
    /// resolution, so the pixels on screen are produced by the same code that bakes the file
    /// Windows receives. That identity — not a matching formula copied twice — is the
    /// WYSIWYG guarantee.
    /// </summary>
    private async Task ShowImagePreviewAsync(string path)
    {
        try
        {
            await SizePreviewToMonitorAsync();
            if (!string.IsNullOrEmpty(path)) ImagePathText.Text = path;
            await RenderFramingPreviewAsync();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "ShowImagePreview");
            StatusText.Text = $"Preview failed: {ex.Message}";
        }
    }

    /// <summary>Rebuilds the "Recent wallpapers" strip from the view model's last-10 list.</summary>
    private async Task RefreshRecentsAsync()
    {
        if (RecentList is null || RecentPanel is null) return;

        RecentList.Children.Clear();
        foreach (var path in ViewModel.RecentImages)
        {
            if (!System.IO.File.Exists(path)) continue;

            var button = new Button { Tag = path, Width = 104, Height = 58, Padding = new Thickness(0) };
            try
            {
                var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
                using (var stream = await file.OpenAsync(Windows.Storage.FileAccessMode.Read))
                {
                    var bmp = new BitmapImage();
                    bmp.SetSource(stream);
                    button.Content = new Image
                    {
                        Source = bmp,
                        Width = 104,
                        Height = 58,
                        Stretch = Stretch.UniformToFill
                    };
                }
            }
            catch (Exception ex)
            {
                DebugLog.LogError(ex, "RefreshRecents");
                button.Content = new TextBlock
                {
                    Text = System.IO.Path.GetFileName(path),
                    FontSize = 10,
                    TextWrapping = TextWrapping.Wrap
                };
            }

            var local = path;
            button.Click += (s, e) => { _ = SelectRecentAsync(local); };
            RecentList.Children.Add(button);
        }

        RecentPanel.Visibility = RecentList.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>
    /// P-017 asks for the current desktop background to appear in Recents. It is read from
    /// the shell (IDesktopWallpaper per monitor, SPI fallback), added to the last-10 list and
    /// the strip is rebuilt — display only, nothing is staged.
    /// </summary>
    private async Task SeedCurrentWallpaperAsync()
    {
        try
        {
            if (ViewModel is null) return;
            string? current = await ViewModel.GetCurrentWallpaperAsync();
            if (string.IsNullOrWhiteSpace(current)) return;

            ViewModel.SurfaceRecent(current);
            DebugLog.Log($"[WallpaperPage] current wallpaper surfaced in recents: {current}");
            await RefreshRecentsAsync();
        }
        catch (Exception ex)
        {
            DebugLog.LogError(ex, "SeedCurrentWallpaper");
        }
    }

    /// <summary>Clicking a recent thumbnail stages it (and flips to Static) and previews it.</summary>
    private async Task SelectRecentAsync(string path)
    {
        await ViewModel.SetImageCommand.ExecuteAsync(path);
        await ShowImagePreviewAsync(path);
        StatusText.Text = ViewModel.StatusMessage;
        await RefreshRecentsAsync();
    }

    /// <summary>
    /// Single source of truth for what the preview box shows, driven by the Live/Static switch.
    ///
    /// LIVE   -> the 15 FPS pattern timer runs and RefreshPreview draws the selected pattern.
    /// STATIC -> the timer is stopped, every pattern frame is dropped and the box shows the
    ///           staged picture (or a static placeholder). No FPS readout, no governor strip
    ///           and no pattern pixels survive here — this is what "no pattern data leak on
    ///           the static image page" means in code.
    /// </summary>
    private void SyncPreviewMode()
    {
        if (ViewModel is null || PreviewImage is null || PreviewPlaceholder is null ||
            PreviewPlaceholderText is null || TierText is null || PreviewLoading is null)
            return;

        bool stat = ViewModel.StaticMode;

        // Engine telemetry (governor / FPS / layer capability) is Live-only.
        TierText.Visibility = stat ? Visibility.Collapsed : Visibility.Visible;
        if (LayerText is not null)
            LayerText.Visibility = stat ? Visibility.Collapsed : Visibility.Visible;

        // §5: ONE preview frame. In Static the pattern preview box is hidden entirely and the
        // monitor-locked framing preview inside the image card takes over.
        if (PreviewContainer is not null)
            PreviewContainer.Visibility = stat ? Visibility.Collapsed : Visibility.Visible;

        if (stat)
        {
            _previewTimer.Stop();
            DropPatternFrame();
            PreviewLoading.Visibility = Visibility.Collapsed;

            if (!string.IsNullOrEmpty(ViewModel.ImagePath))
            {
                PreviewPlaceholder.Visibility = Visibility.Collapsed;
                _ = ShowImagePreviewAsync(ViewModel.ImagePath);
            }
            else
            {
                PreviewPlaceholderText.Text = "Choose an image to preview";
                PreviewPlaceholder.Visibility = Visibility.Visible;
            }
        }
        else
        {
            // Back to Live: clear the staged picture out of the box and resume pattern frames.
            PreviewImage.Source = null;
            PreviewPlaceholderText.Text = "Select a pattern to preview";
            PreviewPlaceholder.Visibility = Visibility.Visible;
            PreviewLoading.Visibility = Visibility.Collapsed;
            _previewTimer.Stop();
            _previewTimer.Start();
            RefreshPreview();
        }
    }

    /// <summary>Releases the pattern preview frame so no live-pattern pixels stay in the box.</summary>
    private void DropPatternFrame()
    {
        _previewStream?.Dispose();
        _previewStream = null;
        _previewBitmap = null;
        PreviewImage.Source = null;
    }

    /// <summary>
    /// Live/Static switch: Static hides the pattern-only controls so Apply is unambiguous —
    /// in Static mode it writes the picked picture, in Live mode it drives the pattern engine.
    /// </summary>
    private void ModeSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (SettingsGrid is null || ApplyButton is null || FramedImage is null) return;

        bool stat = ViewModel.StaticMode;
        SettingsGrid.Visibility = stat ? Visibility.Collapsed : Visibility.Visible;
        ImageCard.Visibility = stat ? Visibility.Visible : Visibility.Collapsed;
        ApplyButton.Content = stat ? "Apply Image" : "Apply Wallpaper";

        // Preview box, timer, placeholder text and engine strip: one mode-aware routine.
        SyncPreviewMode();

        if (stat)
        {
            // Entering Static: lock the frame to the monitor and draw the staged picture.
            ApplyFitModeUi();
            _ = ShowImagePreviewAsync(ViewModel.ImagePath ?? string.Empty);
        }

        StatusText.Text = stat
            ? (string.IsNullOrEmpty(ViewModel.ImagePath)
                ? "Static mode — choose an image, then press Apply"
                : $"Static mode — press Apply to set {System.IO.Path.GetFileName(ViewModel.ImagePath)}")
            : "Live mode — Apply starts the pattern engine";
    }

    private async void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        await ViewModel.ApplyWallpaperConfigCommand.ExecuteAsync(null);
        await RefreshRecentsAsync();
        if (BakeStatusText is not null) BakeStatusText.Text = ViewModel.BakeStatus;
    }

    /// <summary>§5 Revert — restores the snapshot taken immediately before the last apply.</summary>
    private async void RevertButton_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel is null) return;
        await ViewModel.RevertWallpaperCommand.ExecuteAsync(null);
        if (BakeStatusText is not null) BakeStatusText.Text = string.Empty;
    }

    private void ToggleToggle_Click(object sender, RoutedEventArgs e)
    {
        // Toggle only changes state — does NOT apply wallpaper.
        // User must click "Apply Wallpaper" to start the wallpaper engine.
        ViewModel.ToggleWallpaperCommand.Execute(null);
        // Update button text directly because OnPropertyChanged is suppressed for
        // this property in the headless environment (ViewModelBase.cs:73-80).
        ToggleToggle.Content = ViewModel.IsWallpaperEnabled ? "Enabled" : "Disabled";
    }

    private void RgbModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (RgbModeCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out var mode))
        {
            ViewModel.RgbMode = (RgbMode)mode;
        }
    }

    private void QualityCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (QualityCombo.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<WallpaperQuality>(item.Content?.ToString(), out var quality))
        {
            ViewModel.Quality = quality;
        }
    }

    private void GovernorModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (GovernorModeCombo.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<WallpaperGovernorMode>(item.Tag?.ToString(), out var mode))
        {
            ViewModel.GovernorMode = mode;
        }
    }

    private void RenderModeCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (RenderModeCombo.SelectedItem is ComboBoxItem item &&
            Enum.TryParse<WallpaperRenderMode>(item.Tag?.ToString() ?? "", out var mode))
        {
            ViewModel.RenderMode = mode;
        }
    }

    private async void BgColorButton_Click(object sender, RoutedEventArgs e)
    {
        var color = await Controls.ColorPickerDialog.PickColorAsync(
            this.XamlRoot, "Select Background Color", ViewModel.BackgroundColor);
        if (color.HasValue)
        {
            ViewModel.BackgroundColor = color.Value;
            BgColorPreview.Background = new SolidColorBrush(color.Value);
            DebugLog.Log($"[DEBUG] BgColorButton_Click: color = {color.Value}");
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        // Sync preview background color swatch with ViewModel
        if (BgColorPreview != null)
        {
            BgColorPreview.Background = new SolidColorBrush(ViewModel.BackgroundColor);
        }
        if (StaticBgPreview != null)
        {
            StaticBgPreview.Background = new SolidColorBrush(ViewModel.BackgroundColor);
        }
    }
}
