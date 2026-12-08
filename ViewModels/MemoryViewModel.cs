using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class MemoryViewModel : PageViewModel
{
    public ChartData Chart { get; } = new("Paměť", maxY: 100, showYAxis: true, labeler: v => $"{v:0} %");

    [ObservableProperty] private ulong _used;
    [ObservableProperty] private ulong _free;
    [ObservableProperty] private ulong _total;
    [ObservableProperty] private double _usedPercent;
    [ObservableProperty] private ulong _swapUsed;
    [ObservableProperty] private ulong _swapTotal;
    [ObservableProperty] private double _swapPercent;
    [ObservableProperty] private bool _hasSwap;

    public string SwapTitle { get; } = OperatingSystem.IsWindows() ? "Stránkovací soubor" : "Swap";

    public override void Update(SystemSnapshot s)
    {
        var m = s.Memory;
        Chart.Push(m.UsedPercent);
        Used = m.Used;
        Free = m.Free;
        Total = m.Total;
        UsedPercent = m.UsedPercent;
        SwapUsed = m.SwapUsed;
        SwapTotal = m.SwapTotal;
        SwapPercent = m.SwapPercent;
        HasSwap = m.SwapTotal > 0;
    }
}
