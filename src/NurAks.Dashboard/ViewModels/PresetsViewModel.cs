using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NurAks.Common.Models;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// View model for Presets page.
/// </summary>
public partial class PresetsViewModel : ObservableObject
{
    private readonly MainViewModel _mainViewModel;

    [ObservableProperty]
    private PresetConfig? _selectedPreset;

    public PresetsViewModel(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
    }

    public IEnumerable<PresetConfig> BuiltInPresets => _mainViewModel.PresetManager.GetBuiltInPresets();
    public IEnumerable<PresetConfig> CustomPresets => _mainViewModel.PresetManager.GetCustomPresets();

    [RelayCommand]
    private void ApplyPreset(string presetId)
    {
        _mainViewModel.ApplyPresetCommand.Execute(presetId);
    }

    [RelayCommand]
    private void SaveCurrentAsPreset()
    {
        _mainViewModel.SaveCurrentAsPresetCommand.Execute(null);
        OnPropertyChanged(nameof(CustomPresets));
    }

    [RelayCommand]
    private void DeletePreset(string presetId)
    {
        _mainViewModel.DeletePresetCommand.Execute(presetId);
        OnPropertyChanged(nameof(CustomPresets));
    }

    [RelayCommand]
    private void RefreshPresets()
    {
        OnPropertyChanged(nameof(BuiltInPresets));
        OnPropertyChanged(nameof(CustomPresets));
    }
}
