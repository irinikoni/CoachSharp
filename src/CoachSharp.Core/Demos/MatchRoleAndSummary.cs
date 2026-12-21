using System.Globalization;
using System.Text.Json.Serialization;

namespace CoachSharp.Core.Demos;

public sealed record MatchRoleBadge(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("tone")] string Tone,
    [property: JsonPropertyName("reason")] string Reason,
    [property: JsonPropertyName("tagline")] string Tagline);

public sealed record MatchMetricDelta(
    [property: JsonPropertyName("key")] string Key,
    [property: JsonPropertyName("label")] string Label,
    [property: JsonPropertyName("value")] double Value,
    [property: JsonPropertyName("baseline")] double Baseline,
    [property: JsonPropertyName("delta")] double Delta,
    [property: JsonPropertyName("better")] bool Better,
    [property: JsonPropertyName("unit")] string Unit);

public sealed record MatchHalfSplit(
    [property: JsonPropertyName("h1_rounds")] int H1Rounds,
    [property: JsonPropertyName("h1_adr")] double H1Adr,
    [property: JsonPropertyName("h1_kd")] double H1Kd,
    [property: JsonPropertyName("h1_side")] string H1Side,
    [property: JsonPropertyName("h2_rounds")] int H2Rounds,
    [property: JsonPropertyName("h2_adr")] double H2Adr,
    [property: JsonPropertyName("h2_kd")] double H2Kd,
    [property: JsonPropertyName("h2_side")] string H2Side,
    [property: JsonPropertyName("delta_adr")] double DeltaAdr,
    [property: JsonPropertyName("tag")] string Tag);

public sealed record MatchSessionRollup(
    [property: JsonPropertyName("matches")] int Matches,
    [property: JsonPropertyName("wins")] int Wins,
    [property: JsonPropertyName("losses")] int Losses,
    [property: JsonPropertyName("avg_rating")] double AvgRating,
    [property: JsonPropertyName("avg_adr")] double AvgAdr,
    [property: JsonPropertyName("start_utc")] long StartUtc,
    [property: JsonPropertyName("end_utc")] long EndUtc,
    [property: JsonPropertyName("best_map")] string BestMap,
    [property: JsonPropertyName("top_role")] string TopRole,
    [property: JsonPropertyName("top_leak")] string TopLeak,
    [property: JsonPropertyName("match_ids")] List<string> MatchIds);

public sealed record UtilityBeltMapRow(
    [property: JsonPropertyName("map")] string Map,
    [property: JsonPropertyName("map_display")] string MapDisplay,
    [property: JsonPropertyName("matches")] int Matches,
    [property: JsonPropertyName("deaths")] int Deaths,
    [property: JsonPropertyName("unused_count")] int UnusedCount,
    [property: JsonPropertyName("unused_value")] int UnusedValue,
    [property: JsonPropertyName("unused_per_death")] double UnusedPerDeath,
    [property: JsonPropertyName("value_per_death")] double ValuePerDeath,
    [property: JsonPropertyName("early_unused")] int EarlyUnused);

public sealed record UtilityBeltAudit(
    [property: JsonPropertyName("total_deaths")] int TotalDeaths,
    [property: JsonPropertyName("total_unused")] int TotalUnused,
    [property: JsonPropertyName("total_value")] int TotalValue,
    [property: JsonPropertyName("unused_per_death")] double UnusedPerDeath,
    [property: JsonPropertyName("value_per_death")] double ValuePerDeath,
    [property: JsonPropertyName("early_unused")] int EarlyUnused,
    [property: JsonPropertyName("worst_map")] string? WorstMap,
    [property: JsonPropertyName("tip")] string Tip,
    [property: JsonPropertyName("by_map")] List<UtilityBeltMapRow> ByMap);

