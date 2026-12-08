using ActivityMonitor.Converters;
using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class OverviewViewModel : PageViewModel
{
    public ChartData CpuChart { get; } = new("CPU");
    public ChartData MemoryChart { get; } = new("Paměť");
    public ChartData DiskChart { get; } = new(["Čtení", "Zápis"], maxY: null);
    public ChartData NetworkChart { get; } = new(["Přijato", "Odesláno"], maxY: null);

    [ObservableProperty] private string _cpuText = "—";
    [ObservableProperty] private string _cpuDetail = "";
    [ObservableProperty] private string _memoryText = "—";
    [ObservableProperty] private string _memoryDetail = "";
    [ObservableProperty] private string _diskText = "—";
    [ObservableProperty] private string _diskDetail = "";
    [ObservableProperty] private string _networkText = "—";
    [ObservableProperty] private string _networkDetail = "";

    public override void Update(SystemSnapshot s)
    {
        CpuChart.Push(s.CpuPercent);
        CpuText = PercentConverter.Format(s.CpuPercent);
        CpuDetail = $"{s.LogicalCores} logických procesorů · {s.Processes.Count} procesů";

        MemoryChart.Push(s.Memory.UsedPercent);
        MemoryText = PercentConverter.Format(s.Memory.UsedPercent);
        MemoryDetail = $"{BytesConverter.Format(s.Memory.Used)} z {BytesConverter.Format(s.Memory.Total)}";

        DiskChart.Push(s.DiskReadPerSecond, s.DiskWritePerSecond);
        DiskText = BytesConverter.FormatRate(s.DiskReadPerSecond + s.DiskWritePerSecond);
        DiskDetail = $"Čtení {BytesConverter.FormatRate(s.DiskReadPerSecond)} · Zápis {BytesConverter.FormatRate(s.DiskWritePerSecond)}";

        NetworkChart.Push(s.NetReceivedPerSecond, s.NetSentPerSecond);
        NetworkText = BytesConverter.FormatRate(s.NetReceivedPerSecond + s.NetSentPerSecond);
        NetworkDetail = $"↓ {BytesConverter.FormatRate(s.NetReceivedPerSecond)} · ↑ {BytesConverter.FormatRate(s.NetSentPerSecond)}";
    }
}
