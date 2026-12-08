using ActivityMonitor.Models;

namespace ActivityMonitor.Services;

/// <summary>
/// Platform-specific system readings. Everything that is identical on both platforms
/// (process list, network interfaces, drive usage) lives in <see cref="MetricsService"/>.
/// Methods are called from a single background thread, never concurrently.
/// </summary>
public interface ISystemMetricsProvider : IDisposable
{
    /// <summary>Total CPU busy percentage (0–100) since the previous call. First call may return 0.</summary>
    double ReadCpuPercent();

    MemoryInfo ReadMemory();

    /// <summary>Disk read/write throughput in bytes per second since the previous call.</summary>
    (double Read, double Write) ReadDiskRates();

    BatteryInfo ReadBattery();

    TimeSpan ReadUptime();

    /// <summary>
    /// Extra per-process data (owner, executable path, and on macOS CPU time / RSS for processes
    /// owned by other users). <paramref name="newPids"/> are PIDs seen for the first time;
    /// implementations may return data for just those or for all processes.
    /// </summary>
    IReadOnlyDictionary<int, ProcessExtra> ReadProcessExtras(IReadOnlyCollection<int> newPids);
}
