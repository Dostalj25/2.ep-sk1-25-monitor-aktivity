namespace ActivityMonitor.Models;

public enum ThemeMode { System, Light, Dark }

public sealed class AppSettings
{
    /// <summary>Refresh interval in seconds: 1, 2 or 5.</summary>
    public int IntervalSeconds { get; set; } = 1;

    public ThemeMode Theme { get; set; } = ThemeMode.System;

    /// <summary>Accent color as #RRGGBB, or null for the system accent.</summary>
    public string? AccentColor { get; set; }
}
