using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace GammaToggleApp.Converters;

public sealed class ActiveProfileGlowConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var isActive = value is true;
        return isActive ? 0.42 : 0.0;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
