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

            // Default: select first pattern for preview only.
            if (ViewModel.AvailablePatterns.Count > 0)
            {
                ViewModel.SelectPatternCommand.Execute(ViewModel.AvailablePatterns[0].Id);
            }

            DebugLog.Log("[DEBUG] WallpaperPage: calling UpdateFpsDisplay()...");
            UpdateFpsDisplay();

            DebugLog.Log("[DEBUG] WallpaperPage: starting preview timer...");
            _previewTimer.Start();
            _loading = false;
            DebugLog.Log("[DEBUG] WallpaperPage: OnLoaded EXIT (hardware connecting in background)");

            // TEMP TEST CODE — auto-apply wallpaper after 2 seconds
            DebugLog.Log("[TEMP] Scheduling auto-apply...");
            _ = AutoApplyTempAsync();
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[ERROR] WallpaperPage: OnLoaded FAILED: {ex.GetType().Name}: {ex.Message}");
            DebugLog.Log($"[ERROR] WallpaperPage: StackTrace: {ex.StackTrace}");
            StatusText.Text = $"Error: {ex.Message}";
        }
    }

    private async Task AutoApplyTempAsync()
    {
        await Task.Delay(2000);
        DebugLog.Log("[TEMP] Auto-applying wallpaper...");
        try
        {
            if (!ViewModel.IsWallpaperEnabled)
                ViewModel.ToggleWallpaperCommand.Execute(null);
            ViewModel.ApplyWallpaperConfigCommand.Execute(null);
            DebugLog.Log("[TEMP] ApplyWallpaperConfigCommand executed");
        }
        catch (Exception ex)
        {
            DebugLog.Log($"[TEMP] Auto-apply FAILED: {ex.GetType().Name}: {ex.Message}");
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        _fpsCts?.Cancel();
        _previewTimer.Stop();
        _previewStream?.Dispose();
        _previewStream = null;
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

    private void ApplyButton_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.ApplyWallpaperConfigCommand.Execute(null);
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

    private void FpsCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (FpsCombo.SelectedItem is ComboBoxItem item &&
            int.TryParse(item.Tag?.ToString(), out var fps))
        {
            ViewModel.TargetFps = fps;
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

    private CancellationTokenSource? _fpsCts;

    private async void UpdateFpsDisplay()
    {
        _fpsCts = new CancellationTokenSource();
        try
        {
            while (!_fpsCts.Token.IsCancellationRequested)
            {
                await Task.Delay(500, _fpsCts.Token);
                FpsText.Text = $"FPS: {ViewModel.CurrentFps:F0}";
                StatusText.Text = ViewModel.StatusMessage;
            }
        }
        catch { /* ignore */ }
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
    }
}
