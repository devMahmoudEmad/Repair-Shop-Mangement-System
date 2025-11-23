using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace AbuEishaRepairShop.Desktop.Converters;

/// <summary>
/// Converter that adds 1 to an integer value (for converting 0-based to 1-based indexing)
/// </summary>
public class AddOneConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int intValue)
        {
            return intValue + 1;
        }
        return value;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is int intValue)
        {
            return intValue - 1;
        }
        return value;
    }
}
