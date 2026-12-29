using System.Text.Json;
using CoachSharp.Core.Demos;

namespace CoachSharp.Core.Steam;

public sealed record GsiRoundFeedback(
    int Round,
    string MapName,
    string Team,
    bool? Won,
    int Kills,
    int Headshots,
    int? Damage, // null when CS2 does not send it
    bool Died,
    string Severity, // "ok", "warn", "err"
    string Headline,
    IReadOnlyList<string> Issues,
    string? Tip,
    int? NextCash = null, // projected from cash before the round award; null when it cannot be known
    int LossStreak = 0,
    int NextLossBonus = 0,
    bool HalfEnds = false);

public sealed record GsiBuyPhaseAdvice(
    int Round,
    string MapName,
    string Team,
    bool IsPistolRound,
    int StartWealth,
    int CurrentMoney,
    int EquipValue,
    int TargetSpend,
    int ReserveFloor,
    int LossStreak,
    int NextLossBonus,
    string BuyCall,
    string Severity, // "ok", "warn", "err"
    string ActionHeadline,
    IReadOnlyList<string> Checklist,
    string? HistoricalTip,
    int? CashIfLost = null,
    int? CashIfWon = null,
    bool HalfEnds = false,
    bool HasArmor = false,
    bool HasHelmet = false,
    bool HasKit = false,
    int NadeCount = 0);

public sealed record GsiPostDeathSummary(
    int Round,
    string MapName,
    string Team,
    int Kills,
    int? Damage, // null when CS2 does not send it
    int Money,
    int LossStreak,
    int NextLossBonus,
    int ProjectedNextCash,
    string NextBuyForecast,
    string Severity, // "ok", "warn", "err"
    string Headline,
    IReadOnlyList<string> Issues,
    string? Tip,
    int? CashIfLost = null,
    int? CashIfWon = null,
    bool HalfEnds = false);

/// <summary>Round money rules shared by the live cards.</summary>
public static class RoundEconomy
{
    public const int MaxCash = 16000;
    /// <summary>Smallest award for a won round (elimination or time). Bomb and defuse wins pay more.</summary>
    public const int WinAward = 3250;

    public static int LossBonus(int lossStreak) => 1400 + Math.Clamp(lossStreak, 0, 4) * 500;

    public static int FullBuyCost(string team) => team == "CT" ? 4100 : 3900;

    public static int Add(int cash, int award) => Math.Clamp(cash + award, 0, MaxCash);

    public static string Forecast(string team, int cash) =>
        cash >= FullBuyCost(team) ? "Full buy" : cash >= 2400 ? "Force / half" : "Eco / save";

    /// <summary>Rounds per half for modes that swap sides, or 0 when the mode is unknown.</summary>
    public static int HalfLength(string? mode) => mode?.ToLowerInvariant() switch
    {
        "competitive" or "premier" => 12,
        "scrimcomp2v2" => 8,
        _ => 0,
    };
}

/// <summary>
/// Tracks live CS2 Game State Integration (GSI) payloads across a round and emits live buy-phase
/// spend advice, immediate post-death summaries, and end-of-round feedback.
/// Works strictly from local-player GSI data (zero memory reading or game injection).
/// </summary>
public sealed class GsiRoundCoach
{
    private readonly object _gate = new();

    private string _mapName = "";
    private string _lastRoundPhase = "";
    private int _currentRound = -1;
    private int _lastProcessedOverRound = -1;
    private string _team = "";
    private int _consecutiveLosses;
    private int? _mapCtLosses;
    private int? _mapTLosses;
    private string _mapMode = "";
    private int _roundLossStreak;
    private bool _bombPlanted;

    // Live-round peak/last-seen telemetry for the local player
    private bool _sawLiveThisRound;
    private bool _died;
    private int _buyMoney;
    private int _equipValue;
    private int _armor;
    private bool _helmet;
    private bool _defuseKit;
    private int _roundKills;
    private int _roundKillHs;
    private int? _roundDmg; // CS2 leaves round_totaldmg out, so "no damage" and "unknown" must stay apart
    private string _localSid = ""; // who plays here, for configs that did not ask CS2 for "provider"
    private int _lastMoney;
    private int _lastFlashed;
    private int _lastHealth = 100;
    private int _lastBurning;
    private string _activeWeaponName = "";
    private string _activeWeaponType = "";
    private string _activeWeaponState = "";
    private int _activeAmmoClip;
    private List<(string Name, int Cost)> _unusedUtil = [];
    private int _deathFlashed;
    private bool _deathReloading;
    private int _deathReloadClip;
    private string _deathHeldBadItem = "";
    private int _deathUnusedUtilCount;
    private int _deathUnusedUtilValue;
    private string _deathUnusedUtilNames = "";
    private bool _hasDeathSnapshot;
    private string _lastFreezetimeKey = "";
    private string? _activeFreezetimeTip;

    // Live freezetime buy-phase evaluation (never Math.Max so refunds & drops update immediately)
    private bool _hasFreezetimePlayerState;
    private bool _hasFreezetimeStartWealth;
    private int _freezetimeStartWealth;
    private int _liveMoney;
    private int _liveEquipValue;
    private int _liveArmor;
    private bool _liveHelmet;
    private bool _liveDefuseKit;
    private bool _liveHasPrimary;
    private int _liveNadeCount;
    private string _liveWeaponSig = "";
    private string _lastBuyAdviceSignature = "";

    public event Action<GsiRoundFeedback>? RoundEnded;
    public event Action? RoundStarted; // Fired on freezetime/live so overlays hide before buy menu
    public event Action<string, string>? FreezetimeEntered;
    public event Action? FreezetimeEnded;
    public event Action<GsiBuyPhaseAdvice>? BuyAdviceUpdated;
    public event Action<GsiPostDeathSummary>? PlayerDied;

    public Func<string, string, string?>? FreezetimeTipProvider { get; set; }

    public GsiRoundFeedback? LastFeedback { get; private set; }
    public GsiBuyPhaseAdvice? CurrentBuyAdvice { get; private set; }
    public GsiPostDeathSummary? LastDeathSummary { get; private set; }

    public string? ActiveFreezetimeTip
    {
        get { lock (_gate) return _activeFreezetimeTip; }
    }

    public void ProcessPayload(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object) return;

        string? providerSid = null;
        if (root.TryGetProperty("provider", out var provEl) && provEl.ValueKind == JsonValueKind.Object)
            providerSid = GetString(provEl, "steamid");

