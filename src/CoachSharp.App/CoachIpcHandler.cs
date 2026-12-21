using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoachSharp.Core.Config;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Suite;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

/// <summary>
/// Handles IPC requests from the CoachSharp companion WebView2 UI.
/// Reads directly from ClipSharp's shared SQLite ledger (<c>matches.db</c>) and demo archive.
/// </summary>
internal sealed class CoachIpcHandler
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowW(string? cls, string? title);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);

    private readonly MatchLedgerStore _ledger;
    private readonly CoachAppSettings _settings;
    private readonly Cs2GsiListener _gsi;
    private readonly Action<GsiRoundFeedback> _showOverlay;
    private readonly Action<GsiBuyPhaseAdvice>? _showBuyOverlay;
    private readonly Action<GsiPostDeathSummary>? _showDeathOverlay;
    private readonly Action _hideOverlay;
    private readonly Action? _hideFreezetimeTip;
    private readonly Action? _onFreezetimeTipToggled;
    private readonly Action? _invalidateTipCache;
    private readonly Action<string> _setOverlayCorner;
    private readonly Action _reapplyGsi;
    private readonly Action<int, int>? _onScanProgress;
    private readonly Func<List<CoachLiveRoundDto>>? _getLiveRounds;
    private readonly Func<(string Status, string Text)>? _getHotkeyState;
    private readonly Func<OverlayDisplaySnapshot>? _getDisplayInfo;
    private readonly LocalDemoWatcherService _watcher;
    private int _scanBusy;

    internal CoachIpcHandler(
        MatchLedgerStore ledger,
        CoachAppSettings settings,
        Cs2GsiListener gsi,
        LocalDemoWatcherService watcher,
        Action<GsiRoundFeedback> showOverlay,
        Action hideOverlay,
        Action<string> setOverlayCorner,
        Action reapplyGsi,
        Action<int, int>? onScanProgress = null,
        Func<List<CoachLiveRoundDto>>? getLiveRounds = null,
        Func<(string Status, string Text)>? getHotkeyState = null,
        Action? hideFreezetimeTip = null,
        Action? invalidateTipCache = null,
        Action<GsiBuyPhaseAdvice>? showBuyOverlay = null,
        Action<GsiPostDeathSummary>? showDeathOverlay = null,
        Func<OverlayDisplaySnapshot>? getDisplayInfo = null,
        Action? onFreezetimeTipToggled = null)
    {
        _ledger = ledger;
        _settings = settings;
        _gsi = gsi;
        _watcher = watcher;
        _showOverlay = showOverlay;
        _showBuyOverlay = showBuyOverlay;
        _showDeathOverlay = showDeathOverlay;
        _hideOverlay = hideOverlay;
        _setOverlayCorner = setOverlayCorner;
        _reapplyGsi = reapplyGsi;
        _onScanProgress = onScanProgress;
        _getLiveRounds = getLiveRounds;
        _getHotkeyState = getHotkeyState;
        _hideFreezetimeTip = hideFreezetimeTip;
        _onFreezetimeTipToggled = onFreezetimeTipToggled;
        _invalidateTipCache = invalidateTipCache;
        _getDisplayInfo = getDisplayInfo;
    }

    internal async Task<JsonNode?> HandleAsync(string method, JsonElement args)
    {
        switch (method)
        {
            case "coach.overview":
                return GetOverview(args);

            case "coach.match":
                return GetMatchDetail(args);

            case "coach.live.history":
                return JsonSerializer.SerializeToNode(_getLiveRounds?.Invoke() ?? [], CoachJsonContext.Default.ListCoachLiveRoundDto);

            case "coach.overlay.state":
                return BuildOverlayState();

            case "coach.overlay.toggle":
                if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("enabled", out var enEl))
                    _settings.OverlayEnabled = enEl.GetBoolean();
                else
                    _settings.OverlayEnabled = !_settings.OverlayEnabled;
                CoachPaths.SaveSettings(_settings);
                if (!_settings.OverlayEnabled) _hideOverlay();
                return BuildOverlayState();

            case "coach.overlay.corner":
                if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("corner", out var cEl))
                {
                    var corner = cEl.GetString() ?? "right-top";
                    if (corner is "right-top" or "right-mid" or "left-top")
                    {
                        _settings.OverlayCorner = corner;
                        CoachPaths.SaveSettings(_settings);
                        _setOverlayCorner(corner);
                    }
                }
                return BuildOverlayState();

            case "coach.overlay.test":
                _showOverlay(new GsiRoundFeedback(
                    Round: 11,
                    MapName: "de_mirage",
                    Team: "CT",
                    Won: false,
                    Kills: 0,
                    Headshots: 0,
                    Damage: 42,
                    Died: true,
                    Severity: "err",
                    Headline: "2 unused nades ($500): Flash, Smoke",
                    Issues:
                    [
                        "2 unused nades ($500): Flash, Smoke",
                        "Died mid-reload (18 bullets left)",
                        "No defuse kit on buy round",
                    ],
                    Tip: "Spend early delay util and reload only behind hard cover."));
                return new JsonObject { ["ok"] = true };

            case "coach.overlay.test_buy":
                _showBuyOverlay?.Invoke(new GsiBuyPhaseAdvice(
                    Round: 5,
                    MapName: "de_mirage",
                    Team: "CT",
                    IsPistolRound: false,
                    StartWealth: 4300,
                    CurrentMoney: 1200,
                    EquipValue: 3100,
                    TargetSpend: 4300,
                    ReserveFloor: 0,
                    LossStreak: 1,
                    NextLossBonus: 1900,
                    BuyCall: "FULL BUY",
                    Severity: "warn",
                    ActionHeadline: "Buy Defuse Kit ($400) + Flash ($200)",
                    Checklist:
                    [
                        "Armor: Kevlar+Helm",
                        "Kit: Missing ($400)",
                        "Util: 1 nade",
                        "Next loss: +$1,900",
                    ],
                    HistoricalTip: _settings.FreezetimeTipEnabled
                        ? "Mirage CT · Mid >30m (1K/5D): smoke first or play off-angle"
                        : null));
                return new JsonObject { ["ok"] = true };

            case "coach.overlay.test_death":
                _showDeathOverlay?.Invoke(new GsiPostDeathSummary(
                    Round: 8,
                    MapName: "de_inferno",
                    Team: "CT",
                    Kills: 1,
                    Damage: 84,
                    Money: 1850,
                    LossStreak: 2,
                    NextLossBonus: 2400,
                    ProjectedNextCash: 4250,
                    NextBuyForecast: "Full Buy next",
                    Severity: "warn",
                    Headline: "Left 1 nade unused (Smoke)",
                    Issues:
                    [
                        "Left 1 nade unused (Smoke)",
                        "Died without kit ($400) on CT gun round",
                    ],
                    Tip: "Throw early info/delay util before taking dry duels."));
                return new JsonObject { ["ok"] = true };

            case "coach.overlay.hide":
                _hideOverlay();
                return new JsonObject { ["ok"] = true };

            case "coach.freezetime_tip.toggle":
                if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("enabled", out var ftEl))
                    _settings.FreezetimeTipEnabled = ftEl.GetBoolean();
                else
                    _settings.FreezetimeTipEnabled = !_settings.FreezetimeTipEnabled;
                CoachPaths.SaveSettings(_settings);
                if (_onFreezetimeTipToggled != null)
                    _onFreezetimeTipToggled();
                else if (!_settings.FreezetimeTipEnabled)
                    _hideFreezetimeTip?.Invoke();
                return BuildOverlayState();

            case "coach.gsi.toggle":
                if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("enabled", out var gEl))
                    _settings.GsiEnabled = gEl.GetBoolean();
                else
                    _settings.GsiEnabled = !_settings.GsiEnabled;
                CoachPaths.SaveSettings(_settings);
                _reapplyGsi();
                return BuildOverlayState();

            case "coach.archive.scan":
                return await ScanSharedArchiveAsync().ConfigureAwait(false);

            case "coach.autoimport.toggle":
                if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("enabled", out var aiEl))
                    _settings.AutoImportEnabled = aiEl.GetBoolean();
                else
                    _settings.AutoImportEnabled = !_settings.AutoImportEnabled;
                CoachPaths.SaveSettings(_settings);
                _watcher.TriggerNow();
                return BuildOverlayState();

            case "coach.clipper.open":
                return OpenInClipperOrGitHub(args);

            case "coach.death_clip":
                return SendDeathClipToClipper(args);

            case "coach.mouse.config":
                return ReadCs2MouseConfig(args);

            case "open_url":
            {
                var url = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("url", out var uEl) ? uEl.GetString() : null;
                if (!string.IsNullOrWhiteSpace(url) &&
                    (url.StartsWith("https://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("http://", StringComparison.OrdinalIgnoreCase)))
                {
                    Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true });
                }
                return new JsonObject { ["ok"] = true };
            }

            default:
                return new JsonObject { ["ok"] = true };
        }
    }

    private JsonNode? BuildOverlayState()
    {
        var csgoDir = FindLiveCsgoDir();
        bool cfgInstalled = !string.IsNullOrEmpty(csgoDir) &&
                            File.Exists(Cs2GsiListener.GetConfigPath(csgoDir, Cs2GsiListener.CoachConfigFileName));
        var st = _gsi.GetStatus(cfgInstalled);
        var imp = _watcher.GetStatus();
        var (hkStatus, hkText) = _getHotkeyState?.Invoke() ?? ("disabled", _settings.OverlayHotkey ?? "");
        CoachDisplayInfoDto? displayDto = null;
        if (_getDisplayInfo != null)
        {
            var snap = _getDisplayInfo();
            displayDto = new CoachDisplayInfoDto(
                MonitorWidth: snap.MonitorWidth,
                MonitorHeight: snap.MonitorHeight,
                DpiScale: snap.DpiScale,
                DpiPct: snap.DpiPct,
                Cs2Detected: snap.Cs2Detected,
                ViewportWidth: snap.ViewportWidth,
                ViewportHeight: snap.ViewportHeight,
                AspectLabel: snap.AspectLabel,
                ResolvedZone: snap.ResolvedZone,
                EffectiveScale: snap.EffectiveScale,
                ShiftedForSafety: snap.ShiftedForSafety,
                Cs2VideoRes: snap.Cs2VideoRes);
        }
        var dto = new CoachOverlayStateDto(
            OverlayEnabled: _settings.OverlayEnabled,
            OverlayCorner: _settings.OverlayCorner,
            GsiEnabled: _settings.GsiEnabled,
            GsiRunning: st.Running,
            GsiPort: st.Port,
            GsiConfigInstalled: st.ConfigInstalled,
            GsiMap: st.CurrentMap,
            GsiRoundPhase: st.RoundPhase,
            GsiError: st.Error,
            ClipperDetected: imp.ClipperDetected,
            ClipperReason: imp.ClipperReason,
            AutoImportActive: imp.Active,
            AutoImportEnabled: _settings.AutoImportEnabled,
            AutoImportCount: imp.ImportedCount,
            BackupCount: imp.BackedUpCount,
            BackupDir: imp.BackupDir,
            HotkeyStatus: hkStatus,
            HotkeyText: hkText,
            FreezetimeTipEnabled: _settings.FreezetimeTipEnabled,
            DisplayInfo: displayDto);
        return JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachOverlayStateDto);
    }

    private JsonObject GetOverview(JsonElement args)
    {
        var steamPath = SteamEnvironment.FindSteamPath();
        var localAccounts = SteamEnvironment.DetectSteamAccounts(steamPath);
        var localSids = localAccounts.Select(a => a.SteamId64).ToHashSet();
        var coachedPlayers = _ledger.ListCoachedPlayers();

        ulong targetSid = 0;
        if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("steamid64", out var sEl) &&
            ulong.TryParse(sEl.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSid) && parsedSid > 0)
        {
            targetSid = parsedSid;
        }
        else
        {
            targetSid = coachedPlayers.FirstOrDefault(p => localSids.Contains(p.SteamId64)).SteamId64;
            if (targetSid == 0 && localAccounts.Count > 0) targetSid = localAccounts[0].SteamId64;
            if (targetSid == 0 && coachedPlayers.Count > 0) targetSid = coachedPlayers[0].SteamId64;
        }

        string? mapFilter = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("map", out var mEl) ? mEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(mapFilter) || mapFilter == "__all__") mapFilter = null;
        int limit = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("limit", out var lEl) && lEl.TryGetInt32(out var lVal)
            ? Math.Clamp(lVal, 1, MatchLedgerStore.MaxCoachMatches)
            : 25;
        long? fromUnix = ReadUnix(args, "from");
        long? toUnix = ReadUnix(args, "to");
        if (fromUnix > toUnix) (fromUnix, toUnix) = (toUnix, fromUnix);

        var allForPlayer = targetSid > 0
            ? _ledger.ListPlayerMatchStats(targetSid, mapFilter: null, limit: MatchLedgerStore.MaxCoachMatches, fromUnix, toUnix)
            : [];
        var filtered = mapFilter != null
            ? allForPlayer.Where(m => string.Equals(m.Map, mapFilter, StringComparison.OrdinalIgnoreCase)).Take(limit).ToList()
            : allForPlayer.Take(limit).ToList();
        long? firstTs = filtered.Count > 0 ? filtered.Min(m => m.PlayedAtUtc) : null;
        long? lastTs = filtered.Count > 0 ? filtered.Max(m => m.PlayedAtUtc) : null;

        var report = CoachingEngine.BuildReport(filtered);
        var matchRoles = new Dictionary<string, MatchRoleBadge>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in filtered)
        {
            if (!string.IsNullOrEmpty(row.MatchId))
                matchRoles[row.MatchId] = MatchRoleClassifier.Classify(row);
        }
        var latestSession = MatchRoleClassifier.BuildSessionRollups(filtered).FirstOrDefault();
        var utilityBeltAudit = MatchRoleClassifier.BuildUtilityBeltAudit(filtered);

        var playersArr = new JsonArray();
        foreach (var p in coachedPlayers.OrderByDescending(x => localSids.Contains(x.SteamId64)).ThenByDescending(x => x.Matches))
        {
            playersArr.Add((JsonNode)new JsonObject
            {
                ["steamid64"] = p.SteamId64.ToString(CultureInfo.InvariantCulture),
                ["name"] = string.IsNullOrWhiteSpace(p.Name) ? p.SteamId64.ToString(CultureInfo.InvariantCulture) : p.Name,
                ["matches"] = p.Matches,
                ["is_local"] = localSids.Contains(p.SteamId64),
            });
        }

        var mapsArr = new JsonArray();
        foreach (var g in allForPlayer.GroupBy(m => m.Map, StringComparer.OrdinalIgnoreCase).OrderByDescending(g => g.Count()))
        {
            var code = g.First().Map;
            mapsArr.Add((JsonNode)new JsonObject
            {
                ["map"] = code,
                ["label"] = DemoAnalyzer.PrettyMapName(code),
                ["matches"] = g.Count(),
            });
        }

        return new JsonObject
        {
            ["steamid64"] = targetSid > 0 ? targetSid.ToString(CultureInfo.InvariantCulture) : "",
            ["map_filter"] = mapFilter ?? "__all__",
            ["limit"] = limit,
            ["from"] = fromUnix,
            ["to"] = toUnix,
            ["range_total"] = mapFilter != null
                ? allForPlayer.Count(m => string.Equals(m.Map, mapFilter, StringComparison.OrdinalIgnoreCase))
                : allForPlayer.Count,
            ["first_played_at"] = firstTs,
            ["last_played_at"] = lastTs,
            ["players"] = playersArr,
            ["available_maps"] = mapsArr,
            ["clipper_exe_found"] = ClipperPresenceDetector.FindExecutablePath() != null,
            ["clipper_github_url"] = ClipperGitHubUrl,
            ["match_roles"] = JsonSerializer.SerializeToNode(matchRoles, CoreJsonContext.Default.DictionaryStringMatchRoleBadge),
            ["latest_session"] = latestSession != null ? JsonSerializer.SerializeToNode(latestSession, CoreJsonContext.Default.MatchSessionRollup) : null,
            ["utility_belt_audit"] = JsonSerializer.SerializeToNode(utilityBeltAudit, CoreJsonContext.Default.UtilityBeltAudit),
            ["report"] = JsonSerializer.SerializeToNode(report, CoreJsonContext.Default.CoachReport),
        };
    }

    private JsonObject? GetMatchDetail(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object) return null;
        var matchId = args.TryGetProperty("match_id", out var mEl) ? mEl.GetString() : null;
        if (string.IsNullOrWhiteSpace(matchId)) return null;

        ulong targetSid = 0;
        if (args.TryGetProperty("steamid64", out var sEl) &&
            ulong.TryParse(sEl.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsedSid) && parsedSid > 0)
        {
            targetSid = parsedSid;
        }
        if (targetSid == 0)
        {
            var players = _ledger.ListCoachedPlayers();
            if (players.Count > 0) targetSid = players[0].SteamId64;
        }
        if (targetSid == 0) return null;

        var rows = _ledger.ListPlayerMatchStats(targetSid, mapFilter: null, limit: MatchLedgerStore.MaxCoachMatches);
        var row = rows.FirstOrDefault(r => string.Equals(r.MatchId, matchId, StringComparison.OrdinalIgnoreCase));
        if (row == null) return null;

        var report = CoachingEngine.BuildReport([row]);
        var baselineRows = rows.Where(r => !string.Equals(r.MatchId, row.MatchId, StringComparison.OrdinalIgnoreCase)).Take(25).ToList();
        var baselineReport = baselineRows.Count > 0 ? CoachingEngine.BuildReport(baselineRows) : null;
        var role = MatchRoleClassifier.Classify(row, report);
        var deltas = MatchRoleClassifier.BuildBaselineDeltas(report, baselineReport);
        var halfSplit = MatchRoleClassifier.BuildHalfSplit(row);
        var belt = MatchRoleClassifier.BuildUtilityBeltAudit([row]);
        return new JsonObject
        {
            ["match_id"] = row.MatchId,
            ["map"] = row.Map,
            ["map_display"] = DemoAnalyzer.PrettyMapName(row.Map),
            ["played_at_utc"] = row.PlayedAtUtc,
            ["won"] = row.WonMatch,
            ["kills"] = row.Kills,
            ["deaths"] = row.Deaths,
            ["assists"] = row.Assists,
            ["rounds_played"] = row.RoundsPlayed,
            ["rounds_won"] = row.RoundsWon,
            ["clipper_exe_found"] = ClipperPresenceDetector.FindExecutablePath() != null,
            ["clipper_github_url"] = ClipperGitHubUrl,
            ["demo_found"] = FindDemoPathForMatch(row.MatchId) != null,
            ["role"] = JsonSerializer.SerializeToNode(role, CoreJsonContext.Default.MatchRoleBadge),
            ["baseline_deltas"] = JsonSerializer.SerializeToNode(deltas, CoreJsonContext.Default.ListMatchMetricDelta),
            ["half_split"] = JsonSerializer.SerializeToNode(halfSplit, CoreJsonContext.Default.MatchHalfSplit),
            ["utility_belt"] = JsonSerializer.SerializeToNode(belt, CoreJsonContext.Default.UtilityBeltAudit),
            ["report"] = JsonSerializer.SerializeToNode(report, CoreJsonContext.Default.CoachReport),
        };
    }

    private const string ClipperGitHubUrl = "https://github.com/irinikoni/ClipSharp";

    private JsonObject OpenInClipperOrGitHub(JsonElement args)
    {
        var rawMatchId = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("match_id", out var mEl) ? mEl.GetString() : null;
        var matchId = SuiteActionValidator.IsSafeMatchId(rawMatchId) ? rawMatchId!.Trim() : null;
        var mode = args.ValueKind == JsonValueKind.Object && args.TryGetProperty("mode", out var mdEl) ? mdEl.GetString() : "auto";

        if (!string.Equals(mode, "github", StringComparison.OrdinalIgnoreCase))
        {
            var exe = ClipperPresenceDetector.FindExecutablePath();
            if (!string.IsNullOrEmpty(exe))
            {
                var demoPath = FindDemoPathForMatch(matchId);
                var safeDemoPath = SuiteActionValidator.IsSafeDemoPath(demoPath) ? demoPath : null;

                if (SuiteBridge.IsPeerRunning())
                {
                    if (matchId == null && safeDemoPath == null)
                    {
                        FocusWindowByClass("ClipSharpMainWindow");
                        return new JsonObject
                        {
                            ["ok"] = true,
                            ["action"] = "focused",
                            ["demo_found"] = false,
                        };
                    }

                    var dto = new SuiteActionDto(
                        Action: SuiteProtocol.OpenMatchAction,
                        MatchId: matchId,
                        DemoPath: safeDemoPath,
                        CreatedAtUtc: DateTimeOffset.UtcNow.ToUnixTimeSeconds());
                    if (SuiteBridge.WritePendingAction(dto))
                    {
                        SuiteBridge.SignalActionReady(SuiteProtocol.ClipActionReadyEventName);
                        FocusWindowByClass("ClipSharpMainWindow");
                        return new JsonObject
                        {
                            ["ok"] = true,
                            ["action"] = "focused",
                            ["demo_found"] = safeDemoPath != null,
                        };
                    }
                }

                var psi = new ProcessStartInfo
                {
                    FileName = exe,
                    WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
                    UseShellExecute = true,
                };
                if (matchId != null)
                    psi.Arguments = $"--open-match \"{matchId}\"";
                else if (safeDemoPath != null)
                    psi.Arguments = $"\"{safeDemoPath}\"";
                Process.Start(psi);
                return new JsonObject
                {
                    ["ok"] = true,
                    ["action"] = "launched",
                    ["demo_found"] = safeDemoPath != null,
                };
            }
        }

        Process.Start(new ProcessStartInfo { FileName = ClipperGitHubUrl, UseShellExecute = true });
        return new JsonObject
        {
            ["ok"] = true,
            ["action"] = "github",
            ["url"] = ClipperGitHubUrl,
        };
    }

    private JsonObject SendDeathClipToClipper(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object)
            return new JsonObject { ["ok"] = false, ["error"] = "Invalid death clip parameters." };

        var matchId = args.TryGetProperty("match_id", out var mEl) ? mEl.GetString() : null;
        var steamId = args.TryGetProperty("steamid64", out var sEl) ? sEl.GetString() : null;
        int round = args.TryGetProperty("round", out var rEl) && rEl.TryGetInt32(out var rVal) ? rVal : -1;
        int tick = args.TryGetProperty("tick", out var tEl) && tEl.TryGetInt32(out var tVal) ? tVal : -1;

        if (!SuiteActionValidator.IsSafeMatchId(matchId) ||
            !SuiteActionValidator.IsValidSteamId64(steamId) ||
            round < 0 || tick < 0)
        {
            return new JsonObject { ["ok"] = false, ["error"] = "Invalid death clip parameters." };
        }

        var exe = ClipperPresenceDetector.FindExecutablePath();
        if (string.IsNullOrEmpty(exe))
        {
            Process.Start(new ProcessStartInfo { FileName = ClipperGitHubUrl, UseShellExecute = true });
            return new JsonObject
            {
                ["ok"] = true,
                ["action"] = "github",
                ["url"] = ClipperGitHubUrl,
            };
        }

        var demoPath = FindDemoPathForMatch(matchId);
        var safeDemoPath = SuiteActionValidator.IsSafeDemoPath(demoPath) ? demoPath : null;
        var dto = new SuiteActionDto(
            Action: SuiteProtocol.RenderDeathClipAction,
            MatchId: matchId,
            SteamId64: steamId,
            DemoPath: safeDemoPath,
            Round: round,
            Tick: tick,
            CreatedAtUtc: DateTimeOffset.UtcNow.ToUnixTimeSeconds());

        if (SuiteBridge.IsPeerRunning() && SuiteBridge.WritePendingAction(dto))
        {
            SuiteBridge.SignalActionReady(SuiteProtocol.ClipActionReadyEventName);
            FocusWindowByClass("ClipSharpMainWindow");
            return new JsonObject
            {
                ["ok"] = true,
                ["action"] = "queued",
                ["demo_found"] = safeDemoPath != null,
            };
        }

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            WorkingDirectory = Path.GetDirectoryName(exe) ?? "",
            Arguments = $"--render-death --match \"{matchId}\" --steamid {steamId} --round {round} --tick {tick}",
            UseShellExecute = true,
        };
        Process.Start(psi);
        return new JsonObject
        {
            ["ok"] = true,
            ["action"] = "launched",
            ["demo_found"] = safeDemoPath != null,
        };
    }

    private static void FocusWindowByClass(string className)
    {
        try
        {
            var hwnd = FindWindowW(className, null);
            if (hwnd != IntPtr.Zero)
            {
                ShowWindow(hwnd, 9); // SW_RESTORE
                SetForegroundWindow(hwnd);
            }
        }
        catch { }
    }

    private string? FindDemoPathForMatch(string? matchId)
    {
        if (string.IsNullOrWhiteSpace(matchId)) return null;
        var clipperSettings = LoadSharedClipperSettings();
        var csgoDir = FindLiveCsgoDir();
        var dirs = new List<string>();
        if (!string.IsNullOrWhiteSpace(clipperSettings?.ArchiveRoot))
        {
            var archDemos = Path.Combine(clipperSettings.ArchiveRoot, "demos");
            if (Directory.Exists(archDemos)) dirs.Add(archDemos);
            else if (Directory.Exists(clipperSettings.ArchiveRoot)) dirs.Add(clipperSettings.ArchiveRoot);
        }
        else if (!string.IsNullOrEmpty(csgoDir))
        {
            var volRoot = Path.GetPathRoot(Path.GetFullPath(csgoDir));
            if (!string.IsNullOrEmpty(volRoot))
            {
                var defArchDemos = Path.Combine(volRoot, "ClipSharp_Archive", "demos");
                if (Directory.Exists(defArchDemos)) dirs.Add(defArchDemos);
            }
        }
        var backupDir = CoachPaths.GetBackupDemosDir(_settings);
        if (Directory.Exists(backupDir)) dirs.Add(backupDir);
        if (!string.IsNullOrEmpty(csgoDir))
        {
            var replays = Path.Combine(csgoDir, "replays");
            if (Directory.Exists(replays)) dirs.Add(replays);
        }

        foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var f in Directory.EnumerateFiles(dir, "*.dem", SearchOption.AllDirectories))
                {
                    var stem = Path.GetFileNameWithoutExtension(f);
                    if (string.Equals(stem, matchId, StringComparison.OrdinalIgnoreCase) ||
                        stem.Contains(matchId, StringComparison.OrdinalIgnoreCase))
                    {
                        return f;
                    }
                }
            }
            catch { }
        }
        return null;
    }

    private async Task<JsonNode?> ScanSharedArchiveAsync()
    {
        if (Interlocked.CompareExchange(ref _scanBusy, 1, 0) != 0)
            return JsonSerializer.SerializeToNode(new CoachScanResultDto(false, 0, 0, 0, "", "Scan already running."), CoachJsonContext.Default.CoachScanResultDto);

        try
        {
            var clipperSettings = LoadSharedClipperSettings();
            var csgoDir = FindLiveCsgoDir();
            var demoDirs = new List<string>();
            if (!string.IsNullOrWhiteSpace(clipperSettings?.ArchiveRoot))
            {
                var archDemos = Path.Combine(clipperSettings.ArchiveRoot, "demos");
                if (Directory.Exists(archDemos)) demoDirs.Add(archDemos);
                else if (Directory.Exists(clipperSettings.ArchiveRoot)) demoDirs.Add(clipperSettings.ArchiveRoot);
            }
            else if (!string.IsNullOrEmpty(csgoDir))
            {
                var volRoot = Path.GetPathRoot(Path.GetFullPath(csgoDir));
                if (!string.IsNullOrEmpty(volRoot))
                {
                    var defArchDemos = Path.Combine(volRoot, "ClipSharp_Archive", "demos");
                    if (Directory.Exists(defArchDemos)) demoDirs.Add(defArchDemos);
                }
            }
            var backupDir = CoachPaths.GetBackupDemosDir(_settings);
            if (Directory.Exists(backupDir)) demoDirs.Add(backupDir);
            if (!string.IsNullOrEmpty(csgoDir))
            {
                var replays = Path.Combine(csgoDir, "replays");
                if (Directory.Exists(replays)) demoDirs.Add(replays);
            }

            var files = demoDirs
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .SelectMany(d => Directory.EnumerateFiles(d, "*.dem", SearchOption.AllDirectories))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var analyzer = new DemoAnalyzer();
            int scanned = 0, skipped = 0, failed = 0, done = 0;
            _onScanProgress?.Invoke(0, files.Count);
            foreach (var file in files)
            {
                try
                {
                    var match = await analyzer.ParseAsync(file).ConfigureAwait(false);
                    if (match.PlayerStats is { Count: > 0 })
                    {
                        _ledger.UpsertPlayerMatchStats(match.PlayerStats);
                        _invalidateTipCache?.Invoke();
                        scanned++;
                    }
                    else skipped++;
                }
                catch { failed++; }
                done++;
                _onScanProgress?.Invoke(done, files.Count);
            }

            var label = demoDirs.Count > 0 ? demoDirs[0] : "no archive folder configured";
            var msg = $"Scanned {scanned} demo{(scanned == 1 ? "" : "s")}" + (failed > 0 ? $" ({failed} failed)" : "") + ".";
            return JsonSerializer.SerializeToNode(new CoachScanResultDto(true, scanned, skipped, failed, label, msg), CoachJsonContext.Default.CoachScanResultDto);
        }
        finally
        {
            MemoryTrim.Run();
            Interlocked.Exchange(ref _scanBusy, 0);
        }
    }

    internal static AppSettings? LoadSharedClipperSettings()
    {
        try
        {
            var p = CoachPaths.GetSharedClipperSettingsPath();
            if (!File.Exists(p)) return null;
            return JsonSerializer.Deserialize(File.ReadAllText(p), CoreJsonContext.Default.AppSettings);
        }
        catch { return null; }
    }

    internal static string? FindLiveCsgoDir()
    {
        try
        {
            var steamPath = SteamEnvironment.FindSteamPath();
            var cs = LoadSharedClipperSettings();
            return SteamEnvironment.FindCsgoDir(steamPath, cs?.CsgoDirOverride);
        }
        catch { return null; }
    }

    private JsonObject ReadCs2MouseConfig(JsonElement args)
    {
        double sens = 1.0, mYaw = 0.022, mPitch = 0.022;
        bool found = false;
        string source = "default";
        double chSize = 2.5, chGap = -2.0, chThick = 1.0;
        int chR = 56, chG = 189, chB = 248;
        bool chDot = false, chOutline = true;

        try
        {
            var steamPath = SteamEnvironment.FindSteamPath();
            if (!string.IsNullOrWhiteSpace(steamPath))
            {
                var userdata = Path.Combine(steamPath, "userdata");
                if (Directory.Exists(userdata))
                {
                    ulong targetSid = 0;
                    if (args.ValueKind == JsonValueKind.Object && args.TryGetProperty("steamid64", out var sEl))
                        ulong.TryParse(sEl.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out targetSid);

                    var candidates = new List<string>();
                    if (targetSid > 76561197960265728UL)
                    {
                        var acct = (targetSid - 76561197960265728UL).ToString(CultureInfo.InvariantCulture);
                        var direct = Path.Combine(userdata, acct, "730", "local", "cfg", "cs2_user_convars_0_slot0.vcfg");
                        if (File.Exists(direct)) candidates.Add(direct);
                    }
                    foreach (var dir in Directory.EnumerateDirectories(userdata))
                    {
                        var f = Path.Combine(dir, "730", "local", "cfg", "cs2_user_convars_0_slot0.vcfg");
                        if (File.Exists(f) && !candidates.Contains(f, StringComparer.OrdinalIgnoreCase))
                            candidates.Add(f);
                    }

                    var chosen = candidates
                        .OrderByDescending(f => candidates.IndexOf(f) == 0 && targetSid > 0 ? 1 : 0)
                        .ThenByDescending(f => File.GetLastWriteTimeUtc(f))
                        .FirstOrDefault();

                    if (!string.IsNullOrEmpty(chosen))
                    {
                        var text = File.ReadAllText(chosen);
                        if (TryParseVcfgDouble(text, "sensitivity", out var s) && s > 0.01 && s <= 30.0)
                        {
                            sens = s;
                            found = true;
                            source = Path.GetFileName(chosen);
                        }
                        if (TryParseVcfgDouble(text, "m_yaw", out var y) && y > 0.001 && y <= 0.2)
                            mYaw = y;
                        if (TryParseVcfgDouble(text, "m_pitch", out var p) && Math.Abs(p) > 0.001 && Math.Abs(p) <= 0.2)
                            mPitch = p;

                        if (TryParseVcfgDouble(text, "cl_crosshairsize", out var sz)) chSize = Math.Clamp(sz, 0.5, 10.0);
                        if (TryParseVcfgDouble(text, "cl_crosshairgap", out var gp)) chGap = Math.Clamp(gp, -6.0, 10.0);
                        if (TryParseVcfgDouble(text, "cl_crosshairthickness", out var th)) chThick = Math.Clamp(th, 0.5, 4.0);
                        if (TryParseVcfgDouble(text, "cl_crosshaircolor_r", out var rVal)) chR = (int)Math.Clamp(rVal, 0, 255);
                        if (TryParseVcfgDouble(text, "cl_crosshaircolor_g", out var gVal)) chG = (int)Math.Clamp(gVal, 0, 255);
                        if (TryParseVcfgDouble(text, "cl_crosshaircolor_b", out var bVal)) chB = (int)Math.Clamp(bVal, 0, 255);
                        if (TryParseVcfgDouble(text, "cl_crosshairdot", out var dotVal)) chDot = dotVal >= 0.5;
                        if (TryParseVcfgDouble(text, "cl_crosshair_drawoutline", out var outVal)) chOutline = outVal >= 0.5;
                    }
                }
            }
        }
        catch { }

        return new JsonObject
        {
            ["found"] = found,
            ["sensitivity"] = Math.Round(sens, 4),
            ["m_yaw"] = Math.Round(mYaw, 5),
            ["m_pitch"] = Math.Round(mPitch, 5),
            ["source"] = source,
            ["ch_size"] = Math.Round(chSize, 2),
            ["ch_gap"] = Math.Round(chGap, 2),
            ["ch_thick"] = Math.Round(chThick, 2),
            ["ch_r"] = chR,
            ["ch_g"] = chG,
            ["ch_b"] = chB,
            ["ch_dot"] = chDot,
            ["ch_outline"] = chOutline,
        };
    }

    private static bool TryParseVcfgDouble(string text, string key, out double val)
    {
        val = 0;
        var needle = $"\"{key}\"";
        int idx = text.IndexOf(needle, StringComparison.OrdinalIgnoreCase);
        if (idx < 0) return false;
        int q1 = text.IndexOf('"', idx + needle.Length);
        if (q1 < 0) return false;
        int q2 = text.IndexOf('"', q1 + 1);
        if (q2 < 0) return false;
        var raw = text.AsSpan(q1 + 1, q2 - q1 - 1).Trim();
        return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out val);
    }

    private static long? ReadUnix(JsonElement args, string name)
    {
        if (args.ValueKind != JsonValueKind.Object || !args.TryGetProperty(name, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt64(out var v)) return v > 0 ? v : null;
        if (el.ValueKind == JsonValueKind.String && long.TryParse(el.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out v)) return v > 0 ? v : null;
        return null;
    }
}
