using Microsoft.UI.Xaml.Data;

namespace NurAks.Dashboard.Converters;

/// <summary>
/// Converts a bool to one of two text values supplied via ConverterParameter
/// in "FalseText|TrueText" form. Example: ConverterParameter='Disabled|Enabled'
/// yields 'Disabled' for false and 'Enabled' for true.
/// </summary>
public class BoolToSwitchTextConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        var parts = (parameter as string ?? "Disabled|Enabled").Split('|');
        bool isOn = value is bool b && b;
        if (parts.Length >= 2)
            return isOn ? parts[1] : parts[0];
        return isOn ? "On" : "Off";
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language)
        => throw new NotSupportedException();
}
