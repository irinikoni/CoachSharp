using CoachSharp.Core.Win32;

namespace CoachSharp.Core.Steam;

public enum OverlayTone { Neutral, Ok, Warn, Err }

/// <summary>One finished round of the current match, as the overlay needs it.</summary>
public sealed record OverlayRoundMark(bool? Won, int? Damage, bool Died, IReadOnlyList<string> Issues);

/// <summary>Small buy-menu style tile inside the coach card.</summary>
public sealed record OverlayTile(string Label, string Value, OverlayTone Tone);

/// <summary>One number in the strip. <see cref="Pips"/> replaces the value with won/lost marks, oldest first.</summary>
public sealed record OverlayCell(
    string Label,
    string Value,
    string Sub,
    OverlayTone Tone = OverlayTone.Neutral,
    IReadOnlyList<bool?>? Pips = null);

/// <summary>Everything one overlay state shows. The renderer drops the least important parts when space is short.</summary>
public sealed record OverlayContent(
    OverlayPhase Phase,
    string Team,
    OverlayTone Tone,
    string Title,
    string Meta,
    string CompactMeta,
    string Headline,
    IReadOnlyList<OverlayTile> Tiles,
    IReadOnlyList<string> Lines,
    string? Action,
    string? DemoTip,
    string? AimTip,
    string? Guard,
    IReadOnlyList<OverlayCell> Cells,
    double? SpendFraction = null,
    double? KeepFraction = null,
    /// <summary>When only one tip fits, the two take turns by round.</summary>
    bool AimTipFirst = false);

/// <summary>Turns live coaching events into overlay text. Uses only the local player's own GSI data and own demos.</summary>
public static class OverlayContentBuilder
{
    public const int FormRounds = 5;

    public static OverlayContent ForBuy(GsiBuyPhaseAdvice a, IReadOnlyList<OverlayRoundMark> rounds, string? aimTip = null)
    {
        var tiles = new List<OverlayTile>(3)
        {
            new("ARMOR", a.HasArmor ? (a.HasHelmet ? "Kevlar + helm" : "Kevlar") : "None",
                a.HasArmor ? OverlayTone.Ok : OverlayTone.Warn),
        };
        if (a.Team == "CT")
            tiles.Add(new("KIT", a.HasKit ? "Ready" : "$400", a.HasKit ? OverlayTone.Ok : OverlayTone.Warn));
        tiles.Add(new("GRENADES", $"{a.NadeCount} / 4", a.NadeCount >= 2 ? OverlayTone.Ok : OverlayTone.Neutral));

        bool underFloor = a.ReserveFloor > 0 && a.CurrentMoney < a.ReserveFloor;
        var cells = new List<OverlayCell>(4)
        {
            new("CASH LEFT", Money(a.CurrentMoney),
                a.ReserveFloor > 0 ? $"keep {Money(a.ReserveFloor)}" : $"gear {Money(a.EquipValue)}",
                underFloor ? OverlayTone.Err : OverlayTone.Neutral),
        };
        AddOutcomeCells(cells, a.Team, a.CashIfLost, a.CashIfWon, a.HalfEnds);
        AddFormCell(cells, rounds);

        int wealth = Math.Max(1, Math.Max(a.StartWealth, a.EquipValue + a.CurrentMoney));
        return new OverlayContent(
            OverlayPhase.BuyPhase,
            a.Team,
            ToTone(a.Severity),
            a.BuyCall,
            $"R{a.Round} · {a.Team}",
            $"R{a.Round} · {Money(a.CurrentMoney)} left",
            a.ActionHeadline,
            tiles,
            [],
            Action: null,
            DemoTip: Clean(a.HistoricalTip),
            AimTip: Clean(aimTip),
            Guard: LiveGuard.TopAlert(rounds),
            cells,
            SpendFraction: Math.Clamp(1 - a.CurrentMoney / (double)wealth, 0, 1),
            KeepFraction: a.ReserveFloor > 0 ? Math.Clamp(1 - a.ReserveFloor / (double)wealth, 0, 1) : null,
            AimTipFirst: a.Round % 2 == 0);
    }

    public static OverlayContent ForDeath(GsiPostDeathSummary d, IReadOnlyList<OverlayRoundMark> rounds)
    {
        var cells = new List<OverlayCell>(4) { RoundCell(d.Kills, d.Damage) };
        AddOutcomeCells(cells, d.Team, d.CashIfLost, d.CashIfWon, d.HalfEnds);
        AddFormCell(cells, rounds);
        return new OverlayContent(
            OverlayPhase.PostDeath,
            d.Team,
            ToTone(d.Severity),
            "YOU DIED",
            $"R{d.Round} · {d.Team}",
            CompactMeta(d.Kills, d.Damage),
            d.Headline,
            [],
            WithoutHeadline(d.Issues, d.Headline),
            Clean(d.Tip),
            DemoTip: null,
            AimTip: null,
            Guard: null,
            cells);
    }

