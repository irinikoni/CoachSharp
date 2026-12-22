using Avalonia;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Win32;

namespace CoachSharp.Avalonia;

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        if (!OperatingSystem.IsLinux())
        {
            Console.Error.WriteLine("This build of CoachSharp is for Linux. Use the Windows app instead.");
            return 1;
        }

        if (args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            return RunSelftest();
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .LogToTrace();

    private static int RunSelftest()
    {
        try
        {
            var appData = SteamEnvironment.GetAppDataDir(create: false);
            var report = CoachingEngine.BuildReport([]);
            var role = MatchRoleClassifier.Classify(new PlayerMatchStats
            {
                MatchId = "selftest",
                Map = "de_mirage",
                RoundsPlayed = 24,
                RoundsWon = 13,
                WonMatch = true,
                Kills = 28,
                Deaths = 12,
                TotalDamage = 2600,
                KastRounds = 18,
            });
            using var db = new MatchLedgerStore(Path.Combine(Path.GetTempPath(), $"coachsharp_av_test_{Guid.NewGuid():N}.db"));
            Console.WriteLine($"COACH_AVALONIA_SELFTEST_OK os={(OperatingSystem.IsLinux() ? "linux" : OperatingSystem.IsWindows() ? "win" : "other")} role={role.Id} matches={report.MatchCount} db_dir_exists={Directory.Exists(appData)}");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"COACH_AVALONIA_SELFTEST_FAIL: {ex}");
            return 1;
        }
    }
}
