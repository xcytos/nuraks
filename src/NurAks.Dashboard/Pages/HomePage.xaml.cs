using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace NurAks.Dashboard;

public sealed partial class HomePage : Page
{
    private ViewModels.MainViewModel ViewModel => App.ViewModel!;
    private bool _loading;

    public HomePage()
    {
        this.InitializeComponent();
        this.Loaded += OnLoaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _loading = true;
        EdgeLightingToggle.IsOn = ViewModel.IsEdgeLightingEnabled;
        _loading = false;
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
