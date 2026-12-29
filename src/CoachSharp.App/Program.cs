using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Suite;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

internal static class Program
{
    [DllImport("ole32.dll")] private static extern int OleInitialize(IntPtr pvReserved);
    [DllImport("ole32.dll")] private static extern void OleUninitialize();
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetDllDirectoryW(string lpPathName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string? cls, string? title);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);

    [STAThread]
    private static int Main(string[] args)
    {
        BootstrapNativeDlls();

        if (args.Length > 0 && string.Equals(args[0], "--selftest", StringComparison.OrdinalIgnoreCase))
        {
            return RunSelfTest();
        }

        var cliAction = CliActionParser.Parse(args);

        _ = OleInitialize(IntPtr.Zero);
        try
        {
            using var mutex = new Mutex(initiallyOwned: true, @"Local\CoachSharp_SingleInstance", out bool createdNew);
            if (!createdNew)
            {
                if (cliAction != null)
                {
                    SuiteBridge.WriteSelfPendingAction(cliAction);
                    SuiteBridge.SignalActionReady(SuiteProtocol.CoachActionReadyEventName);
                }
                var existing = FindWindowW("CoachSharpMainWindow", null);
                if (existing != IntPtr.Zero)
                {
                    ShowWindow(existing, 9); // SW_RESTORE
                    SetForegroundWindow(existing);
                }
                return 0;
            }

            using var win = new CoachCompanionWindow(initialAction: cliAction, startInTray: cliAction == null && args.Contains("--background"));
            return win.Run();
        }
        finally
        {
            OleUninitialize();
        }
    }

    private static int RunSelfTest()
    {
        var gsiCoach = new GsiRoundCoach();
        var vp1080 = new PixelRect(0, 0, 1920, 1080);
        var vp43 = new PixelRect(0, 0, 1280, 960);

        foreach (var vp in new[] { vp1080, vp43 })
        {
            foreach (var phase in new[] { OverlayPhase.BuyPhase, OverlayPhase.PostDeath, OverlayPhase.RoundOver })
            {
                var placed = OverlaySafeZone.ComputePlacement(vp, 1.5, "right-top", phase, 320, 148);
                if (placed.Bounds.Width <= 0 || placed.Bounds.Height <= 0)
                    return 2;
                foreach (var z in OverlaySafeZone.GetHudExclusionZones(vp, phase))
                {
                    if (placed.Bounds.IntersectionArea(z) != 0)
                        return 3;
                }
            }
        }

        // Draw every phase in each layout; GDI and the font lookup must also work in the AOT build
        foreach (var (w, h) in new[] { (1920, 1080), (1920, 1200), (1280, 960), (1280, 720), (3440, 1440) })
        {
            var window = new PixelRect(0, 0, w, h);
            foreach (var content in new[]
            {
                OverlayContentBuilder.ForBuy(OverlaySamples.Buy, OverlaySamples.Rounds, OverlaySamples.AimTip),
                OverlayContentBuilder.ForDeath(OverlaySamples.Death, OverlaySamples.Rounds),
                OverlayContentBuilder.ForRound(OverlaySamples.Round, OverlaySamples.Rounds),
            })
            {
                var layout = Cs2HudLayout.Compute(window, 1.5, "right-top", content.Phase);
                foreach (var z in Cs2HudLayout.GetHudZones(window, content.Phase))
                {
                    if (layout.Card.IntersectionArea(z) != 0 || (layout.Strip?.IntersectionArea(z) ?? 0) != 0)
                        return 4;
                }
                var card = OverlayRenderer.RenderCard(content, layout.Card.Width, layout.Card.Height, layout.Scale, layout.Strip == null);
                if (card.Width > layout.Card.Width || card.Height > layout.Card.Height || !HasText(card)) return 5;
                if (layout.Strip is { } s && !HasText(OverlayRenderer.RenderStrip(content, s.Width, s.Height, layout.Scale))) return 6;
            }
        }

        var stateDto = new CoachOverlayStateDto(
            OverlayEnabled: true,
            OverlayCorner: "right-top",
            GsiEnabled: true,
            GsiRunning: false,
            GsiPort: Cs2GsiListener.DefaultCoachPort,
            GsiConfigInstalled: false,
            GsiMap: null,
            GsiRoundPhase: null,
            GsiError: null,
            DisplayInfo: new CoachDisplayInfoDto(1920, 1080, 1.5, 150, false, 1920, 1080, "16:9", "right-top-header", 1.38, false, "1920x1080 (16:9)"));
        var buyDto = new CoachLiveBuyDto(
            Round: 1, Map: "de_mirage", Team: "CT", IsPistolRound: true,
            StartWealth: 800, CurrentMoney: 150, EquipValue: 650, TargetSpend: 800, ReserveFloor: 0,
            LossStreak: 0, NextLossBonus: 1400, BuyCall: "PISTOL", Severity: "ok",
            ActionHeadline: "Pistol buy set", Checklist: ["Armor: Kevlar"], HistoricalTip: null);
        var deathDto = new CoachLiveDeathDto(
            Round: 4, Map: "de_mirage", Team: "CT", Kills: 1, Damage: 85, Money: 1800,
            LossStreak: 1, NextLossBonus: 1900, ProjectedNextCash: 3700, NextBuyForecast: "Force / Half next",
            Severity: "warn", Headline: "Left 1 grenade unused (Smoke)",
            Issues: ["Left 1 grenade unused (Smoke)"], Tip: "Throw your grenades early.");

        _ = JsonSerializer.Serialize(stateDto, CoachJsonContext.Default.CoachOverlayStateDto);
        _ = JsonSerializer.Serialize(buyDto, CoachJsonContext.Default.CoachLiveBuyDto);
        _ = JsonSerializer.Serialize(deathDto, CoachJsonContext.Default.CoachLiveDeathDto);
        _ = gsiCoach.CurrentBuyAdvice;

        Console.WriteLine("COACH_SELFTEST_OK");
        return 0;
    }

    /// <summary>True when the panel has near-white opaque pixels, which only text produces.</summary>
    private static bool HasText(OverlayBitmap b)
    {
        int bright = 0;
        for (int i = 0; i < b.Pixels.Length; i += 4)
            if (b.Pixels[i + 1] > 200 && b.Pixels[i + 3] > 230) bright++;
        return bright > 100;
    }

    private static void BootstrapNativeDlls()
    {
        try
        {
            var nativeDir = Path.Combine(CoachPaths.GetCoachDataDir(), "native");
            Directory.CreateDirectory(nativeDir);
            var asm = typeof(Program).Assembly;
            foreach (var fileName in new[] { "WebView2Loader.dll", "e_sqlite3.dll" })
            {
                var resName = asm.GetManifestResourceNames()
                    .FirstOrDefault(n => n.Replace('\\', '/').Equals($"native/{fileName}", StringComparison.OrdinalIgnoreCase));
                if (resName == null) continue;
                using var s = asm.GetManifestResourceStream(resName);
                if (s == null) continue;
                using var ms = new MemoryStream();
                s.CopyTo(ms);
                var bytes = ms.ToArray();
                var dst = Path.Combine(nativeDir, fileName);
                var stampPath = dst + ".sha";
                var sha = Convert.ToHexString(SHA256.HashData(bytes));
                bool needWrite = !File.Exists(dst) ||
                                 new FileInfo(dst).Length != bytes.Length ||
                                 !File.Exists(stampPath) ||
                                 File.ReadAllText(stampPath).Trim() != sha;
                if (needWrite)
                {
                    try { File.WriteAllBytes(dst, bytes); File.WriteAllText(stampPath, sha); }
                    catch { }
                }
                try { NativeLibrary.Load(dst); } catch { }
            }
            SetDllDirectoryW(nativeDir);
        }
        catch { }
    }
}
