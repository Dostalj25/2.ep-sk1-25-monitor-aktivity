using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using ActivityMonitor.Models;
using Avalonia.Threading;

namespace ActivityMonitor.Services;

/// <summary>
/// Samples the system on a background task (PeriodicTimer) and raises <see cref="Updated"/>
/// on the UI thread. Platform-specific readings come from <see cref="ISystemMetricsProvider"/>.
/// </summary>
public sealed class MetricsService : IDisposable
{
    private readonly ISystemMetricsProvider _provider;
    private readonly PeriodicTimer _timer;
    private readonly CancellationTokenSource _cts = new();

    // state kept between two samples (only touched by the sampling task)
    private readonly Dictionary<int, ProcessExtra> _extras = new();
    private Dictionary<int, (TimeSpan Cpu, string Name)> _prevCpu = new();
    private Dictionary<string, (long Rx, long Tx)> _prevNet = new();
    private long _prevTimestamp;

    public MetricsService(TimeSpan interval)
    {
        _provider = CreateProvider();
        _timer = new PeriodicTimer(interval);
    }

    /// <summary>Raised on the UI thread after every sample.</summary>
    public event Action<SystemSnapshot>? Updated;

    public TimeSpan Interval
    {
        get => _timer.Period;
        set => _timer.Period = value;
    }

    public static ISystemMetricsProvider CreateProvider()
    {
        if (OperatingSystem.IsWindows()) return new WindowsMetricsProvider();
        if (OperatingSystem.IsMacOS()) return new MacMetricsProvider();
        throw new PlatformNotSupportedException("Monitor aktivity podporuje pouze Windows a macOS.");
    }

    public void Start() => _ = Task.Run(LoopAsync);

    private async Task LoopAsync()
    {
        try
        {
            // Prime all delta-based counters, so the first published sample already has real rates.
            TryCollect();
            await Task.Delay(500, _cts.Token);
            Publish(TryCollect());

            while (await _timer.WaitForNextTickAsync(_cts.Token))
                Publish(TryCollect());
        }
        catch (OperationCanceledException)
        {
            // shutting down
        }
    }

    private void Publish(SystemSnapshot? snapshot)
    {
        if (snapshot is null) return;
        Dispatcher.UIThread.Post(() => Updated?.Invoke(snapshot));
    }

    private SystemSnapshot? TryCollect()
    {
        try
        {
            return Collect();
        }
        catch (Exception ex)
        {
            // A single failed sample must never stop the loop or crash the app.
            Debug.WriteLine($"Sampling failed: {ex}");
            return null;
        }
    }

    private SystemSnapshot Collect()
    {
        long now = Stopwatch.GetTimestamp();
        double elapsed = _prevTimestamp == 0 ? 0 : Stopwatch.GetElapsedTime(_prevTimestamp, now).TotalSeconds;
        _prevTimestamp = now;

        double cpu = _provider.ReadCpuPercent();
        var memory = _provider.ReadMemory();
        var (diskRead, diskWrite) = _provider.ReadDiskRates();
        var (rx, tx, adapters) = ReadNetwork(elapsed);
        var (processes, threads) = ReadProcesses(elapsed);

        return new SystemSnapshot(
            cpu, memory, diskRead, diskWrite, rx, tx,
            ReadDrives(), adapters, _provider.ReadBattery(),
            processes, Environment.ProcessorCount, threads, _provider.ReadUptime());
    }

    private (List<ProcessSample> Samples, int Threads) ReadProcesses(double elapsed)
    {
        var processes = Process.GetProcesses();
        var samples = new List<ProcessSample>(processes.Length);
        var nextCpu = new Dictionary<int, (TimeSpan, string)>(processes.Length);
        int cores = Environment.ProcessorCount;
        int totalThreads = 0;

        try
        {
            var newPids = new List<int>();
            foreach (var p in processes)
                if (!_extras.ContainsKey(p.Id)) newPids.Add(p.Id);
            foreach (var (pid, extra) in _provider.ReadProcessExtras(newPids))
                _extras[pid] = extra;

            foreach (var p in processes)
            {
                int pid = p.Id;
                string name;
                try { name = p.ProcessName; }
                catch (Exception) { continue; } // exited between enumeration and now

                _extras.TryGetValue(pid, out var extra);
                TimeSpan? cpuTime = extra?.CpuTime ?? Try(() => p.TotalProcessorTime);
                long memory = extra?.ResidentBytes ?? Try(() => p.WorkingSet64) ?? 0;
                int threads = extra?.Threads ?? Try(() => p.Threads.Count) ?? 0;
                totalThreads += threads;

                double cpuPercent = 0;
                if (cpuTime is { } t)
                {
                    if (elapsed > 0 && _prevCpu.TryGetValue(pid, out var prev) && prev.Name == name)
                        cpuPercent = Math.Clamp((t - prev.Cpu).TotalSeconds / (elapsed * cores) * 100.0, 0, 100);
                    nextCpu[pid] = (t, name);
                }

                // ProcessName is truncated on macOS (16 chars); prefer the full executable file name.
                string? path = extra?.Path;
                string fileName = string.IsNullOrEmpty(path) ? "" : Path.GetFileName(path);
                if (fileName.Length > name.Length && fileName.StartsWith(name, StringComparison.Ordinal))
                    name = fileName;

                samples.Add(new ProcessSample(pid, name, cpuPercent, memory, threads, extra?.User ?? "—", path));
            }
        }
        finally
        {
            foreach (var p in processes) p.Dispose();
        }

        _prevCpu = nextCpu;
        var alive = samples.Select(s => s.Pid).ToHashSet();
        foreach (var dead in _extras.Keys.Where(pid => !alive.Contains(pid)).ToList())
            _extras.Remove(dead);

        return (samples, totalThreads);
    }

