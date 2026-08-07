using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace NurAks.Dashboard.Controls;

/// <summary>
/// Reusable color selection dialog. Shared by Colors and Edge Lighting pages.
/// </summary>
public static class ColorPickerDialog
{
    /// <summary>
    /// Show a color picker dialog and return the selected color, or null if cancelled.
    /// </summary>
    /// <param name="xamlRoot">XamlRoot of the host window (required by ContentDialog).</param>
    /// <param name="title">Dialog title.</param>
    /// <param name="initialColor">Color the picker starts with.</param>
    /// <returns>Selected color or null when the user cancels.</returns>
    public static async Task<Color?> PickColorAsync(XamlRoot xamlRoot, string title, Color initialColor)
    {
        var colorPicker = new ColorPicker
        {
            IsColorSpectrumVisible = true,
            IsColorChannelTextInputVisible = true,
            IsHexInputVisible = true,
            Color = initialColor,
            Width = 320,
            Height = 420
        };

        var dialog = new ContentDialog
        {
            Title = title,
            PrimaryButtonText = "Apply",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = xamlRoot,
            Content = colorPicker
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
            return null;

        return colorPicker.Color;
    }
}
