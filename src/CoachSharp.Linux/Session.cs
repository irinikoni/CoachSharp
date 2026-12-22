using System.Text.Json;
using System.Text.Json.Nodes;
using CoachSharp.App;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;

namespace CoachSharp.Linux;

/// <summary>
/// Everything behind the page: the match database, the CS2 connection and demo import. It has no UI calls,
/// so <c>--selftest</c> can run it without a display.
/// </summary>
internal sealed class Session : IDisposable
{
    private readonly CoachAppSettings _settings;
    private readonly MatchLedgerStore _ledger;
    private readonly Cs2GsiListener _gsi = new();
    private readonly GsiRoundCoach _roundCoach = new();
    private readonly LocalDemoWatcherService _watcher;
    private readonly CoachIpcHandler _ipc;
    private readonly List<CoachLiveRoundDto> _liveRounds = [];
    private readonly Action<JsonObject> _send;
    private (string Key, string? Tip)? _tip;

    public Session(CoachAppSettings settings, string ledgerPath, Action<JsonObject> send)
    {
        _settings = settings;
        _ledger = new MatchLedgerStore(ledgerPath);
        _send = send;
        _watcher = new LocalDemoWatcherService(_ledger, _settings, CoachIpcHandler.FindLiveCsgoDir, file =>
        {
            _tip = null;
            _send(new JsonObject { ["type"] = "evt", ["name"] = "demo.imported", ["file"] = file });
        });
        _ipc = new CoachIpcHandler(
            _ledger,
            _settings,
            _gsi,
            _watcher,
            showOverlay: _ => { },
            hideOverlay: () => { },
            setOverlayCorner: _ => { },
            reapplyGsi: ApplyGsiSettings,
            onScanProgress: (done, total) =>
                _send(new JsonObject { ["type"] = "evt", ["name"] = "scan.progress", ["done"] = done, ["total"] = total }),
            getLiveRounds: () => { lock (_liveRounds) return [.. _liveRounds]; },
            invalidateTipCache: () => _tip = null);
    }

    /// <summary>Connects to CS2 and starts watching for new demos.</summary>
    public void Start()
    {
        _roundCoach.FreezetimeTipProvider = (map, team) => _settings.FreezetimeTipEnabled ? Tip(map, team) : null;
        _gsi.PayloadReceived += _roundCoach.ProcessPayload;
        _roundCoach.RoundEnded += feedback =>
        {
            var dto = LiveEvents.ToLiveRoundDto(feedback);
            lock (_liveRounds) LiveEvents.AddRound(_liveRounds, dto);
            _send(LiveEvents.Round(dto));
        };
        _roundCoach.BuyAdviceUpdated += advice => _send(LiveEvents.Buy(advice));
        _roundCoach.PlayerDied += summary => _send(LiveEvents.Death(summary));

        ApplyGsiSettings();
        _watcher.Start();
    }

    /// <summary>Answers a message off the UI thread and sends the reply.</summary>
    public void Respond(string message) => _ = Task.Run(async () => _send(await HandleAsync(message).ConfigureAwait(false)));

    /// <summary>Answers one message from the page with the reply to send back.</summary>
    public async Task<JsonObject> HandleAsync(string message)
    {
        string? id = null;
        try
        {
            using var doc = JsonDocument.Parse(message);
            var root = doc.RootElement;
            id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
            var method = root.TryGetProperty("method", out var mEl) ? mEl.GetString() ?? "" : "";
            var args = root.TryGetProperty("args", out var aEl) ? aEl.Clone() : default;
            // The window and tray belong to the desktop here
            var data = method.StartsWith("window.", StringComparison.Ordinal) || method == "coach.suite.ready"
                ? new JsonObject { ["ok"] = true }
                : await _ipc.HandleAsync(method, args).ConfigureAwait(false);
            return new JsonObject { ["type"] = "res", ["id"] = id, ["ok"] = true, ["data"] = data };
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Coach IPC error ({id ?? "?"}): {ex.Message}");
            return new JsonObject { ["type"] = "res", ["id"] = id, ["ok"] = false, ["error"] = ex.Message };
        }
    }

    private string? Tip(string map, string team)
    {
        var normMap = map.Trim().ToLowerInvariant();
        var normTeam = team.Trim().ToUpperInvariant();
        if (normMap.Length == 0 || normTeam is not ("CT" or "T")) return null;
        var key = $"{normMap}|{normTeam}";
        if (_tip is { } cached && cached.Key == key) return cached.Tip;
        var tip = LiveEvents.ReadTipsFromDb(normMap, normTeam).MapTip;
        _tip = (key, tip);
        return tip;
    }

    private void ApplyGsiSettings()
    {
        var csgoDir = CoachIpcHandler.FindLiveCsgoDir();
        try
        {
            if (!_settings.GsiEnabled)
            {
                _gsi.Stop();
                _gsi.SetError(null);
                if (!string.IsNullOrEmpty(csgoDir))
                    Cs2GsiListener.RemoveConfig(csgoDir, Cs2GsiListener.CoachConfigFileName);
                return;
            }

            int port = Math.Clamp(_settings.GsiPort, 1024, 65535);
            if (string.IsNullOrWhiteSpace(_settings.GsiToken))
            {
                _settings.GsiToken = Cs2GsiListener.GenerateAuthToken();
                CoachPaths.SaveSettings(_settings);
            }
            _gsi.Start(port, _settings.GsiToken);
            if (string.IsNullOrEmpty(csgoDir))
                _gsi.SetError("Couldn't find CS2. Listening on 127.0.0.1:" + port);
            else
                _gsi.SetError(Cs2GsiListener.InstallConfig(csgoDir, port, _settings.GsiToken, Cs2GsiListener.CoachConfigFileName, "CoachSharp GSI v1")
                    ? null
                    : "Couldn't find CS2's cfg folder.");
        }
        catch (Exception ex)
        {
            _gsi.SetError(ex.Message);
        }
    }

    public void Dispose()
    {
        _gsi.Dispose();
        _watcher.Dispose();
    }
}
