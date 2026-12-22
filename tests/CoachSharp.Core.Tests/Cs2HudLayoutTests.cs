using CoachSharp.Core.Win32;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class Cs2HudLayoutTests
{
    private static readonly OverlayPhase[] Phases = [OverlayPhase.BuyPhase, OverlayPhase.PostDeath, OverlayPhase.RoundOver];

    public static IEnumerable<object[]> Windows()
    {
        // window size, render size when the picture is stretched or has black bars
        (int W, int H, int Rw, int Rh)[] cases =
        [
            (1280, 720, 0, 0), (1600, 900, 0, 0), (1920, 1080, 0, 0), (2560, 1440, 0, 0), (3840, 2160, 0, 0),
            (1024, 768, 0, 0), (1280, 960, 0, 0), (1440, 1080, 0, 0), (1920, 1440, 0, 0), (1280, 1024, 0, 0),
            (1280, 800, 0, 0), (1680, 1050, 0, 0), (1920, 1200, 0, 0), (2560, 1600, 0, 0),
            (2560, 1080, 0, 0), (3440, 1440, 0, 0), (5120, 1440, 0, 0),
            (1920, 1080, 1280, 960), (1920, 1080, 1440, 1080), (2560, 1440, 1920, 1440), (1920, 1080, 1680, 1050),
            (2560, 1440, 1280, 1024), (3440, 1440, 1920, 1080), (1920, 1200, 1920, 1080),
        ];
        foreach (var c in cases)
        foreach (var pos in new[] { "right-top", "left-top", "right-mid" })
        foreach (var dpi in new[] { 1.0, 1.25, 1.5, 2.0 })
            yield return [c.W, c.H, c.Rw, c.Rh, pos, dpi];
    }

    private static void AssertClear(OverlayLayout layout, PixelRect window, IReadOnlyList<PixelRect> zones)
    {
        foreach (var panel in layout.Strip is { } s ? new[] { layout.Card, s } : [layout.Card])
        {
            Assert.False(panel.IsEmpty);
            Assert.True(panel.Left >= window.Left && panel.Top >= window.Top && panel.Right <= window.Right && panel.Bottom <= window.Bottom,
                $"{panel} leaves {window}");
            foreach (var z in zones)
                Assert.True(panel.IntersectionArea(z) == 0, $"{layout.ZoneName} {panel} covers {z}");
        }
    }

    [Theory]
    [MemberData(nameof(Windows))]
    public void TopRowPanels_NeverCoverTheHud(int w, int h, int rw, int rh, string pos, double dpi)
    {
        var window = new PixelRect(0, 0, w, h);
        (int, int)? render = rw > 0 ? (rw, rh) : null;
        foreach (var phase in Phases)
        {
            var layout = Cs2HudLayout.Compute(window, dpi, pos, phase, render: render);
            if (pos == "right-mid")
            {
                Assert.Equal(OverlayLayoutMode.MidCard, layout.Mode);
                continue; // placed and tested by OverlaySafeZone
            }
            Assert.NotEqual(OverlayLayoutMode.MidCard, layout.Mode);
            Assert.True(layout.Card.Height >= 40 * layout.Scale);
            AssertClear(layout, window, Cs2HudLayout.GetHudZones(window, phase, render: render));
        }
    }

    [Theory]
    [InlineData(1920, 1080, OverlayLayoutMode.Split)]
    [InlineData(2560, 1440, OverlayLayoutMode.Split)]
    [InlineData(1920, 1200, OverlayLayoutMode.Split)]
    [InlineData(3440, 1440, OverlayLayoutMode.Split)]
    [InlineData(1280, 960, OverlayLayoutMode.CompactRight)]
    [InlineData(1920, 1440, OverlayLayoutMode.CompactRight)]
    [InlineData(1280, 1024, OverlayLayoutMode.CompactRight)]
    public void SplitsWhereBothSidesHaveRoom_OtherwiseOnePanel(int w, int h, OverlayLayoutMode expected)
    {
        foreach (var phase in Phases)
            Assert.Equal(expected, Cs2HudLayout.Compute(new PixelRect(0, 0, w, h), 1.0, "right-top", phase).Mode);
    }

    [Fact]
    public void ZonesContainTheHudAsMeasuredInRealScreenshots()
    {
        // Pixel positions read off in-game screenshots (radar, team counter with money, killfeed line)
        (PixelRect Window, PixelRect Radar, PixelRect Counter, PixelRect Killfeed)[] shots =
        [
            (new(0, 0, 2560, 1440), new(7, 7, 393, 393), new(840, 0, 1713, 250), new(2150, 97, 2545, 145)),
            (new(0, 0, 1920, 1200), new(5, 5, 327, 327), new(596, 0, 1326, 208), new(1450, 81, 1905, 120)),
            (new(0, 0, 1920, 1440), new(6, 6, 392, 392), new(522, 0, 1397, 250), new(1330, 98, 1905, 200)),
        ];
        foreach (var (window, radar, counter, killfeed) in shots)
        foreach (var phase in Phases)
        {
            var zones = Cs2HudLayout.GetHudZones(window, phase);
            bool Covered(PixelRect r) => zones.Any(z => z.Left <= r.Left && z.Top <= r.Top && z.Right >= r.Right && z.Bottom >= r.Bottom);
            Assert.True(Covered(radar), $"radar {window}");
            Assert.True(Covered(counter), $"counter {window}");
            if (phase != OverlayPhase.BuyPhase) Assert.True(Covered(killfeed), $"killfeed {window}");
        }
    }

    [Fact]
    public void SizeFollowsTheGameHud_NotWindowsDpi()
    {
        var window = new PixelRect(0, 0, 1920, 1080);
        var at100 = Cs2HudLayout.Compute(window, 1.0, "right-top", OverlayPhase.BuyPhase);
        Assert.Equal(at100, Cs2HudLayout.Compute(window, 2.0, "right-top", OverlayPhase.BuyPhase));
        var uhd = Cs2HudLayout.Compute(new PixelRect(0, 0, 3840, 2160), 1.0, "right-top", OverlayPhase.BuyPhase);
        Assert.Equal(at100.Scale * 2, uhd.Scale, 3);
    }

    [Fact]
    public void SecondMonitorOffset_IsKept()
    {
        var window = new PixelRect(1920, -200, 1920 + 2560, -200 + 1440);
        foreach (var phase in Phases)
            AssertClear(Cs2HudLayout.Compute(window, 1.5, "right-top", phase), window, Cs2HudLayout.GetHudZones(window, phase));
    }

    [Theory]
    [InlineData(1.0, 1.0, 0.85, 1.0, false)]
    [InlineData(1.0, 1.0, 1.0, 1.3, false)]
    [InlineData(1.0, 1.0, 1.0, 1.5, false)]
    [InlineData(0.9, 0.9, 1.0, 1.0, false)]
    [InlineData(0.5, 1.0, 1.0, 1.0, false)]
    [InlineData(1.0, 1.0, 1.0, 1.0, true)]
    [InlineData(1.0, 1.0, 1.2, 1.3, true)]
    public void PlayerHudSettings_MoveThePanelsOutOfTheWay(double sx, double sy, double scale, double radar, bool telemetry)
    {
        var settings = new Cs2HudSettings(sx, sy, scale, radar, telemetry);
        foreach (var (w, h) in new[] { (1920, 1080), (1920, 1200), (1440, 1080), (3440, 1440) })
        foreach (var phase in Phases)
        {
            var window = new PixelRect(0, 0, w, h);
            var layout = Cs2HudLayout.Compute(window, 1.0, "right-top", phase, settings);
            if (layout.Mode != OverlayLayoutMode.MidCard)
                AssertClear(layout, window, Cs2HudLayout.GetHudZones(window, phase, settings));
        }
    }

    [Fact]
    public void ParsesHudConvars_WithSuffixesAndBadValues()
    {
        var s = Cs2HudSettings.Parse("""
            "convars"
            {
                "hud_scaling$3"		"0.900000"
                "safezonex"		"0.8"
                "safezoney"		"abc"
                "cl_hud_radar_scale"		"1.3"
                "cl_hud_telemetry_frametime_show"		"1"
                "cl_hud_telemetry_ping_poor"		"100"
            }
            """);
        Assert.Equal(new Cs2HudSettings(0.8, 1.0, 0.9, 1.3, false), s);
        Assert.True(Cs2HudSettings.Parse("\"cl_hud_telemetry_ping_show\" \"2\"").TelemetryAlwaysOn);
        Assert.Equal(Cs2HudSettings.Default, Cs2HudSettings.Parse(null));
        Assert.Equal(Cs2HudSettings.Default, Cs2HudSettings.Load(@"Z:\missing"));
    }

    [Theory]
    [InlineData("right-top", "right-top")]
    [InlineData("right-mid", "right-mid")]
    [InlineData(" LEFT-TOP ", "left-top")]
    [InlineData("", "right-top")]
    [InlineData(null, "right-top")]
    [InlineData("something-old", "right-top")]
    public void SavedPositions_KeepLoading(string? saved, string expected) =>
        Assert.Equal(expected, Cs2HudLayout.NormalizePosition(saved));
}
