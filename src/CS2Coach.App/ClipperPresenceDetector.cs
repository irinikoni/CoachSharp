using System.Diagnostics;
using Microsoft.Win32;

namespace CS2Coach.App;

public sealed record ClipperPresence(bool Detected, string Reason)
{
    public static readonly ClipperPresence Absent = new(false, "standalone");
}

/// <summary>
/// Checks whether CS2 Clipper is running or installed/known on this PC.
/// Local background demo import &amp; backup only run when <see cref="ClipperPresence.Detected"/> is false.
/// </summary>
internal static class ClipperPresenceDetector
{
    private const string ClipperMutexName = @"Local\CS2ClipperNet_SingleInstance";

    public static ClipperPresence Detect()
    {
        // 1. Live single-instance mutex (catches CS2Clipper even if the exe was renamed)
        try
        {
            if (Mutex.TryOpenExisting(ClipperMutexName, out var mutex))
            {
                mutex.Dispose();
                return new(true, "running (mutex)");
            }
        }
        catch { }

        // 2. Running process by name
        try
        {
            var procs = Process.GetProcessesByName("CS2Clipper");
            bool any = procs.Length > 0;
            foreach (var p in procs)
            {
                try { p.Dispose(); } catch { }
            }
            if (any) return new(true, "running (PID)");
        }
        catch { }

        // 3. Known app data directory (only counts if Clipper actually wrote settings.json or matches.db)
        try
        {
            var clipperData = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "CS2Clipper");
            if (File.Exists(Path.Combine(clipperData, "settings.json")))
                return new(true, "installed (AppData)");
            if (File.Exists(Path.Combine(clipperData, "matches.db")))
                return new(true, "known DB (AppData)");
        }
        catch { }

        // 4. Sibling executable next to CS2Coach.exe
        try
        {
            var baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(baseDir) && File.Exists(Path.Combine(baseDir, "CS2Clipper.exe")))
                return new(true, "side-by-side exe");
        }
        catch { }

        // 5. Registered Windows Uninstall entry (HKCU / HKLM)
        if (HasUninstallEntry(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") ||
            HasUninstallEntry(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") ||
            HasUninstallEntry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"))
        {
            return new(true, "installed (Registry)");
        }

        return ClipperPresence.Absent;
    }

    public static string? FindExecutablePath()
    {
        // 1. Running CS2Clipper process path
        try
        {
            foreach (var p in Process.GetProcessesByName("CS2Clipper"))
            {
                try
                {
                    var path = p.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                        return path;
                }
                catch { }
                finally { try { p.Dispose(); } catch { } }
            }
        }
        catch { }

        // 2. Sibling / known install locations
        var candidates = new List<string>();
        var baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            candidates.Add(Path.Combine(baseDir, "CS2Clipper.exe"));
            candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "..", "CS2Clipper", "dist", "CS2Clipper", "CS2Clipper.exe")));
            candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "CS2Clipper", "CS2Clipper.exe")));
        }
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localApp))
        {
            candidates.Add(Path.Combine(localApp, "CS2Clipper", "CS2Clipper.exe"));
            candidates.Add(Path.Combine(localApp, "Programs", "CS2Clipper", "CS2Clipper.exe"));
        }
        var progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(progFiles))
            candidates.Add(Path.Combine(progFiles, "CS2Clipper", "CS2Clipper.exe"));

        foreach (var c in candidates)
        {
            try { if (File.Exists(c)) return c; } catch { }
        }

        // 3. Registry Uninstall InstallLocation / DisplayIcon
        foreach (var (root, subPath) in new[]
        {
            (Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Uninstall"),
            (Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"),
        })
        {
            var found = FindExeInUninstall(root, subPath);
            if (!string.IsNullOrEmpty(found)) return found;
        }

        return null;
    }

    private static string? FindExeInUninstall(RegistryKey root, string subPath)
    {
        try
        {
            using var key = root.OpenSubKey(subPath);
            if (key == null) return null;
            foreach (var name in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(name);
                var display = sub?.GetValue("DisplayName") as string;
                if (string.IsNullOrWhiteSpace(display) ||
                    (!display.Contains("CS2 Clipper", StringComparison.OrdinalIgnoreCase) &&
                     !display.Contains("CS2Clipper", StringComparison.OrdinalIgnoreCase)))
                    continue;

                var loc = sub?.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(loc))
                {
                    var exe = Path.Combine(loc.Trim('"'), "CS2Clipper.exe");
                    if (File.Exists(exe)) return exe;
                }
                var icon = sub?.GetValue("DisplayIcon") as string;
                if (!string.IsNullOrWhiteSpace(icon))
                {
                    var clean = icon.Split(',')[0].Trim().Trim('"');
                    if (clean.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(clean))
                        return clean;
                }
            }
        }
        catch { }
        return null;
    }

    private static bool HasUninstallEntry(RegistryKey root, string subPath)
    {
        try
        {
            using var key = root.OpenSubKey(subPath);
            if (key == null) return false;
            foreach (var name in key.GetSubKeyNames())
            {
                using var sub = key.OpenSubKey(name);
                var display = sub?.GetValue("DisplayName") as string;
                if (!string.IsNullOrWhiteSpace(display) &&
                    (display.Contains("CS2 Clipper", StringComparison.OrdinalIgnoreCase) ||
                     display.Contains("CS2Clipper", StringComparison.OrdinalIgnoreCase)))
                {
                    return true;
                }
            }
        }
        catch { }
        return false;
    }
}
