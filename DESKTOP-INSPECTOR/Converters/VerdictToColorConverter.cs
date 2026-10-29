using Windows.UI;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using NurAks.DesktopInspector.Core.Models;

namespace NurAks.DesktopInspector.UI.Converters;

public sealed class VerdictToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is DiagnosticVerdict verdict)
        {
            return verdict switch
            {
                DiagnosticVerdict.PassApiFacts or DiagnosticVerdict.PassVisualCheck =>
                    new SolidColorBrush(Color.FromArgb(255, 34, 197, 94)),
                DiagnosticVerdict.WarnInconclusive =>
                    new SolidColorBrush(Color.FromArgb(255, 239, 68, 68)),
                DiagnosticVerdict.FailGeometry or DiagnosticVerdict.FailHostError or DiagnosticVerdict.FailPlacement =>
                    new SolidColorBrush(Color.FromArgb(255, 239, 68, 68)),
                DiagnosticVerdict.Inconclusive =>
                    new SolidColorBrush(Color.FromArgb(255, 156, 163, 175)),
                _ => new SolidColorBrush(Color.FromArgb(255, 156, 163, 175))
            };
        }
        return new SolidColorBrush(Color.FromArgb(255, 156, 163, 175));
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        throw new NotImplementedException();
    }
}

