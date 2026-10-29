using Windows.UI;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Media;
using NurAks.DesktopInspector.Core.Models;

namespace NurAks.DesktopInspector.UI.Converters;

public sealed class EvidenceToColorConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is EvidenceSource source)
        {
            return source switch
            {
                EvidenceSource.Api => new SolidColorBrush(Color.FromArgb(255, 34, 197, 94)),
                EvidenceSource.Observed => new SolidColorBrush(Color.FromArgb(255, 34, 197, 94)),
                EvidenceSource.Inferred => new SolidColorBrush(Color.FromArgb(255, 96, 165, 250)),
                EvidenceSource.HostReport => new SolidColorBrush(Color.FromArgb(255, 167, 139, 230)),
                EvidenceSource.Unavailable => new SolidColorBrush(Color.FromArgb(255, 100, 116, 130)),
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