        string? mapName = null;
        string? mapPhase = null;
        string? mapMode = null;
        int mapRound = -1;
        int? mapCtLosses = null;
        int? mapTLosses = null;
        if (root.TryGetProperty("map", out var mapEl) && mapEl.ValueKind == JsonValueKind.Object)
        {
            mapName = GetString(mapEl, "name");
            mapPhase = GetString(mapEl, "phase")?.ToLowerInvariant();
            mapMode = GetString(mapEl, "mode");
            if (mapEl.TryGetProperty("round", out var rEl) && rEl.TryGetInt32(out var rNum))
                mapRound = rNum;
            if (mapEl.TryGetProperty("team_ct", out var ctEl) && ctEl.ValueKind == JsonValueKind.Object &&
                ctEl.TryGetProperty("consecutive_round_losses", out var ctLossEl) && ctLossEl.TryGetInt32(out var ctLossVal))
                mapCtLosses = Math.Max(0, ctLossVal);
            if (mapEl.TryGetProperty("team_t", out var tEl) && tEl.ValueKind == JsonValueKind.Object &&
                tEl.TryGetProperty("consecutive_round_losses", out var tLossEl) && tLossEl.TryGetInt32(out var tLossVal))
                mapTLosses = Math.Max(0, tLossVal);
        }

        string? roundPhase = null;
        string? winTeam = null;
        bool bombPlanted = false;
        if (root.TryGetProperty("round", out var roundEl) && roundEl.ValueKind == JsonValueKind.Object)
        {
            roundPhase = GetString(roundEl, "phase")?.ToLowerInvariant();
            winTeam = GetString(roundEl, "win_team")?.ToUpperInvariant();
            bombPlanted = GetString(roundEl, "bomb") is "planted" or "exploded" or "defused";
        }

        GsiRoundFeedback? emitEnd = null;
        GsiPostDeathSummary? emitDeath = null;
        bool emitStart = false;
        (string Map, string Team, string Key)? emitFreezetime = null;
        bool emitFreezetimeEnd = false;
        int effectiveRoundForBuy = 1;
        bool shouldEvaluateBuyAdvice = false;