/// <summary>
/// Pure CoachSharp match role classifier, baseline delta builder, H1/H2 split,
/// session rollup, and pre-round utility belt audit helpers.
/// Kept outside the 9 synced Core files so ClipSharp stays drift-free.
/// </summary>
public static class MatchRoleClassifier
{
    public const int DefaultSessionGapSeconds = 7200;

    public static MatchRoleBadge Classify(PlayerMatchStats row, CoachReport? report = null)
    {
        report ??= CoachingEngine.BuildReport([row]);
        var rounds = Math.Max(1, row.RoundsPlayed);
        var deaths = Math.Max(1, row.Deaths);
        var kd = (double)row.Kills / deaths;
        var kpr = (double)row.Kills / rounds;
        var adr = report.Adr;
        var score = report.LocalScore;
        var kast = report.KastPct;
        var hsPct = report.RifleHsPct ?? report.HsPct;
        var openTot = row.OpeningWins + row.OpeningLosses;
        var openWr = openTot > 0 ? (row.OpeningWins * 100.0) / openTot : 0;
        var utilDmg = row.HeDamage + row.FireDamage;
        var sniperKills = (row.Weapons ?? [])
            .Where(w => IsSniperWeapon(w.Weapon))
            .Sum(w => w.Kills);
        var sniperShare = row.Kills > 0 ? (sniperKills * 100.0) / row.Kills : 0;
        var ecoKills = (row.EconEco?.Kills ?? 0) + (row.EconHero?.Kills ?? 0);
        var ecoDeaths = (row.EconEco?.Deaths ?? 0) + (row.EconHero?.Deaths ?? 0);
        var ct = row.SideCt;
        var ctAdr = ct is { Rounds: >= 6 } ? (double)ct.Damage / ct.Rounds : 0;
        var ctKd = ct is { Rounds: >= 6 } ? (double)ct.Kills / Math.Max(1, ct.Deaths) : 0;
        var disc = row.Discipline;
        var half = BuildHalfSplit(row);

        var tag = (string roleId, string[] lines) => PickLine(row.MatchId, roleId, lines);

        // 1. Dominant carry (won or tragic loss)
        if (score >= 1.28 || (adr >= 98 && kpr >= 0.92 && kd >= 1.25))
        {
            return row.WonMatch
                ? new MatchRoleBadge("the_carry", "The Carry", "gold",
                    $"{score.ToString("0.00", CultureInfo.InvariantCulture)} score · {adr:0} ADR · {row.Kills}K",
                    tag("the_carry", [
                        "Backpack zipped, chiropractor booked",
                        "Four teammates owe you a skin",
                        "Turned a lobby into a personal DM server",
                        "You queued for 5v5 and ran it solo",
                    ]))
                : new MatchRoleBadge("tragic_carry", "Tragic Carry", "amber",
                    $"{score.ToString("0.00", CultureInfo.InvariantCulture)} score · {adr:0} ADR in a loss",
                    tag("tragic_carry", [
                        "Did everything except defuse with your teeth",
                        "Dropped a clinic and still lost ELO",
                        "Nothing hurts quite like top fragging a red square",
                        "That match owed you a refund",
                    ]));
        }

        // 2. Specialist weapon / aim standouts
        if (sniperKills >= 6 && sniperShare >= 38)
        {
            return new MatchRoleBadge("sharpshooter", "Sharpshooter", "cyan",
                $"{sniperKills}/{row.Kills} kills on sniper ({sniperShare:0}%)",
                tag("sharpshooter", [
                    "Charged $4,750 rent on that lane",
                    "Turned peeking you into a loading screen",
                    "No-scope insurance not included",
                ]));
        }

        if (row.Kills >= 12 && hsPct >= 62)
        {
            return new MatchRoleBadge("headhunter", "Headhunter", "cyan",
                $"{hsPct:0}% HS · {row.Kills}K",
                tag("headhunter", [
                    "Bodies are strictly optional today",
                    "Crosshair glued to helmets",
                    "Left the spray pattern untouched",
                ]));
        }

        // 3. Clutch closer
        if (row.ClutchesWon >= 2 || (row.ClutchesAttempted >= 3 && row.ClutchesWon * 100.0 / Math.Max(1, row.ClutchesAttempted) >= 50))
        {
            return new MatchRoleBadge("the_closer", "The Closer", "emerald",
                $"{row.ClutchesWon}/{row.ClutchesAttempted} clutches won",
                tag("the_closer", [
                    "Heart rate stayed flat while everyone muted up",
                    "Four dead teammates coaching wrong, and you still pulled it off",
                    "Sold them the fake and kept the round",
                ]));
        }

        // 4. Entry fragger
        if (openTot >= 4 && openWr >= 60)
        {
            return new MatchRoleBadge("entry_fragger", "Entry Fragger", "emerald",
                $"{row.OpeningWins}W-{row.OpeningLosses}L opening duels ({openWr:0}%)",
                tag("entry_fragger", [
                    "Walked in first and stayed standing",
                    "Broke the door down so the team could jog in",
                    "Site belonged to you by 1:35",
                ]));
        }

        // 5. Utility master
        if (utilDmg >= 95 || row.EnemyFlashS >= 14.0 || row.FlashAssists >= 3)
        {
            return new MatchRoleBadge("utility_master", "Utility Master", "cyan",
                $"{utilDmg} util dmg · {row.EnemyFlashS:0.0}s flash · {row.FlashAssists} ast",
                tag("utility_master", [
                    "Gave the enemy team permanent monitor glare",
                    "Half their HP vanished before you peeked",
                    "Got every dollar's worth out of the belt",
                ]));
        }

        // 6. Anchor on CT side
        if (ct is { Rounds: >= 6 } && ctAdr >= 86 && ctKd >= 1.25 && (disc?.ManUpDeaths ?? 0) <= 2)
        {
            return new MatchRoleBadge("anchor", "The Anchor", "emerald",
                $"CT {ctAdr:0} ADR · {ctKd:0.00} K/D",
                tag("anchor", [
                    "Site closed, try the other one",
                    "Five Ts walked in, none signed the guestbook",
                    "Sat alone on site waiting for a rotate that never came",
                ]));
        }

        // 7. Team player / Trader
        if (row.TradeKills >= 4 || (row.Assists >= 6 && kast >= 74))
        {
            return new MatchRoleBadge("the_trader", "The Trader", "emerald",
                $"{row.TradeKills} trade K · {row.Assists}A · {kast:0}% KAST",
                tag("the_trader", [
                    "Never let a teammate die for free",
                    "Instant karma department",
                    "Second man in, cleanest job done",
                ]));
        }

        // 8. Support
        if (row.FlashesThrown + row.SmokesThrown >= 10 && (row.EnemyFlashS >= 6.0 || row.FlashAssists >= 2))
        {
            return new MatchRoleBadge("support", "Support", "cyan",
                $"{row.FlashesThrown}F/{row.SmokesThrown}S · {row.EnemyFlashS:0.0}s blind",
                tag("support", [
                    "Fed everyone else white screens and free kills",
                    "Scoreboard won't thank you, the round win will",
                    "Running utility like it's a full-time shift",
                ]));
        }

        // 9. Eco demon
        if (ecoKills >= 5 && ecoKills > ecoDeaths)
        {
            return new MatchRoleBadge("eco_demon", "Eco Demon", "gold",
                $"{ecoKills}K/{ecoDeaths}D in eco/hero buys",
                tag("eco_demon", [
                    "Broke their economy with a pistol and a dream",
                    "Full buys hate to see you on a Deagle",
                    "More dangerous with $800 than $4,750",
                ]));
        }

        // 10. Glass cannon (high output, high deaths)
        if ((adr >= 84 || row.Kills >= 18) && row.Deaths >= 18 && kd < 1.08)
        {
            return new MatchRoleBadge("glass_cannon", "Glass Cannon", "amber",
                $"{row.Kills}K/{row.Deaths}D · {adr:0} ADR",
                tag("glass_cannon", [
                    "Never met a fight you didn't swing",
                    "Loud, violent, and back in spawn every 40 seconds",
                    "Great damage. Terrible life expectancy.",
                ]));
        }

        // 11. Half-split storytellers
        if (half.H1Rounds >= 6 && half.H2Rounds >= 6 && half.DeltaAdr >= 24)
        {
            return new MatchRoleBadge("slow_starter", "Second-Half Spike", "cyan",
                $"H1 {half.H1Adr:0} → H2 {half.H2Adr:0} ADR (+{half.DeltaAdr:0})",
                tag("slow_starter", [
                    "Treated the first half like a warm-up DM",
                    "Monitor finally turned on after halftime",
                    "Slept through R1-12, woke up swinging",
                ]));
        }
        if (half.H1Rounds >= 6 && half.H2Rounds >= 6 && half.DeltaAdr <= -24)
        {
            return new MatchRoleBadge("late_fade", "Late Fade", "slate",
                $"H1 {half.H1Adr:0} → H2 {half.H2Adr:0} ADR ({half.DeltaAdr:0})",
                tag("late_fade", [
                    "Peaked at round 7 and watched from the death cam after",
                    "Hands got cold right when it counted",
                    "Great first half, mysterious disappearance after",
                ]));
        }

        // 12. Result-aware low-game labels
        if (row.UnusedUtilOnDeath >= 10 && row.UnusedUtilValueOnDeath >= 2500)
        {
            return new MatchRoleBadge("full_belt", "Full Belt", "red",
                $"{row.UnusedUtilOnDeath} nades unused (${row.UnusedUtilValueOnDeath:N0})",
                tag("full_belt", [
                    "Died with enough grenades to open a kiosk in spawn",
                    "Saving that flash for CS3?",
                    "Shopkeeper's favorite customer",
                ]));
        }

        if (row.WonMatch && score < 0.86)
        {
            return new MatchRoleBadge("passenger", "Passenger", "slate",
                $"Won with {score.ToString("0.00", CultureInfo.InvariantCulture)} score · {adr:0} ADR",
                tag("passenger", [
                    "Window seat, seatbelt on, free ELO",
                    "Got the green square without sweating once",
                    "Showed up, dropped a smoke, collected the win",
                ]));
        }

        if (score < 0.72 && kd < 0.78)
        {
            return new MatchRoleBadge("off_game", "Off Game", "red",
                $"{score.ToString("0.00", CultureInfo.InvariantCulture)} score · {row.Kills}/{row.Deaths}",
                tag("off_game", [
                    "Everyone else got a highlight reel. You got cardio.",
                    "Blame the mouse pad and queue next",
                    "We never speak of this demo again",
                ]));
        }

        return new MatchRoleBadge("flex", "Flex", "slate",
            $"{score.ToString("0.00", CultureInfo.InvariantCulture)} score · {adr:0} ADR · {kast:0}% KAST",
            tag("flex", [
                "Honest shift, zero drama",
                "Quietly held the whole thing together",
                "Did a little of everything and didn't throw",
            ]));
    }

