using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using System.Text;
using ActivityMonitor.Models;

namespace ActivityMonitor.Services;

[SupportedOSPlatform("windows")]
public sealed class WindowsMetricsProvider : ISystemMetricsProvider
{
    private ulong _prevIdle, _prevTotal;
    private PerformanceCounter? _diskRead, _diskWrite, _pageFileUsage;
    private bool _countersTried;

    public double ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idle, out var kernel, out var user)) return 0;
        ulong total = kernel + user; // kernel time already includes idle time
        bool first = _prevTotal == 0;
        ulong dIdle = idle - _prevIdle, dTotal = total - _prevTotal;
        _prevIdle = idle;
        _prevTotal = total;
        if (first || dTotal == 0) return 0;
        return Math.Clamp((1.0 - (double)dIdle / dTotal) * 100.0, 0, 100);
    }

    public MemoryInfo ReadMemory()
    {
        var status = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref status)) return new MemoryInfo(0, 0, 0, 0);

        EnsureCounters();
        // Commit limit = RAM + page files, so the difference is the page file size.
        ulong swapTotal = status.ullTotalPageFile > status.ullTotalPhys ? status.ullTotalPageFile - status.ullTotalPhys : 0;
        double pagePercent = SafeNext(_pageFileUsage);
        ulong swapUsed = (ulong)(swapTotal * Math.Clamp(pagePercent, 0, 100) / 100.0);

        return new MemoryInfo(status.ullTotalPhys, status.ullTotalPhys - status.ullAvailPhys, swapTotal, swapUsed);
    }

    public (double Read, double Write) ReadDiskRates()
    {
        EnsureCounters();
        return (SafeNext(_diskRead), SafeNext(_diskWrite));
    }

    public BatteryInfo ReadBattery()
    {
        if (!GetSystemPowerStatus(out var s) || (s.BatteryFlag & 128) != 0 || s.BatteryFlag == 255)
            return BatteryInfo.None;

        bool onAc = s.ACLineStatus == 1;
        bool charging = (s.BatteryFlag & 8) != 0;
        double percent = s.BatteryLifePercent == 255 ? 0 : s.BatteryLifePercent;
        TimeSpan? remaining = s.BatteryLifeTime > 0 ? TimeSpan.FromSeconds(s.BatteryLifeTime) : null;
        string status = charging ? "Nabíjí se" : onAc ? (percent >= 100 ? "Nabito" : "Napájeno ze sítě") : "Vybíjí se";
        return new BatteryInfo(true, percent, charging, onAc, remaining, status);
    }

    public TimeSpan ReadUptime() => TimeSpan.FromMilliseconds(Environment.TickCount64);

    public IReadOnlyDictionary<int, ProcessExtra> ReadProcessExtras(IReadOnlyCollection<int> newPids)
    {
        var result = new Dictionary<int, ProcessExtra>(newPids.Count);
        foreach (int pid in newPids)
        {
            if (pid is 0 or 4)
            {
                result[pid] = new ProcessExtra("SYSTEM", null, null, null, null);
                continue;
            }

            string? user = null, path = null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero)
            {
                result[pid] = new ProcessExtra(null, null, null, null, null);
                continue;
            }
            try
            {
                var buffer = new StringBuilder(1024);
                int size = buffer.Capacity;
                if (QueryFullProcessImageName(h, 0, buffer, ref size)) path = buffer.ToString();

                if (OpenProcessToken(h, TOKEN_QUERY, out var token))
                {
                    try
                    {
                        using var identity = new WindowsIdentity(token);
                        user = identity.Name;
                        int slash = user.IndexOf('\\');
                        if (slash >= 0) user = user[(slash + 1)..];
                    }
                    catch (Exception) { /* token of a protected process */ }
                    finally { CloseHandle(token); }
                }
            }
            finally { CloseHandle(h); }

            result[pid] = new ProcessExtra(user, null, null, null, path);
        }
        return result;
    }

    private void EnsureCounters()
    {
        if (_countersTried) return;
        _countersTried = true;
        _diskRead = TryCounter("PhysicalDisk", "Disk Read Bytes/sec", "_Total");
        _diskWrite = TryCounter("PhysicalDisk", "Disk Write Bytes/sec", "_Total");
        _pageFileUsage = TryCounter("Paging File", "% Usage", "_Total");
    }

    private static PerformanceCounter? TryCounter(string category, string counter, string instance)
    {
        try
        {
            var c = new PerformanceCounter(category, counter, instance, readOnly: true);
            c.NextValue(); // first sample of a rate counter is always 0; prime it
            return c;
        }
        catch (Exception)
        {
            return null; // counters disabled / corrupted registry / missing rights
        }
    }

    private static double SafeNext(PerformanceCounter? counter)
    {
        try { return counter?.NextValue() ?? 0; }
        catch (Exception) { return 0; }
    }

    public void Dispose()
    {
        _diskRead?.Dispose();
        _diskWrite?.Dispose();
        _pageFileUsage?.Dispose();
    }

    // ---------- P/Invoke ----------

    private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
    private const uint TOKEN_QUERY = 0x0008;

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public int BatteryLifeTime;
        public int BatteryFullLifeTime;
    }

    // FILETIME is two little-endian DWORDs, i.e. a 64-bit tick count.
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out ulong idleTime, out ulong kernelTime, out ulong userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode, EntryPoint = "QueryFullProcessImageNameW")]
    private static extern bool QueryFullProcessImageName(IntPtr process, int flags, StringBuilder exeName, ref int size);

    [DllImport("advapi32.dll", SetLastError = true)]
    private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr handle);
}
