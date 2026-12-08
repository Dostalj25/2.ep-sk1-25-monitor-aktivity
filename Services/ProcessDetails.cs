using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;

namespace ActivityMonitor.Services;

public sealed record ProcessDetail(int Pid, string Name, string User, string Path, string StartTime, string Priority);

public static class ProcessDetails
{
    private const string Unavailable = "Nedostupné (přístup odepřen)";

    /// <summary>Reads details of a running process; returns null if it has already exited.</summary>
    public static ProcessDetail? Read(int pid, string name, string user, string? knownPath)
    {
        string path = knownPath ?? Unavailable, start = Unavailable, priority = Unavailable;
        try
        {
            using var p = Process.GetProcessById(pid);
            if (knownPath is null)
            {
                try { path = p.MainModule?.FileName ?? Unavailable; } catch (Exception) { /* denied */ }
            }
            try { start = p.StartTime.ToString("G", CultureInfo.CurrentCulture); } catch (Exception) { /* denied */ }
            try { priority = $"{PriorityName(p.PriorityClass)} (základní {p.BasePriority})"; }
            catch (Exception)
            {
                try { priority = $"Základní {p.BasePriority}"; } catch (Exception) { /* denied */ }
            }
        }
        catch (ArgumentException)
        {
            return null; // process is gone
        }
        catch (InvalidOperationException)
        {
            return null;
        }

        // /bin/ps is setuid on macOS and can describe processes of other users.
        if (OperatingSystem.IsMacOS() && (start == Unavailable || priority == Unavailable))
        {
            var ps = MacMetricsProvider.Run("/bin/ps", "-o", "nice=,lstart=", "-p", pid.ToString(CultureInfo.InvariantCulture)).Trim();
            var m = Regex.Match(ps, @"^(-?\d+)\s+(.+)$");
            if (m.Success)
            {
                if (priority == Unavailable) priority = $"nice {m.Groups[1].Value}";
                var stamp = Regex.Replace(m.Groups[2].Value.Trim(), @"\s+", " ");
                if (start == Unavailable && DateTime.TryParseExact(stamp, "ddd MMM d HH:mm:ss yyyy",
                        CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var started))
                    start = started.ToString("G", CultureInfo.CurrentCulture);
            }
        }

        return new ProcessDetail(pid, name, user, path, start, priority);
    }

    private static string PriorityName(ProcessPriorityClass c) => c switch
    {
        ProcessPriorityClass.Idle => "Nízká",
        ProcessPriorityClass.BelowNormal => "Nižší než normální",
        ProcessPriorityClass.Normal => "Normální",
        ProcessPriorityClass.AboveNormal => "Vyšší než normální",
        ProcessPriorityClass.High => "Vysoká",
        ProcessPriorityClass.RealTime => "Reálný čas",
        _ => c.ToString(),
    };
}
