using ActivityMonitor.Models;
using ActivityMonitor.Services;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;

namespace ActivityMonitor.ViewModels;

/// <summary>One row of the process table; updated in place every tick.</summary>
public sealed partial class ProcessItemViewModel : ObservableObject
{
    public int Pid { get; }

    [ObservableProperty] [NotifyPropertyChangedFor(nameof(Initial))] private string _name = "";
    [ObservableProperty] private double _cpu;
    [ObservableProperty] private long _memory;
    [ObservableProperty] private int _threads;
    [ObservableProperty] private string _user = "";
    [ObservableProperty] private string? _path;
    [ObservableProperty] private Bitmap? _icon;

    /// <summary>Shown instead of the icon when the executable has none.</summary>
    public string Initial => Name.Length > 0 ? char.ToUpperInvariant(Name[0]).ToString() : "?";

    public ProcessItemViewModel(ProcessSample sample)
    {
        Pid = sample.Pid;
        Update(sample);
        _ = LoadIconAsync();
    }

    public void Update(ProcessSample s)
    {
        Name = s.Name;
        Cpu = s.CpuPercent;
        Memory = s.MemoryBytes;
        Threads = s.Threads;
        User = s.User;
        Path ??= s.Path;
    }

    private async Task LoadIconAsync()
    {
        try
        {
            Icon = await IconService.GetAsync(Path);
        }
        catch (Exception)
        {
            // no icon, the initial letter is shown
        }
    }
}
