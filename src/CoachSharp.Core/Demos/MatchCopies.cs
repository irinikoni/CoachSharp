namespace CoachSharp.Core.Demos;

/// <summary>
/// CS2 sometimes downloads one match twice, under two names with the same content.
/// Without this the match would count twice in every average.
/// </summary>
public static class MatchCopies
{
    private static object Key(PlayerMatchStats s) =>
        (s.SteamId64, s.Map.ToLowerInvariant(), s.RoundsPlayed, s.RoundsWon, s.Kills, s.Deaths, s.Assists, s.Headshots, s.TotalDamage, s.KastRounds, s.FlashesThrown, s.EnemyFlashS);

    public static bool Same(PlayerMatchStats a, PlayerMatchStats b) => a.TotalDamage > 0 && Key(a).Equals(Key(b));

    /// <summary>
    /// Stats saved before December 2026 miss round 1. Those matches end on 12, which no finished match does
    /// (13 wins it). A surrender at exactly 12 looks the same; reading it again then changes nothing.
    /// </summary>
    public static bool MissesFirstRound(PlayerMatchStats s)
    {
        int lost = s.RoundsPlayed - s.RoundsWon;
        return Math.Max(s.RoundsWon, lost) == 12 && Math.Min(s.RoundsWon, lost) < 12;
    }

    /// <summary>Keeps the first-played copy of each match, in the order given. Temporary demos from rendering are no matches.</summary>
    public static List<PlayerMatchStats> Drop(IReadOnlyList<PlayerMatchStats> all)
    {
        var rows = all.Where(r => !r.MatchId.StartsWith("_clip_tmp_", StringComparison.OrdinalIgnoreCase)).ToList();
        var keep = rows.Where(r => r.TotalDamage > 0).GroupBy(Key).Select(g => g.MinBy(r => r.PlayedAtUtc)!).ToHashSet();
        return rows.Where(r => r.TotalDamage <= 0 || keep.Contains(r)).ToList();
    }
}
