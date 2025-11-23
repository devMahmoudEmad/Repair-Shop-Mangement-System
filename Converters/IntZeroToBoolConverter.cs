using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace AbuEishaRepairShop.Desktop.Converters;

public class IntZeroToBoolConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int i) return i == 0; // true when list is empty
        return false;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotSupportedException();
    }
}
