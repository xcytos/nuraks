using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// View model for Settings page.
/// </summary>
public partial class SettingsViewModel : ObservableObject
{
    private readonly MainViewModel _mainViewModel;

    [ObservableProperty]
    private bool _startWithWindows;

    [ObservableProperty]
    private bool _startMinimized;

    [ObservableProperty]
    private bool _minimizeToTray;

    [ObservableProperty]
    private bool _enableNotifications;

    [ObservableProperty]
    private string _selectedTheme;

    public SettingsViewModel(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _startWithWindows = mainViewModel.Config.Settings.StartWithWindows;
        _startMinimized = mainViewModel.Config.Settings.StartMinimized;
        _minimizeToTray = mainViewModel.Config.Settings.MinimizeToTray;
        _enableNotifications = mainViewModel.Config.Settings.EnableNotifications;
        _selectedTheme = mainViewModel.Config.Settings.Theme;
    }

    public string[] Themes => new[] { "Light", "Dark", "System" };

    partial void OnStartWithWindowsChanged(bool value)
    {
        _mainViewModel.Config.Settings.StartWithWindows = value;
        SaveConfig();
    }

    partial void OnStartMinimizedChanged(bool value)
    {
        _mainViewModel.Config.Settings.StartMinimized = value;
        SaveConfig();
    }

    partial void OnMinimizeToTrayChanged(bool value)
    {
        _mainViewModel.Config.Settings.MinimizeToTray = value;
        SaveConfig();
    }

    partial void OnEnableNotificationsChanged(bool value)
    {
        _mainViewModel.Config.Settings.EnableNotifications = value;
        SaveConfig();
    }

    partial void OnSelectedThemeChanged(string value)
    {
        _mainViewModel.Config.Settings.Theme = value;
        SaveConfig();
    }

    [RelayCommand]
    private void ResetToDefaults()
    {
        _mainViewModel.ResetToDefaultsCommand.Execute(null);
        StartWithWindows = false;
        StartMinimized = false;
        MinimizeToTray = true;
        EnableNotifications = true;
        SelectedTheme = "System";
    }

    private void SaveConfig()
    {
        _mainViewModel.ConfigManager.Save();
    }
}
