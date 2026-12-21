using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class MatchRoleAndSummaryTests
{
    private static PlayerMatchStats MakeBase(bool won = true, int rounds = 24, int kills = 16, int deaths = 16, int damage = 1800) => new()
    {
        MatchId = Guid.NewGuid().ToString("N"),
        Map = "de_mirage",
        MapDisplay = "Mirage",
        PlayedAtUtc = 1_700_000_000,
        RoundsPlayed = rounds,
        RoundsWon = won ? 13 : 10,
        WonMatch = won,
        Kills = kills,
        Deaths = deaths,
        Assists = 4,
        Headshots = 7,
        TotalDamage = damage,
        KastRounds = 17,
        ShotsFired = 240,
        ShotsHit = 55,
    };

    [Fact]
    public void Classify_HighImpactWin_ReturnsTheCarry()
    {
        var row = MakeBase(won: true, rounds: 22, kills: 28, deaths: 12, damage: 2700);
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("the_carry", role.Id);
        Assert.Equal("The Carry", role.Label);
    }

    [Fact]
    public void Classify_HighImpactLoss_ReturnsTragicCarry()
    {
        var row = MakeBase(won: false, rounds: 22, kills: 27, deaths: 13, damage: 2650);
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("tragic_carry", role.Id);
        Assert.Equal("Tragic Carry", role.Label);
    }

    [Fact]
    public void Classify_SniperDominant_ReturnsSharpshooter()
    {
        var row = MakeBase(won: true, rounds: 24, kills: 18, deaths: 15, damage: 1750);
        row.Weapons.Add(new WeaponCoachingStats { Weapon = "awp", Kills = 11, Shots = 35, Hits = 16, Damage = 1100 });
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("sharpshooter", role.Id);
    }

    [Fact]
    public void Classify_ClutchesWon_ReturnsTheCloser()
    {
        var row = MakeBase(won: true, rounds: 24, kills: 17, deaths: 14, damage: 1700);
        row.ClutchesAttempted = 3;
        row.ClutchesWon = 2;
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("the_closer", role.Id);
    }

    [Fact]
    public void Classify_EntryDuels_ReturnsEntryFragger()
    {
        var row = MakeBase(won: true, rounds: 24, kills: 17, deaths: 15, damage: 1800);
        row.OpeningWins = 4;
        row.OpeningLosses = 1;
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("entry_fragger", role.Id);
    }

    [Fact]
    public void Classify_UnusedBelt_ReturnsFullBelt()
    {
        var row = MakeBase(won: false, rounds: 24, kills: 14, deaths: 16, damage: 1500);
        row.UnusedUtilOnDeath = 12;
        row.UnusedUtilValueOnDeath = 3100;
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("full_belt", role.Id);
    }

    [Fact]
    public void Classify_LowScoreWin_ReturnsPassenger()
    {
        var row = MakeBase(won: true, rounds: 24, kills: 9, deaths: 12, damage: 1150);
        row.KastRounds = 14;
        var role = MatchRoleClassifier.Classify(row);
        Assert.Equal("passenger", role.Id);
    }

    [Fact]
    public void BuildHalfSplit_DetectsColdStartAndLateFade()
    {
        var cold = MakeBase();
        cold.Discipline = new DisciplineStats
        {
            H1Rounds = 12, H1Damage = 600, H1Kills = 4, H1Deaths = 8, H1Side = 2,
            H2Rounds = 12, H2Damage = 1200, H2Kills = 12, H2Deaths = 5, H2Side = 3,
        };
        var s1 = MatchRoleClassifier.BuildHalfSplit(cold);
        Assert.Equal("Started cold", s1.Tag);
        Assert.Equal("T", s1.H1Side);
        Assert.Equal("CT", s1.H2Side);
        Assert.Equal(50, s1.DeltaAdr);

        var fade = MakeBase();
        fade.Discipline = new DisciplineStats
        {
            H1Rounds = 12, H1Damage = 1200, H1Kills = 12, H1Deaths = 5, H1Side = 3,
            H2Rounds = 12, H2Damage = 600, H2Kills = 4, H2Deaths = 8, H2Side = 2,
        };
        Assert.Equal("Faded late", MatchRoleClassifier.BuildHalfSplit(fade).Tag);
    }

    [Fact]
    public void BuildBaselineDeltas_HandlesInvertedTtd()
    {
        var matchRow = MakeBase(won: true, kills: 20, deaths: 12, damage: 2200);
        matchRow.TtdMsSum = 4200;
        matchRow.TtdCount = 10;
        var baseRow = MakeBase(won: false, kills: 14, deaths: 16, damage: 1600);
        baseRow.TtdMsSum = 5000;
        baseRow.TtdCount = 10;

        var deltas = MatchRoleClassifier.BuildBaselineDeltas(
            CoachingEngine.BuildReport([matchRow]),
            CoachingEngine.BuildReport([baseRow]));
        var ttd = deltas.Single(d => d.Key == "ttd");
        Assert.True(ttd.Delta < 0);
        Assert.True(ttd.Better);
    }

    [Fact]
    public void BuildSessionRollups_GroupsMatchesWithinTwoHours()
    {
        var m1 = MakeBase(won: true);
        m1.PlayedAtUtc = 1_700_000_000;
        var m2 = MakeBase(won: false);
        m2.PlayedAtUtc = 1_700_003_600; // +1h same session
        var m3 = MakeBase(won: true);
        m3.PlayedAtUtc = 1_699_900_000; // previous day

        var sessions = MatchRoleClassifier.BuildSessionRollups([m1, m2, m3]);
        Assert.Equal(2, sessions.Count);
        Assert.Equal(2, sessions[0].Matches);
        Assert.Equal(1, sessions[0].Wins);
        Assert.Equal(1, sessions[0].Losses);
    }

    [Fact]
    public void BuildUtilityBeltAudit_RanksWorstMapFirst()
    {
        var mirage = MakeBase();
        mirage.Map = "de_mirage";
        mirage.Deaths = 15;
        mirage.UnusedUtilOnDeath = 21;
        mirage.UnusedUtilValueOnDeath = 5200;
        mirage.EarlyUnusedUtilOnDeath = 6;

        var inferno = MakeBase();
        inferno.Map = "de_inferno";
        inferno.Deaths = 15;
        inferno.UnusedUtilOnDeath = 6;
        inferno.UnusedUtilValueOnDeath = 1400;

        var audit = MatchRoleClassifier.BuildUtilityBeltAudit([inferno, mirage]);
        Assert.Equal("Mirage", audit.WorstMap);
        Assert.Equal("de_mirage", audit.ByMap[0].Map);
        Assert.Equal(27, audit.TotalUnused);
    }
}
