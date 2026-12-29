using System.Text.Json;
using CoachSharp.Core.Steam;
using Xunit;

namespace CoachSharp.Core.Tests;

/// <summary>What CS2 really sends: no damage, live rounds counted from 0, and the watched teammate's numbers after you die.</summary>
public class GsiRealMatchTests
{
    private const string Me = "76561198000000001", Mate = "76561198000000099";

    private static void Feed(GsiRoundCoach coach, string phase, int round, string? sid, int kills, int health = 100, string? provider = null,
        int money = 1000, string? win = null, string damage = "")
    {
        var json = $$"""
        {
          {{(provider == null ? "" : $"\"provider\": {{ \"steamid\": \"{provider}\" }},")}}
          "map": { "name": "de_nuke", "mode": "competitive", "phase": "live", "round": {{round}} },
          "round": { "phase": "{{phase}}"{{(win == null ? "" : $", \"win_team\": \"{win}\"")}} },
          "player": { {{(sid == null ? "" : $"\"steamid\": \"{sid}\",")}} "team": "CT",
            "state": { "health": {{health}}, "armor": 100, "money": {{money}}, "equip_value": 1000, "round_kills": {{kills}}{{damage}} } }
        }
        """;
        using var doc = JsonDocument.Parse(json);
        coach.ProcessPayload(doc.RootElement);
    }

    [Fact]
    public void Config_AsksCs2WhoIsPlaying() =>
        Assert.Matches("\"provider\"\\s+\"1\"", Cs2GsiListener.BuildConfigText(3000, "t"));

    [Theory]
    [InlineData(Me, Me, Mate)]       // new config
    [InlineData(null, Me, Mate)]     // config from an older version: CS2 reads it only when it starts
    [InlineData(null, null, null)]   // nothing says whose numbers these are
    public void KillsOfTheTeammateYouWatch_AreNotYours(string? provider, string? me, string? mate)
    {
        var coach = new GsiRoundCoach();
        for (int round = 14; round <= 15; round++)
        {
            Feed(coach, "freezetime", round, me, 0, provider: provider);
            Feed(coach, "live", round, me, 1, provider: provider);
            Feed(coach, "live", round, me, 1, health: 0, provider: provider);
            Feed(coach, "live", round, mate, 3, provider: provider, money: 9000);
            Feed(coach, "over", round + 1, mate, 3, provider: provider, money: 9000, win: "T");
            Assert.Equal(1, coach.LastFeedback!.Kills);
            Assert.True(coach.LastFeedback.Died);
            Assert.True(coach.LastFeedback.NextCash < 9000);
        }
    }

    [Fact]
    public void DeathCardAndRoundList_UseTheSameRoundNumber()
    {
        var coach = new GsiRoundCoach();
        Feed(coach, "freezetime", 16, Me, 0, provider: Me);
        Assert.Equal(17, coach.CurrentBuyAdvice!.Round);
        Feed(coach, "live", 16, Me, 0, provider: Me);
        Feed(coach, "live", 16, Me, 0, health: 0, provider: Me);
        Assert.Equal(17, coach.LastDeathSummary!.Round);
        Feed(coach, "over", 17, Me, 0, health: 0, provider: Me, win: "T");
        Assert.Equal(17, coach.LastFeedback!.Round);
    }

    [Fact]
    public void MissingDamage_IsUnknown_NotZero()
    {
        var coach = new GsiRoundCoach();
        Feed(coach, "live", 3, Me, 0, provider: Me);
        Feed(coach, "live", 3, Me, 0, health: 0, provider: Me);
        Feed(coach, "over", 4, Me, 0, health: 0, provider: Me, win: "T");
        Assert.Null(coach.LastFeedback!.Damage);
        Assert.DoesNotContain(coach.LastFeedback.Issues, i => i.Contains("damage", StringComparison.OrdinalIgnoreCase));
        foreach (var c in new[] { OverlayContentBuilder.ForRound(coach.LastFeedback, [new(false, null, true, [])]), OverlayContentBuilder.ForDeath(coach.LastDeathSummary!, []) })
        {
            Assert.Equal("0K", c.CompactMeta);
            Assert.DoesNotContain(c.Cells, x => x.Sub.Contains("dmg") || x.Sub.Contains("damage"));
        }

        Feed(coach, "live", 4, Me, 0, provider: Me, damage: ", \"round_totaldmg\": 0");
        Feed(coach, "over", 5, Me, 0, provider: Me, win: "T", damage: ", \"round_totaldmg\": 0");
        Assert.Contains("No damage this round", coach.LastFeedback!.Issues);
    }
}
