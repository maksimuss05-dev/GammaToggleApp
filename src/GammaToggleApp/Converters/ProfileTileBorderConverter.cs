using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace GammaToggleApp.Converters;

/// <summary>Внутренние линии сетки 2×N: правый край у левого столбца, низ у всех ячеек.</summary>
public sealed class ProfileTileBorderConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        var index = value is int i ? i : 0;
        var isRightColumn = index % 2 == 1;
        return isRightColumn
            ? new Thickness(0, 0, 0, 1)
            : new Thickness(0, 0, 1, 1);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
