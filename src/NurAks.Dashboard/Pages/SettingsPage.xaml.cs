using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class SettingsPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;
    private SettingsViewModel _viewModel;

    public SettingsPage()
    {
        this.InitializeComponent();
        _viewModel = new SettingsViewModel(ViewModel);

        StartWithWindowsToggle.IsOn = _viewModel.StartWithWindows;
        StartMinimizedToggle.IsOn = _viewModel.StartMinimized;
        MinimizeToTrayToggle.IsOn = _viewModel.MinimizeToTray;
        EnableNotificationsToggle.IsOn = _viewModel.EnableNotifications;
    }

    private void StartWithWindowsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        _viewModel.StartWithWindows = StartWithWindowsToggle.IsOn;
    }

    private void StartMinimizedToggle_Toggled(object sender, RoutedEventArgs e)
    {
        _viewModel.StartMinimized = StartMinimizedToggle.IsOn;
    }

    private void MinimizeToTrayToggle_Toggled(object sender, RoutedEventArgs e)
    {
        _viewModel.MinimizeToTray = MinimizeToTrayToggle.IsOn;
    }

    private void EnableNotificationsToggle_Toggled(object sender, RoutedEventArgs e)
    {
        _viewModel.EnableNotifications = EnableNotificationsToggle.IsOn;
    }

    private void ThemeComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_viewModel == null) return;
        if (ThemeComboBox.SelectedItem is ComboBoxItem item)
        {
            _viewModel.SelectedTheme = item.Content?.ToString() ?? "System";
        }
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        _viewModel.ResetToDefaultsCommand.Execute(null);
        StartWithWindowsToggle.IsOn = false;
        StartMinimizedToggle.IsOn = false;
        MinimizeToTrayToggle.IsOn = true;
        EnableNotificationsToggle.IsOn = true;
        ThemeComboBox.SelectedIndex = 2;
    }
}
