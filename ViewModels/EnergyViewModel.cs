using ActivityMonitor.Models;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

public sealed partial class EnergyViewModel : PageViewModel
{
    [ObservableProperty] private bool _hasBattery;
    [ObservableProperty] private double _percent;
    [ObservableProperty] private string _status = "Načítání…";
    [ObservableProperty] private string _powerSource = "—";
    [ObservableProperty] private string _remaining = "—";
    [ObservableProperty] private bool _isCharging;

    public override void Update(SystemSnapshot s)
    {
        var b = s.Battery;
        HasBattery = b.HasBattery;
        Status = b.Status;
        if (!b.HasBattery) return;

        Percent = b.Percent;
        IsCharging = b.IsCharging;
        PowerSource = b.OnAcPower ? "Napájecí adaptér" : "Baterie";
        Remaining = b.Remaining is { } r
            ? $"{(int)r.TotalHours} h {r.Minutes} min {(b.IsCharging ? "do nabití" : "zbývá")}"
            : b.IsCharging ? "Počítá se…" : b.OnAcPower ? "—" : "Odhad není k dispozici";
    }
}
