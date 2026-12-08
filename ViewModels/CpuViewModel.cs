using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class CpuViewModel : PageViewModel
{
    public ChartData Chart { get; } = new("CPU", maxY: 100, showYAxis: true, labeler: v => $"{v:0} %");

    [ObservableProperty] private double _usage;
    [ObservableProperty] private int _logicalCores = Environment.ProcessorCount;
    [ObservableProperty] private int _processCount;
    [ObservableProperty] private int _threadCount;
    [ObservableProperty] private string _uptime = "—";

    public string Architecture { get; } = System.Runtime.InteropServices.RuntimeInformation.OSArchitecture.ToString();

    public override void Update(SystemSnapshot s)
    {
        Chart.Push(s.CpuPercent);
        Usage = s.CpuPercent;
        LogicalCores = s.LogicalCores;
        ProcessCount = s.Processes.Count;
        ThreadCount = s.ThreadCount;
        Uptime = s.Uptime.Days > 0
            ? $"{s.Uptime.Days} d {s.Uptime:hh\\:mm\\:ss}"
            : s.Uptime.ToString(@"hh\:mm\:ss");
    }
}
