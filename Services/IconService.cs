using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.Versioning;
using Avalonia.Media.Imaging;

namespace ActivityMonitor.Services;

/// <summary>Loads (and caches) application icons for executables. Returns null when there is none.</summary>
public static class IconService
{
    private static readonly ConcurrentDictionary<string, Task<Bitmap?>> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly SemaphoreSlim Throttle = new(4);
    private static readonly string MacCacheDir = Path.Combine(Path.GetTempPath(), "ActivityMonitorIcons");

    public static Task<Bitmap?> GetAsync(string? executablePath)
    {
        if (string.IsNullOrEmpty(executablePath)) return Task.FromResult<Bitmap?>(null);

        string key = executablePath;
        if (OperatingSystem.IsMacOS())
        {
            // Helpers inside an app bundle share the outermost bundle's icon.
            int app = executablePath.IndexOf(".app/", StringComparison.Ordinal);
            if (app < 0) return Task.FromResult<Bitmap?>(null);
            key = executablePath[..(app + 4)];
        }

        return Cache.GetOrAdd(key, k => Task.Run(() => LoadAsync(k)));
    }

    private static async Task<Bitmap?> LoadAsync(string key)
    {
        await Throttle.WaitAsync();
        try
        {
            if (OperatingSystem.IsWindows()) return LoadWindows(key);
            if (OperatingSystem.IsMacOS()) return LoadMac(key);
            return null;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Icon for {key} failed: {ex.Message}");
            return null;
        }
        finally
        {
            Throttle.Release();
        }
    }

    [SupportedOSPlatform("windows")]
    private static Bitmap? LoadWindows(string exePath)
    {
        if (!File.Exists(exePath)) return null;
        using var icon = System.Drawing.Icon.ExtractAssociatedIcon(exePath);
        if (icon is null) return null;
        using var bmp = icon.ToBitmap();
        using var ms = new MemoryStream();
        bmp.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
        ms.Position = 0;
        return new Bitmap(ms);
    }

    [SupportedOSPlatform("macos")]
    private static Bitmap? LoadMac(string bundle)
    {
        string plist = Path.Combine(bundle, "Contents", "Info.plist");
        if (!File.Exists(plist)) return null;

        string iconName = MacMetricsProvider.Run("/usr/bin/plutil", "-extract", "CFBundleIconFile", "raw", "-o", "-", plist).Trim();
        if (iconName.Length == 0) return null; // icon only in an asset catalog (Assets.car)
        if (!iconName.EndsWith(".icns", StringComparison.OrdinalIgnoreCase)) iconName += ".icns";

        string icns = Path.Combine(bundle, "Contents", "Resources", iconName);
        if (!File.Exists(icns)) return null;

        Directory.CreateDirectory(MacCacheDir);
        string png = Path.Combine(MacCacheDir, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(bundle)))[..16] + ".png");
        if (!File.Exists(png))
            MacMetricsProvider.Run("/usr/bin/sips", "-s", "format", "png", "-Z", "64", icns, "--out", png);

        return File.Exists(png) ? new Bitmap(png) : null;
    }
}
