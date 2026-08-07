using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using NurAks.Common.Enums;
using NurAks.Common.Models;

namespace NurAks.Dashboard.ViewModels;

/// <summary>
/// View model for Edge Lighting configuration page.
/// </summary>
public partial class EdgeLightingViewModel : ObservableObject
{
    private readonly MainViewModel _mainViewModel;

    [ObservableProperty]
    private EdgeConfig _selectedEdge;

    [ObservableProperty]
    private string _selectedEdgeName = "Top";

    public EdgeLightingViewModel(MainViewModel mainViewModel)
    {
        _mainViewModel = mainViewModel;
        _selectedEdge = mainViewModel.Config.EdgeLighting.Top;
    }

    public EdgeConfig SelectedEdge
    {
        get => _selectedEdge;
        set
        {
            SetProperty(ref _selectedEdge, value);
            OnPropertyChanged(nameof(CurrentThickness));
            OnPropertyChanged(nameof(CurrentOpacity));
            OnPropertyChanged(nameof(CurrentStyle));
            OnPropertyChanged(nameof(CurrentAnimation));
        }
    }

    public int CurrentThickness
    {
        get => SelectedEdge.Thickness;
        set
        {
            SelectedEdge.Thickness = Math.Clamp(value, 1, 100);
            OnPropertyChanged();
            SaveConfig();
        }
    }

    public int CurrentOpacity
    {
        get => SelectedEdge.Opacity;
        set
        {
            SelectedEdge.Opacity = Math.Clamp(value, 0, 100);
            OnPropertyChanged();
            SaveConfig();
        }
    }

    public EdgeStyle CurrentStyle
    {
        get => SelectedEdge.Style;
        set
        {
            SelectedEdge.Style = value;
            OnPropertyChanged();
            SaveConfig();
        }
    }

    public AnimationType CurrentAnimation
    {
        get => SelectedEdge.Animation;
        set
        {
            SelectedEdge.Animation = value;
            OnPropertyChanged();
            SaveConfig();
        }
    }

    [RelayCommand]
    private void SelectEdge(string edgeName)
    {
        SelectedEdgeName = edgeName;
        SelectedEdge = edgeName switch
        {
            "Top" => _mainViewModel.Config.EdgeLighting.Top,
            "Bottom" => _mainViewModel.Config.EdgeLighting.Bottom,
            "Left" => _mainViewModel.Config.EdgeLighting.Left,
            "Right" => _mainViewModel.Config.EdgeLighting.Right,
            _ => _mainViewModel.Config.EdgeLighting.Top
        };
    }

    [RelayCommand]
    private void ToggleEdge()
    {
        SelectedEdge.IsEnabled = !SelectedEdge.IsEnabled;
        SaveConfig();
    }

    private void SaveConfig()
    {
        _mainViewModel.ConfigManager.Save();
    }
}
