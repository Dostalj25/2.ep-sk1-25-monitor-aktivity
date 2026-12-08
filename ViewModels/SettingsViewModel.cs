using ActivityMonitor.Models;
using ActivityMonitor.Services;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed record AccentOption(string Name, string? Hex)
{
    public IBrush Brush { get; } = Hex is null ? Brushes.Transparent : new SolidColorBrush(Color.Parse(Hex));
    public bool IsSystem => Hex is null;
}

public sealed partial class SettingsViewModel : PageViewModel
{
    private static readonly int[] Intervals = [1, 2, 5];

    private readonly AppSettings _settings;
    private readonly Action<int> _intervalChanged;

    public IReadOnlyList<string> IntervalNames { get; } = ["1 sekunda", "2 sekundy", "5 sekund"];
    public IReadOnlyList<string> ThemeNames { get; } = ["Podle systému", "Světlý", "Tmavý"];

    public IReadOnlyList<AccentOption> Accents { get; } =
    [
        new("Systémová", null),
        new("Modrá", "#0078D4"),
        new("Tyrkysová", "#00B7C3"),
        new("Zelená", "#107C10"),
        new("Fialová", "#8764B8"),
        new("Růžová", "#E3008C"),
        new("Červená", "#E81123"),
        new("Oranžová", "#CA5010"),
        new("Zlatá", "#C19C00"),
    ];

    [ObservableProperty] private int _intervalIndex;
    [ObservableProperty] private int _themeIndex;
    [ObservableProperty] private AccentOption _selectedAccent;

    public SettingsViewModel(AppSettings settings, Action<int> intervalChanged)
    {
        _settings = settings;
        _intervalChanged = intervalChanged;
        _intervalIndex = Math.Max(0, Array.IndexOf(Intervals, settings.IntervalSeconds));
        _themeIndex = (int)settings.Theme;
        _selectedAccent = Accents.FirstOrDefault(a => string.Equals(a.Hex, settings.AccentColor, StringComparison.OrdinalIgnoreCase)) ?? Accents[0];
    }

    partial void OnIntervalIndexChanged(int value)
    {
        if (value < 0) return;
        _settings.IntervalSeconds = Intervals[value];
        _intervalChanged(_settings.IntervalSeconds);
        SettingsService.Save(_settings);
    }

    partial void OnThemeIndexChanged(int value)
    {
        if (value < 0) return;
        _settings.Theme = (ThemeMode)value;
        ThemeService.Apply(_settings);
        SettingsService.Save(_settings);
    }

    partial void OnSelectedAccentChanged(AccentOption value)
    {
        if (value is null) return;
        _settings.AccentColor = value.Hex;
        ThemeService.Apply(_settings);
        SettingsService.Save(_settings);
    }
}
