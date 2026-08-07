using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace NurAks.Dashboard;

public sealed partial class HomePage : Page
{
    private ViewModels.MainViewModel ViewModel => App.ViewModel!;
    private bool _loading;

    public HomePage()
    {
        this.InitializeComponent();
        this.Loaded += OnLoaded;
        this.Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loading = true;
        EdgeLightingToggle.IsOn = ViewModel.IsEdgeLightingEnabled;
        _loading = false;
        ViewModel.PropertyChanged += ViewModel_PropertyChanged;
        UpdateHcrUi();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        ViewModel.PropertyChanged -= ViewModel_PropertyChanged;
    }

    private void ViewModel_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ViewModels.MainViewModel.HardwareConnected) ||
            e.PropertyName == nameof(ViewModels.MainViewModel.HardwareTheme))
        {
            UpdateHcrUi();
        }
    }

    private void UpdateHcrUi()
    {
        if (HcrDot == null) return;

        var connected = ViewModel.HardwareConnected;
        var theme = ViewModel.HardwareTheme;

        HcrDot.Fill = new Microsoft.UI.Xaml.Media.SolidColorBrush(
            connected ? Microsoft.UI.Colors.SeaGreen : Microsoft.UI.Colors.Gray);
        HcrStatusText.Text = connected ? "Connected" : "Disconnected";

        if (connected && theme != null)
        {
            var (r, g, b) = theme.GetAccentRgb();
            HcrSwatch.Background = new SolidColorBrush(Windows.UI.Color.FromArgb(255, r, g, b));
            HcrAccentText.Text = $"#{r:X2}{g:X2}{b:X2}";
            HcrEffectText.Text = $"Effect: {theme.Effect}";
            HcrQualityText.Text = $"Quality: {theme.Quality}";
            HcrProviderText.Text = $"Provider: {theme.Provider}";
        }
        else
        {
            HcrSwatch.Background = null;
            HcrAccentText.Text = "--";
            HcrEffectText.Text = "Effect: --";
            HcrQualityText.Text = "Quality: --";
            HcrProviderText.Text = "Provider: --";
        }
    }

    private void EdgeLightingToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (EdgeLightingToggle.IsOn)
            ViewModel.StartEdgeLighting();
        else
            ViewModel.StopEdgeLighting();
    }

    private void BrowsePresets_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.NavigateCommand.Execute("Presets");
    }

    private void ConfigureEdgeLighting_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.NavigateCommand.Execute("EdgeLighting");
    }
}
