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
    private readonly Func<List<CoachLiveRoundDto>>? _getLiveRounds;
    private readonly Func<(string Status, string Text)>? _getHotkeyState;
    private readonly Func<OverlayDisplaySnapshot>? _getDisplayInfo;
    private readonly LocalDemoWatcherService _watcher;
    private readonly Func<string, string?>? _pickFolder;
    private readonly Action? _settingsApplied;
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
        Func<List<CoachLiveRoundDto>>? getLiveRounds = null,
        Func<(string Status, string Text)>? getHotkeyState = null,
        Action? hideFreezetimeTip = null,
        Action? invalidateTipCache = null,
        Action<GsiBuyPhaseAdvice>? showBuyOverlay = null,
        Action<GsiPostDeathSummary>? showDeathOverlay = null,
        Func<OverlayDisplaySnapshot>? getDisplayInfo = null,
        Action? onFreezetimeTipToggled = null,
        Func<string, string?>? pickFolder = null,
        Action? settingsApplied = null)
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
        _pickFolder = pickFolder;
        _settingsApplied = settingsApplied;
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
                _showOverlay(OverlaySamples.Round);
                return new JsonObject { ["ok"] = true };

            case "coach.overlay.test_buy":
                _showBuyOverlay?.Invoke(_settings.FreezetimeTipEnabled
                    ? OverlaySamples.Buy
                    : OverlaySamples.Buy with { HistoricalTip = null });
                return new JsonObject { ["ok"] = true };

            case "coach.overlay.test_death":
                _showDeathOverlay?.Invoke(OverlaySamples.Death);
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
                return await ScanSharedArchiveAsync(args.ValueKind == JsonValueKind.Object && args.TryGetProperty("all", out var allEl) && allEl.ValueKind == JsonValueKind.True).ConfigureAwait(false);

            case "coach.setup.state":
                return await BuildSetupStateAsync().ConfigureAwait(false);

            case "coach.settings.save":
                ApplySettings(args);
                return await BuildSetupStateAsync().ConfigureAwait(false);

            case "coach.dialog.folder":
                return PickFolder(args);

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
                if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme is not ("https" or "steam"))
                    throw new ArgumentException("Only https and steam links can be opened.");
                Process.Start(new ProcessStartInfo { FileName = uri.AbsoluteUri, UseShellExecute = true });
                return new JsonObject { ["ok"] = true };
            }

            default:
                throw new InvalidOperationException($"Unknown request: {method}");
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
            ? MatchCopies.Drop(_ledger.ListPlayerMatchStats(targetSid, mapFilter: null, limit: MatchLedgerStore.MaxCoachMatches, fromUnix, toUnix))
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
            ["reread_count"] = CountWorthRereading(allForPlayer),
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
        var baselineRows = MatchCopies.Drop(rows.Where(r => r != row && !MatchCopies.Same(r, row)).ToList()).Take(25).ToList();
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
            ["round_log"] = new JsonArray(row.RoundLog.Select(r => (JsonNode)new JsonObject { ["r"] = r.Round, ["w"] = r.Won, ["s"] = r.Side }).ToArray()),
            ["half_split"] = JsonSerializer.SerializeToNode(halfSplit, CoreJsonContext.Default.MatchHalfSplit),
            ["utility_belt"] = JsonSerializer.SerializeToNode(belt, CoreJsonContext.Default.UtilityBeltAudit),
            ["aim_review"] = AimReview.Build(row.AimFights) is { } aim
                ? JsonSerializer.SerializeToNode(aim, CoreJsonContext.Default.AimReviewReport)
                : null,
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
            return new JsonObject { ["ok"] = false, ["error"] = "Couldn't make that clip." };

        var matchId = args.TryGetProperty("match_id", out var mEl) ? mEl.GetString() : null;
        var steamId = args.TryGetProperty("steamid64", out var sEl) ? sEl.GetString() : null;
        int round = args.TryGetProperty("round", out var rEl) && rEl.TryGetInt32(out var rVal) ? rVal : -1;
        int tick = args.TryGetProperty("tick", out var tEl) && tEl.TryGetInt32(out var tVal) ? tVal : -1;

        if (!SuiteActionValidator.IsSafeMatchId(matchId) ||
            !SuiteActionValidator.IsValidSteamId64(steamId) ||
            round < 0 || tick < 0)
        {
            return new JsonObject { ["ok"] = false, ["error"] = "Couldn't make that clip." };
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

    /// <summary>Every folder a demo can be in: ClipSharp's archive, CoachSharp's backups and CS2's own downloads.</summary>
    /// <summary>Matches that miss round 1 and whose demo is still here, so reading it again fixes them.</summary>
    private int CountWorthRereading(List<PlayerMatchStats> rows)
    {
        var old = rows.Where(r => r.RoundLog.Count == 0 || MatchCopies.MissesFirstRound(r)).Select(r => r.MatchId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return old.Count == 0
            ? 0
            : DemoImportPlanner.ListFiles(GetDemoDirs(FindLiveCsgoDir())).Count(f => old.Contains(DemoAnalyzer.ExtractMatchId(f.Path)));
    }

    private List<string> GetDemoDirs(string? csgoDir)
    {
        var dirs = new List<string>();
        var archive = LoadSharedClipperSettings()?.ArchiveRoot;
        if (string.IsNullOrWhiteSpace(archive) && !string.IsNullOrEmpty(csgoDir) && Path.GetPathRoot(Path.GetFullPath(csgoDir)) is { Length: > 0 } root)
            archive = Path.Combine(root, "ClipSharp_Archive");
        if (!string.IsNullOrWhiteSpace(archive)) dirs.Add(Path.Combine(archive, "demos"));
        dirs.Add(CoachPaths.GetBackupDemosDir(_settings));
        if (!string.IsNullOrEmpty(csgoDir)) dirs.Add(Path.Combine(csgoDir, "replays"));
        return dirs.Where(Directory.Exists).ToList();
    }

    private string? FindDemoPathForMatch(string? matchId) =>
        string.IsNullOrWhiteSpace(matchId)
            ? null
            : DemoImportPlanner.ListFiles(GetDemoDirs(FindLiveCsgoDir()))
                .Select(f => f.Path)
                .FirstOrDefault(f => Path.GetFileNameWithoutExtension(f).Contains(matchId, StringComparison.OrdinalIgnoreCase));

    private async Task<JsonNode?> ScanSharedArchiveAsync(bool all)
    {
        if (Interlocked.CompareExchange(ref _scanBusy, 1, 0) != 0)
            return ScanResult(false, new DemoImportResult(0, 0, 0), "Your demos are already being read.");
        try
        {
            var csgoDir = FindLiveCsgoDir();
            var files = DemoImportPlanner.ListFiles(GetDemoDirs(csgoDir));
            if (files.Count == 0)
                return ScanResult(false, new DemoImportResult(0, 0, 0), csgoDir == null
                    ? "Couldn't find CS2. Pick its folder in Settings."
                    : "No demos found. Download a match in CS2 under Watch, Your Matches, then try again.");

            var r = await _watcher.ImportAsync(files, all).ConfigureAwait(false);
            _invalidateTipCache?.Invoke();
            var msg = r.Added > 0 ? $"{(all ? "Read" : "Added")} {r.Added} match{(r.Added == 1 ? "" : "es")}." : "You're up to date. No new matches.";
            if (r.Failed > 0) msg += $" {r.Failed} demo{(r.Failed == 1 ? "" : "s")} couldn't be read.";
            return ScanResult(true, r, msg);
        }
        finally
        {
            Interlocked.Exchange(ref _scanBusy, 0);
        }
    }

    private static JsonNode? ScanResult(bool ok, DemoImportResult r, string message) =>
        JsonSerializer.SerializeToNode(new CoachScanResultDto(ok, r.Added, r.WithoutStats, r.Failed, message), CoachJsonContext.Default.CoachScanResultDto);

    /// <summary>What the first-run screen and Settings show: what was found, what works and the current choices.</summary>
    private async Task<JsonObject> BuildSetupStateAsync()
    {
        var steamPath = SteamEnvironment.FindSteamPath();
        var csgoDir = FindLiveCsgoDir();
        var demos = DemoImportPlanner.ListFiles(GetDemoDirs(csgoDir));
        var backupDir = CoachPaths.GetBackupDemosDir(_settings);
        var clipper = ClipperPresenceDetector.Detect();
        bool cfgInstalled = csgoDir != null && File.Exists(Cs2GsiListener.GetConfigPath(csgoDir, Cs2GsiListener.CoachConfigFileName));
        var gsi = _gsi.GetStatus(cfgInstalled);
        return new JsonObject
        {
            ["version"] = typeof(CoachIpcHandler).Assembly.GetName().Version?.ToString(3),
            ["steam_found"] = steamPath != null,
            ["account"] = SteamEnvironment.DetectSteamAccounts(steamPath).FirstOrDefault()?.PersonaName,
            ["csgo_dir"] = csgoDir,
            ["csgo_auto"] = string.IsNullOrWhiteSpace(_settings.CsgoDirOverride),
            ["gsi_ready"] = gsi.Running && gsi.ConfigInstalled,
            ["gsi_error"] = gsi.Error,
            ["cs2_running"] = SteamEnvironment.IsCs2Running(),
            ["demo_count"] = demos.Select(d => DemoAnalyzer.ExtractMatchId(d.Path)).Distinct(StringComparer.OrdinalIgnoreCase).Count(),
            ["new_count"] = await _watcher.CountPendingAsync(demos).ConfigureAwait(false),
            ["clipper_running"] = clipper.Running,
            ["clipper_installed"] = clipper.Detected,
            ["backup_dir"] = backupDir,
            ["backup_bytes"] = demos.Where(d => d.Path.StartsWith(backupDir, StringComparison.OrdinalIgnoreCase)).Sum(d => d.Size),
            ["settings"] = new JsonObject
            {
                ["overlay_enabled"] = _settings.OverlayEnabled,
                ["overlay_corner"] = _settings.OverlayCorner,
                ["overlay_hotkey"] = _settings.OverlayHotkey,
                ["freezetime_tip_enabled"] = _settings.FreezetimeTipEnabled,
                ["gsi_enabled"] = _settings.GsiEnabled,
                ["auto_import_enabled"] = _settings.AutoImportEnabled,
                ["backup_demos_enabled"] = _settings.BackupDemosEnabled,
                ["csgo_dir_override"] = _settings.CsgoDirOverride,
                ["launch_on_boot"] = _settings.LaunchOnBoot,
            },
        };
    }

    /// <summary>Checks the whole change first, so a bad value changes nothing.</summary>
    private void ApplySettings(JsonElement args)
    {
        if (args.ValueKind != JsonValueKind.Object) throw new ArgumentException("Nothing to save.");
        bool? Flag(string name) => args.TryGetProperty(name, out var el) && el.ValueKind is JsonValueKind.True or JsonValueKind.False ? el.GetBoolean() : null;
        string? Text(string name) => args.TryGetProperty(name, out var el) && el.ValueKind == JsonValueKind.String ? el.GetString()!.Trim() : null;

        var hotkey = Text("overlay_hotkey");
        if (hotkey is { Length: > 0 } && !HotkeyParser.TryParse(hotkey, out _, out _))
            throw new ArgumentException($"\"{hotkey}\" isn't a shortcut. Try something like Ctrl+Alt+O.");
        var folder = Text("csgo_dir_override");
        if (folder is { Length: > 0 })
            folder = PathSafety.ResolveCs2CsgoDir(folder) ?? throw new ArgumentException("CS2 isn't in that folder. Pick \"Counter-Strike Global Offensive\".");

        var oldFolder = _settings.CsgoDirOverride;
        var oldGsi = _settings.GsiEnabled;
        _settings.OverlayHotkey = hotkey ?? _settings.OverlayHotkey;
        _settings.CsgoDirOverride = folder ?? _settings.CsgoDirOverride;
        _settings.GsiEnabled = Flag("gsi_enabled") ?? _settings.GsiEnabled;
        _settings.AutoImportEnabled = Flag("auto_import_enabled") ?? _settings.AutoImportEnabled;
        _settings.BackupDemosEnabled = Flag("backup_demos_enabled") ?? _settings.BackupDemosEnabled;
        _settings.LaunchOnBoot = Flag("launch_on_boot") ?? _settings.LaunchOnBoot;
        CoachPaths.SaveSettings(_settings);

        if (oldFolder != _settings.CsgoDirOverride || oldGsi != _settings.GsiEnabled) _reapplyGsi();
        _settingsApplied?.Invoke();
        _watcher.TriggerNow();
    }

    private JsonObject PickFolder(JsonElement args)
    {
        if (_pickFolder == null) throw new NotSupportedException("Type the folder instead.");
        return new JsonObject { ["result"] = _pickFolder("Pick the \"Counter-Strike Global Offensive\" folder") };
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
            return SteamEnvironment.FindCsgoDir(steamPath, CoachPaths.CsgoDirOverride is { Length: > 0 } own ? own : cs?.CsgoDirOverride);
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
