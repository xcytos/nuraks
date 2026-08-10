using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using NurAks.Common.Enums;
using NurAks.Common.Interfaces;
using NurAks.Common.Models;
using NurAks.Dashboard.Controls;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class EdgeLightingPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;
    private List<EdgeConfig> _currentEdges = new();
    private string _currentSelection = "All";
    private bool _loading;

    public EdgeLightingPage()
    {
        this.InitializeComponent();
        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        _loading = true;
        HcrToggle.IsOn = ViewModel.Config.EdgeLighting.HcrEnabled;
        _loading = false;
        UpdateGlobalStatus();
        PopulateGradients();
        EdgeListView.SelectedIndex = 0;
        LoadSelection("All");
        PopulatePatterns();
        UpdateHcrUi();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.HardwareConnected) ||
            e.PropertyName == nameof(MainViewModel.HardwareTheme))
        {
            UpdateHcrUi();
        }
    }

    private void HcrToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        ViewModel.Config.EdgeLighting.HcrEnabled = HcrToggle.IsOn;
        ViewModel.ApplyConfig();
        UpdateHcrUi();
    }

    private bool IsHcrActive => ViewModel.Config.EdgeLighting.HcrEnabled && ViewModel.HardwareConnected;

    private void UpdateHcrUi()
    {
        if (HcrToggle == null) return;

        if (ViewModel.Config.EdgeLighting.HcrEnabled && ViewModel.HardwareConnected)
        {
            HcrStatusText.Text = "HCR connected - using hardware accent";
            var (r, g, b) = ViewModel.HardwareTheme.GetAccentRgb();
            HcrStatusText.Text = $"HCR connected - accent #{r:X2}{g:X2}{b:X2}";
            HcrStatusText.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.SeaGreen);
            ColorSwatch.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, r, g, b));
            ColorHexText.Text = $"#{r:X2}{g:X2}{b:X2}";
            GradientComboBox.IsEnabled = false;
            PickColorButton.IsEnabled = false;
        }
        else
        {
            HcrStatusText.Text = ViewModel.HardwareConnected
                ? "HCR off - using manual colors"
                : "HCR not connected - fallback to manual";
            HcrStatusText.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray);
            GradientComboBox.IsEnabled = true;
            PickColorButton.IsEnabled = true;
            UpdateColorUi();
        }
    }

    private void UpdateGlobalStatus()
    {
        GlobalStatusText.Text = ViewModel.IsEdgeLightingEnabled ? "ON" : "OFF";
        GlobalStatusText.Foreground = ViewModel.IsEdgeLightingEnabled
            ? new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.SeaGreen)
            : new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Gray);
    }

    private void PopulateGradients()
    {
        _loading = true;
        GradientComboBox.Items.Clear();
        GradientComboBox.Items.Add(new ComboBoxItem { Content = "Solid Color", Tag = "" });
        foreach (var gradient in ViewModel.Config.EdgeLighting.Gradients)
        {
            GradientComboBox.Items.Add(new ComboBoxItem { Content = gradient.Name, Tag = gradient.Id });
        }
        _loading = false;
    }

    private void EdgeListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading) return;
        if (sender is ListView listView && listView.SelectedItem is ListViewItem item)
        {
            string tag = item.Tag?.ToString() ?? "All";
            LoadSelection(tag);
        }
    }

    private List<EdgeConfig> ResolveEdges(string tag)
    {
        return tag switch
        {
            "All" => new List<EdgeConfig>
            {
                ViewModel.Config.EdgeLighting.Top,
                ViewModel.Config.EdgeLighting.Bottom,
                ViewModel.Config.EdgeLighting.Left,
                ViewModel.Config.EdgeLighting.Right
            },
            "TopBottom" => new List<EdgeConfig>
            {
                ViewModel.Config.EdgeLighting.Top,
                ViewModel.Config.EdgeLighting.Bottom
            },
            "LeftRight" => new List<EdgeConfig>
            {
                ViewModel.Config.EdgeLighting.Left,
                ViewModel.Config.EdgeLighting.Right
            },
            "Top" => new List<EdgeConfig> { ViewModel.Config.EdgeLighting.Top },
            "Bottom" => new List<EdgeConfig> { ViewModel.Config.EdgeLighting.Bottom },
            "Left" => new List<EdgeConfig> { ViewModel.Config.EdgeLighting.Left },
            "Right" => new List<EdgeConfig> { ViewModel.Config.EdgeLighting.Right },
            _ => new List<EdgeConfig> { ViewModel.Config.EdgeLighting.Top }
        };
    }

    private void LoadSelection(string tag)
    {
        _loading = true;
        _currentSelection = tag;
        _currentEdges = ResolveEdges(tag);
        var first = _currentEdges.First();

        EdgeTitle.Text = tag switch
        {
            "All" => "All Edges",
            "TopBottom" => "Top & Bottom",
            "LeftRight" => "Left & Right",
            _ => $"{tag} Edge"
        };

        EdgeEnabledToggle.IsOn = first.IsEnabled;

        // When a pattern is active, sliders reflect pattern preset, not edge config
        if (string.IsNullOrEmpty(ViewModel.ActivePatternId))
        {
            ThicknessSlider.Value = first.Thickness;
            OpacitySlider.Value = first.Opacity;
            FalloffSlider.Value = first.Falloff;
            SoftnessSlider.Value = first.Softness;
            BlurRadiusSlider.Value = first.BlurRadius;

            ThicknessText.Text = first.Thickness.ToString();
            OpacityText.Text = first.Opacity.ToString();
            FalloffText.Text = first.Falloff.ToString();
            SoftnessText.Text = first.Softness.ToString();
            BlurRadiusText.Text = first.BlurRadius.ToString();
        }

        BlendModeComboBox.SelectedIndex = first.BlendMode switch
        {
            BlendMode.Multiply => 1,
            BlendMode.Screen => 2,
            BlendMode.Overlay => 3,
            BlendMode.Add => 4,
            _ => 0
        };

        switch (first.Style)
        {
            case EdgeStyle.Solid: StyleSolid.IsChecked = true; break;
            case EdgeStyle.Border: StyleBorder.IsChecked = true; break;
            case EdgeStyle.Glow: StyleGlow.IsChecked = true; break;
            case EdgeStyle.Ambient: StyleAmbient.IsChecked = true; break;
            default: StyleGlow.IsChecked = true; break;
        }

        switch (first.Animation)
        {
            case AnimationType.Static: AnimStatic.IsChecked = true; break;
            case AnimationType.Breathing: AnimBreathing.IsChecked = true; break;
            case AnimationType.Rainbow: AnimRainbow.IsChecked = true; break;
            default: AnimStatic.IsChecked = true; break;
        };

        SelectGradient(first.GradientId);
        UpdateColorUi();
        _loading = false;
    }

    private void SelectGradient(string gradientId)
    {
        int index = 0;
        for (int i = 0; i < GradientComboBox.Items.Count; i++)
        {
            if (GradientComboBox.Items[i] is ComboBoxItem item && item.Tag?.ToString() == gradientId)
            {
                index = i;
                break;
            }
        }
        GradientComboBox.SelectedIndex = index;
    }

    private void EdgeEnabledToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        foreach (var edge in _currentEdges)
            edge.IsEnabled = EdgeEnabledToggle.IsOn;
        ViewModel.ApplyConfig();
    }

    private void StyleRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        if (sender is RadioButton radio && radio.IsChecked == true)
        {
            var style = radio.Tag?.ToString() switch
            {
                "Solid" => EdgeStyle.Solid,
                "Border" => EdgeStyle.Border,
                "Glow" => EdgeStyle.Glow,
                "Ambient" => EdgeStyle.Ambient,
                _ => EdgeStyle.Solid
            };
            foreach (var edge in _currentEdges)
                edge.Style = style;
            ViewModel.ApplyConfig();
        }
    }

    private void GradientComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        if (GradientComboBox.SelectedItem is ComboBoxItem item)
        {
            foreach (var edge in _currentEdges)
                edge.GradientId = item.Tag?.ToString() ?? string.Empty;
            UpdateColorUi();
            ViewModel.ApplyConfig();
        }
    }

    private void ThicknessSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        int value = (int)e.NewValue;
        foreach (var edge in _currentEdges)
            edge.Thickness = value;
        ThicknessText.Text = value.ToString();
        SavePresetIfActive();
        ViewModel.ApplyConfig();
    }

    private void OpacitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        int value = (int)e.NewValue;
        foreach (var edge in _currentEdges)
            edge.Opacity = value;
        OpacityText.Text = value.ToString();
        SavePresetIfActive();
        ViewModel.ApplyConfig();
    }

    private void AnimRadio_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        if (sender is RadioButton radio && radio.IsChecked == true)
        {
            var animation = radio.Tag?.ToString() switch
            {
                "Static" => AnimationType.Static,
                "Breathing" => AnimationType.Breathing,
                "Rainbow" => AnimationType.Rainbow,
                _ => AnimationType.Static
            };
            foreach (var edge in _currentEdges)
                edge.Animation = animation;
            ViewModel.ApplyConfig();
        }
    }

    private void FalloffSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        int value = (int)e.NewValue;
        foreach (var edge in _currentEdges)
            edge.Falloff = value;
        FalloffText.Text = value.ToString();
        SavePresetIfActive();
        ViewModel.ApplyConfig();
    }

    private void SoftnessSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        int value = (int)e.NewValue;
        foreach (var edge in _currentEdges)
            edge.Softness = value;
        SoftnessText.Text = value.ToString();
        SavePresetIfActive();
        ViewModel.ApplyConfig();
    }

    private void BlurRadiusSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        int value = (int)e.NewValue;
        foreach (var edge in _currentEdges)
            edge.BlurRadius = value;
        BlurRadiusText.Text = value.ToString();
        SavePresetIfActive();
        ViewModel.ApplyConfig();
    }

    private void BlendModeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        if (BlendModeComboBox.SelectedItem is ComboBoxItem item)
        {
            var mode = item.Tag?.ToString() switch
            {
                "Multiply" => BlendMode.Multiply,
                "Screen" => BlendMode.Screen,
                "Overlay" => BlendMode.Overlay,
                "Add" => BlendMode.Add,
                _ => BlendMode.Normal
            };
            foreach (var edge in _currentEdges)
                edge.BlendMode = mode;
            ViewModel.ApplyConfig();
        }
    }

    private void PopulatePatterns()
    {
        _loading = true;
        foreach (var pattern in ViewModel.AvailablePatterns)
        {
            PatternComboBox.Items.Add(new ComboBoxItem { Content = pattern.Name, Tag = pattern.Id });
        }

        string activeId = ViewModel.ActivePatternId;
        int idx = 0;
        for (int i = 0; i < PatternComboBox.Items.Count; i++)
        {
            if (PatternComboBox.Items[i] is ComboBoxItem item && item.Tag?.ToString() == activeId)
            {
                idx = i;
                break;
            }
        }
        PatternComboBox.SelectedIndex = idx;
        _loading = false;

        _previousPatternId = activeId;
        LoadPatternPreset(activeId, applyToEdges: true);
    }

    private string _previousPatternId = "";

    private void PatternComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || _currentEdges.Count == 0) return;
        if (PatternComboBox.SelectedItem is ComboBoxItem item)
        {
            string newId = item.Tag?.ToString() ?? "";
            if (_previousPatternId != "" && _previousPatternId != newId)
                SavePatternPreset(_previousPatternId);

            ViewModel.SetActivePattern(newId);
            LoadPatternPreset(newId, applyToEdges: true);
            _previousPatternId = newId;
        }
    }

    private void SavePatternPreset(string patternId)
    {
        var presets = ViewModel.Config.EdgeLighting.PatternPresets;
        if (!presets.ContainsKey(patternId))
            presets[patternId] = new PatternPreset();

        var p = presets[patternId];
        p.Thickness = (int)ThicknessSlider.Value;
        p.Opacity = (int)OpacitySlider.Value;
        p.Falloff = (int)FalloffSlider.Value;
        p.Softness = (int)SoftnessSlider.Value;
        p.BlurRadius = (int)BlurRadiusSlider.Value;
    }

    private void LoadPatternPreset(string patternId, bool applyToEdges = false)
    {
        if (string.IsNullOrEmpty(patternId)) return;

        var presets = ViewModel.Config.EdgeLighting.PatternPresets;
        PatternPreset p;
        if (!presets.TryGetValue(patternId, out var existing))
        {
            p = new PatternPreset { Falloff = 40 };
            presets[patternId] = p;
        }
        else
        {
            p = existing;
        }

        _loading = true;
        ThicknessSlider.Value = p.Thickness;
        OpacitySlider.Value = p.Opacity;
        FalloffSlider.Value = p.Falloff;
        SoftnessSlider.Value = p.Softness;
        BlurRadiusSlider.Value = p.BlurRadius;
        ThicknessText.Text = p.Thickness.ToString();
        OpacityText.Text = p.Opacity.ToString();
        FalloffText.Text = p.Falloff.ToString();
        SoftnessText.Text = p.Softness.ToString();
        BlurRadiusText.Text = p.BlurRadius.ToString();
        _loading = false;

        if (applyToEdges && _currentEdges.Count > 0)
        {
            foreach (var edge in _currentEdges)
            {
                edge.Thickness = p.Thickness;
                edge.Opacity = p.Opacity;
                edge.Falloff = p.Falloff;
                edge.Softness = p.Softness;
                edge.BlurRadius = p.BlurRadius;
            }
            ViewModel.ApplyConfig();
        }
    }

    private void SavePresetIfActive()
    {
        if (!string.IsNullOrEmpty(ViewModel.ActivePatternId))
            SavePatternPreset(ViewModel.ActivePatternId);
    }

    private void UpdateColorUi()
    {
        var gradientId = _currentEdges.Count > 0 ? _currentEdges[0].GradientId : string.Empty;
        var gradient = ViewModel.Config.EdgeLighting.GetGradient(gradientId);

        if (gradient != null && gradient.Stops.Count > 0)
        {
            var first = gradient.Stops[0];
            var color = Windows.UI.Color.FromArgb(255, first.Red, first.Green, first.Blue);
            ColorSwatch.Background = new SolidColorBrush(color);
            ColorHexText.Text = gradient.Name;
        }
        else if (_currentEdges.Count > 0)
        {
            var edge = _currentEdges[0];
            var color = Windows.UI.Color.FromArgb(255, edge.Red, edge.Green, edge.Blue);
            ColorSwatch.Background = new SolidColorBrush(color);
            ColorHexText.Text = edge.GetColorAsHex();
        }
    }

    private async void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (_currentEdges.Count == 0) return;

        var edge = _currentEdges[0];
        var initialColor = Windows.UI.Color.FromArgb(255, edge.Red, edge.Green, edge.Blue);
        var color = await ColorPickerDialog.PickColorAsync(this.XamlRoot, $"Pick {_currentSelection} Color", initialColor);

        if (color.HasValue)
        {
            foreach (var target in _currentEdges)
            {
                target.SetColor(color.Value.R, color.Value.G, color.Value.B);
                target.GradientId = string.Empty;
            }
            SelectGradient(string.Empty);
            UpdateColorUi();
            ViewModel.ApplyConfig();
        }
    }
}
