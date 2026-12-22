using System.Text.Json.Serialization;

namespace CoachSharp.Core.Demos;

public sealed record AimPartCount(
    [property: JsonPropertyName("part")] string Part,
    [property: JsonPropertyName("hits")] int Hits,
    [property: JsonPropertyName("damage")] int Damage);

/// <summary>Misses of one bullet range. The directions are off the body; <c>OnBody</c> missed although the aim line crossed it.</summary>
public sealed record AimMissSplit(
    [property: JsonPropertyName("shots")] int Shots,
    [property: JsonPropertyName("hits")] int Hits,
    [property: JsonPropertyName("high")] int High,
    [property: JsonPropertyName("low")] int Low,
    [property: JsonPropertyName("left")] int Left,
    [property: JsonPropertyName("right")] int Right,
    [property: JsonPropertyName("on_body")] int OnBody)
{
    [JsonPropertyName("misses")] public int Misses => Shots - Hits;
}

public sealed record AimReviewReport(
    [property: JsonPropertyName("given")] List<AimPartCount> Given,
    [property: JsonPropertyName("taken")] List<AimPartCount> Taken,
    [property: JsonPropertyName("first")] AimMissSplit First,
    [property: JsonPropertyName("spray")] AimMissSplit Spray,
    [property: JsonPropertyName("moving")] int Moving,
    [property: JsonPropertyName("finding")] string Finding,
    [property: JsonPropertyName("fights")] List<AimFight> Fights);

/// <summary>Summarises recorded fights: which body parts were hit, and how the other bullets missed.</summary>
public static class AimReview
{
    public const int FirstBullets = 3;
    private sealed record Pattern(double Share, double Usual, string What, string Advice);

    private static readonly string[] Parts = ["head", "chest", "stomach", "arms", "legs"];

    public static AimReviewReport? Build(IReadOnlyList<AimFight>? fights)
    {
        if (fights == null) return null;
        var shots = fights.SelectMany(f => f.Shots).ToList();
        return new AimReviewReport(
            CountParts(shots.Where(s => s.HitGroup != 0).Select(s => (s.HitGroup, s.Damage))),
            CountParts(fights.SelectMany(f => f.HitsTaken).Select(h => (h.HitGroup, h.Damage))),
            Split(shots.Where(s => s.Bullet <= FirstBullets)),
            Split(shots.Where(s => s.Bullet > FirstBullets)),
            shots.Count(s => s.Cause == "m"),
            FindPattern(shots, minFirst: 20, minSpray: 15, minScore: 0.6) is { } p
                ? $"{p.Share * 100:0}% of misses {p.What} (usual {p.Usual * 100:0}%). {p.Advice}" : "",
            [.. fights]);
    }

    /// <summary>One line about the player's usual miss over recent matches, or null when nothing stands out.</summary>
    public static string? BuildTip(IEnumerable<PlayerMatchStats> newestFirst, int matches = 10)
    {
        // Many bullets, so smaller habits are real
        var p = FindPattern(newestFirst.Where(m => m.AimFights is { Count: > 0 }).Take(matches)
            .SelectMany(m => m.AimFights!).SelectMany(f => f.Shots).ToList(), minFirst: 60, minSpray: 40, minScore: 0.4);
        return p == null ? null : $"{p.Share * 100:0}% {p.What.Replace("were on target but fired while moving", "on target but moving")}. {p.Advice}";
    }

    internal static string PartOf(int hitGroup) => hitGroup switch
    {
        1 => "head",
        3 => "stomach",
        4 or 5 => "arms",
        6 or 7 => "legs",
        _ => "chest",
    };

    /// <summary>"high", "low", "left", "right", or "on" when the aim line crossed the body.</summary>
    internal static string Direction(int x, int y)
    {
        if (AimReviewTracker.IsOnBody(x, y)) return "on";
        double aside = Math.Abs(x) - AimReviewTracker.HalfWidthAt(y);
        double above = y - AimReviewTracker.StandingHeight, below = -y;
        if (above > 0 && above >= aside) return "high";
        if (below > 0 && below >= aside) return "low";
        return x < 0 ? "left" : "right";
    }

    private static List<AimPartCount> CountParts(IEnumerable<(int HitGroup, int Damage)> hits)
    {
        var list = hits.ToList();
        return Parts.Select(p =>
        {
            var on = list.Where(h => PartOf(h.HitGroup) == p).ToList();
            return new AimPartCount(p, on.Count, on.Sum(h => h.Damage));
        }).ToList();
    }

    private static AimMissSplit Split(IEnumerable<AimShot> shots)
    {
        int n = 0, hits = 0, high = 0, low = 0, left = 0, right = 0, on = 0;
        foreach (var s in shots)
        {
            n++;
            if (s.HitGroup != 0) { hits++; continue; }
            switch (Direction(s.X, s.Y))
            {
                case "high": high++; break;
                case "low": low++; break;
                case "left": left++; break;
                case "right": right++; break;
                default: on++; break;
            }
        }
        return new AimMissSplit(n, hits, high, low, left, right, on);
    }

    /// <summary>
    /// Compares the player's misses with what is normal. A body is tall and narrow, so everyone misses mostly sideways;
    /// only a share clearly above the usual one is worth a tip. Usual = median and high = 90th percentile
    /// of 200 player rows from 21 matchmaking demos (2026).
    /// </summary>
    private static Pattern? FindPattern(IReadOnlyList<AimShot> shots, int minFirst, int minSpray, double minScore)
    {
        var first = Split(shots.Where(s => s.Bullet <= FirstBullets));
        var spray = Split(shots.Where(s => s.Bullet > FirstBullets));
        static int OneSided(int side, int other) => side > other * 1.2 ? side : 0; // wide on both sides is scatter, not a habit
        Pattern? best = null;
        double bestScore = minScore;

        void Check(int count, int misses, int minMisses, double usual, double high, string what, string advice)
        {
            if (misses < minMisses) return;
            double share = count / (double)misses, score = (share - usual) / (high - usual);
            if (score <= bestScore) return;
            bestScore = score;
            best = new Pattern(share, usual, what, advice);
        }

        Check(spray.High, spray.Misses, minSpray, 0.11, 0.24, "go high after bullet 3", "Pull down more.");
        Check(spray.Low, spray.Misses, minSpray, 0.02, 0.08, "go low after bullet 3", "Pull down less.");
        Check(OneSided(spray.Left, spray.Right), spray.Misses, minSpray, 0.28, 0.40, "go left after bullet 3", "Shorten the spray or correct right.");
        Check(OneSided(spray.Right, spray.Left), spray.Misses, minSpray, 0.33, 0.48, "go right after bullet 3", "Shorten the spray or correct left.");
        Check(first.High, first.Misses, minFirst, 0.04, 0.10, "go high on bullets 1-3", "Hold the crosshair lower.");
        Check(first.Low, first.Misses, minFirst, 0.01, 0.10, "go low on bullets 1-3", "Hold the crosshair at head height.");
        Check(OneSided(first.Left, first.Right), first.Misses, minFirst, 0.29, 0.39, "go left on bullets 1-3", "Settle the crosshair before you fire.");
        Check(OneSided(first.Right, first.Left), first.Misses, minFirst, 0.32, 0.46, "go right on bullets 1-3", "Settle the crosshair before you fire.");
        int misses = first.Misses + spray.Misses;
        Check(shots.Count(s => s.Cause == "m"), misses, minFirst, 0.10, 0.20, "were on target but fired while moving", "Stop, then shoot.");
        return best;
    }
}
