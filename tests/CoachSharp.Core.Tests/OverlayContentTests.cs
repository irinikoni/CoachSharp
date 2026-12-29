using System.Text.Json;
using CoachSharp.Core.Steam;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class OverlayContentTests
{
    private const string Sid = "76561198000000001";

    private static void Feed(GsiRoundCoach coach, string phase, int round, string team = "T", int money = 0, int equip = 200,
        int health = 100, int losses = 0, string mode = "competitive", string? win = null, string? bomb = null, string sid = Sid)
    {
        var side = team == "CT" ? "team_ct" : "team_t";
        var winPart = win == null ? "" : $", \"win_team\": \"{win}\"";
        var bombPart = bomb == null ? "" : $", \"bomb\": \"{bomb}\"";
        var json = $$"""
        {
          "provider": { "steamid": "{{Sid}}" },
          "map": { "name": "de_mirage", "mode": "{{mode}}", "phase": "live", "round": {{round}}, "{{side}}": { "consecutive_round_losses": {{losses}} } },
          "round": { "phase": "{{phase}}"{{winPart}}{{bombPart}} },
          "player": { "steamid": "{{sid}}", "team": "{{team}}",
            "state": { "health": {{health}}, "armor": 0, "money": {{money}}, "equip_value": {{equip}}, "round_totaldmg": 42 } }
        }
        """;
        using var doc = JsonDocument.Parse(json);
        coach.ProcessPayload(doc.RootElement);
    }

    private static GsiRoundFeedback PlayRound(string team, int round, int money, int losses, string winner, bool dies, string? bomb = null, string mode = "competitive")
    {
        var coach = new GsiRoundCoach();
        Feed(coach, "freezetime", round, team, money, losses: losses, mode: mode);
        Feed(coach, "live", round, team, money, losses: losses, bomb: bomb, mode: mode);
        if (dies) Feed(coach, "live", round, team, money, health: 0, losses: losses, mode: mode);
        // Once over, the game has already paid the award and counted the round
        Feed(coach, "over", round + 1, team, money + 1900, health: dies ? 0 : 100, losses: losses + 1, win: winner, mode: mode);
        return coach.LastFeedback!;
    }

    [Fact]
    public void NextCash_UsesMoneyFromBeforeTheAward()
    {
        Assert.Equal(1000 + 1900, PlayRound("CT", 5, 1000, 1, "T", dies: true).NextCash);
        Assert.Equal(1000 + 3250, PlayRound("CT", 5, 1000, 1, "CT", dies: false).NextCash);
        Assert.Equal(RoundEconomy.MaxCash, PlayRound("CT", 5, 15500, 0, "CT", dies: false).NextCash);
    }

    [Fact]
    public void NextCash_IsUnknownForTerroristsWhoSaved_UnlessTheBombWasPlanted()
    {
        Assert.Null(PlayRound("T", 5, 1000, 1, "CT", dies: false).NextCash);
        Assert.Equal(2900, PlayRound("T", 5, 1000, 1, "CT", dies: false, bomb: "planted").NextCash);
    }

    [Theory]
    [InlineData("competitive", 11, true, false)]
    [InlineData("scrimcomp2v2", 7, true, false)]
    [InlineData("competitive", 23, false, false)]
    [InlineData("competitive", 26, false, false)]
    [InlineData("competitive", 10, false, true)]
    [InlineData("casual", 11, false, true)]
    public void HalfEnd_ResetsCashInsteadOfProjectingIt(string mode, int round, bool halfEnds, bool hasCash)
    {
        var fb = PlayRound("CT", round, 1000, 1, "T", dies: true, mode: mode);
        Assert.Equal(halfEnds, fb.HalfEnds);
        Assert.Equal(hasCash, fb.NextCash.HasValue);

        var cells = OverlayContentBuilder.ForRound(fb, []).Cells;
        if (halfEnds) Assert.Contains(cells, c => c.Value == "$800");
        else Assert.DoesNotContain(cells, c => c.Value == "$800");
    }

    [Fact]
    public void LastRoundOfHalf_NeverTellsThePlayerToSave()
    {
        var coach = new GsiRoundCoach();
        Feed(coach, "freezetime", 10, "CT", 1500, losses: 1);
        Assert.Equal("ECO / SAVE", coach.CurrentBuyAdvice!.BuyCall);
        Assert.Equal(1500 + 1900, coach.CurrentBuyAdvice.CashIfLost);
        Assert.Equal(1500 + 3250, coach.CurrentBuyAdvice.CashIfWon);

        Feed(coach, "freezetime", 11, "CT", 1500, losses: 1);
        Assert.Equal("FORCE BUY", coach.CurrentBuyAdvice!.BuyCall);
        Assert.Equal(0, coach.CurrentBuyAdvice.ReserveFloor);
        Assert.Null(coach.CurrentBuyAdvice.CashIfLost);
    }

    [Fact]
    public void SpectatedPlayer_NeverReachesTheOverlay()
    {
        var coach = new GsiRoundCoach();
        Feed(coach, "freezetime", 4, "CT", 1000);
        Feed(coach, "live", 4, "CT", 1000);
        Feed(coach, "live", 4, "CT", 1000, health: 0);
        Feed(coach, "live", 4, "CT", 9999, equip: 7000, sid: "76561198000000099");
        Feed(coach, "over", 5, "CT", 9999, win: "T", sid: "76561198000000099");
        Assert.Equal(1000 + 1400, coach.LastFeedback!.NextCash);
        Assert.Equal(42, coach.LastFeedback.Damage);
    }

    [Fact]
    public void Content_DropsRepeatedHeadline_AndHandlesEmptyHistory()
    {
        var death = new GsiPostDeathSummary(8, "de_inferno", "CT", 1, 84, 1850, 2, 2400, 4250, "Full Buy next", "warn",
            "Left 1 nade unused (Smoke)", ["Left 1 nade unused (Smoke)", "No defuse kit on buy round"], " ", 4250, 5100);
        var c = OverlayContentBuilder.ForDeath(death, []);
        Assert.Equal(["No defuse kit on buy round"], c.Lines);
        Assert.Null(c.Action);
        Assert.Equal(["THIS ROUND", "IF LOST", "IF WON"], c.Cells.Select(x => x.Label));

        var marks = Enumerable.Range(0, 7).Select(i => new OverlayRoundMark(i % 2 == 0, 50, false, [])).ToList();
        var form = OverlayContentBuilder.ForDeath(death, marks).Cells[^1];
        Assert.Equal("LAST 5", form.Label);
        Assert.Equal(5, form.Pips!.Count);
    }

    [Fact]
    public void AimTip_TakesTurnsWithTheMapTip()
    {
        var coach = new GsiRoundCoach();
        foreach (var round in new[] { 3, 4 })
        {
            Feed(coach, "freezetime", round, "CT", 4000);
            var c = OverlayContentBuilder.ForBuy(coach.CurrentBuyAdvice!, [], " Pull down more. ");
            Assert.Equal("Pull down more.", c.AimTip);
            Assert.Equal(round == 3, c.AimTipFirst); // round 3 counted from 0 is the 4th round
        }
        Assert.Null(OverlayContentBuilder.ForBuy(coach.CurrentBuyAdvice!, []).AimTip);
    }

    [Fact]
    public void LiveGuard_UsesTheSameThresholdsAsTheLiveTab()
    {
        OverlayRoundMark Lost(params string[] issues) => new(false, 0, true, issues);
        OverlayRoundMark won = new(true, 80, false, []);
        Assert.Null(LiveGuard.TopAlert([]));
        Assert.Null(LiveGuard.TopAlert([Lost(), Lost()]));
        Assert.Contains("3 losses", LiveGuard.TopAlert([won, Lost(), Lost(), Lost()]));
        Assert.Contains("unused grenades", LiveGuard.TopAlert([Lost("2 unused nades ($500): Flash, Smoke"), won, Lost("Left 1 nade unused (HE)")]));
        Assert.Contains("reloading", LiveGuard.TopAlert([Lost("Died mid-reload (18 bullets left)"), won, Lost("Died mid-reload (12 bullets left)")]));
    }
}
