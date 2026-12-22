using CoachSharp.Core.Steam;

namespace CoachSharp.App;

/// <summary>Example data for the overlay previews in the Live tab and for the self-test.</summary>
internal static class OverlaySamples
{
    public static readonly IReadOnlyList<OverlayRoundMark> Rounds =
    [
        new(true, 104, false, []),
        new(false, 61, true, ["2 unused grenades ($500): Flash, Smoke"]),
        new(true, 88, false, []),
        new(false, 12, true, ["Left 1 grenade unused (HE)"]),
        new(false, 42, true, ["Died heavily blinded"]),
    ];

    public const string AimTip = "24% go high after bullet 3. Pull down more.";

    public static readonly GsiBuyPhaseAdvice Buy = new(
        Round: 6, MapName: "de_mirage", Team: "CT", IsPistolRound: false,
        StartWealth: 5300, CurrentMoney: 1200, EquipValue: 4100, TargetSpend: 5300, ReserveFloor: 0,
        LossStreak: 2, NextLossBonus: 2400, BuyCall: "FULL BUY", Severity: "warn",
        ActionHeadline: "Buy Defuse Kit ($400)",
        Checklist: ["Armor: Kevlar + helmet", "Kit: Missing ($400)", "Grenades: 1", "Loss bonus: +$2,400"],
        HistoricalTip: "Mirage CT · Mid >30m (1K/5D): smoke first or play off-angle",
        CashIfLost: 3600, CashIfWon: 4450, HasArmor: true, HasHelmet: true, HasKit: false, NadeCount: 1);

    public static readonly GsiPostDeathSummary Death = new(
        Round: 8, MapName: "de_inferno", Team: "CT", Kills: 1, Damage: 84, Money: 1850,
        LossStreak: 2, NextLossBonus: 2400, ProjectedNextCash: 4250, NextBuyForecast: "Full Buy next",
        Severity: "warn", Headline: "Left 1 grenade unused (Smoke)",
        Issues: ["Left 1 grenade unused (Smoke)", "No defuse kit on buy round"],
        Tip: "Throw a grenade before you take a fight.",
        CashIfLost: 4250, CashIfWon: 5100);

    public static readonly GsiRoundFeedback Round = new(
        Round: 10, MapName: "de_mirage", Team: "CT", Won: false, Kills: 0, Headshots: 0, Damage: 42, Died: true,
        Severity: "err", Headline: "2 unused grenades ($500): Flash, Smoke",
        Issues: ["2 unused grenades ($500): Flash, Smoke", "Died mid-reload (18 bullets left)", "No defuse kit on buy round"],
        Tip: "Throw a grenade before you take a fight.",
        NextCash: 3650, LossStreak: 3, NextLossBonus: 2900);
}