    private (double Rx, double Tx, List<AdapterInfo> Adapters) ReadNetwork(double elapsed)
    {
        var adapters = new List<AdapterInfo>();
        var next = new Dictionary<string, (long, long)>();
        double totalRx = 0, totalTx = 0;

        NetworkInterface[] nics;
        try { nics = NetworkInterface.GetAllNetworkInterfaces(); }
        catch (NetworkInformationException) { return (0, 0, adapters); }

        foreach (var nic in nics)
        {
            try
            {
                if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;

                long rxBytes, txBytes;
                try
                {
                    var stats = nic.GetIPStatistics();
                    (rxBytes, txBytes) = (stats.BytesReceived, stats.BytesSent);
                }
                catch (PlatformNotSupportedException)
                {
                    var stats = nic.GetIPv4Statistics();
                    (rxBytes, txBytes) = (stats.BytesReceived, stats.BytesSent);
                }
                next[nic.Id] = (rxBytes, txBytes);

                double rx = 0, tx = 0;
                if (elapsed > 0 && _prevNet.TryGetValue(nic.Id, out var prev))
                {
                    rx = Math.Max(0, rxBytes - prev.Rx) / elapsed;
                    tx = Math.Max(0, txBytes - prev.Tx) / elapsed;
                }
                totalRx += rx;
                totalTx += tx;

                if (nic.OperationalStatus != OperationalStatus.Up) continue;

                var addresses = nic.GetIPProperties().UnicastAddresses
                    .Select(a => a.Address)
                    .Where(a => a.AddressFamily == AddressFamily.InterNetwork ||
                                (a.AddressFamily == AddressFamily.InterNetworkV6 && !a.IsIPv6LinkLocal))
                    .Select(a => a.ToString())
                    .ToList();
                if (addresses.Count == 0) continue; // e.g. macOS awdl0/utunN: up, but not really connected

                var mac = nic.GetPhysicalAddress().GetAddressBytes();

                adapters.Add(new AdapterInfo(
                    nic.Id, nic.Name, nic.Description, nic.NetworkInterfaceType.ToString(),
                    nic.OperationalStatus.ToString(), Try(() => nic.Speed) ?? -1,
                    mac.Length == 0 ? "—" : string.Join(":", mac.Select(b => b.ToString("X2"))),
                    string.Join(", ", addresses),
                    rx, tx));
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException or InvalidOperationException)
            {
                // interface disappeared or statistics not available
            }
        }

        _prevNet = next;
        adapters.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        return (totalRx, totalTx, adapters);
    }

    private static List<DriveUsage> ReadDrives()
    {
        var result = new List<DriveUsage>();
        foreach (var d in DriveInfo.GetDrives())
        {
            try
            {
                if (!d.IsReady || d.TotalSize <= 0) continue;
                string label;
                if (OperatingSystem.IsWindows())
                {
                    if (d.DriveType is not (DriveType.Fixed or DriveType.Removable)) continue;
                    label = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Místní disk" : d.VolumeLabel;
                }
                else
                {
                    // macOS lists dozens of internal APFS mounts; show only the root and user volumes.
                    if (d.Name == "/") label = "Systémový disk";
                    else if (d.Name.StartsWith("/Volumes/", StringComparison.Ordinal)) label = Path.GetFileName(d.Name);
                    else continue;
                }
                result.Add(new DriveUsage(d.Name, label, d.DriveFormat, (ulong)d.TotalSize, (ulong)d.AvailableFreeSpace));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // drive not accessible right now
            }
        }
        return result;
    }

    private static T? Try<T>(Func<T> read) where T : struct
    {
        try { return read(); }
        catch (Exception) { return null; } // access denied, process exited, not supported
    }

    public void Dispose()
    {
        _cts.Cancel();
        _timer.Dispose();
        _provider.Dispose();
    }
}
