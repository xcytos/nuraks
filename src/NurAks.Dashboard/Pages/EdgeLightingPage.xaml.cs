using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using NurAks.Common.Enums;
using NurAks.Common.Models;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class EdgeLightingPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;
    private EdgeConfig _currentEdge = null!;

    public EdgeLightingPage()
    {
        this.InitializeComponent();
        LoadEdge("Right");
    }

    private void EdgeListView_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (sender is ListView listView && listView.SelectedItem is ListViewItem item)
        {
            string edgeName = item.Tag?.ToString() ?? "Top";
            LoadEdge(edgeName);
        }
    }

    private void LoadEdge(string edgeName)
    {
        _currentEdge = edgeName switch
        {
            "Top" => ViewModel.Config.EdgeLighting.Top,
            "Bottom" => ViewModel.Config.EdgeLighting.Bottom,
            "Left" => ViewModel.Config.EdgeLighting.Left,
            "Right" => ViewModel.Config.EdgeLighting.Right,
            _ => ViewModel.Config.EdgeLighting.Top
        };

        EdgeTitle.Text = $"{edgeName} Edge";
        EdgeEnabledToggle.IsOn = _currentEdge.IsEnabled;
        ThicknessSlider.Value = _currentEdge.Thickness;
        OpacitySlider.Value = _currentEdge.Opacity;

        ThicknessText.Text = $"{_currentEdge.Thickness}px";
        OpacityText.Text = $"{_currentEdge.Opacity}%";

        StyleRadioButtons.SelectedIndex = _currentEdge.Style switch
        {
            EdgeStyle.Solid => 0,
            EdgeStyle.Border => 1,
            EdgeStyle.Glow => 2,
            EdgeStyle.Ambient => 3,
            _ => 0
        };

        AnimationRadioButtons.SelectedIndex = _currentEdge.Animation switch
        {
            AnimationType.Static => 0,
            AnimationType.Breathing => 1,
            AnimationType.Rainbow => 2,
            _ => 0
        };
    }

    private void EdgeEnabledToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_currentEdge != null)
        {
            _currentEdge.IsEnabled = EdgeEnabledToggle.IsOn;
            ViewModel.ConfigManager.Save();
        }
    }

    private void StyleRadioButtons_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_currentEdge != null && StyleRadioButtons.SelectedItem is RadioButton radio)
        {
            _currentEdge.Style = radio.Tag?.ToString() switch
            {
                "Solid" => EdgeStyle.Solid,
                "Border" => EdgeStyle.Border,
                "Glow" => EdgeStyle.Glow,
                "Ambient" => EdgeStyle.Ambient,
                _ => EdgeStyle.Solid
            };
            ViewModel.ConfigManager.Save();
        }
    }

    private void ThicknessSlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_currentEdge != null)
        {
            _currentEdge.Thickness = (int)e.NewValue;
            ThicknessText.Text = $"{(int)e.NewValue}px";
            ViewModel.ConfigManager.Save();
        }
    }

    private void OpacitySlider_ValueChanged(object sender, RangeBaseValueChangedEventArgs e)
    {
        if (_currentEdge != null)
        {
            _currentEdge.Opacity = (int)e.NewValue;
            OpacityText.Text = $"{(int)e.NewValue}%";
            ViewModel.ConfigManager.Save();
        }
    }

    private void AnimationRadioButtons_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_currentEdge != null && AnimationRadioButtons.SelectedItem is RadioButton radio)
        {
            _currentEdge.Animation = radio.Tag?.ToString() switch
            {
                "Static" => AnimationType.Static,
                "Breathing" => AnimationType.Breathing,
                "Rainbow" => AnimationType.Rainbow,
                _ => AnimationType.Static
            };
            ViewModel.ConfigManager.Save();
        }
    }
}
