using System.Globalization;
using Avalonia.Data.Converters;

namespace ActivityMonitor.Converters;

/// <summary>
/// Formats a byte count as B / KB / MB / GB / TB (base 1024).
/// ConverterParameter "rate" appends "/s".
/// </summary>
public sealed class BytesConverter : IValueConverter
{
    public static readonly BytesConverter Instance = new();

    private static readonly string[] Units = ["B", "KB", "MB", "GB", "TB", "PB"];

    public static string Format(double bytes)
    {
        if (double.IsNaN(bytes) || bytes < 0) bytes = 0;
        int unit = 0;
        while (bytes >= 1000 && unit < Units.Length - 1) // 1000+ rolls over so "1024 B" never shows
        {
            bytes /= 1024;
            unit++;
        }
        return unit == 0
            ? $"{bytes:0} {Units[unit]}"
            : string.Format(CultureInfo.CurrentCulture, "{0:0.0} {1}", bytes, Units[unit]);
    }

    public static string FormatRate(double bytesPerSecond) => Format(bytesPerSecond) + "/s";

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        if (value is null) return null;
        double bytes = System.Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return parameter as string == "rate" ? FormatRate(bytes) : Format(bytes);
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
