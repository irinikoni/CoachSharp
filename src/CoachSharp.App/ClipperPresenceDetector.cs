using System.Diagnostics;
using System.Runtime.Versioning;
using Microsoft.Win32;

namespace CoachSharp.App;

public sealed record ClipperPresence(bool Detected, string Reason, bool Running = false)
{
    public static readonly ClipperPresence Absent = new(false, "standalone");
}

/// <summary>
/// Checks whether ClipSharp is running or installed/known on this PC. Background demo import rests only
/// while it is running; being installed is not enough, because then nothing would import new matches.
/// </summary>
internal static class ClipperPresenceDetector
{
    private const string ClipperMutexName = @"Local\ClipSharp_SingleInstance";

    public static ClipperPresence Detect()
    {
        // 1. Live single-instance mutex (checks ClipSharp + legacy CS2Clipper mutex)
        foreach (var mName in new[] { ClipperMutexName, @"Local\CS2ClipperNet_SingleInstance" })
        {
            try
            {
                if (Mutex.TryOpenExisting(mName, out var mutex))
                {
                    mutex.Dispose();
                    return new(true, "running (mutex)", Running: true);
                }
            }
            catch { }
        }

        // 2. Running process by name (checks ClipSharp + legacy CS2Clipper)
        foreach (var pName in new[] { "ClipSharp", "CS2Clipper" })
        {
            try
            {
                var procs = Process.GetProcessesByName(pName);
                bool any = procs.Length > 0;
                foreach (var p in procs)
                {
                    try { p.Dispose(); } catch { }
                }
                if (any) return new(true, "running (PID)", Running: true);
            }
            catch { }
        }

        // 3. Suite registry pointer (suite.json, strictly read-only)
        try
        {
            if (SuiteBridge.ReadPeerPointer() != null)
                return new(true, "suite registry");
        }
        catch { }

        // 4. Known app data directories (ClipSharp + legacy CS2Clipper, strictly read-only)
        try
        {
            foreach (var clipperData in SuiteBridge.EnumeratePeerDataDirs())
            {
                if (File.Exists(Path.Combine(clipperData, "settings.json")))
                    return new(true, "installed (AppData)");
                if (File.Exists(Path.Combine(clipperData, "matches.db")))
                    return new(true, "known DB (AppData)");
            }
        }
        catch { }

        // 5. Sibling executable next to CoachSharp.exe
        try
        {
            var baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrWhiteSpace(baseDir) && File.Exists(Path.Combine(baseDir, "ClipSharp.exe")))
                return new(true, "side-by-side exe");
        }
        catch { }

        // 6. Registered Windows Uninstall entry (HKCU / HKLM)
        if (OperatingSystem.IsWindows() &&
            (HasUninstallEntry(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") ||
            HasUninstallEntry(Registry.LocalMachine, @"Software\Microsoft\Windows\CurrentVersion\Uninstall") ||
            HasUninstallEntry(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall")))
        {
            return new(true, "installed (Registry)");
        }

        return ClipperPresence.Absent;
    }

    public static string? FindExecutablePath()
    {
        // 1. Suite registry pointer (suite.json, strictly read-only)
        try
        {
            var ptr = SuiteBridge.ReadPeerPointer();
            if (ptr != null && File.Exists(ptr.ExePath))
                return ptr.ExePath;
        }
        catch { }

        // 2. Running ClipSharp / CS2Clipper process path
        foreach (var pName in new[] { "ClipSharp", "CS2Clipper" })
        {
            try
            {
                foreach (var p in Process.GetProcessesByName(pName))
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
        }

        // 3. Sibling / known install locations
        var candidates = new List<string>();
        var baseDir = AppContext.BaseDirectory;
        if (!string.IsNullOrWhiteSpace(baseDir))
        {
            candidates.Add(Path.Combine(baseDir, "ClipSharp.exe"));
            candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "..", "ClipSharp", "dist", "ClipSharp", "ClipSharp.exe")));
            candidates.Add(Path.GetFullPath(Path.Combine(baseDir, "..", "ClipSharp", "ClipSharp.exe")));
        }
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localApp))
        {
            candidates.Add(Path.Combine(localApp, "ClipSharp", "ClipSharp.exe"));
            candidates.Add(Path.Combine(localApp, "Programs", "ClipSharp", "ClipSharp.exe"));
        }
        var progFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(progFiles))
            candidates.Add(Path.Combine(progFiles, "ClipSharp", "ClipSharp.exe"));

        foreach (var c in candidates)
        {
            try { if (File.Exists(c)) return c; } catch { }
        }

        // 3. Registry Uninstall InstallLocation / DisplayIcon
        if (!OperatingSystem.IsWindows()) return null;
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

    [SupportedOSPlatform("windows")]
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
                    (!display.Contains("ClipSharp", StringComparison.OrdinalIgnoreCase) &&
                     !display.Contains("CS2Clipper", StringComparison.OrdinalIgnoreCase)))
                    continue;

                var loc = sub?.GetValue("InstallLocation") as string;
                if (!string.IsNullOrWhiteSpace(loc))
                {
                    var exe = Path.Combine(loc.Trim('"'), "ClipSharp.exe");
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

    [SupportedOSPlatform("windows")]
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
                    (display.Contains("ClipSharp", StringComparison.OrdinalIgnoreCase) ||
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
