using System.Collections.ObjectModel;
using ActivityMonitor.Converters;
using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class DiskViewModel : PageViewModel
{
    public ChartData Chart { get; } = new(["Čtení", "Zápis"], maxY: null, showYAxis: true, labeler: BytesConverter.FormatRate);

    public ObservableCollection<DriveUsage> Drives { get; } = new();

    [ObservableProperty] private double _readRate;
    [ObservableProperty] private double _writeRate;

    public override void Update(SystemSnapshot s)
    {
        Chart.Push(s.DiskReadPerSecond, s.DiskWritePerSecond);
        ReadRate = s.DiskReadPerSecond;
        WriteRate = s.DiskWritePerSecond;
        Sync(Drives, s.Drives);
    }
}
