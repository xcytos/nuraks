using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using NurAks.Common.Models;

namespace NurAks.Dashboard.Converters;

/// <summary>
/// Builds a horizontal LinearGradientBrush preview from a GradientConfig.
/// </summary>
public class GradientPreviewConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is GradientConfig gradient && gradient.Stops.Count > 0)
        {
            var brush = new LinearGradientBrush
            {
                StartPoint = new Windows.Foundation.Point(0, 0),
                EndPoint = new Windows.Foundation.Point(1, 0)
            };

            foreach (var stop in gradient.Stops.OrderBy(s => s.Offset))
            {
                brush.GradientStops.Add(new Microsoft.UI.Xaml.Media.GradientStop
                {
                    Offset = Math.Clamp(stop.Offset, 0, 1),
                    Color = Windows.UI.Color.FromArgb(255, stop.Red, stop.Green, stop.Blue)
                });
            }

            return brush;
        }

        return new SolidColorBrush(Windows.UI.Color.FromArgb(255, 128, 128, 128));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
