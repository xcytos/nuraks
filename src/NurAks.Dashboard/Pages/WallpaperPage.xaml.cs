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

            _ = RefreshRecentsAsync();

            // Coming back in Static mode: the preview box must show the stored image, not the
            // live pattern the timer would otherwise draw.
            if (ViewModel.StaticMode && !string.IsNullOrEmpty(ViewModel.ImagePath))
                _ = ShowImagePreviewAsync(ViewModel.ImagePath);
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
            // Static mode with a staged picture: the preview shows THAT picture and the
            // 15 FPS pattern timer must not overwrite it.
            if (ViewModel.StaticMode && !string.IsNullOrEmpty(ViewModel.ImagePath)) return;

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
        ImagePreview.Source = null;
        ImagePreview.Visibility = Visibility.Collapsed;
        ImagePlaceholder.Visibility = Visibility.Visible;
        ImagePathText.Text = "No image selected — the desktop keeps its current background.";
        StatusText.Text = ViewModel.StatusMessage;
    }

    /// <summary>Shows a staged picture in the Live Preview box (decodes via WinRT so the
    /// stream stays valid for lazy decode).</summary>
    private async Task ShowImagePreviewAsync(string path)
    {
        try
        {
            var file = await Windows.Storage.StorageFile.GetFileFromPathAsync(path);
            using (var stream = await file.OpenAsync(Windows.Storage.FileAccessMode.Read))
            {
                var bitmap = new BitmapImage();
                bitmap.SetSource(stream);
                ImagePreview.Source = bitmap;
            }
            ImagePreview.Visibility = Visibility.Visible;
            ImagePlaceholder.Visibility = Visibility.Collapsed;
            ImagePathText.Text = path;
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

    /// <summary>Clicking a recent thumbnail stages it (and flips to Static) and previews it.</summary>
    private async Task SelectRecentAsync(string path)
    {
        await ViewModel.SetImageCommand.ExecuteAsync(path);
        await ShowImagePreviewAsync(path);
        StatusText.Text = ViewModel.StatusMessage;
        await RefreshRecentsAsync();
    }

    /// <summary>
    /// Live/Static switch: Static hides the pattern-only controls so Apply is unambiguous —
    /// in Static mode it writes the picked picture, in Live mode it drives the pattern engine.
    /// </summary>
    private void ModeSwitch_Toggled(object sender, RoutedEventArgs e)
    {
        if (SettingsGrid is null || ApplyButton is null || ImagePreview is null) return;

        bool stat = ViewModel.StaticMode;
        SettingsGrid.Visibility = stat ? Visibility.Collapsed : Visibility.Visible;
        ImageCard.Visibility = stat ? Visibility.Visible : Visibility.Collapsed;
        ApplyButton.Content = stat ? "Apply Image" : "Apply Wallpaper";

        // Static mode must SHOW the staged image — otherwise the preview keeps whatever the
        // 15 FPS pattern timer last drew, which reads as "my image was ignored".
        if (stat && !string.IsNullOrEmpty(ViewModel.ImagePath))
        {
            _ = ShowImagePreviewAsync(ViewModel.ImagePath);
        }
        else if (stat)
        {
            ImagePreview.Source = null;
            ImagePreview.Visibility = Visibility.Collapsed;
            ImagePlaceholder.Visibility = Visibility.Visible;
            ImagePathText.Text = "No image selected — the desktop keeps its current background.";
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
