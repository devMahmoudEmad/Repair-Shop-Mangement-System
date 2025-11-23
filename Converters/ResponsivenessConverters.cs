using System;
using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Input;

namespace AbuEishaRepairShop.Desktop.Converters;

/// <summary>
/// Converter for status color based on error state
/// </summary>
public class BoolToStatusColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool hasError)
        {
            return hasError ? Brush.Parse("#EF4444") : Brush.Parse("#374151");
        }
        return Brush.Parse("#374151");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for loading state to opacity
/// </summary>
public class LoadingToOpacityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isLoading)
        {
            return isLoading ? 0.6 : 1.0;
        }
        return 1.0;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for progress value to visibility
/// </summary>
public class ProgressToVisibilityConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is double progress)
        {
            return progress > 0;
        }
        return false;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for status message icon
/// </summary>
public class StatusToIconConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string status && !string.IsNullOrEmpty(status))
        {
            if (status.StartsWith("✅"))
                return "✅";
            else if (status.StartsWith("❌"))
                return "❌";
            else if (status.StartsWith("⚠️"))
                return "⚠️";
            else if (status.StartsWith("ℹ️"))
                return "ℹ️";
            else
                return "📋";
        }
        return "";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for loading state to cursor
/// </summary>
public class LoadingToCursorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool isLoading)
        {
            return new Cursor(isLoading ? StandardCursorType.Wait : StandardCursorType.Arrow);
        }
        return new Cursor(StandardCursorType.Arrow);
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Multi-value converter for operation state
/// </summary>
public class OperationStateConverter : IMultiValueConverter
{
    public object Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count >= 2 && values[0] is bool isLoading && values[1] is bool hasError)
        {
            if (isLoading)
                return "جاري العمل...";
            else if (hasError)
                return "حدث خطأ";
            else
                return "جاهز";
        }
        return "غير معروف";
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for elapsed time formatting
/// </summary>
public class ElapsedTimeConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is TimeSpan elapsed)
        {
            if (elapsed.TotalDays >= 1)
                return $"{elapsed.Days} يوم";
            else if (elapsed.TotalHours >= 1)
                return $"{elapsed.Hours} ساعة";
            else if (elapsed.TotalMinutes >= 1)
                return $"{elapsed.Minutes} دقيقة";
            else
                return $"{elapsed.Seconds} ثانية";
        }
        return "";
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Converter for operation status to color
/// </summary>
public class OperationStatusToColorConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is string status)
        {
            return status switch
            {
                "جاري العمل..." => Brush.Parse("#3B82F6"),
                "تم بنجاح" => Brush.Parse("#10B981"),
                "حدث خطأ" => Brush.Parse("#EF4444"),
                "تم إلغاء العملية" => Brush.Parse("#F59E0B"),
                _ => Brush.Parse("#6B7280")
            };
        }
        return Brush.Parse("#6B7280");
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        throw new NotImplementedException();
    }
}

/// <summary>
/// Negates a boolean value. Returns false for non-bool inputs by default.
/// </summary>
public class BooleanNegationConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is bool b)
            return !b;
        return false;
    }
}