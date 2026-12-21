using CoachSharp.Core.Win32;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class OverlaySafeZoneTests
{
    public static IEnumerable<object[]> AllResolutionMatrix()
    {
        (int W, int H)[] resolutions =
        [
            (1280, 720),
            (1920, 1080),
            (2560, 1440),
            (3840, 2160),
            (1280, 960),
            (1440, 1080),
            (1680, 1050),
            (3440, 1440),
        ];
        double[] dpis = [1.0, 1.25, 1.5, 1.75, 2.0];
        string[] corners = ["right-top", "right-mid", "left-top"];
        OverlayPhase[] phases = [OverlayPhase.BuyPhase, OverlayPhase.PostDeath, OverlayPhase.RoundOver];

        foreach (var (w, h) in resolutions)
        foreach (var dpi in dpis)
        foreach (var corner in corners)
        foreach (var phase in phases)
        {
            yield return [w, h, dpi, corner, phase];
        }
    }

    [Theory]
    [InlineData(1280, 960, AspectClass.Ratio4x3)]
    [InlineData(1440, 1080, AspectClass.Ratio4x3)]
    [InlineData(1680, 1050, AspectClass.Ratio16x10)]
    [InlineData(1280, 720, AspectClass.Ratio16x9)]
    [InlineData(1920, 1080, AspectClass.Ratio16x9)]
    [InlineData(3440, 1440, AspectClass.Ratio21x9)]
    public void ClassifyAspect_MapsStandardResolutions(int w, int h, AspectClass expected)
    {
        Assert.Equal(expected, OverlaySafeZone.ClassifyAspect(w, h));
    }

    [Theory]
    [MemberData(nameof(AllResolutionMatrix))]
    public void ComputePlacement_NeverOverlapsHudZones_AcrossAllResolutionsAndDpis(
        int width,
        int height,
        double dpiScale,
        string corner,
        OverlayPhase phase)
    {
        var viewport = new PixelRect(0, 0, width, height);
        var result = OverlaySafeZone.ComputePlacement(viewport, dpiScale, corner, phase, baseCardWidth: 320, desiredContentHeight: 148);

        Assert.False(string.IsNullOrWhiteSpace(result.ResolvedZone));
        Assert.True(result.EffectiveScale >= 0.65 && result.EffectiveScale <= 2.5);
        Assert.True(result.Bounds.Width >= 180, $"Too narrow ({result.Bounds.Width}) at {width}x{height}@{dpiScale}");
        Assert.True(result.Bounds.Height >= 44, $"Too short ({result.Bounds.Height}) at {width}x{height}@{dpiScale}");

        // Must lie completely inside viewport
        Assert.True(result.Bounds.Left >= viewport.Left);
        Assert.True(result.Bounds.Top >= viewport.Top);
        Assert.True(result.Bounds.Right <= viewport.Right);
        Assert.True(result.Bounds.Bottom <= viewport.Bottom);

        // Must have strictly zero intersection area with every active CS2 HUD exclusion zone
        var exclusions = OverlaySafeZone.GetHudExclusionZones(viewport, phase);
        Assert.NotEmpty(exclusions);
        foreach (var zone in exclusions)
        {
            Assert.Equal(0L, result.Bounds.IntersectionArea(zone));
        }
    }

    [Fact]
    public void ComputePlacement_SecondaryMonitorOffset_PreservesOriginAndZeroOverlap()
    {
        var viewport = new PixelRect(1920, 120, 1920 + 1920, 120 + 1080);
        foreach (var phase in new[] { OverlayPhase.BuyPhase, OverlayPhase.PostDeath, OverlayPhase.RoundOver })
        {
            var result = OverlaySafeZone.ComputePlacement(viewport, 1.5, "right-top", phase);
            Assert.True(result.Bounds.Left >= viewport.Left);
            Assert.True(result.Bounds.Top >= viewport.Top);
            Assert.True(result.Bounds.Right <= viewport.Right);
            Assert.True(result.Bounds.Bottom <= viewport.Bottom);
            foreach (var zone in OverlaySafeZone.GetHudExclusionZones(viewport, phase))
                Assert.Equal(0L, result.Bounds.IntersectionArea(zone));
        }
    }

    [Fact]
    public void ComputePlacement_BuyPhaseRightTop_TriggersCompactInvariantOnConstrainedHeader()
    {
        var p720 = OverlaySafeZone.ComputePlacement(new PixelRect(0, 0, 1280, 720), 1.0, "right-top", OverlayPhase.BuyPhase);
        Assert.Equal("right-top-header", p720.ResolvedZone);
        Assert.True(p720.Bounds.Height < (int)Math.Round(128 * p720.EffectiveScale));

        var p1080At200 = OverlaySafeZone.ComputePlacement(new PixelRect(0, 0, 1920, 1080), 2.0, "right-top", OverlayPhase.BuyPhase);
        Assert.Equal("right-top-header", p1080At200.ResolvedZone);
        Assert.True(p1080At200.Bounds.Height < (int)Math.Round(128 * p1080At200.EffectiveScale));
    }

    [Fact]
    public void ComputePlacement_4x3RightMidBuyPhase_ShiftsSafelyOutOfBuyMenu()
    {
        var vp43 = new PixelRect(0, 0, 1280, 960);
        var result = OverlaySafeZone.ComputePlacement(vp43, 1.5, "right-mid", OverlayPhase.BuyPhase);

        Assert.True(result.ShiftedForSafety);
        Assert.NotEqual("right-mid-margin", result.ResolvedZone);
        foreach (var zone in OverlaySafeZone.GetHudExclusionZones(vp43, OverlayPhase.BuyPhase))
            Assert.Equal(0L, result.Bounds.IntersectionArea(zone));
    }

    [Fact]
    public void ClampCompanionBounds_CentersOffScreenAndClampsOversizedToWorkArea()
    {
        var smallWork = new PixelRect(0, 0, 1280, 680);
        var clampedFirstRun = OverlaySafeZone.ClampCompanionBounds(null, null, 1240, 820, smallWork, 1.0);
        Assert.Equal(1240, clampedFirstRun.Width);
        Assert.Equal(680, clampedFirstRun.Height);
        Assert.True(clampedFirstRun.Left >= 0 && clampedFirstRun.Right <= 1280);
        Assert.True(clampedFirstRun.Top >= 0 && clampedFirstRun.Bottom <= 680);

        var offScreen = OverlaySafeZone.ClampCompanionBounds(-4000, -2000, 1000, 700, smallWork, 1.0);
        Assert.True(offScreen.Left >= 0 && offScreen.Right <= 1280);
        Assert.True(offScreen.Top >= 0 && offScreen.Bottom <= 680);

        var work1080 = new PixelRect(0, 0, 1920, 1032);
        var scaled200 = OverlaySafeZone.ClampCompanionBounds(100, 100, 600, 400, work1080, 2.0);
        Assert.True(scaled200.Width >= 1520);
        Assert.True(scaled200.Height >= 1008);
    }
}