    public static MatchHalfSplit BuildHalfSplit(PlayerMatchStats row)
    {
        var d = row.Discipline;
        if (d == null)
            return new MatchHalfSplit(0, 0, 0, "", 0, 0, 0, "", 0, "No split");

        var h1Adr = d.H1Rounds > 0 ? Math.Round((double)d.H1Damage / d.H1Rounds, 1) : 0;
        var h2Adr = d.H2Rounds > 0 ? Math.Round((double)d.H2Damage / d.H2Rounds, 1) : 0;
        var h1Kd = d.H1Deaths > 0 ? Math.Round((double)d.H1Kills / d.H1Deaths, 2) : d.H1Kills;
        var h2Kd = d.H2Deaths > 0 ? Math.Round((double)d.H2Kills / d.H2Deaths, 2) : d.H2Kills;
        var delta = Math.Round(h2Adr - h1Adr, 1);

        var tag = d.H1Rounds < 4 || d.H2Rounds < 4
            ? "Short game"
            : delta >= 18
                ? "Started cold"
                : delta <= -18
                    ? "Faded late"
                    : "Steady";

        return new MatchHalfSplit(
            d.H1Rounds, h1Adr, h1Kd, FormatSide(d.H1Side),
            d.H2Rounds, h2Adr, h2Kd, FormatSide(d.H2Side),
            delta, tag);
    }

