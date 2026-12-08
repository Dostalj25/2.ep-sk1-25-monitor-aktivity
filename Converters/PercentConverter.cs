using System.Globalization;
using Avalonia.Data.Converters;

namespace ActivityMonitor.Converters;

/// <summary>Formats a 0–100 number as a percentage with one decimal place, e.g. "12,3 %".</summary>
public sealed class PercentConverter : IValueConverter
{
    public static readonly PercentConverter Instance = new();

    public static string Format(double percent) => string.Format(CultureInfo.CurrentCulture, "{0:0.0} %", percent);

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
        => value is null ? null : Format(System.Convert.ToDouble(value, CultureInfo.InvariantCulture));

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
