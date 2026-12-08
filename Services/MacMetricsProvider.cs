using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text.RegularExpressions;
using ActivityMonitor.Models;

namespace ActivityMonitor.Services;

[SupportedOSPlatform("macos")]
public sealed partial class MacMetricsProvider : ISystemMetricsProvider
{
    private readonly uint _host = mach_host_self();
    private ulong _prevIdle, _prevTotal;
    private ulong _prevDiskRead, _prevDiskWrite;
    private long _prevDiskTimestamp;

    public unsafe double ReadCpuPercent()
    {
        // host_cpu_load_info: ticks for user, system, idle, nice (summed over all cores)
        uint* ticks = stackalloc uint[4];
        uint count = 4;
        if (host_statistics(_host, HOST_CPU_LOAD_INFO, ticks, ref count) != 0) return 0;

        ulong idle = ticks[2];
        ulong total = (ulong)ticks[0] + ticks[1] + ticks[2] + ticks[3];
        bool first = _prevTotal == 0;
        ulong dIdle = idle - _prevIdle, dTotal = total - _prevTotal;
        _prevIdle = idle;
        _prevTotal = total;
        if (first || dTotal == 0) return 0;
        return Math.Clamp((1.0 - (double)dIdle / dTotal) * 100.0, 0, 100);
    }

    public MemoryInfo ReadMemory()
    {
        ulong total = SysctlValue<ulong>("hw.memsize");

        // Same definition as Activity Monitor: used = app memory + wired + compressed,
        // where app memory = anonymous pages - purgeable pages.
        string vm = Run("/usr/bin/vm_stat");
        ulong pageSize = 4096;
        var pageMatch = PageSizeRegex().Match(vm);
        if (pageMatch.Success) pageSize = ulong.Parse(pageMatch.Groups[1].Value, CultureInfo.InvariantCulture);

        var pages = new Dictionary<string, ulong>();
        foreach (Match m in VmStatLineRegex().Matches(vm))
            pages[m.Groups[1].Value.Trim()] = ulong.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);

        ulong Get(string key) => pages.TryGetValue(key, out var v) ? v : 0;
        ulong anonymous = Get("Anonymous pages");
        ulong purgeable = Get("Pages purgeable");
        ulong app = anonymous > purgeable ? anonymous - purgeable : 0;
        ulong used = (app + Get("Pages wired down") + Get("Pages occupied by compressor")) * pageSize;
        if (total > 0 && used > total) used = total;

