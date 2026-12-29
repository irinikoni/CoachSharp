using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class MatchCopiesTests
{
    private static PlayerMatchStats Row(string id, long played, int kills = 17, int damage = 2556) =>
        new() { MatchId = id, SteamId64 = 1, Map = "de_dust2", PlayedAtUtc = played, RoundsPlayed = 19, RoundsWon = 13, Kills = kills, Deaths = 8, TotalDamage = damage };

    [Fact]
    public void ACopyUnderAnotherName_CountsOnce_AndTheEarlierOneStays()
    {
        var kept = MatchCopies.Drop([Row("copy", 200), Row("other", 150, kills: 9, damage: 1200), Row("real", 100)]);
        Assert.Equal(["other", "real"], kept.Select(r => r.MatchId));
    }

    [Fact]
    public void TemporaryDemosFromRendering_AreNotMatches() =>
        Assert.Equal(["real"], MatchCopies.Drop([Row("_clip_tmp_ee74", 1), Row("real", 100)]).Select(r => r.MatchId));

    [Theory]
    [InlineData(18, 12, true)]
    [InlineData(18, 6, true)]
    [InlineData(19, 13, false)]
    [InlineData(24, 12, false)]
    [InlineData(5, 0, false)]
    public void AScoreEndingOnTwelve_MeansTheFirstRoundIsMissing(int played, int won, bool expected) =>
        Assert.Equal(expected, MatchCopies.MissesFirstRound(new() { RoundsPlayed = played, RoundsWon = won }));

    [Fact]
    public void MatchesWithoutStats_AreNeverTakenForCopies()
    {
        Assert.Equal(2, MatchCopies.Drop([Row("a", 1, 0, 0), Row("b", 2, 0, 0)]).Count);
        Assert.False(MatchCopies.Same(Row("a", 1, 0, 0), Row("b", 2, 0, 0)));
    }

    /// <summary>Matches saved before rounds were recorded must still load, with an empty list.</summary>
    [Fact]
    public void AnOlderSavedMatch_HasNoRoundLog_AndANewOneKeepsIt()
    {
        var old = System.Text.Json.JsonSerializer.Deserialize<PlayerMatchStats>("""{"match_id":"x","kills":3}""")!;
        Assert.Empty(old.RoundLog);
        old.RoundLog.Add(new RoundResult(4, true, 3));
        var again = System.Text.Json.JsonSerializer.Deserialize<PlayerMatchStats>(System.Text.Json.JsonSerializer.Serialize(old))!;
        Assert.Equal([new RoundResult(4, true, 3)], again.RoundLog);
    }
}
