using System;
using System.Globalization;
using Avalonia.Data.Converters;

namespace AbuEishaRepairShop.Desktop.Converters;

/// <summary>
/// Converter that returns true if string is not null or empty
/// </summary>
public class StringNotEmptyConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        return !string.IsNullOrEmpty(value?.ToString());
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
