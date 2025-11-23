using Avalonia.Data.Converters;
using Avalonia.Media;
using AbuEishaRepairShop.Desktop.Models;
using System;
using System.Globalization;

namespace AbuEishaRepairShop.Desktop.Converters;

public class StatusColorConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is DeviceStatus status)
        {
            return status switch
            {
                DeviceStatus.Pending => Brushes.Orange,
                DeviceStatus.InProgress => Brushes.Blue,
                DeviceStatus.Ready => Brushes.Green,
                DeviceStatus.Delivered => Brushes.Purple,
                _ => Brushes.Gray
            };
        }
        return Brushes.Gray;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}