    public static List<MatchMetricDelta> BuildBaselineDeltas(CoachReport matchReport, CoachReport? baselineReport)
    {
        if (baselineReport == null || baselineReport.MatchCount == 0)
            return [];

        var list = new List<MatchMetricDelta>();
        AddDelta(list, "score", "Score", matchReport.LocalScore, baselineReport.LocalScore, true, "");
        AddDelta(list, "adr", "ADR", matchReport.Adr, baselineReport.Adr, true, "");
        AddDelta(list, "kast", "KAST", matchReport.KastPct, baselineReport.KastPct, true, "%");
        AddDelta(list, "hs", "HS%", matchReport.HsPct, baselineReport.HsPct, true, "%");
        AddDelta(list, "strafe", "Strafe", matchReport.CounterStrafePct, baselineReport.CounterStrafePct, true, "%");
        if (matchReport.AvgTtdMs.HasValue && baselineReport.AvgTtdMs.HasValue)
            AddDelta(list, "ttd", "TTD", matchReport.AvgTtdMs.Value, baselineReport.AvgTtdMs.Value, false, "ms");
        if (matchReport.AvgCrosshairErrDeg.HasValue && baselineReport.AvgCrosshairErrDeg.HasValue)
            AddDelta(list, "preaim", "Pre-aim", matchReport.AvgCrosshairErrDeg.Value, baselineReport.AvgCrosshairErrDeg.Value, false, "°");
        return list;
    }

