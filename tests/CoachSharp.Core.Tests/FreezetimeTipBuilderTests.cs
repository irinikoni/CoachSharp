using System.Text.Json;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class FreezetimeTipBuilderTests
{
    private static void Feed(GsiRoundCoach coach, string json)
    {
        using var doc = JsonDocument.Parse(json);
        coach.ProcessPayload(doc.RootElement);
    }

    private static PlayerMatchStats MakeMatch(string map, List<MapHeatPoint> heatPoints, DisciplineStats? discipline = null) => new()
    {
        MatchId = "ft_1",
        SteamId64 = 76561198000000001UL,
        Map = map,
        MapDisplay = DemoAnalyzer.PrettyMapName(map),
        PlayedAtUtc = 1796000000,
        RoundsPlayed = 24,
        HeatPoints = heatPoints,
        Discipline = discipline,
    };

    [Fact]
    public void Build_ReturnsNull_WhenNoMatchesOrFewerThanThreeMatchingDeaths()
    {
        Assert.Null(FreezetimeTipBuilder.Build([], "de_mirage", "CT"));

        // 2 deaths on Mirage CT (below threshold), plus 4 deaths on Mirage T and 4 deaths on Dust2 CT (non-matching)
        // and match-wide Discipline counts >= 3 (must NOT leak across sides).
        var matches = new List<PlayerMatchStats>
        {
            MakeMatch(
                "de_mirage",
                [
                    new MapHeatPoint(-450, -500, "d", 3, DistM: 32),
                    new MapHeatPoint(-450, -500, "d", 3, DistM: 34),
                    new MapHeatPoint(-450, -500, "k", 3, DistM: 30),
                    new MapHeatPoint(-450, -500, "d", 2, DistM: 30),
                    new MapHeatPoint(-450, -500, "d", 2, DistM: 30),
                    new MapHeatPoint(-450, -500, "d", 2, DistM: 30),
                    new MapHeatPoint(-450, -500, "d", 2, DistM: 30),
                ],
                discipline: new DisciplineStats { CaughtUtilDeaths = 5, BadReloadDeaths = 4 }),
            MakeMatch(
                "de_dust2",
                [
                    new MapHeatPoint(-420, 1500, "d", 3, DistM: 28),
                    new MapHeatPoint(-420, 1500, "d", 3, DistM: 28),
                    new MapHeatPoint(-420, 1500, "d", 3, DistM: 28),
                    new MapHeatPoint(-420, 1500, "d", 3, DistM: 28),
                ]),
        };

        Assert.Null(FreezetimeTipBuilder.Build(matches, "de_mirage", "CT"));
        Assert.Null(FreezetimeTipBuilder.Build(matches, "de_mirage", "SPEC"));
    }

    [Fact]
    public void Build_ReturnsConciseOneLineTip_NamingZoneAndKd_WhenLosingZoneHasThreeOrMoreDeaths()
    {
        var matches = new List<PlayerMatchStats>
        {
            MakeMatch("de_mirage", [
                // Winning zone: A Site CT (4K/1D) - must be ignored
                new MapHeatPoint(-350, -1950, "k", 3, DistM: 18),
                new MapHeatPoint(-350, -1950, "k", 3, DistM: 18),
                new MapHeatPoint(-350, -1950, "k", 3, DistM: 18),
                new MapHeatPoint(-350, -1950, "k", 3, DistM: 18),
                new MapHeatPoint(-350, -1950, "d", 3, DistM: 18),

                // Mild losing zone: B Site CT (1K/3D)
                new MapHeatPoint(-2050, 200, "k", 3, DistM: 10),
                new MapHeatPoint(-2050, 200, "d", 3, DistM: 10),
                new MapHeatPoint(-2050, 200, "d", 3, DistM: 10),
                new MapHeatPoint(-2050, 200, "d", 3, DistM: 10),

                // Worst losing zone: Mid >30m CT (1K/5D)
                new MapHeatPoint(-450, -500, "k", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 31),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 33),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 34),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 35),
            ]),
        };

        var tip = FreezetimeTipBuilder.Build(matches, "de_mirage", "CT");

        Assert.NotNull(tip);
        Assert.DoesNotContain("\n", tip);
        Assert.DoesNotContain("\r", tip);
        Assert.DoesNotContain("—", tip);
        Assert.Contains("Mirage CT", tip);
        Assert.Contains("Mid", tip);
        Assert.Contains(">30m", tip);
        Assert.Contains("1K/5D", tip);
    }

    [Fact]
    public void Build_AggregatesZoneAcrossDistances_WhenPerDistanceBucketBelowThreshold()
    {
        var matches = new List<PlayerMatchStats>
        {
            MakeMatch("de_inferno", [
                new MapHeatPoint(650, 1450, "d", 2, DistM: 9),
                new MapHeatPoint(650, 1450, "d", 2, DistM: 18),
                new MapHeatPoint(650, 1450, "d", 2, DistM: 28),
            ]),
        };

        var tip = FreezetimeTipBuilder.Build(matches, "de_inferno", "T");

        Assert.NotNull(tip);
        Assert.Contains("Inferno T", tip);
        Assert.Contains("Banana", tip);
        Assert.Contains("0K/3D", tip);
    }

    [Fact]
    public void Build_FallsBackToSideDisciplineLeak_WhenDeathsSpreadAcrossZones()
    {
        var matches = new List<PlayerMatchStats>
        {
            MakeMatch("de_mirage", [
                new MapHeatPoint(-350, -1950, "d", 3, DistM: 15, Reason: "Died mid-reload (14 bullets left)"),
                new MapHeatPoint(-2050, 200, "d", 3, DistM: 12, Reason: "Died mid-reload (12 bullets left)"),
                new MapHeatPoint(250, -1550, "d", 3, DistM: 20, Reason: "Died mid-reload (18 bullets left)"),
            ]),
        };

        var tip = FreezetimeTipBuilder.Build(matches, "de_mirage", "CT");

        Assert.NotNull(tip);
        Assert.Contains("Mirage CT", tip);
        Assert.Contains("reload", tip, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("3D", tip);
    }

    [Fact]
    public void Build_ReturnsNull_WhenMatchingDeathsAreOnlyInEvenZoneWithoutDisciplineLeak()
    {
        var matches = new List<PlayerMatchStats>
        {
            MakeMatch("de_mirage", [
                new MapHeatPoint(-450, -500, "k", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "k", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "k", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 32),
                new MapHeatPoint(-450, -500, "d", 3, DistM: 32),
            ]),
        };

        Assert.Null(FreezetimeTipBuilder.Build(matches, "de_mirage", "CT"));
    }

    [Fact]
    public void GsiRoundCoach_ShowsTipOnFreezetime_AndHidesImmediatelyOnLiveTransition()
    {
        var coach = new GsiRoundCoach
        {
            FreezetimeTipProvider = (map, team) => $"{map}:{team}:tip",
        };

        var entered = new List<(string Map, string Team)>();
        int endedCount = 0;
        coach.FreezetimeEntered += (map, team) => entered.Add((map, team));
        coach.FreezetimeEnded += () => endedCount++;

        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 1 },
          "round": { "phase": "freezetime" },
          "player": { "team": "CT" }
        }
        """);

        Assert.Single(entered);
        Assert.Equal(("de_mirage", "CT"), entered[0]);
        Assert.Equal("de_mirage:CT:tip", coach.ActiveFreezetimeTip);
        Assert.Equal(0, endedCount);

        // Duplicate freezetime tick for same (map, team) must not re-fire
        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 1 },
          "round": { "phase": "freezetime" },
          "player": { "team": "CT" }
        }
        """);
        Assert.Single(entered);

        // Live phase hides tip immediately
        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 1 },
          "round": { "phase": "live" },
          "player": { "team": "CT" }
        }
        """);
        Assert.Null(coach.ActiveFreezetimeTip);
        Assert.Equal(1, endedCount);

        // Next round freezetime shows tip again; warmup clears immediately
        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 2 },
          "round": { "phase": "freezetime" },
          "player": { "team": "T" }
        }
        """);
        Assert.Equal(2, entered.Count);
        Assert.Equal(("de_mirage", "T"), entered[1]);
        Assert.Equal("de_mirage:T:tip", coach.ActiveFreezetimeTip);

        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "warmup", "round": 0 },
          "round": { "phase": "freezetime" },
          "player": { "team": "T" }
        }
        """);
        Assert.Null(coach.ActiveFreezetimeTip);
        Assert.Equal(2, endedCount);
    }

    [Fact]
    public void GsiRoundCoach_DirectFreezetimeKeyChangeReturningNull_EmitsFreezetimeEnded()
    {
        var coach = new GsiRoundCoach
        {
            FreezetimeTipProvider = (_, team) => team == "CT" ? "Mirage CT · Mid >30m (1K/4D): smoke first" : null,
        };

        int endedCount = 0;
        coach.FreezetimeEnded += () => endedCount++;

        // Same round, direct CT -> T freezetime swap where T returns null
        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 12 },
          "round": { "phase": "freezetime" },
          "player": { "team": "CT" }
        }
        """);
        Assert.NotNull(coach.ActiveFreezetimeTip);
        Assert.Equal(0, endedCount);

        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 12 },
          "round": { "phase": "freezetime" },
          "player": { "team": "T" }
        }
        """);
        Assert.Null(coach.ActiveFreezetimeTip);
        Assert.Equal(1, endedCount);

        // Direct round jump during freezetime where new round returns null
        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 12 },
          "round": { "phase": "freezetime" },
          "player": { "team": "CT" }
        }
        """);
        Assert.NotNull(coach.ActiveFreezetimeTip);

        Feed(coach, """
        {
          "map": { "name": "de_mirage", "phase": "live", "round": 13 },
          "round": { "phase": "freezetime" },
          "player": { "team": "T" }
        }
        """);
        Assert.Null(coach.ActiveFreezetimeTip);
        Assert.Equal(2, endedCount);
    }
}
