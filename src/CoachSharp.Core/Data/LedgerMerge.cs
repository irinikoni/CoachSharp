using Microsoft.Data.Sqlite;

namespace CoachSharp.Core.Data;

/// <summary>
/// CoachSharp keeps its own database until ClipSharp is installed, then both use ClipSharp's. This copies
/// the matches CoachSharp collected on its own across, so they don't disappear from the app.
/// </summary>
public static class LedgerMerge
{
    /// <summary>Copies stats the shared database doesn't have. Never changes existing rows. Returns the rows added.</summary>
    public static int CopyMissingStats(string ownDb, string sharedDb)
    {
        if (!File.Exists(ownDb) || string.Equals(Path.GetFullPath(ownDb), Path.GetFullPath(sharedDb), StringComparison.OrdinalIgnoreCase))
            return 0;
        using var conn = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = sharedDb, Pooling = false }.ToString());
        conn.Open();
        using var cmd = conn.CreateCommand();
        cmd.CommandText = "PRAGMA busy_timeout=5000; ATTACH DATABASE $own AS own;";
        cmd.Parameters.AddWithValue("$own", ownDb);
        cmd.ExecuteNonQuery();
        cmd.Parameters.Clear();
        cmd.CommandText = """
            INSERT OR IGNORE INTO main.player_match_stats (match_id, steamid64, player_name, map, played_at_utc, rating, stats_json)
            SELECT o.match_id, o.steamid64, o.player_name, o.map, o.played_at_utc, o.rating, o.stats_json
            FROM own.player_match_stats o
            WHERE NOT EXISTS (SELECT 1 FROM main.player_match_stats s WHERE s.match_id = o.match_id AND s.steamid64 = o.steamid64);
            """;
        return cmd.ExecuteNonQuery();
    }
}