    public static List<MatchSessionRollup> BuildSessionRollups(IReadOnlyList<PlayerMatchStats> rows, int gapSeconds = DefaultSessionGapSeconds)
    {
        if (rows.Count == 0) return [];
        var ordered = rows.OrderByDescending(r => r.PlayedAtUtc).ToList();
        var sessions = new List<List<PlayerMatchStats>>();
        var current = new List<PlayerMatchStats> { ordered[0] };

        for (int i = 1; i < ordered.Count; i++)
        {
            var prev = ordered[i - 1].PlayedAtUtc;
            var cur = ordered[i].PlayedAtUtc;
            var gap = prev > 0 && cur > 0 ? Math.Abs(prev - cur) : long.MaxValue;
            if (gap <= gapSeconds)
                current.Add(ordered[i]);
            else
            {
                sessions.Add(current);
                current = [ordered[i]];
            }
        }
        sessions.Add(current);

        var rollups = new List<MatchSessionRollup>(sessions.Count);
        foreach (var group in sessions)
        {
            var report = CoachingEngine.BuildReport(group);
            var wins = group.Count(m => m.WonMatch);
            var losses = group.Count - wins;
            var roles = group.Select(m => Classify(m).Label)
                .GroupBy(x => x)
                .OrderByDescending(g => g.Count())
                .FirstOrDefault()?.Key ?? "Flex";
            var bestMap = group
                .GroupBy(m => DemoAnalyzer.PrettyMapName(m.Map))
                .Select(g => new { Map = g.Key, Rating = g.Average(x => x.Rating) })
                .OrderByDescending(x => x.Rating)
                .FirstOrDefault()?.Map ?? "";
            var topLeak = report.WeakSpots.FirstOrDefault()?.Title ?? "No major leak";
            rollups.Add(new MatchSessionRollup(
                group.Count,
                wins,
                losses,
                Math.Round(report.LocalScore, 2),
                Math.Round(report.Adr, 1),
                group.Min(m => m.PlayedAtUtc),
                group.Max(m => m.PlayedAtUtc),
                bestMap,
                roles,
                topLeak,
                group.Select(m => m.MatchId).ToList()));
        }
        return rollups;
    }

