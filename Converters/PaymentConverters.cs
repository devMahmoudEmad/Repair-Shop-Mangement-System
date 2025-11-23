using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using AbuEishaRepairShop.Desktop.Models;

namespace AbuEishaRepairShop.Desktop.Converters;

public class BoolToPaymentTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isPaid)
        {
            return isPaid ? "مدفوع / Paid" : "غير مدفوع / Unpaid";
        }
        return "غير مدفوع / Unpaid";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class BoolToPaymentColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isPaid)
        {
            return isPaid ? "Green" : "Red";
        }
        return "Red";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

// Payment status converter (no archived devices)
public class PaymentStatusToTextConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is PaymentStatus status)
        {
            return status switch
            {
                PaymentStatus.FullyPaid => "مدفوع بالكامل / Fully Paid",
                PaymentStatus.PartiallyPaid => "مدفوع جزئياً / Partially Paid",
                PaymentStatus.Unpaid => "غير مدفوع / Unpaid",
                _ => "غير مدفوع / Unpaid"
            };
        }
        return "غير مدفوع / Unpaid";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class PaymentStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is PaymentStatus status)
        {
            return status switch
            {
                PaymentStatus.FullyPaid => new SolidColorBrush(Colors.Green),
                PaymentStatus.PartiallyPaid => new SolidColorBrush(Colors.Orange),
                PaymentStatus.Unpaid => new SolidColorBrush(Colors.Red),
                _ => new SolidColorBrush(Colors.Red)
            };
        }
        return new SolidColorBrush(Colors.Red);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class DecimalToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is decimal cost)
        {
            return cost > 0;
        }
        return false;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class PaymentStatusColorConverter : IValueConverter
{
    public static readonly PaymentStatusColorConverter Instance = new();

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is PaymentStatus status)
        {
            return status switch
            {
                PaymentStatus.FullyPaid => "#43e97b", // Green
                PaymentStatus.PartiallyPaid => "#fa709a", // Orange/Pink
                PaymentStatus.Unpaid => "#ff9a9e", // Light Red
                _ => "#E0E0E0" // Gray
            };
        }
        return "#E0E0E0";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

public class DecimalToEgpConverter : IValueConverter
{
    private static readonly CultureInfo EgpCulture = new("ar-EG");
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value == null) return "0 ج.م";
        try
        {
            decimal d = System.Convert.ToDecimal(value, CultureInfo.InvariantCulture);
            // Use Arabic Egypt culture, ensure symbol ج.م
            var formatted = string.Format(EgpCulture, "{0:N2}", d);
            return formatted + " ج.م"; // Explicit to avoid different symbols
        }
        catch { return "0 ج.م"; }
    }
    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string s)
        {
            s = s.Replace("ج.م", "", StringComparison.OrdinalIgnoreCase).Trim();
            if (decimal.TryParse(s, NumberStyles.Any, EgpCulture, out var d)) return d;
        }
        return 0m;
    }
}
