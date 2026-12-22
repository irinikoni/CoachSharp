using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoachSharp.App;
using CoachSharp.Core.Config;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Suite;
using CoachSharp.Core.Win32;
using Microsoft.Data.Sqlite;

namespace CoachSharp.App;

/// <summary>Live feed messages and tip lookups shared by the Windows and Linux hosts.</summary>
internal static class LiveEvents
{
    internal static CoachLiveRoundDto ToLiveRoundDto(GsiRoundFeedback fb) => new(
        Round: fb.Round,
        Map: fb.MapName,
        Team: fb.Team,
        Won: fb.Won,
        Kills: fb.Kills,
        Headshots: fb.Headshots,
        Damage: fb.Damage,
        Died: fb.Died,
        Severity: fb.Severity,
        Headline: fb.Headline,
        Issues: fb.Issues.ToList(),
        Tip: fb.Tip);

    /// <summary>Appends a finished round, starting over when the map or match changes.</summary>
    internal static void AddRound(List<CoachLiveRoundDto> rounds, CoachLiveRoundDto dto)
    {
        if (rounds.Count > 0)
        {
            var prev = rounds[^1];
            if ((!string.IsNullOrWhiteSpace(dto.Map) && !string.Equals(prev.Map, dto.Map, StringComparison.OrdinalIgnoreCase)) ||
                (dto.Round <= 1 && rounds.Count > 1))
            {
                rounds.Clear();
            }
        }
        rounds.Add(dto);
        if (rounds.Count > 40) rounds.RemoveAt(0);
    }

    internal static JsonObject Round(CoachLiveRoundDto dto)
    {
        return new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.round",
            ["round"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveRoundDto),
        };
    }

    internal static JsonObject Buy(GsiBuyPhaseAdvice effective)
    {
        var dto = new CoachLiveBuyDto(
            Round: effective.Round,
            Map: effective.MapName,
            Team: effective.Team,
            IsPistolRound: effective.IsPistolRound,
            StartWealth: effective.StartWealth,
            CurrentMoney: effective.CurrentMoney,
            EquipValue: effective.EquipValue,
            TargetSpend: effective.TargetSpend,
            ReserveFloor: effective.ReserveFloor,
            LossStreak: effective.LossStreak,
            NextLossBonus: effective.NextLossBonus,
            BuyCall: effective.BuyCall,
            Severity: effective.Severity,
            ActionHeadline: effective.ActionHeadline,
            Checklist: effective.Checklist.ToList(),
            HistoricalTip: effective.HistoricalTip);

        return new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.buy",
            ["buy"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveBuyDto),
        };
    }

    internal static JsonObject Death(GsiPostDeathSummary summary)
    {
        var dto = new CoachLiveDeathDto(
            Round: summary.Round,
            Map: summary.MapName,
            Team: summary.Team,
            Kills: summary.Kills,
            Damage: summary.Damage,
            Money: summary.Money,
            LossStreak: summary.LossStreak,
            NextLossBonus: summary.NextLossBonus,
            ProjectedNextCash: summary.ProjectedNextCash,
            NextBuyForecast: summary.NextBuyForecast,
            Severity: summary.Severity,
            Headline: summary.Headline,
            Issues: summary.Issues.ToList(),
            Tip: summary.Tip);

        return new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.death",
            ["death"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveDeathDto),
        };
    }

    internal static (string? MapTip, string? AimTip) ReadTipsFromDb(string normMap, string normTeam)
    {
        var dbPath = CoachPaths.GetSharedLedgerDbPath();
        if (!File.Exists(dbPath)) return (null, null);
        try
        {
            var connStr = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadOnly,
            }.ToString();
            using var conn = new SqliteConnection(connStr);
            conn.Open();
            using (var pragma = conn.CreateCommand())
            {
                pragma.CommandText = "PRAGMA busy_timeout=5000;";
                pragma.ExecuteNonQuery();
            }

            var players = new List<(ulong Sid, int Count)>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT steamid64, COUNT(*) AS cnt FROM player_match_stats GROUP BY steamid64 ORDER BY cnt DESC;";
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                {
                    if (ulong.TryParse(rd.GetString(0), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sid))
                        players.Add((sid, rd.GetInt32(1)));
                }
            }
            if (players.Count == 0) return (null, null);

            ulong targetSid = 0;
            try
            {
                var localSids = SteamEnvironment.DetectSteamAccounts(SteamEnvironment.FindSteamPath())
                    .Select(a => a.SteamId64)
                    .ToHashSet();
                targetSid = players.FirstOrDefault(p => localSids.Contains(p.Sid)).Sid;
            }
            catch { }
            if (targetSid == 0) targetSid = players[0].Sid;

            List<PlayerMatchStats> ReadMatches(string? map, int limit)
            {
                var matches = new List<PlayerMatchStats>();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"""
                    SELECT stats_json FROM player_match_stats
                    WHERE steamid64 = $sid{(map == null ? "" : " AND LOWER(map) = LOWER($map)")}
                    ORDER BY played_at_utc DESC, match_id DESC
                    LIMIT {limit};
                    """;
                cmd.Parameters.AddWithValue("$sid", targetSid.ToString(CultureInfo.InvariantCulture));
                if (map != null) cmd.Parameters.AddWithValue("$map", map);
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                {
                    try
                    {
                        var s = JsonSerializer.Deserialize(rd.GetString(0), CoreJsonContext.Default.PlayerMatchStats);
                        if (s != null) matches.Add(s);
                    }
                    catch { }
                }
                return matches;
            }

            return (FreezetimeTipBuilder.Build(ReadMatches(normMap, 50), normMap, normTeam), AimReview.BuildTip(ReadMatches(null, 10)));
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Freezetime tip read skipped: {ex.Message}");
            return (null, null);
        }
    }
}
