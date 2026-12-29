using System.Text.Json;
using CoachSharp.Core.Steam;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class GsiBuyAndDeathTests
{
    private static void Feed(GsiRoundCoach coach, string json)
    {
        using var doc = JsonDocument.Parse(json);
        coach.ProcessPayload(doc.RootElement);
    }

    [Fact]
    public void BuyAdvice_UpdatesLiveAcrossPurchasesRefundsAndDrops_AndClearsOnLive()
    {
        var coach = new GsiRoundCoach
        {
            FreezetimeTipProvider = (map, team) => $"{map}:{team}:smoke_mid",
        };
        var updates = new List<GsiBuyPhaseAdvice>();
        int ftEnded = 0;
        coach.BuyAdviceUpdated += a => updates.Add(a);
        coach.FreezetimeEnded += () => ftEnded++;

        // 1. Start freezetime with $4,700 cash, $200 pistol -> warn: buy armor & primary
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_mirage", "phase": "live", "round": 4, "team_ct": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "steamid": "76561198000000001",
            "team": "CT",
            "state": { "health": 100, "armor": 0, "helmet": false, "defusekit": false, "money": 4700, "equip_value": 200 },
            "weapons": { "weapon_0": { "name": "weapon_usp_silencer", "type": "Pistol", "state": "active", "ammo_clip": 12 } }
          }
        }
        """);

        Assert.Single(updates);
        var a1 = updates[0];
        Assert.Equal("FULL BUY", a1.BuyCall);
        Assert.Equal(4900, a1.StartWealth);
        Assert.Equal(4700, a1.CurrentMoney);
        Assert.Equal(1900, a1.NextLossBonus);
        Assert.Equal("warn", a1.Severity);
        Assert.Equal("de_mirage:CT:smoke_mid", a1.HistoricalTip);
        Assert.NotNull(coach.CurrentBuyAdvice);

        // 2. Teammate drops M4A1-S (no armor yet) -> equip rises without money dropping -> glass-cannon "err"
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_mirage", "phase": "live", "round": 4, "team_ct": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "steamid": "76561198000000001",
            "team": "CT",
            "state": { "health": 100, "armor": 0, "helmet": false, "defusekit": false, "money": 4700, "equip_value": 3100 },
            "weapons": {
              "weapon_0": { "name": "weapon_usp_silencer", "type": "Pistol", "state": "holstered" },
              "weapon_1": { "name": "weapon_m4a1_silencer", "type": "Rifle", "state": "active", "ammo_clip": 20 }
            }
          }
        }
        """);

        Assert.Equal(2, updates.Count);
        Assert.Equal("err", updates[1].Severity);
        Assert.Contains("Kevlar", updates[1].ActionHeadline);

        // 3. Player buys Kevlar+Helm ($1000) + Kit ($400) + 3 nades ($900) -> $2400 left -> "ok"
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_mirage", "phase": "live", "round": 4, "team_ct": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "steamid": "76561198000000001",
            "team": "CT",
            "state": { "health": 100, "armor": 100, "helmet": true, "defusekit": true, "money": 2400, "equip_value": 5400 },
            "weapons": {
              "weapon_0": { "name": "weapon_m4a1_silencer", "type": "Rifle", "state": "active" },
              "weapon_1": { "name": "weapon_smokegrenade", "type": "Grenade", "state": "holstered" },
              "weapon_2": { "name": "weapon_flashbang", "type": "Grenade", "state": "holstered" },
              "weapon_3": { "name": "weapon_hegrenade", "type": "Grenade", "state": "holstered" }
            }
          }
        }
        """);

        Assert.Equal(3, updates.Count);
        Assert.Equal(2400, updates[2].CurrentMoney);
        Assert.Equal(5400, updates[2].EquipValue);

        // 4. Player refunds Kevlar+Helm+Kit+nades -> money goes BACK UP, equip goes BACK DOWN immediately
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_mirage", "phase": "live", "round": 4, "team_ct": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "steamid": "76561198000000001",
            "team": "CT",
            "state": { "health": 100, "armor": 0, "helmet": false, "defusekit": false, "money": 4700, "equip_value": 3100 },
            "weapons": {
              "weapon_0": { "name": "weapon_m4a1_silencer", "type": "Rifle", "state": "active" }
            }
          }
        }
        """);

        Assert.Equal(4, updates.Count);
        Assert.Equal(4700, updates[3].CurrentMoney);
        Assert.Equal(3100, updates[3].EquipValue);
        Assert.Equal("err", updates[3].Severity);

        // 5. Transition to live hides buy advice immediately
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_mirage", "phase": "live", "round": 4 },
          "round": { "phase": "live" }
        }
        """);

        Assert.Null(coach.CurrentBuyAdvice);
        Assert.Equal(1, ftEnded);
    }

    [Fact]
    public void BuyAdvice_PistolAndEcoReserveFloor_EnforceLossBonusMath()
    {
        var coach = new GsiRoundCoach();
        var updates = new List<GsiBuyPhaseAdvice>();
        coach.BuyAdviceUpdated += a => updates.Add(a);

        // Pistol round (round 0, $800)
        Feed(coach, """
        {
          "map": { "name": "de_dust2", "phase": "live", "round": 0 },
          "round": { "phase": "freezetime" },
          "player": {
            "team": "T",
            "state": { "health": 100, "armor": 0, "money": 800, "equip_value": 200 }
          }
        }
        """);
        Assert.Single(updates);
        Assert.True(updates[0].IsPistolRound);
        Assert.Equal("PISTOL", updates[0].BuyCall);
        Assert.Equal(0, updates[0].ReserveFloor);

        // Eco round: T side with $2,000, 1 loss (nextLossBonus = $1,900 -> ReserveFloor = 3900 - 1900 = $2,000)
        Feed(coach, """
        {
          "map": { "name": "de_dust2", "phase": "live", "round": 2, "team_t": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "team": "T",
            "state": { "health": 100, "armor": 0, "money": 2000, "equip_value": 200 }
          }
        }
        """);
        Assert.Equal(2, updates.Count);
        Assert.Equal("ECO / SAVE", updates[1].BuyCall);
        Assert.Equal(2000, updates[1].ReserveFloor);
        Assert.Equal("ok", updates[1].Severity);

        // Overspend on eco (buys deagle $700 -> $1,300 left < $2,000 floor) -> "err"
        Feed(coach, """
        {
          "map": { "name": "de_dust2", "phase": "live", "round": 2, "team_t": { "consecutive_round_losses": 1 } },
          "round": { "phase": "freezetime" },
          "player": {
            "team": "T",
            "state": { "health": 100, "armor": 0, "money": 1300, "equip_value": 700 },
            "weapons": { "weapon_0": { "name": "weapon_deagle", "type": "Pistol", "state": "active" } }
          }
        }
        """);
        Assert.Equal(3, updates.Count);
        Assert.Equal("err", updates[2].Severity);
        Assert.Contains("Overspent eco", updates[2].ActionHeadline);
    }

    [Fact]
    public void PlayerDied_EmitsImmediatePostDeathSummaryWithLossBonusForecast_AndSpectatorGuardIsolatesLocalStats()
    {
        var coach = new GsiRoundCoach();
        GsiPostDeathSummary? death = null;
        GsiRoundFeedback? roundEnd = null;
        int roundStarts = 0;
        coach.PlayerDied += d => death = d;
        coach.RoundEnded += fb => roundEnd = fb;
        coach.RoundStarted += () => roundStarts++;

        // Local player enters live round with $1,800, AK-47, 2 unused nades
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_inferno", "phase": "live", "round": 6, "team_t": { "consecutive_round_losses": 2 } },
          "round": { "phase": "live" },
          "player": {
            "steamid": "76561198000000001",
            "team": "T",
            "state": { "health": 100, "armor": 100, "helmet": true, "money": 1800, "equip_value": 3900, "round_kills": 1, "round_totaldmg": 108 },
            "weapons": {
              "weapon_0": { "name": "weapon_ak47", "type": "Rifle", "state": "reloading", "ammo_clip": 18 },
              "weapon_1": { "name": "weapon_flashbang", "type": "Grenade", "state": "holstered" },
              "weapon_2": { "name": "weapon_smokegrenade", "type": "Grenade", "state": "holstered" }
            }
          }
        }
        """);
        Assert.Null(death);

        // Local player dies (hp -> 0)
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_inferno", "phase": "live", "round": 6, "team_t": { "consecutive_round_losses": 2 } },
          "round": { "phase": "live" },
          "player": {
            "steamid": "76561198000000001",
            "team": "T",
            "state": { "health": 0, "armor": 0, "money": 1800, "equip_value": 3900, "round_kills": 1, "round_totaldmg": 108 },
            "weapons": {}
          }
        }
        """);

        Assert.NotNull(death);
        Assert.Equal(7, death!.Round); // CS2 counts live rounds from 0
        Assert.Equal("T", death.Team);
        Assert.Equal(1, death.Kills);
        Assert.Equal(108, death.Damage);
        Assert.Equal(2, death.LossStreak);
        Assert.Equal(2400, death.NextLossBonus);
        Assert.Equal(4200, death.ProjectedNextCash);
        Assert.Equal("Full Buy next", death.NextBuyForecast);
        Assert.Equal("err", death.Severity);
        Assert.Contains(death.Issues, i => i.Contains("mid-reload"));
        Assert.Contains(death.Issues, i => i.Contains("2 unused grenades"));

        // Now dead player spectates an alive CT/T teammate (player.steamid != provider.steamid)!
        // Must NOT overwrite local player's 1K / 108 DMG / died state, while still processing round over!
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_inferno", "phase": "live", "round": 6 },
          "round": { "phase": "live" },
          "player": {
            "steamid": "76561198000000999",
            "team": "CT",
            "state": { "health": 100, "armor": 100, "money": 9500, "equip_value": 6000, "round_kills": 4, "round_totaldmg": 380 }
          }
        }
        """);

        // Round ends while spectating teammate
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_inferno", "phase": "live", "round": 6 },
          "round": { "phase": "over", "win_team": "CT" },
          "player": {
            "steamid": "76561198000000999",
            "team": "CT",
            "state": { "health": 100, "round_kills": 4, "round_totaldmg": 380 }
          }
        }
        """);

        Assert.NotNull(roundEnd);
        Assert.Equal("T", roundEnd!.Team);
        Assert.Equal(false, roundEnd.Won);
        Assert.True(roundEnd.Died);
        Assert.Equal(1, roundEnd.Kills);
        Assert.Equal(108, roundEnd.Damage);

        // Next round freezetime transition while still spectating fires RoundStarted
        Feed(coach, """
        {
          "provider": { "steamid": "76561198000000001" },
          "map": { "name": "de_inferno", "phase": "live", "round": 7 },
          "round": { "phase": "freezetime" }
        }
        """);
        Assert.Equal(1, roundStarts);
    }
}