        lock (_gate)
        {
            if (!string.IsNullOrWhiteSpace(mapName)) _mapName = mapName;
            if (mapMode != null) _mapMode = mapMode;
            if (mapCtLosses.HasValue) _mapCtLosses = mapCtLosses.Value;
            if (mapTLosses.HasValue) _mapTLosses = mapTLosses.Value;

            if (mapPhase is "warmup" or "gameover")
            {
                if (_lastRoundPhase == "over") emitStart = true;
                if (_lastRoundPhase == "freezetime" || _activeFreezetimeTip != null || _lastFreezetimeKey.Length > 0 || CurrentBuyAdvice != null)
                    emitFreezetimeEnd = true;
                _lastRoundPhase = mapPhase;
                _lastFreezetimeKey = "";
                _activeFreezetimeTip = null;
                CurrentBuyAdvice = null;
                _lastBuyAdviceSignature = "";
                ResetRound();
                if (mapPhase == "gameover")
                {
                    _consecutiveLosses = 0;
                    _mapCtLosses = null;
                    _mapTLosses = null;
                    LastDeathSummary = null;
                }
            }
            else
            {
                // Detect round number change
                if (mapRound >= 0 && mapRound != _currentRound && roundPhase != "over")
                {
                    _currentRound = mapRound;
                    if (_activeFreezetimeTip != null || CurrentBuyAdvice != null)
                        emitFreezetimeEnd = true;
                    _lastFreezetimeKey = "";
                    _activeFreezetimeTip = null;
                    CurrentBuyAdvice = null;
                    _lastBuyAdviceSignature = "";
                    ResetRound();
                }

                _bombPlanted |= bombPlanted;

                // Update player telemetry when present and strictly belonging to the local player (not spectating)
                if (root.TryGetProperty("player", out var pEl) && pEl.ValueKind == JsonValueKind.Object)
                {
                    var playerSid = GetString(pEl, "steamid");
                    // After you die, CS2 sends the numbers of whoever you watch. In freezetime everyone is alive, so that is you.
                    if (!string.IsNullOrWhiteSpace(providerSid)) _localSid = providerSid.Trim();
                    else if (roundPhase == "freezetime" && !string.IsNullOrWhiteSpace(playerSid)) _localSid = playerSid.Trim();
                    bool isLocalPlayer = _localSid.Length > 0 && !string.IsNullOrWhiteSpace(playerSid)
                        ? string.Equals(_localSid, playerSid.Trim(), StringComparison.Ordinal)
                        : !_died;

                    if (isLocalPlayer)
                    {
                        var team = GetString(pEl, "team")?.ToUpperInvariant();
                        if (team is "CT" or "T") _team = team;
                        // The game may already count this round once it is over, so remember the streak it was played with
                        if (roundPhase is "freezetime" or "live") _roundLossStreak = GetEffectiveLossStreak();

                        if (pEl.TryGetProperty("state", out var st) && st.ValueKind == JsonValueKind.Object)
                        {
                            int hp = GetInt(st, "health", _lastHealth);
                            int armor = GetInt(st, "armor", _armor);
                            bool helmet = GetBool(st, "helmet");
                            bool kit = GetBool(st, "defusekit");
                            int flashed = GetInt(st, "flashed", 0);
                            int burning = GetInt(st, "burning", 0);
                            int money = GetInt(st, "money", _lastMoney);
                            int eqVal = GetInt(st, "equip_value", _equipValue);
                            int rKills = GetInt(st, "round_kills", _roundKills);
                            int rKillHs = GetInt(st, "round_killhs", _roundKillHs);
                            int rDmg = GetInt(st, "round_totaldmg", -1);

                            if (roundPhase == "freezetime")
                            {
                                _buyMoney = Math.Max(_buyMoney, money);
                                _equipValue = Math.Max(_equipValue, eqVal);
                                _armor = armor;
                                _helmet = helmet;
                                _defuseKit = kit;

                                // Live buy evaluation never uses Math.Max so refunds & teammate drops update immediately
                                _hasFreezetimePlayerState = true;
                                if (!_hasFreezetimeStartWealth)
                                {
                                    _freezetimeStartWealth = Math.Max(0, money + eqVal);
                                    _hasFreezetimeStartWealth = true;
                                }
                                _liveMoney = money;
                                _liveEquipValue = eqVal;
                                _liveArmor = armor;
                                _liveHelmet = helmet;
                                _liveDefuseKit = kit;
                            }
                            else if (roundPhase == "live")
                            {
                                if (!_sawLiveThisRound)
                                {
                                    _sawLiveThisRound = true;
                                    _buyMoney = Math.Max(_buyMoney, money);
                                    _equipValue = Math.Max(_equipValue, eqVal);
                                    _armor = armor;
                                    _helmet = helmet;
                                    _defuseKit = kit;
                                }
                                if (eqVal > _equipValue) _equipValue = eqVal;
                                if (armor > _armor) _armor = armor;
                                if (helmet) _helmet = true;
                                if (kit) _defuseKit = true;
                                _liveMoney = money;
                                _liveEquipValue = eqVal;
                            }

                            if (rKills > _roundKills) _roundKills = rKills;
                            if (rKillHs > _roundKillHs) _roundKillHs = rKillHs;
                            if (rDmg > (_roundDmg ?? -1)) _roundDmg = rDmg;
                            _lastMoney = money;

                            // Parse weapons BEFORE evaluating death snapshot, and NEVER wipe _unusedUtil on a 0-HP death packet
                            // (CS2 sends weapons: {} on the tick the player dies).
                            if (hp > 0 && pEl.TryGetProperty("weapons", out var wObj) && wObj.ValueKind == JsonValueKind.Object)
                                ParseWeapons(wObj);

                            // Capture death snapshot on transition to 0 HP during live play
                            if (roundPhase == "live" && hp <= 0 && _lastHealth > 0 && _sawLiveThisRound && !_hasDeathSnapshot)
                            {
                                _died = true;
                                _hasDeathSnapshot = true;
                                _deathFlashed = Math.Max(flashed, _lastFlashed);
                                _deathReloading = string.Equals(_activeWeaponState, "reloading", StringComparison.OrdinalIgnoreCase);
                                _deathReloadClip = _activeAmmoClip;
                                _deathHeldBadItem = ClassifyBadHeldItem(_activeWeaponType, _activeWeaponName);
                                _deathUnusedUtilCount = _unusedUtil.Count;
                                _deathUnusedUtilValue = _unusedUtil.Sum(u => u.Cost);
                                _deathUnusedUtilNames = string.Join(", ", _unusedUtil.Select(u => u.Name));

                                int deathRound = Math.Max(0, _currentRound) + 1; // CS2 counts from 0 until the round is over
                                emitDeath = BuildPostDeathSummary(deathRound, money, mapRound >= 0 ? mapRound : _currentRound);
                                LastDeathSummary = emitDeath;
                            }

                            _lastHealth = hp;
                            _lastFlashed = flashed;
                            _lastBurning = burning;
                        }
                    }
                }

                // Transition: over -> freezetime or live (hide end-of-round overlay so buy menu is NEVER blocked!)
                if ((roundPhase is "freezetime" or "live") && _lastRoundPhase == "over")
                {
                    emitStart = true;
                }

                // Freezetime lifecycle: show once per (map, side) on freezetime, hide immediately on live/over
                if (roundPhase == "freezetime")
                {
                    if (!string.IsNullOrWhiteSpace(_mapName) && _team is "CT" or "T")
                    {
                        var ftKey = $"{_mapName.Trim().ToLowerInvariant()}|{_team}";
                        if (_lastFreezetimeKey != ftKey)
                        {
                            _lastFreezetimeKey = ftKey;
                            emitFreezetime = (_mapName, _team, ftKey);
                        }
                    }
                    if (_hasFreezetimePlayerState && _team is "CT" or "T")
                    {
                        shouldEvaluateBuyAdvice = true;
                        effectiveRoundForBuy = mapRound >= 0 ? mapRound : Math.Max(0, _currentRound);
                    }
                }
                else if (roundPhase == "live" &&
                         (_lastRoundPhase != "live" || _activeFreezetimeTip != null || _lastFreezetimeKey.Length > 0 || CurrentBuyAdvice != null))
                {
                    _lastFreezetimeKey = "";
                    _activeFreezetimeTip = null;
                    CurrentBuyAdvice = null;
                    _lastBuyAdviceSignature = "";
                    emitFreezetimeEnd = true;
                }
                else if (roundPhase == "over" &&
                         (_lastRoundPhase == "freezetime" || _activeFreezetimeTip != null || _lastFreezetimeKey.Length > 0 || CurrentBuyAdvice != null))
                {
                    _lastFreezetimeKey = "";
                    _activeFreezetimeTip = null;
                    CurrentBuyAdvice = null;
                    _lastBuyAdviceSignature = "";
                    emitFreezetimeEnd = true;
                }

                // Transition: live -> over (emit end-of-round coaching card)
                if (roundPhase == "over" && _lastRoundPhase != "over" && _sawLiveThisRound)
                {
                    int displayRound = Math.Max(0, _currentRound) + 1;
                    if (displayRound != _lastProcessedOverRound)
                    {
                        _lastProcessedOverRound = displayRound;
                        emitEnd = BuildFeedback(displayRound, winTeam);
                        LastFeedback = emitEnd;
                    }
                }

                if (!string.IsNullOrWhiteSpace(roundPhase))
                    _lastRoundPhase = roundPhase;
            }
        }

        if (emitStart)
        {
            try { RoundStarted?.Invoke(); } catch { }
        }
        if (emitFreezetimeEnd)
        {
            try { FreezetimeEnded?.Invoke(); } catch { }
        }
        if (emitFreezetime is { } ft)
        {
            var provider = FreezetimeTipProvider;
            string? tip = null;
            if (provider != null)
            {
                try { tip = provider(ft.Map, ft.Team); } catch { }
            }

            bool stillInFreezetime;
            bool clearedPriorTip = false;
            lock (_gate)
            {
                stillInFreezetime = _lastRoundPhase == "freezetime" && _lastFreezetimeKey == ft.Key;
                if (stillInFreezetime)
                {
                    var nextTip = string.IsNullOrWhiteSpace(tip) ? null : tip.Trim();
                    clearedPriorTip = nextTip == null && _activeFreezetimeTip != null;
                    _activeFreezetimeTip = nextTip;
                }
            }

            if (clearedPriorTip)
            {
                try { FreezetimeEnded?.Invoke(); } catch { }
            }
            if (stillInFreezetime)
            {
                try { FreezetimeEntered?.Invoke(ft.Map, ft.Team); } catch { }
            }
        }

        GsiBuyPhaseAdvice? emitBuyAdvice = null;
        if (shouldEvaluateBuyAdvice)
        {
            lock (_gate)
            {
                if (_lastRoundPhase == "freezetime" && _hasFreezetimePlayerState && _team is "CT" or "T")
                {
                    var (advice, sig) = BuildBuyAdvice(effectiveRoundForBuy);
                    if (!string.Equals(sig, _lastBuyAdviceSignature, StringComparison.Ordinal))
                    {
                        _lastBuyAdviceSignature = sig;
                        CurrentBuyAdvice = advice;
                        emitBuyAdvice = advice;
                    }
                }
            }
        }

