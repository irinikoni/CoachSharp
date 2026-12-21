using System.Runtime.InteropServices;
using System.Text;
using Avalonia;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Win32;
#if AV_WIN32_ONLY
using SharpCompress.Compressors.LZMA;
#endif

namespace CoachSharp.Avalonia;

internal static class Program
{
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDllDirectoryW(string lpPathName);

    [STAThread]
    public static int Main(string[] args)
    {
        if (OperatingSystem.IsWindows())
            BootstrapNativeDlls();

        if (args.Any(a => string.Equals(a, "--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            return RunSelftest();
        }

        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
        return 0;
    }

    public static AppBuilder BuildAvaloniaApp()
        => AppBuilder.Configure<App>()
#if AV_WIN32_ONLY
            .UseWin32()
            .UseSkia()
#else
            .UsePlatformDetect()
#endif
            .LogToTrace();

    private static void BootstrapNativeDlls()
    {
#if AV_WIN32_ONLY
        try
        {
            var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var nativeDir = Path.Combine(localApp, "CSharpSuite", "native", "win-x64");
            Directory.CreateDirectory(nativeDir);
            string[] dlls = ["e_sqlite3.dll", "libHarfBuzzSharp.dll", "libSkiaSharp.dll", "av_libglesv2.dll"];
            var verStampPath = Path.Combine(nativeDir, ".coachsharp.ver");
            var verStamp = typeof(Program).Assembly.ManifestModule.ModuleVersionId.ToString("N");
            bool allPresent = File.Exists(verStampPath) &&
                              File.ReadAllText(verStampPath).Trim() == verStamp &&
                              dlls.All(f => File.Exists(Path.Combine(nativeDir, f)));
            if (allPresent)
            {
                SetDllDirectoryW(nativeDir);
                return;
            }
            var asm = typeof(Program).Assembly;
            var resName = asm.GetManifestResourceNames()
                .FirstOrDefault(n => n.Replace('\\', '/').Equals("native/win-x64.pack.lzma", StringComparison.OrdinalIgnoreCase));
            if (resName != null)
            {
                using var res = asm.GetManifestResourceStream(resName);
                if (res != null)
                {
                    var props = new byte[5];
                    res.ReadExactly(props);
                    var sizeBuf = new byte[8];
                    res.ReadExactly(sizeBuf);
                    var outLen = BitConverter.ToInt64(sizeBuf, 0);
                    using var lzma = new LzmaStream(props, res, res.Length - 13, outLen);
                    using var br = new BinaryReader(lzma, Encoding.UTF8);
                    int count = br.ReadInt32();
                    for (int i = 0; i < count; i++)
                    {
                        int nameLen = br.ReadUInt16();
                        var fileName = Encoding.UTF8.GetString(br.ReadBytes(nameLen));
                        int dataLen = br.ReadInt32();
                        var bytes = br.ReadBytes(dataLen);
                        var dst = Path.Combine(nativeDir, fileName);
                        var tmp = dst + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        try
                        {
                            File.WriteAllBytes(tmp, bytes);
                            File.Move(tmp, dst, overwrite: true);
                        }
                        catch { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
                        try { NativeLibrary.Load(dst); } catch { }
                    }
                    File.WriteAllText(verStampPath, verStamp);
                }
            }
            SetDllDirectoryW(nativeDir);
        }
        catch { }
#endif
    }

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