        var swap = SysctlValue<XswUsage>("vm.swapusage");
        return new MemoryInfo(total, used, swap.Total, swap.Used);
    }

    public (double Read, double Write) ReadDiskRates()
    {
        // iostat on macOS reports only combined MB, so read the per-driver byte counters
        // (cumulative since boot) from the I/O Registry and differentiate them.
        string output = Run("/usr/sbin/ioreg", "-c", "IOBlockStorageDriver", "-r", "-w", "0");
        ulong read = 0, write = 0;
        foreach (Match m in DiskBytesRegex().Matches(output))
        {
            ulong value = ulong.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            if (m.Groups[1].Value == "Read") read += value; else write += value;
        }

        long now = Stopwatch.GetTimestamp();
        double seconds = Stopwatch.GetElapsedTime(_prevDiskTimestamp, now).TotalSeconds;
        bool first = _prevDiskTimestamp == 0;
        double r = first || read < _prevDiskRead ? 0 : (read - _prevDiskRead) / seconds;
        double w = first || write < _prevDiskWrite ? 0 : (write - _prevDiskWrite) / seconds;
        _prevDiskRead = read;
        _prevDiskWrite = write;
        _prevDiskTimestamp = now;
        return (r, w);
    }

    public BatteryInfo ReadBattery()
    {
        // e.g. " -InternalBattery-0 (id=123)	76%; discharging; 7:42 remaining present: true"
        string output = Run("/usr/bin/pmset", "-g", "batt");
        var m = BatteryRegex().Match(output);
        if (!m.Success) return BatteryInfo.None;

        double percent = double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        string state = m.Groups[2].Value.Trim().ToLowerInvariant();
        bool onAc = output.Contains("'AC Power'", StringComparison.Ordinal);
        bool charging = state == "charging";

        TimeSpan? remaining = null;
        var t = RemainingRegex().Match(output);
        if (t.Success)
        {
            var ts = new TimeSpan(int.Parse(t.Groups[1].Value), int.Parse(t.Groups[2].Value), 0);
            if (ts > TimeSpan.Zero) remaining = ts;
        }

        string status = state switch
        {
            "charging" => "Nabíjí se",
            "discharging" => "Vybíjí se",
            "charged" => "Nabito",
            "finishing charge" => "Dokončuje nabíjení",
            _ when onAc => "Napájeno ze sítě (nenabíjí)",
            _ => state,
        };
        return new BatteryInfo(true, percent, charging, onAc, remaining, status);
    }

    public TimeSpan ReadUptime()
    {
        var boot = SysctlValue<Timeval>("kern.boottime");
        if (boot.Seconds == 0) return TimeSpan.FromMilliseconds(Environment.TickCount64);
        return DateTimeOffset.UtcNow - DateTimeOffset.FromUnixTimeSeconds(boot.Seconds);
    }

    public IReadOnlyDictionary<int, ProcessExtra> ReadProcessExtras(IReadOnlyCollection<int> newPids)
    {
        // /bin/ps is setuid root, so unlike System.Diagnostics.Process it can read CPU time and
        // RSS of processes owned by root and other users. One call covers every process.
        var result = new Dictionary<int, ProcessExtra>();

        // "ps -M" prints one line per thread; the requested pid is the last column of every line.
        var threads = new Dictionary<int, int>();
        foreach (var line in Run("/bin/ps", "-axM", "-o", "pid=").Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            int lastSpace = line.TrimEnd().LastIndexOf(' ');
            if (int.TryParse(line.AsSpan(lastSpace + 1).Trim(), out int threadPid))
                threads[threadPid] = threads.GetValueOrDefault(threadPid) + 1;
        }

        string output = Run("/bin/ps", "-axo", "pid=,user=,rss=,cputime=,comm=");
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.Split((char[]?)null, 5, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 4 || !int.TryParse(parts[0], out int pid)) continue;
            long? rss = long.TryParse(parts[2], out long kb) ? kb * 1024 : null;
            TimeSpan? cpu = ParseCpuTime(parts[3]);
            string? path = parts.Length == 5 ? parts[4].Trim() : null;
            int? threadCount = threads.TryGetValue(pid, out int n) ? n : null;
            result[pid] = new ProcessExtra(parts[1], cpu, rss, threadCount, path);
        }
        return result;
    }

    /// <summary>Parses ps "cputime": [dd-][hh:]mm:ss.ss (minutes may exceed 59).</summary>
    internal static TimeSpan? ParseCpuTime(string s)
    {
        int days = 0;
        int dash = s.IndexOf('-');
        if (dash > 0)
        {
            if (!int.TryParse(s[..dash], out days)) return null;
            s = s[(dash + 1)..];
        }
        var fields = s.Split(':');
        double seconds = 0;
        foreach (var f in fields)
        {
            if (!double.TryParse(f, NumberStyles.Float, CultureInfo.InvariantCulture, out double v)) return null;
            seconds = seconds * 60 + v;
        }
        return TimeSpan.FromSeconds(seconds + days * 86400.0);
    }

    /// <summary>Runs a command and returns its stdout, or an empty string on any failure.</summary>
    internal static string Run(string file, params string[] args)
    {
        const int timeoutMs = 3000;
        try
        {
            var info = new ProcessStartInfo(file)
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true,
            };
            foreach (var a in args) info.ArgumentList.Add(a);
            using var p = Process.Start(info);
            if (p is null) return "";
            var stdout = p.StandardOutput.ReadToEndAsync();
            _ = p.StandardError.ReadToEndAsync();
            if (!p.WaitForExit(timeoutMs))
            {
                try { p.Kill(); } catch (Exception) { /* already gone */ }
                return "";
            }
            return stdout.Result;
        }
        catch (Exception)
        {
            return "";
        }
    }

    public void Dispose() { }

    // ---------- native ----------

    private const int HOST_CPU_LOAD_INFO = 3;

    [StructLayout(LayoutKind.Sequential)]
    private struct XswUsage
    {
        public ulong Total;
        public ulong Available;
        public ulong Used;
        public uint PageSize;
        public int Encrypted;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Timeval
    {
        public long Seconds;
        public long Microseconds; // int + padding on 64-bit
    }

    private static unsafe T SysctlValue<T>(string name) where T : unmanaged
    {
        T value = default;
        nint size = sizeof(T);
        return sysctlbyname(name, &value, ref size, IntPtr.Zero, 0) == 0 ? value : default;
    }

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern uint mach_host_self();

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern unsafe int host_statistics(uint host, int flavor, uint* info, ref uint count);

    [DllImport("/usr/lib/libSystem.dylib")]
    private static extern unsafe int sysctlbyname(string name, void* oldp, ref nint oldlenp, IntPtr newp, nint newlen);

    [GeneratedRegex(@"page size of (\d+) bytes")]
    private static partial Regex PageSizeRegex();

    [GeneratedRegex(@"^([^:\n]+):\s+(\d+)\.", RegexOptions.Multiline)]
    private static partial Regex VmStatLineRegex();

    [GeneratedRegex(@"""Bytes \((Read|Write)\)""=(\d+)")]
    private static partial Regex DiskBytesRegex();

    [GeneratedRegex(@"InternalBattery[^\t]*\t\s*(\d+)%;\s*([^;]+);")]
    private static partial Regex BatteryRegex();

    [GeneratedRegex(@"(\d+):(\d+) remaining")]
    private static partial Regex RemainingRegex();
}
