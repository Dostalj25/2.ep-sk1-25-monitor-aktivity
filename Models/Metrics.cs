namespace ActivityMonitor.Models;

/// <summary>Physical memory and swap / page file, in bytes.</summary>
public sealed record MemoryInfo(ulong Total, ulong Used, ulong SwapTotal, ulong SwapUsed)
{
    public ulong Free => Total > Used ? Total - Used : 0;
    public double UsedPercent => Total == 0 ? 0 : Used * 100.0 / Total;
    public double SwapPercent => SwapTotal == 0 ? 0 : SwapUsed * 100.0 / SwapTotal;
}

public sealed record BatteryInfo(bool HasBattery, double Percent, bool IsCharging, bool OnAcPower, TimeSpan? Remaining, string Status)
{
    public static readonly BatteryInfo None = new(false, 0, false, true, null, "Bez baterie");
}

public sealed record DriveUsage(string Name, string Label, string Format, ulong Total, ulong Free)
{
    public ulong Used => Total - Free;
    public double UsedPercent => Total == 0 ? 0 : Used * 100.0 / Total;
}

public sealed record AdapterInfo(
    string Id, string Name, string Description, string Type, string Status,
    long SpeedBitsPerSecond, string MacAddress, string Addresses,
    double ReceivedPerSecond, double SentPerSecond)
{
    public string SpeedText => SpeedBitsPerSecond switch
    {
        <= 0 => "—",
        >= 1_000_000_000 => $"{SpeedBitsPerSecond / 1e9:0.#} Gb/s",
        _ => $"{SpeedBitsPerSecond / 1e6:0} Mb/s",
    };
}

/// <summary>Platform-specific per-process data that System.Diagnostics.Process cannot always provide.</summary>
public sealed record ProcessExtra(string? User, TimeSpan? CpuTime, long? ResidentBytes, int? Threads, string? Path);

public sealed record ProcessSample(int Pid, string Name, double CpuPercent, long MemoryBytes, int Threads, string User, string? Path);

public sealed record SystemSnapshot(
    double CpuPercent,
    MemoryInfo Memory,
    double DiskReadPerSecond,
    double DiskWritePerSecond,
    double NetReceivedPerSecond,
    double NetSentPerSecond,
    IReadOnlyList<DriveUsage> Drives,
    IReadOnlyList<AdapterInfo> Adapters,
    BatteryInfo Battery,
    IReadOnlyList<ProcessSample> Processes,
    int LogicalCores,
    int ThreadCount,
    TimeSpan Uptime);
