using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using NurAks.Common.Models;
using NurAks.Dashboard.ViewModels;

namespace NurAks.Dashboard;

public sealed partial class ColorsPage : Page
{
    private MainViewModel ViewModel => App.ViewModel!;

    public ColorsPage()
    {
        this.InitializeComponent();
        UpdateColorTexts();
    }

    private void UpdateColorTexts()
    {
        TopColorText.Text = ViewModel.Config.EdgeLighting.Top.GetColorAsHex();
        BottomColorText.Text = ViewModel.Config.EdgeLighting.Bottom.GetColorAsHex();
        LeftColorText.Text = ViewModel.Config.EdgeLighting.Left.GetColorAsHex();
        RightColorText.Text = ViewModel.Config.EdgeLighting.Right.GetColorAsHex();
    }

    private async void PickColor_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button button && button.Tag is string edgeName)
        {
            var dialog = new ContentDialog
            {
                Title = $"Pick {edgeName} Edge Color",
                PrimaryButtonText = "Apply",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = this.XamlRoot
            };

            var stackPanel = new StackPanel { Spacing = 16 };

            var colorPicker = new ColorPicker
            {
                IsColorSpectrumVisible = true,
                IsColorChannelTextInputVisible = true,
                IsHexInputVisible = true,
                Width = 300,
                Height = 400
            };

            stackPanel.Children.Add(colorPicker);
            dialog.Content = stackPanel;

            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                var color = colorPicker.Color;
                var edgeConfig = edgeName switch
                {
                    "Top" => ViewModel.Config.EdgeLighting.Top,
                    "Bottom" => ViewModel.Config.EdgeLighting.Bottom,
                    "Left" => ViewModel.Config.EdgeLighting.Left,
                    "Right" => ViewModel.Config.EdgeLighting.Right,
                    _ => null
                };

                if (edgeConfig != null)
                {
                    edgeConfig.SetColor(color.R, color.G, color.B);
                    ViewModel.ConfigManager.Save();
                    UpdateColorTexts();
                }
            }
        }
    }
}