        if (emitBuyAdvice != null)
        {
            try { BuyAdviceUpdated?.Invoke(emitBuyAdvice); } catch { }
        }
        if (emitDeath != null)
        {
            try { PlayerDied?.Invoke(emitDeath); } catch { }
        }
        if (emitEnd != null)
        {
            try { RoundEnded?.Invoke(emitEnd); } catch { }
        }
    }

    private void ParseWeapons(JsonElement wObj)
    {
        var util = new List<(string Name, int Cost)>(4);
        var weaponNames = new List<string>(6);
        bool hasPrimary = false;
        foreach (var prop in wObj.EnumerateObject())
        {
            var w = prop.Value;
            if (w.ValueKind != JsonValueKind.Object) continue;
            var name = GetString(w, "name") ?? "";
            var type = GetString(w, "type") ?? "";
            var state = GetString(w, "state") ?? "";
            int clip = GetInt(w, "ammo_clip", -1);

            if (!string.IsNullOrEmpty(name))
                weaponNames.Add(name.ToLowerInvariant());

            if (string.Equals(type, "Rifle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "SniperRifle", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "Submachine Gun", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "Shotgun", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(type, "Machine Gun", StringComparison.OrdinalIgnoreCase))
            {
                hasPrimary = true;
            }

            if (string.Equals(state, "active", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(state, "reloading", StringComparison.OrdinalIgnoreCase))
            {
                _activeWeaponName = name;
                _activeWeaponType = type;
                _activeWeaponState = state;
                if (clip >= 0) _activeAmmoClip = clip;
            }

            if (string.Equals(type, "Grenade", StringComparison.OrdinalIgnoreCase))
            {
                var low = name.ToLowerInvariant();
                if (low.Contains("flashbang")) util.Add(("Flash", 200));
                else if (low.Contains("smoke")) util.Add(("Smoke", 300));
                else if (low.Contains("hegrenade")) util.Add(("HE", 300));
                else if (low.Contains("molotov")) util.Add(("Molly", 400));
                else if (low.Contains("incgrenade")) util.Add(("Incendiary", 500));
            }
        }
        _unusedUtil = util;
        _liveHasPrimary = hasPrimary;
        _liveNadeCount = util.Count;
        weaponNames.Sort(StringComparer.Ordinal);
        _liveWeaponSig = string.Join(",", weaponNames);
    }

    private int GetEffectiveLossStreak()
    {
        if (_team == "CT" && _mapCtLosses.HasValue) return _mapCtLosses.Value;
        if (_team == "T" && _mapTLosses.HasValue) return _mapTLosses.Value;
        return Math.Max(0, _consecutiveLosses);
    }

    /// <summary>
    /// What follows zero-based round <paramref name="mapRound"/>: money carries over, the half ends (cash resets),
    /// or it is unknown because regulation ends or overtime rules apply.
    /// </summary>
    private (bool CashCarries, bool HalfEnds) NextRoundRules(int mapRound)
    {
        int half = RoundEconomy.HalfLength(_mapMode);
        if (half == 0) return (true, false);
        return (mapRound + 1 != half && mapRound + 1 < half * 2, mapRound + 1 == half);
    }

    private (GsiBuyPhaseAdvice Advice, string Signature) BuildBuyAdvice(int mapRound)
    {
        int roundDisplay = mapRound + 1;
        int startWealth = Math.Max(0, _freezetimeStartWealth);
        bool isPistolRound = (mapRound == 0 || mapRound == 12) ||
                             ((mapRound == 1 || mapRound == 13) && startWealth <= 1000 && _buyMoney <= 800);

        int lossStreak = GetEffectiveLossStreak();
        int nextLossBonus = RoundEconomy.LossBonus(lossStreak);
        int fullBuyThreshold = RoundEconomy.FullBuyCost(_team);
        var (cashCarries, halfEnds) = NextRoundRules(mapRound);

        string buyCall;
        int reserveFloor;
        int targetSpend;

        if (isPistolRound)
        {
            buyCall = "PISTOL";
            reserveFloor = 0;
            targetSpend = startWealth;
        }
        else if (startWealth >= fullBuyThreshold)
        {
            buyCall = "FULL BUY";
            reserveFloor = 0;
            targetSpend = startWealth;
        }
        else if (halfEnds)
        {
            // Cash resets after this round, so there is nothing to save for
            buyCall = "FORCE BUY";
            reserveFloor = 0;
            targetSpend = startWealth;
        }
        else if (startWealth >= 2400)
        {
            buyCall = (lossStreak == 0 || lossStreak >= 3 || startWealth >= 3200) ? "FORCE BUY" : "HALF BUY";
            reserveFloor = buyCall == "HALF BUY" ? Math.Max(0, fullBuyThreshold - nextLossBonus) : 0;
            targetSpend = Math.Max(0, startWealth - reserveFloor);
        }
        else
        {
            buyCall = "ECO / SAVE";
            reserveFloor = Math.Max(0, fullBuyThreshold - nextLossBonus);
            targetSpend = Math.Max(0, startWealth - reserveFloor);
        }

        string severity;
        string headline;

        bool hasGlassCannon = (_liveHasPrimary || _liveEquipValue >= 2000) && _liveArmor == 0 && !isPistolRound;
        bool ecoOverspent = (buyCall is "ECO / SAVE" or "HALF BUY") && reserveFloor > 0 && _liveMoney < reserveFloor;

        if (hasGlassCannon)
        {
            severity = "err";
            headline = _liveMoney >= 650
                ? "Buy Kevlar ($650) to go with your gun"
                : "You have a gun but no armor";
        }
        else if (ecoOverspent)
        {
            severity = "err";
            headline = $"Overspent eco: keep ${reserveFloor:N0} for next buy";
        }
        else if (isPistolRound)
        {
            if (_liveMoney >= 650 && _liveArmor == 0 && _liveEquipValue <= 400)
            {
                severity = "warn";
                headline = _team == "CT"
                    ? "Buy Kevlar ($650), or a kit and a grenade"
                    : "Buy Kevlar ($650), or a P250 and a grenade";
            }
            else if (_liveMoney >= 400 && _team == "CT" && !_liveDefuseKit && _liveArmor > 0)
            {
                severity = "warn";
                headline = "You can afford a kit ($400) or flash ($200)";
            }
            else if (_liveMoney >= 300 && _liveNadeCount == 0)
            {
                severity = "warn";
                headline = $"${_liveMoney:N0} left. Buy a grenade";
            }
            else
            {
                severity = "ok";
                headline = "Pistol buy done";
            }
        }
        else if (buyCall is "FULL BUY" or "FORCE BUY")
        {
            if (_liveArmor == 0 && _liveMoney >= 650)
            {
                severity = "warn";
                headline = _liveMoney >= 1000 ? "Buy Kevlar + Helmet ($1,000)" : "Buy Kevlar ($650)";
            }
            else if (!_liveHasPrimary && _liveMoney >= 1800)
            {
                severity = "warn";
                headline = $"Buy a rifle or SMG (${_liveMoney:N0} left)";
            }
            else if (_team == "CT" && !_liveDefuseKit && _liveMoney >= 400 && _liveHasPrimary)
            {
                severity = "warn";
                headline = "Buy Defuse Kit ($400)";
            }
            else if (_liveArmor > 0 && !_liveHelmet && _liveMoney >= 350 && _team == "T")
            {
                severity = "warn";
                headline = "Upgrade Helmet ($350)";
            }
            else if (_liveMoney >= 600 && _liveNadeCount < 3)
            {
                severity = "warn";
                headline = $"Spend ${_liveMoney:N0} on grenades";
            }
            else if (_liveMoney >= 1000 && _liveHasPrimary)
            {
                severity = "warn";
                headline = $"${_liveMoney:N0} spare. Buy grenades or drop a gun";
            }
            else
            {
                severity = "ok";
                headline = _liveMoney >= 200
                    ? $"Buy done (${_liveMoney:N0} saved)"
                    : "Buy done";
            }
        }
        else
        {
            int extra = Math.Max(0, _liveMoney - reserveFloor);
            if (extra >= 500)
            {
                severity = "warn";
                headline = $"Can spend ${extra:N0} (keep ${reserveFloor:N0})";
            }
            else
            {
                severity = "ok";
                headline = $"Saving on track: ${_liveMoney:N0} (keep ${reserveFloor:N0})";
            }
        }

        var checklist = new List<string>(4)
        {
            _liveArmor > 0 ? (_liveHelmet ? "Armor: Kevlar + helmet" : "Armor: Kevlar") : "Armor: None",
        };
        if (_team == "CT")
            checklist.Add(_liveDefuseKit ? "Kit: Ready" : "Kit: Missing ($400)");
        checklist.Add($"Grenades: {_liveNadeCount}");
        checklist.Add(halfEnds ? "Half ends: cash resets"
            : reserveFloor > 0 ? $"Keep: ${reserveFloor:N0}" : $"Loss bonus: +${nextLossBonus:N0}");

        var advice = new GsiBuyPhaseAdvice(
            Round: roundDisplay,
            MapName: _mapName,
            Team: _team,
            IsPistolRound: isPistolRound,
            StartWealth: startWealth,
            CurrentMoney: _liveMoney,
            EquipValue: _liveEquipValue,
            TargetSpend: targetSpend,
            ReserveFloor: reserveFloor,
            LossStreak: lossStreak,
            NextLossBonus: nextLossBonus,
            BuyCall: buyCall,
            Severity: severity,
            ActionHeadline: headline,
            Checklist: checklist,
            HistoricalTip: _activeFreezetimeTip,
            CashIfLost: cashCarries ? RoundEconomy.Add(_liveMoney, nextLossBonus) : null,
            CashIfWon: cashCarries ? RoundEconomy.Add(_liveMoney, RoundEconomy.WinAward) : null,
            HalfEnds: halfEnds,
            HasArmor: _liveArmor > 0,
            HasHelmet: _liveHelmet,
            HasKit: _liveDefuseKit,
            NadeCount: _liveNadeCount);

        var sig = string.Create(
            System.Globalization.CultureInfo.InvariantCulture,
            $"{roundDisplay}|{_mapName}|{_team}|{_liveMoney}|{_liveEquipValue}|{_liveArmor}|{_liveHelmet}|{_liveDefuseKit}|{_liveWeaponSig}|{buyCall}|{severity}|{headline}|{_activeFreezetimeTip}");
        return (advice, sig);
    }

    private GsiPostDeathSummary BuildPostDeathSummary(int roundNum, int money, int mapRound)
    {
        int lossStreak = GetEffectiveLossStreak();
        int nextLossBonus = 1400 + Math.Min(4, lossStreak) * 500;
        int projectedNextCash = Math.Max(0, money + nextLossBonus);
        var (cashCarries, halfEnds) = NextRoundRules(mapRound);
        int fullBuyThreshold = _team == "CT" ? 4100 : 3900;
        string nextBuyForecast = projectedNextCash >= fullBuyThreshold
            ? "Full Buy next"
            : projectedNextCash >= 2400
                ? "Force / Half next"
                : "Eco / Save next";

        var issues = new List<string>(4);
        string? tip = null;

        if (!string.IsNullOrEmpty(_deathHeldBadItem))
        {
            issues.Add($"Caught holding {_deathHeldBadItem}");
            tip ??= "Check angles or get behind cover before you switch off your gun.";
        }
        if (_deathReloading && _deathReloadClip >= 10)
        {
            issues.Add($"Died mid-reload ({_deathReloadClip} bullets left)");
            tip ??= "With 10+ bullets left, only reload behind cover.";
        }
        if (_deathFlashed >= 120)
        {
            issues.Add("Died heavily blinded");
            tip ??= "Turn away from flashes, or get behind cover before you peek again.";
        }
        if (_deathUnusedUtilCount >= 2)
        {
            issues.Add($"{_deathUnusedUtilCount} unused grenades (${_deathUnusedUtilValue}): {_deathUnusedUtilNames}");
            tip ??= "Throw a grenade before you take a fight.";
        }
        else if (_deathUnusedUtilCount == 1 && _roundKills == 0 && _roundDmg is null or < 25)
        {
            issues.Add($"Left 1 grenade unused ({_deathUnusedUtilNames})");
        }
        if (_equipValue >= 2500 && _armor == 0)
        {
            issues.Add("Took a buy fight with no armor");
            tip ??= "Buy Kevlar before you fight rifles.";
        }
        if (_team == "CT" && !_defuseKit && _buyMoney >= 400 && _equipValue >= 2800)
        {
            issues.Add("No defuse kit on buy round");
            tip ??= "Buy a kit ($400) on CT gun rounds if you can.";
        }

        if (issues.Count > 4) issues.RemoveRange(4, issues.Count - 4);

        string severity;
        string headline;
        if (issues.Count == 0)
        {
            severity = "ok";
            headline = _roundKills >= 1
                ? $"Got {KillsAndDamage()} first"
                : $"No mistake found. {nextBuyForecast}";
        }
        else
        {
            severity = (!string.IsNullOrEmpty(_deathHeldBadItem) || (_deathReloading && _deathReloadClip >= 10) || _deathUnusedUtilCount >= 2)
                ? "err"
                : "warn";
            headline = issues[0];
        }

        return new GsiPostDeathSummary(
            Round: Math.Max(1, roundNum),
            MapName: _mapName,
            Team: _team,
            Kills: _roundKills,
            Damage: _roundDmg,
            Money: money,
            LossStreak: lossStreak,
            NextLossBonus: nextLossBonus,
            ProjectedNextCash: projectedNextCash,
            NextBuyForecast: nextBuyForecast,
            Severity: severity,
            Headline: headline,
            Issues: issues,
            Tip: tip,
            CashIfLost: cashCarries ? RoundEconomy.Add(money, nextLossBonus) : null,
            CashIfWon: cashCarries ? RoundEconomy.Add(money, RoundEconomy.WinAward) : null,
            HalfEnds: halfEnds);
    }

    private string KillsAndDamage() =>
        (_roundKills == 1 ? "1 kill" : $"{_roundKills} kills") + (_roundDmg is int dmg ? $", {dmg} damage" : "");

    private static string ClassifyBadHeldItem(string type, string name)
    {
        var low = name.ToLowerInvariant();
        if (string.Equals(type, "Grenade", StringComparison.OrdinalIgnoreCase)) return "utility";
        if (string.Equals(type, "Knife", StringComparison.OrdinalIgnoreCase) || low.Contains("knife") || low.Contains("bayonet")) return "knife";
        if (string.Equals(type, "C4", StringComparison.OrdinalIgnoreCase) || low.Contains("c4")) return "C4";
        return "";
    }

    private GsiRoundFeedback BuildFeedback(int roundNum, string? winTeam)
    {
        bool? won = null;
        if (winTeam is "CT" or "T" && _team is "CT" or "T")
        {
            won = string.Equals(winTeam, _team, StringComparison.OrdinalIgnoreCase);
            _consecutiveLosses = won.Value ? 0 : _consecutiveLosses + 1;
        }

        var issues = new List<string>(4);
        string? tip = null;

        if (_died)
        {
            if (!string.IsNullOrEmpty(_deathHeldBadItem))
            {
                issues.Add($"Caught holding {_deathHeldBadItem}");
                tip ??= "Check angles or get behind cover before you switch off your gun.";
            }

            if (_deathReloading && _deathReloadClip >= 10)
            {
                issues.Add($"Died mid-reload ({_deathReloadClip} bullets left)");
                tip ??= "With 10+ bullets left, only reload behind cover.";
            }

            if (_deathFlashed >= 120)
            {
                issues.Add("Died heavily blinded");
                tip ??= "Turn away from flashes, or get behind cover before you peek again.";
            }

            if (_deathUnusedUtilCount >= 2)
            {
                issues.Add($"{_deathUnusedUtilCount} unused grenades (${_deathUnusedUtilValue}): {_deathUnusedUtilNames}");
                tip ??= "Throw a grenade before you take a fight.";
            }
            else if (_deathUnusedUtilCount == 1 && _roundKills == 0 && _roundDmg is null or < 25)
            {
                issues.Add($"Left 1 grenade unused ({_deathUnusedUtilNames})");
            }
        }

        // Gear checks
        if (won == false && _team == "CT" && !_defuseKit && _buyMoney >= 400 && _equipValue >= 2800)
        {
            issues.Add("No defuse kit on buy round");
            tip ??= "Buy a kit ($400) on CT gun rounds if you can.";
        }
        if (won == false && _equipValue >= 2500 && _armor == 0)
        {
            issues.Add("Took a buy fight with no armor");
            tip ??= "Buy armor with your rifle, unless you're dropping for a teammate.";
        }

        // Impact & economy checks
        if (won == false && _roundKills == 0 && _roundDmg == 0)
        {
            issues.Add("No damage this round");
            tip ??= "Follow a teammate in to trade, or throw an HE or molly first.";
        }
        if (won == false && _lastMoney >= 2900 && _equipValue < 2200)
        {
            issues.Add($"Lost the round with ${_lastMoney:N0} unspent");
        }
        if (_consecutiveLosses >= 3)
        {
            issues.Add($"{_consecutiveLosses} losses in a row. Slow down");
        }

        // Keep overlay scannable: max 4 issues
        if (issues.Count > 4) issues.RemoveRange(4, issues.Count - 4);

        string severity;
        string headline;
        if (issues.Count == 0)
        {
            severity = "ok";
            if (!_died && won == false && _equipValue >= 3000)
                headline = "Rifle saved";
            else if (_roundKills >= 2)
                headline = $"Good round: {KillsAndDamage()}";
            else
                headline = won == true ? "Round won, nothing to fix" : "No clear mistake";
        }
        else
        {
            severity = _died && (!string.IsNullOrEmpty(_deathHeldBadItem) || (_deathReloading && _deathReloadClip >= 10) || _deathUnusedUtilCount >= 2)
                ? "err"
                : "warn";
            headline = issues[0];
        }

        // Once a round is over the game may already report the next round number, so use the round that was played
        var (cashCarries, halfEnds) = NextRoundRules(_currentRound >= 0 ? _currentRound : roundNum);
        int streakNow = won switch
        {
            true => Math.Max(0, _roundLossStreak - 1),
            false => _roundLossStreak + 1,
            _ => _roundLossStreak,
        };
        int? nextCash = null;
        if (cashCarries && won.HasValue)
        {
            // Terrorists who stay alive until time runs out get no loss bonus
            bool paid = won.Value || _died || _team == "CT" || _bombPlanted;
            if (paid)
                nextCash = RoundEconomy.Add(_liveMoney, won.Value ? RoundEconomy.WinAward : RoundEconomy.LossBonus(_roundLossStreak));
        }

        return new GsiRoundFeedback(
            Round: Math.Max(1, roundNum),
            MapName: _mapName,
            Team: _team,
            Won: won,
            Kills: _roundKills,
            Headshots: _roundKillHs,
            Damage: _roundDmg,
            Died: _died,
            Severity: severity,
            Headline: headline,
            Issues: issues,
            Tip: tip,
            NextCash: nextCash,
            LossStreak: streakNow,
            NextLossBonus: RoundEconomy.LossBonus(streakNow),
            HalfEnds: halfEnds);
    }

    private void ResetRound()
    {
        _sawLiveThisRound = false;
        _died = false;
        _bombPlanted = false;
        _buyMoney = 0;
        _equipValue = 0;
        _armor = 0;
        _helmet = false;
        _defuseKit = false;
        _roundKills = 0;
        _roundKillHs = 0;
        _roundDmg = null;
        _lastMoney = 0;
        _lastFlashed = 0;
        _lastHealth = 100;
        _lastBurning = 0;
        _activeWeaponName = "";
        _activeWeaponType = "";
        _activeWeaponState = "";
        _activeAmmoClip = 0;
        _unusedUtil.Clear();
        _hasDeathSnapshot = false;
        _deathFlashed = 0;
        _deathReloading = false;
        _deathReloadClip = 0;
        _deathHeldBadItem = "";
        _deathUnusedUtilCount = 0;
        _deathUnusedUtilValue = 0;
        _deathUnusedUtilNames = "";
        _hasFreezetimePlayerState = false;
        _hasFreezetimeStartWealth = false;
        _freezetimeStartWealth = 0;
        _liveMoney = 0;
        _liveEquipValue = 0;
        _liveArmor = 0;
        _liveHelmet = false;
        _liveDefuseKit = false;
        _liveHasPrimary = false;
        _liveNadeCount = 0;
        _liveWeaponSig = "";
        _lastBuyAdviceSignature = "";
    }

    private static string? GetString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int GetInt(JsonElement el, string prop, int fallback) =>
        el.TryGetProperty(prop, out var v) && v.TryGetInt32(out var n) ? n : fallback;

    private static bool GetBool(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.True;
}

/// <summary>
/// Builds a concise single-line freezetime tip from historical <see cref="PlayerMatchStats"/>
/// heat points strictly scoped to the active <c>(map, side)</c>.
/// </summary>
public static class FreezetimeTipBuilder
{
    private const int MinIncidents = 3;

    private readonly record struct CalloutAnchor(string Label, int X, int Y);

    private static readonly Dictionary<string, CalloutAnchor[]> MapCallouts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["de_dust2"] =
        [
            new("A Long", 1250, 2100), new("A Pit", 1500, 1250), new("A Site", 1120, 2500),
            new("Catwalk", 300, 1450), new("Mid", -420, 1500), new("Lower", -450, 950),
            new("B Tunnels", -1950, 1150), new("B Site", -1550, 2550), new("CT Spawn", 220, 2250), new("T Spawn", -550, -750),
        ],
        ["de_mirage"] =
        [
            new("A Ramp", 250, -1550), new("Palace", 450, -2100), new("A Site", -350, -1950),
            new("Jungle", -750, -1100), new("Window", -1050, -550), new("Mid", -450, -500),
            new("Underpass", -950, -150), new("Apps", -1750, 550), new("B Site", -2050, 200), new("CT Spawn", -1150, -1750),
        ],
        ["de_inferno"] =
        [
            new("Banana", 650, 1450), new("B Site", 450, 2550), new("Mid", 350, 450),
            new("Alt Mid", -250, 200), new("Apps", 1350, 150), new("A Long", 1450, 650),
            new("Pit", 2050, 550), new("Arch", 1350, 1350), new("T Spawn", -1450, 550),
        ],
        ["de_nuke"] =
        [
            new("Outside", 120, -1650), new("Yard", 1150, -1850), new("Lobby", -650, -750),
            new("Ramp", 450, -250), new("A Site", 650, -850), new("B Site", 550, -1100), new("Heaven", 1150, -650),
        ],
        ["de_ancient"] =
        [
            new("A Main", -950, 350), new("A Site", -1150, 1050), new("Mid", -450, 250),
            new("Donut", -800, 650), new("Cave", 950, 150), new("B Site", 850, 1150),
        ],
        ["de_anubis"] =
        [
            new("A Main", 1250, 450), new("A Site", 1150, 1450), new("Mid", -150, 350),
            new("Connector", -650, 950), new("B Main", -1050, 450), new("B Site", -950, 1650),
        ],
        ["de_overpass"] =
        [
            new("A Long", -3100, 250), new("Bathrooms", -2450, -150), new("A Site", -2250, 750),
            new("Connector", -1950, -950), new("Monster", -850, -150), new("B Site", -950, 450),
        ],
        ["de_vertigo"] =
        [
            new("A Ramp", -650, -850), new("A Site", -1250, -1250), new("Mid", -1150, -250),
            new("B Stairs", -2150, -150), new("B Site", -2050, 650),
        ],
    };

    private sealed class ZoneBucket
    {
        public string Callout = "";
        public string DistBucket = "";
        public int Kills;
        public int Deaths;
        public int DistSum;
        public int DistCount;
        public Dictionary<string, int> LeakCounts = new(StringComparer.Ordinal);
    }

    public static string? Build(IReadOnlyList<PlayerMatchStats> matches, string map, string team)
    {
        if (matches == null || matches.Count == 0 || string.IsNullOrWhiteSpace(map) || string.IsNullOrWhiteSpace(team))
            return null;

        var normMap = map.Trim().ToLowerInvariant();
        var normTeam = team.Trim().ToUpperInvariant();
        int targetSide = normTeam switch
        {
            "CT" => 3,
            "T" => 2,
            _ => 0,
        };
        if (targetSide == 0) return null;

        var distBuckets = new Dictionary<string, ZoneBucket>(StringComparer.Ordinal);
        var zoneBuckets = new Dictionary<string, ZoneBucket>(StringComparer.Ordinal);
        var sideLeaks = new Dictionary<string, int>(StringComparer.Ordinal);
        int totalSideDeaths = 0;

        foreach (var m in matches)
        {
            if (m == null || m.HeatPoints == null || m.HeatPoints.Count == 0) continue;
            if (!string.Equals(m.Map?.Trim(), normMap, StringComparison.OrdinalIgnoreCase)) continue;

            foreach (var p in m.HeatPoints)
            {
                if (p == null || p.Side != targetSide || p.Kind is not ("k" or "d")) continue;

                var callout = ResolveCallout(normMap, p.X, p.Y) ?? "";
                var distBucket = p.DistM is > 0
                    ? (p.DistM.Value < 12 ? "close" : p.DistM.Value < 24 ? "mid" : "long")
                    : "";

                var distKey = $"{callout}|{distBucket}";
                if (!distBuckets.TryGetValue(distKey, out var db))
                {
                    db = new ZoneBucket { Callout = callout, DistBucket = distBucket };
                    distBuckets[distKey] = db;
                }

                if (!zoneBuckets.TryGetValue(callout, out var zb))
                {
                    zb = new ZoneBucket { Callout = callout };
                    zoneBuckets[callout] = zb;
                }

                if (p.Kind == "k")
                {
                    db.Kills++;
                    zb.Kills++;
                }
                else
                {
                    totalSideDeaths++;
                    db.Deaths++;
                    zb.Deaths++;
                    if (p.DistM is > 0)
                    {
                        db.DistSum += p.DistM.Value;
                        db.DistCount++;
                        zb.DistSum += p.DistM.Value;
                        zb.DistCount++;
                    }

                    var leak = ClassifyLeak(p.Reason);
                    if (leak != null)
                    {
                        db.LeakCounts[leak] = db.LeakCounts.TryGetValue(leak, out var dc) ? dc + 1 : 1;
                        zb.LeakCounts[leak] = zb.LeakCounts.TryGetValue(leak, out var zc) ? zc + 1 : 1;
                        sideLeaks[leak] = sideLeaks.TryGetValue(leak, out var sc) ? sc + 1 : 1;
                    }
                }
            }
        }

        if (totalSideDeaths < MinIncidents)
            return null;

        var mapPretty = DemoAnalyzer.PrettyMapName(normMap);

        // Prefer losing (callout, distance) sightlines first, then callout-wide losing zones
        var worst = SelectWorstBucket(distBuckets.Values) ?? SelectWorstBucket(zoneBuckets.Values);
        if (worst != null)
        {
            var zoneLabel = worst.Callout.Length > 0 ? worst.Callout : "Duels";
            var distLabel = FormatDistLabel(worst);
            var distPart = distLabel.Length > 0 ? $" {distLabel}" : "";
            var topLeak = worst.LeakCounts
                .Where(kv => kv.Value >= 2)
                .OrderByDescending(kv => kv.Value)
                .Select(kv => kv.Key)
                .FirstOrDefault();
            var action = topLeak != null
                ? LeakAction(topLeak)
                : SightlineAction(worst.DistBucket, worst.Callout);
            return $"{mapPretty} {normTeam} · {zoneLabel}{distPart} ({worst.Kills}K/{worst.Deaths}D): {action}";
        }

        // Fall back to side-scoped discipline leaks when deaths are spread across zones
        var worstLeak = sideLeaks
            .Where(kv => kv.Value >= MinIncidents)
            .OrderByDescending(kv => kv.Value)
            .FirstOrDefault();
        if (worstLeak.Value >= MinIncidents)
        {
            var label = LeakLabel(worstLeak.Key);
            return $"{mapPretty} {normTeam} · {label} ({worstLeak.Value}D): {LeakAction(worstLeak.Key)}";
        }

        return null;
    }

    private static ZoneBucket? SelectWorstBucket(IEnumerable<ZoneBucket> buckets)
    {
        ZoneBucket? best = null;
        double bestScore = double.NegativeInfinity;
        foreach (var b in buckets)
        {
            if (b.Deaths < MinIncidents || b.Deaths <= b.Kills) continue;
            double score = (b.Deaths - b.Kills) * 2.0 + b.Deaths * 0.6;
            if (score > bestScore || (score == bestScore && best != null && b.Deaths > best.Deaths))
            {
                best = b;
                bestScore = score;
            }
        }
        return best;
    }

    private static string? ResolveCallout(string normMap, int x, int y)
    {
        if (!MapCallouts.TryGetValue(normMap, out var anchors)) return null;
        string? best = null;
        double bestDistSq = double.PositiveInfinity;
        foreach (var a in anchors)
        {
            double dx = x - a.X;
            double dy = y - a.Y;
            double dSq = dx * dx + dy * dy;
            if (dSq < bestDistSq)
            {
                bestDistSq = dSq;
                best = a.Label;
            }
        }
        return best;
    }

    private static string FormatDistLabel(ZoneBucket b)
    {
        if (b.DistBucket.Length == 0) return "";
        if (b.DistBucket == "close") return "<12m";
        if (b.DistBucket == "mid") return "12-24m";
        int avg = b.DistCount > 0 ? (int)Math.Round(b.DistSum / (double)b.DistCount) : 24;
        return avg >= 30 ? ">30m" : ">24m";
    }

    private static string? ClassifyLeak(string? reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return null;
        if (reason.Contains("mid-reload", StringComparison.OrdinalIgnoreCase)) return "reload";
        if (reason.Contains("Caught holding", StringComparison.OrdinalIgnoreCase)) return "caught";
        if (reason.Contains("self-blinded", StringComparison.OrdinalIgnoreCase) || reason.Contains("your own flash", StringComparison.OrdinalIgnoreCase)) return "self_blind";
        if (reason.Contains("re-peek", StringComparison.OrdinalIgnoreCase) ||
            reason.Contains("Swung immediately after getting a kill", StringComparison.OrdinalIgnoreCase)) return "repeek";
        if (reason.Contains("unused nades", StringComparison.OrdinalIgnoreCase) || reason.Contains("unused grenades", StringComparison.OrdinalIgnoreCase)) return "unused_util";
        if (reason.Contains("Isolated (", StringComparison.OrdinalIgnoreCase)) return "isolated";
        if (reason.Contains("Man-up throw", StringComparison.OrdinalIgnoreCase) || reason.Contains("Died a player up", StringComparison.OrdinalIgnoreCase)) return "man_up";
        if (reason.Contains("Post-plant T death", StringComparison.OrdinalIgnoreCase) || reason.Contains("after the plant", StringComparison.OrdinalIgnoreCase)) return "post_plant";
        return null;
    }

    private static string LeakLabel(string leak) => leak switch
    {
        "reload" => "Died reloading",
        "caught" => "Caught without a gun",
        "self_blind" => "Self-blinded",
        "repeek" => "Re-peeking",
        "unused_util" => "Unused grenades",
        "isolated" => "Dying alone",
        "man_up" => "Dying a player up",
        "post_plant" => "Deaths after the plant",
        _ => "Mistake",
    };

    private static string LeakAction(string leak) => leak switch
    {
        "reload" => "reload behind cover",
        "caught" => "check the angle before switching",
        "self_blind" => "throw flashes further",
        "repeek" => "move after your first kill",
        "unused_util" => "throw a grenade before peeking",
        "isolated" => "play closer to a teammate",
        "man_up" => "hold crossfires when a player up",
        "post_plant" => "play for time after the plant",
        _ => "slow down and use grenades",
    };

    private static string SightlineAction(string distBucket, string callout)
    {
        if (distBucket == "long")
            return string.Equals(callout, "Window", StringComparison.OrdinalIgnoreCase)
                ? "smoke first or jiggle"
                : "smoke first or play off-angle";
        if (distBucket == "close")
            return "pop-flash before swinging";
        return "jiggle for info or trade";
    }
}
