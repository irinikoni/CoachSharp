using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Diagnostics;

namespace CoachSharp.App;

public sealed record LocalImportStatus(
    bool Active,
    bool ClipperDetected,
    string ClipperReason,
    string BackupDir,
    int ImportedCount,
    int BackedUpCount);

internal sealed record DemoImportResult(int Added, int WithoutStats, int Failed);

/// <summary>
/// Reads new demos into the database, both when asked and in the background. The background part rests
/// while ClipSharp is running, because ClipSharp then moves and reads the same files.
/// </summary>
internal sealed class LocalDemoWatcherService : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan WatcherDebounce = TimeSpan.FromSeconds(3);

    private readonly MatchLedgerStore _ledger;
    private readonly CoachAppSettings _settings;
    private readonly Func<string?> _findCsgoDir;
    private readonly Action<string>? _onDemoImported;
    private readonly Action<int, int>? _onProgress;

    private readonly object _gate = new();
    private readonly SemaphoreSlim _importLock = new(1, 1);
    private readonly DemoImportPlanner _planner = new(); // guarded by _importLock
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private FileSystemWatcher? _watcher;
    private string? _watchedDir;
    private Timer? _debounceTimer;
    private int _tickBusy;

    private bool _active;
    private ClipperPresence _presence = ClipperPresence.Absent;
    private int _importedCount;
    private int _backedUpCount;
    private bool _disposed;

    public LocalDemoWatcherService(
        MatchLedgerStore ledger,
        CoachAppSettings settings,
        Func<string?> findCsgoDir,
        Action<string>? onDemoImported = null,
        Action<int, int>? onProgress = null)
    {
        _ledger = ledger;
        _settings = settings;
        _findCsgoDir = findCsgoDir;
        _onDemoImported = onDemoImported;
        _onProgress = onProgress;
    }

    public void Start()
    {
        lock (_gate)
        {
            if (_disposed || _loopTask != null) return;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _loopTask = Task.Run(() => RunLoopAsync(ct));
        }
    }

    public LocalImportStatus GetStatus()
    {
        lock (_gate)
        {
            return new LocalImportStatus(
                Active: _active,
                ClipperDetected: _presence.Running,
                ClipperReason: _presence.Reason,
                BackupDir: CoachPaths.GetBackupDemosDir(_settings),
                ImportedCount: _importedCount,
                BackedUpCount: _backedUpCount);
        }
    }

    public void TriggerNow()
    {
        lock (_gate)
        {
            if (_disposed || _cts == null || _cts.IsCancellationRequested) return;
            var ct = _cts.Token;
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ => _ = Task.Run(() => TickOnceAsync(ct)), null, WatcherDebounce, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>Demos in the folders that are not in the database yet.</summary>
    public async Task<int> CountPendingAsync(List<LocalDemo> files)
    {
        // While demos are being read the lock is taken for minutes; the caller shows progress then.
        if (!await _importLock.WaitAsync(0).ConfigureAwait(false)) return 0;
        try { return _planner.Pending(files, _ledger.ListCoachedMatchIds()).Count; }
        finally { _importLock.Release(); }
    }

    /// <summary>Reads the demos that still need it. <paramref name="all"/> reads everything again.</summary>
    public async Task<DemoImportResult> ImportAsync(IEnumerable<LocalDemo> files, bool all, CancellationToken ct = default)
    {
        await _importLock.WaitAsync(ct).ConfigureAwait(false);
        int added = 0, withoutStats = 0, failed = 0, done = 0;
        try
        {
            var pending = _planner.Pending(files, _ledger.ListCoachedMatchIds(), all).Where(f => IsFileReadyForRead(f.Path)).ToList();
            if (pending.Count == 0) return new DemoImportResult(0, 0, 0);

            var analyzer = new DemoAnalyzer();
            _onProgress?.Invoke(0, pending.Count);
            foreach (var demo in pending)
            {
                ct.ThrowIfCancellationRequested();
                try
                {
                    var match = await analyzer.ParseAsync(demo.Path, ct: ct).ConfigureAwait(false);
                    if (match.PlayerStats is { Count: > 0 })
                    {
                        _ledger.UpsertPlayerMatchStats(match.PlayerStats);
                        added++;
                        lock (_gate) _importedCount++;
                    }
                    else
                    {
                        withoutStats++;
                        _planner.MarkHandled(demo);
                    }
                }
                catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
                catch (Exception ex)
                {
                    failed++;
                    _planner.MarkHandled(demo);
                    AppLog.Warn($"Couldn't read {Path.GetFileName(demo.Path)}: {ex.Message}");
                }
                _onProgress?.Invoke(++done, pending.Count);
            }
            return new DemoImportResult(added, withoutStats, failed);
        }
        finally
        {
            _importLock.Release();
            if (done > 0) MemoryTrim.Run();
        }
    }

    private async Task RunLoopAsync(CancellationToken ct)
    {
        // Brief startup settle so UI opens immediately
        try { await Task.Delay(TimeSpan.FromSeconds(2), ct).ConfigureAwait(false); }
        catch (OperationCanceledException) { return; }

        while (!ct.IsCancellationRequested)
        {
            await TickOnceAsync(ct).ConfigureAwait(false);
            try { await Task.Delay(PollInterval, ct).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    private async Task TickOnceAsync(CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref _tickBusy, 1, 0) != 0) return;
        try
        {
            var presence = ClipperPresenceDetector.Detect();
            bool active = !presence.Running && _settings.AutoImportEnabled;
            lock (_gate)
            {
                _presence = presence;
                _active = active;
            }
            if (!active)
            {
                StopWatcher();
                return;
            }

            var csgoDir = _findCsgoDir();
            var replays = string.IsNullOrEmpty(csgoDir) ? null : Path.Combine(csgoDir, "replays");
            if (replays != null && !Directory.Exists(replays)) replays = null;
            EnsureWatcher(replays);
            if (replays == null) return;

            var files = DemoImportPlanner.ListFiles([replays]);
            // ClipSharp keeps its own archive, so only back up when it isn't installed.
            if (_settings.BackupDemosEnabled && !presence.Detected) BackUp(files, ct);

            var result = await ImportAsync(files, all: false, ct).ConfigureAwait(false);
            if (result.Added > 0)
                _onDemoImported?.Invoke(result.Added == 1 ? "1 new match" : $"{result.Added} new matches");
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { AppLog.Warn($"Auto-import skipped: {ex.Message}"); }
        finally
        {
            Interlocked.Exchange(ref _tickBusy, 0);
        }
    }

    private void BackUp(List<LocalDemo> files, CancellationToken ct)
    {
        var backupDir = CoachPaths.GetBackupDemosDir(_settings);
        Directory.CreateDirectory(backupDir);
        foreach (var f in new DemoImportPlanner().Pending(files, new HashSet<string>(), all: true))
        {
            if (ct.IsCancellationRequested) return;
            var target = Path.Combine(backupDir, Path.GetFileName(f.Path));
            if (File.Exists(target) && new FileInfo(target).Length == f.Size) continue;
            if (!IsFileReadyForRead(f.Path)) continue;
            var tmp = $"{target}.{Guid.NewGuid():N}.tmp";
            try
            {
                File.Copy(f.Path, tmp, overwrite: true);
                File.Move(tmp, target, overwrite: true);
                lock (_gate) _backedUpCount++;
            }
            catch (Exception ex)
            {
                AppLog.Warn($"Backup of {Path.GetFileName(f.Path)} failed: {ex.Message}");
                try { File.Delete(tmp); } catch { }
            }
        }
    }

    private void EnsureWatcher(string? dir)
    {
        lock (_gate)
        {
            if (_disposed || string.Equals(_watchedDir, dir, StringComparison.OrdinalIgnoreCase)) return;
            StopWatcherInternal();
            if (string.IsNullOrEmpty(dir)) return;
            try
            {
                var w = new FileSystemWatcher(dir, "*.dem")
                {
                    IncludeSubdirectories = false,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.LastWrite,
                    EnableRaisingEvents = true,
                };
                w.Created += OnWatcherEvent;
                w.Renamed += OnWatcherEvent;
                _watcher = w;
                _watchedDir = dir;
            }
            catch { }
        }
    }

    private void OnWatcherEvent(object sender, FileSystemEventArgs e) => TriggerNow();

    private void StopWatcher()
    {
        lock (_gate) StopWatcherInternal();
    }

    private void StopWatcherInternal()
    {
        try { _watcher?.Dispose(); } catch { }
        _watcher = null;
        _watchedDir = null;
    }

    private static bool IsFileReadyForRead(string path)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return fs.Length > 0;
        }
        catch { return false; }
    }

    public void Dispose()
    {
        CancellationTokenSource? cts;
        Task? loop;
        lock (_gate)
        {
            if (_disposed) return;
            _disposed = true;
            _debounceTimer?.Dispose();
            _debounceTimer = null;
            StopWatcherInternal();
            cts = _cts;
            loop = _loopTask;
            _cts = null;
            _loopTask = null;
        }
        try { cts?.Cancel(); } catch { }
        try { loop?.Wait(TimeSpan.FromSeconds(2)); } catch { }
        cts?.Dispose();
    }
}
