using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using NurAks.Common.Effects;
using NurAks.Dashboard.ViewModels;
using Windows.UI;

namespace NurAks.Dashboard;

/// <summary>
/// Compact Color Service: pick a base color, click an effect and it streams to the
/// keyboard immediately through the NurAks-Service WebSocket (theme.set JSON-RPC).
/// </summary>
public sealed partial class ColorServicePage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;

    public ColorServicePage()
    {
        InitializeComponent();

        foreach (var effect in ColorEffectEngine.BasicEffects)
            BasicEffectsPanel.Children.Add(CreateEffectButton(effect));

        foreach (var effect in ColorEffectEngine.AdvancedEffects)
            AdvancedEffectsPanel.Children.Add(CreateEffectButton(effect));

        SpeedSlider.Value = ViewModel.EffectSpeed;
        UpdateBaseSwatch();
        UpdatePreview(ViewModel.EffectPreviewHex);
        UpdateConnectionUi();
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        Unloaded += (_, _) => ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
    }

    private Button CreateEffectButton(ColorEffectType effect)
    {
        var button = new Button
        {
            Content = ColorEffectEngine.DisplayName(effect),
            Tag = effect,
            FontSize = 12,
            Padding = new Thickness(10, 4, 10, 4),
            MinWidth = 0,
            CornerRadius = new CornerRadius(5)
        };
        button.Click += EffectButton_Click;
        HighlightSelected(effect, button);
        return button;
    }

    private void EffectButton_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: ColorEffectType effect }) return;

        ViewModel.ActiveColorEffect = effect;
        foreach (var child in BasicEffectsPanel.Children.Cast<Button>()
                     .Concat(AdvancedEffectsPanel.Children.Cast<Button>()))
            HighlightSelected((ColorEffectType)child.Tag!, child);

        // Effects run instantly — start if idle, live-update if already streaming.
        ViewModel.StartColorEffectCommand.Execute(null);
    }

    private void HighlightSelected(ColorEffectType effect, Button button)
    {
        button.Style = effect == ViewModel.ActiveColorEffect
            ? (Style)Application.Current.Resources["AccentButtonStyle"]
            : (Style)Application.Current.Resources["DefaultButtonStyle"];
    }

    private async void PickColor_Click(object sender, RoutedEventArgs e)
    {
        var initial = Color.FromArgb(255, ViewModel.EffectR, ViewModel.EffectG, ViewModel.EffectB);
        var picked = await Controls.ColorPickerDialog.PickColorAsync(XamlRoot, "Pick base color", initial);
        if (picked == null) return;

        ViewModel.EffectR = picked.Value.R;
        ViewModel.EffectG = picked.Value.G;
        ViewModel.EffectB = picked.Value.B;
        UpdateBaseSwatch();

        // Re-stream with the new base color.
        ViewModel.StartColorEffectCommand.Execute(null);
    }

    private async void Health_Click(object sender, RoutedEventArgs e)
    {
        HcrStatusText.Text = "checking…";
        var health = await ViewModel.HardwareHealthCheckAsync();
        UpdateConnectionUi();
        HcrStatusText.Text = health == null
            ? "service unreachable"
            : $"online · {SummarizeHealth(health)}";
    }

    private static string SummarizeHealth(string json)
    {
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(json);
            var root = doc.RootElement;
            var status = root.TryGetProperty("status", out var s) ? s.GetString() : "?";
            var provider = root.TryGetProperty("provider", out var p) ? p.GetString() : "?";
            return $"{status} · {provider}";
        }
        catch
        {
            return "?";
        }
    }

    private void Speed_ValueChanged(object sender, Microsoft.UI.Xaml.Controls.Primitives.RangeBaseValueChangedEventArgs e)
    {
        if (SpeedText == null) return;
        ViewModel.EffectSpeed = e.NewValue;
        SpeedText.Text = $"{e.NewValue:0.00}x";

        if (ViewModel.IsColorEffectRunning)
            ViewModel.StartColorEffectCommand.Execute(null);
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.EffectPreviewHex))
            UpdatePreview(ViewModel.EffectPreviewHex);
        else if (e.PropertyName == nameof(MainViewModel.HardwareConnected))
            UpdateConnectionUi();
    }

    private void UpdatePreview(string hex)
    {
        PreviewHexText.Text = hex;
        try
        {
            var clean = hex.TrimStart('#');
            byte r = Convert.ToByte(clean.Substring(0, 2), 16);
            byte g = Convert.ToByte(clean.Substring(2, 2), 16);
            byte b = Convert.ToByte(clean.Substring(4, 2), 16);
            PreviewRect.Fill = new SolidColorBrush(Color.FromArgb(255, r, g, b));
        }
        catch { }
    }

    private void UpdateBaseSwatch()
    {
        ColorSwatch.Fill = new SolidColorBrush(Color.FromArgb(255, ViewModel.EffectR, ViewModel.EffectG, ViewModel.EffectB));
        BaseHexText.Text = $"#{ViewModel.EffectR:X2}{ViewModel.EffectG:X2}{ViewModel.EffectB:X2}";
    }

    private void UpdateConnectionUi()
    {
        bool connected = ViewModel.HardwareConnected;
        HcrDot.Fill = new SolidColorBrush(connected ? Microsoft.UI.Colors.SeaGreen : Microsoft.UI.Colors.Gray);
        if (connected && HealthText_isDefault())
            HcrStatusText.Text = "Online";
        else if (!connected)
            HcrStatusText.Text = "Offline";
    }

    private bool HealthText_isDefault() =>
        HcrStatusText.Text is "Offline" or "Online" or "";
}