    /// <param name="rounds">Finished rounds, including this one.</param>
    public static OverlayContent ForRound(GsiRoundFeedback f, IReadOnlyList<OverlayRoundMark> rounds)
    {
        var cells = new List<OverlayCell>(4) { RoundCell(f.Kills, f.Damage) };
        if (f.HalfEnds)
            cells.Add(new("NEXT ROUND", "$800", "sides swap"));
        else if (f.NextCash is int cash)
            cells.Add(new("NEXT ROUND", "~" + Money(cash), RoundEconomy.Forecast(f.Team, cash), CashTone(f.Team, cash)));
        if (!f.HalfEnds && f.NextLossBonus > 0)
            cells.Add(new("LOSS BONUS", "+" + Money(f.NextLossBonus), f.LossStreak == 1 ? "1 loss" : $"{f.LossStreak} losses"));
        AddFormCell(cells, rounds);
        return new OverlayContent(
            OverlayPhase.RoundOver,
            f.Team,
            ToTone(f.Severity),
            f.Won switch { true => "ROUND WON", false => "ROUND LOST", _ => "ROUND OVER" },
            $"R{f.Round} · {f.Team}",
            CompactMeta(f.Kills, f.Damage),
            f.Headline,
            [],
            WithoutHeadline(f.Issues, f.Headline),
            Clean(f.Tip),
            DemoTip: null,
            AimTip: null,
            Guard: LiveGuard.TopAlert(rounds),
            cells);
    }

    private static string CompactMeta(int kills, int? damage) => damage is int d ? $"{kills}K · {d} dmg" : $"{kills}K";

    private static OverlayCell RoundCell(int kills, int? damage) =>
        new("THIS ROUND", $"{kills}K", damage is int d ? $"{d} damage" : "");

    private static void AddOutcomeCells(List<OverlayCell> cells, string team, int? lost, int? won, bool halfEnds)
    {
        if (halfEnds)
        {
            cells.Add(new("NEXT ROUND", "$800", "half ends", OverlayTone.Neutral));
            return;
        }
        if (lost is int l) cells.Add(new("IF LOST", Money(l), RoundEconomy.Forecast(team, l), CashTone(team, l)));
        if (won is int w) cells.Add(new("IF WON", Money(w), RoundEconomy.Forecast(team, w), CashTone(team, w)));
    }

    private static void AddFormCell(List<OverlayCell> cells, IReadOnlyList<OverlayRoundMark> rounds)
    {
        if (rounds.Count == 0) return;
        var last = rounds.Skip(Math.Max(0, rounds.Count - FormRounds)).ToList();
        var avg = last.Average(r => (double?)r.Damage); // skips rounds without damage; null when none has it
        cells.Add(new($"LAST {last.Count}", "", avg is double a ? $"{Math.Round(a)} avg dmg" : "", OverlayTone.Neutral, last.Select(r => r.Won).ToList()));
    }

    private static OverlayTone CashTone(string team, int cash) =>
        cash >= RoundEconomy.FullBuyCost(team) ? OverlayTone.Ok : cash >= 2400 ? OverlayTone.Warn : OverlayTone.Err;

    private static OverlayTone ToTone(string? severity) => severity switch
    {
        "ok" => OverlayTone.Ok,
        "err" => OverlayTone.Err,
        _ => OverlayTone.Warn,
    };

    private static IReadOnlyList<string> WithoutHeadline(IReadOnlyList<string> issues, string headline) =>
        issues.Where(i => !string.Equals(i, headline, StringComparison.Ordinal)).ToList();

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();

    private static string Money(int v) => string.Create(System.Globalization.CultureInfo.InvariantCulture, $"${v:N0}");
}

/// <summary>Match-level warnings. Same thresholds as the Live Guard banner in the Live tab (<c>coach-app.js</c>).</summary>
public static class LiveGuard
{
    public static string? TopAlert(IReadOnlyList<OverlayRoundMark> rounds)
    {
        if (rounds.Count == 0) return null;
        var recent = rounds.Skip(Math.Max(0, rounds.Count - 5)).ToList();
        int utilDeaths = recent.Count(r => r.Died && r.Issues.Any(i => Has(i, "unused") || Has(i, "nade") || Has(i, "flash") || Has(i, "smoke")));
        if (utilDeaths >= 2) return $"{utilDeaths} of last {recent.Count} rounds: died with unused grenades. Throw them early.";
        int reloadDeaths = recent.Count(r => r.Died && r.Issues.Any(i => Has(i, "reload")));
        if (reloadDeaths >= 2) return $"{reloadDeaths} recent deaths while reloading. Reload behind cover.";
        int streak = 0;
        for (int i = rounds.Count - 1; i >= 0 && rounds[i].Won == false; i--) streak++;
        return streak >= 3 ? $"{streak} losses in a row. Slow down and play a default." : null;
    }

    private static bool Has(string text, string word) => text.Contains(word, StringComparison.OrdinalIgnoreCase);
}