    public static UtilityBeltAudit BuildUtilityBeltAudit(IReadOnlyList<PlayerMatchStats> rows)
    {
        if (rows.Count == 0)
            return new UtilityBeltAudit(0, 0, 0, 0, 0, 0, null, "No matches yet.", []);

        var byMap = rows
            .GroupBy(r => r.Map, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var map = g.First().Map;
                var deaths = g.Sum(x => x.Deaths);
                var unused = g.Sum(x => x.UnusedUtilOnDeath);
                var value = g.Sum(x => x.UnusedUtilValueOnDeath);
                var early = g.Sum(x => x.EarlyUnusedUtilOnDeath);
                var upd = deaths > 0 ? Math.Round((double)unused / deaths, 2) : 0;
                var vpd = deaths > 0 ? Math.Round((double)value / deaths, 0) : 0;
                return new UtilityBeltMapRow(map, DemoAnalyzer.PrettyMapName(map), g.Count(), deaths, unused, value, upd, vpd, early);
            })
            .OrderByDescending(m => m.UnusedPerDeath)
            .ThenByDescending(m => m.UnusedValue)
            .ToList();

        var totalDeaths = rows.Sum(x => x.Deaths);
        var totalUnused = rows.Sum(x => x.UnusedUtilOnDeath);
        var totalValue = rows.Sum(x => x.UnusedUtilValueOnDeath);
        var totalEarly = rows.Sum(x => x.EarlyUnusedUtilOnDeath);
        var avgUpd = totalDeaths > 0 ? Math.Round((double)totalUnused / totalDeaths, 2) : 0;
        var avgVpd = totalDeaths > 0 ? Math.Round((double)totalValue / totalDeaths, 0) : 0;
        var worst = byMap.FirstOrDefault(m => m.Deaths >= 10 && m.UnusedPerDeath >= 0.8);

        var tip = worst != null
            ? $"Worst belt leak: {worst.MapDisplay} ({worst.UnusedPerDeath:0.00} nades/death, ${worst.ValuePerDeath:0}/death). Spend one early smoke or HE before taking contact."
            : avgUpd >= 1.0
                ? $"Averaging {avgUpd:0.00} unused nades per death (${totalValue:N0} lost). Throw utility before dry duels."
                : "Solid utility spend before death. Keep clearing danger angles with nades first.";

        return new UtilityBeltAudit(totalDeaths, totalUnused, totalValue, avgUpd, avgVpd, totalEarly, worst?.MapDisplay, tip, byMap);
    }

    private static void AddDelta(List<MatchMetricDelta> list, string key, string label, double val, double baseVal, bool higherBetter, string unit)
    {
        var delta = Math.Round(val - baseVal, key == "score" ? 2 : 1);
        var better = higherBetter ? delta >= 0 : delta <= 0;
        list.Add(new MatchMetricDelta(key, label, Math.Round(val, 2), Math.Round(baseVal, 2), delta, better, unit));
    }

    private static bool IsSniperWeapon(string? weapon)
    {
        var w = (weapon ?? "").ToLowerInvariant();
        return w.Contains("awp") || w.Contains("ssg08") || w.Contains("scar20") || w.Contains("g3sg1");
    }

    private static string FormatSide(int side) => side switch
    {
        2 => "T",
        3 => "CT",
        _ => "",
    };

    private static string PickLine(string? matchId, string roleId, string[] lines)
    {
        if (lines.Length == 0) return "";
        unchecked
        {
            uint hash = 2166136261u;
            var key = $"{matchId}:{roleId}";
            foreach (var c in key)
            {
                hash ^= c;
                hash *= 16777619u;
            }
            return lines[hash % (uint)lines.Length];
        }
    }
}
