using ActivityMonitor.Models;
using Avalonia;
using Avalonia.Media;
using Avalonia.Styling;
using FluentAvalonia.Styling;

namespace ActivityMonitor.Services;

/// <summary>Applies light/dark/system theme and the accent color; notifies charts about accent changes.</summary>
public static class ThemeService
{
    private static readonly Color FallbackAccent = Color.Parse("#0078D4");

    /// <summary>Raised on the UI thread whenever the effective accent color may have changed.</summary>
    public static event Action<Color>? AccentChanged;

    public static Color Accent { get; private set; } = FallbackAccent;

    public static void Apply(AppSettings settings)
    {
        var app = Application.Current;
        if (app is null) return;

        app.RequestedThemeVariant = settings.Theme switch
        {
            ThemeMode.Light => ThemeVariant.Light,
            ThemeMode.Dark => ThemeVariant.Dark,
            _ => ThemeVariant.Default,
        };

        var fluent = app.Styles.OfType<FluentAvaloniaTheme>().FirstOrDefault();
        if (fluent is not null)
        {
            Color? custom = settings.AccentColor is { } hex && Color.TryParse(hex, out var c) ? c : null;
            fluent.PreferUserAccentColor = custom is null;
            fluent.CustomAccentColor = custom;
        }

        RefreshAccent();
    }

    /// <summary>Re-reads SystemAccentColor from the resources (also after an OS theme change).</summary>
    public static void RefreshAccent()
    {
        var app = Application.Current;
        if (app is null) return;
        Accent = app.TryGetResource("SystemAccentColor", app.ActualThemeVariant, out var value) && value is Color color
            ? color
            : FallbackAccent;
        AccentChanged?.Invoke(Accent);
    }
}
