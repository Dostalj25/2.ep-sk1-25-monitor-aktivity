using ActivityMonitor.Models;
using ActivityMonitor.Services;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly MetricsService _metrics;
    private readonly Dictionary<string, PageViewModel> _pages;

    public OverviewViewModel Overview { get; } = new();
    public ProcessesViewModel Processes { get; } = new();
    public CpuViewModel Cpu { get; } = new();
    public MemoryViewModel Memory { get; } = new();
    public DiskViewModel Disk { get; } = new();
    public NetworkViewModel Network { get; } = new();
    public EnergyViewModel Energy { get; } = new();
    public SettingsViewModel Settings { get; }

    [ObservableProperty] private PageViewModel _currentPage;

    public MainWindowViewModel(AppSettings settings)
    {
        ChartData.SetInterval(settings.IntervalSeconds);
        _metrics = new MetricsService(TimeSpan.FromSeconds(settings.IntervalSeconds));

        Settings = new SettingsViewModel(settings, seconds =>
        {
            ChartData.SetInterval(seconds);
            _metrics.Interval = TimeSpan.FromSeconds(seconds);
        });

        _pages = new Dictionary<string, PageViewModel>
        {
            ["Overview"] = Overview,
            ["Processes"] = Processes,
            ["Cpu"] = Cpu,
            ["Memory"] = Memory,
            ["Disk"] = Disk,
            ["Network"] = Network,
            ["Energy"] = Energy,
            ["Settings"] = Settings,
        };
        _currentPage = Overview;

        // All pages are updated even when hidden, so their charts keep a full history.
        _metrics.Updated += snapshot =>
        {
            foreach (var page in _pages.Values)
            {
                try { page.Update(snapshot); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine($"{page.GetType().Name} update failed: {ex}"); }
            }
        };
        _metrics.Start();
    }

    public void Navigate(string key)
    {
        if (_pages.TryGetValue(key, out var page)) CurrentPage = page;
    }

    public void Dispose() => _metrics.Dispose();
}
