using System.Collections.ObjectModel;
using ActivityMonitor.Converters;
using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class NetworkViewModel : PageViewModel
{
    public ChartData Chart { get; } = new(["Přijato", "Odesláno"], maxY: null, showYAxis: true, labeler: BytesConverter.FormatRate);

    public ObservableCollection<AdapterInfo> Adapters { get; } = new();

    [ObservableProperty] private double _received;
    [ObservableProperty] private double _sent;

    public override void Update(SystemSnapshot s)
    {
        Chart.Push(s.NetReceivedPerSecond, s.NetSentPerSecond);
        Received = s.NetReceivedPerSecond;
        Sent = s.NetSentPerSecond;
        Sync(Adapters, s.Adapters);
    }
}
