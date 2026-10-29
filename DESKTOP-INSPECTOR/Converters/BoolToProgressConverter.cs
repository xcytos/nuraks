using Microsoft.UI.Xaml.Data;

namespace NurAks.DesktopInspector.UI.Converters;

public sealed class BoolToProgressConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        return value is bool b && b ? 100.0 : 0.0;
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
    {
        return value is double d && d > 0;
    }
}
