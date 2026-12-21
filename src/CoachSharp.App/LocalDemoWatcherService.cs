using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Diagnostics;

namespace CoachSharp.App;

public sealed record LocalImportStatus(
    bool Active,
    bool ClipperDetected,
    string ClipperReason,
    string? SourceDir,
    string BackupDir,
    int ImportedCount,
    int BackedUpCount,
    string? LastImportedFile,
    DateTimeOffset? LastCheckUtc);

/// <summary>
/// Always-on background local demo importer &amp; automatic backup worker.
/// Strictly dormant whenever <see cref="ClipperPresenceDetector.Detect"/> reports ClipSharp
/// as running or known on this PC.
/// </summary>
internal sealed class LocalDemoWatcherService : IDisposable
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(45);
    private static readonly TimeSpan WatcherDebounce = TimeSpan.FromSeconds(3);

    private readonly MatchLedgerStore _ledger;
    private readonly CoachAppSettings _settings;
    private readonly Func<string?> _findCsgoDir;
    private readonly Action<string>? _onDemoImported;

    private readonly object _gate = new();
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private FileSystemWatcher? _watcher;
    private string? _watchedDir;
    private Timer? _debounceTimer;
    private readonly HashSet<string> _knownProcessed = new(StringComparer.OrdinalIgnoreCase);

    private bool _active;
    private bool _clipperDetected;
    private string _clipperReason = "";
    private string? _sourceDir;
    private int _importedCount;
    private int _backedUpCount;
    private string? _lastImportedFile;
    private DateTimeOffset? _lastCheckUtc;
    private bool _disposed;

    public LocalDemoWatcherService(
        MatchLedgerStore ledger,
        CoachAppSettings settings,
        Func<string?> findCsgoDir,
        Action<string>? onDemoImported = null)
    {
        _ledger = ledger;
        _settings = settings;
        _findCsgoDir = findCsgoDir;
        _onDemoImported = onDemoImported;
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
                ClipperDetected: _clipperDetected,
                ClipperReason: _clipperReason,
                SourceDir: _sourceDir,
                BackupDir: CoachPaths.GetBackupDemosDir(_settings),
                ImportedCount: _importedCount,
                BackedUpCount: _backedUpCount,
                LastImportedFile: _lastImportedFile,
                LastCheckUtc: _lastCheckUtc);
        }
    }

    public void TriggerNow()
    {
        lock (_gate)
        {
            if (_disposed || _cts == null || _cts.IsCancellationRequested) return;
            _debounceTimer?.Dispose();
            _debounceTimer = new Timer(_ => _ = Task.Run(() => TickOnceAsync(_cts.Token)), null, WatcherDebounce, Timeout.InfiniteTimeSpan);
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

    private int _tickBusy;

    private async Task TickOnceAsync(CancellationToken ct)
    {
        if (Interlocked.CompareExchange(ref _tickBusy, 1, 0) != 0) return;
        try
        {
            var presence = ClipperPresenceDetector.Detect();
            var now = DateTimeOffset.UtcNow;

            if (presence.Detected || !_settings.AutoImportEnabled)
            {
                StopWatcher();
                lock (_gate)
                {
                    _active = false;
                    _clipperDetected = presence.Detected;
                    _clipperReason = presence.Detected ? presence.Reason : "disabled";
                    _lastCheckUtc = now;
                }
                return;
            }

            var csgoDir = _findCsgoDir();
            var replaysDir = !string.IsNullOrEmpty(csgoDir) ? Path.Combine(csgoDir, "replays") : null;
            var sourceDir = (!string.IsNullOrWhiteSpace(replaysDir) && Directory.Exists(replaysDir))
                ? replaysDir
                : null;

            lock (_gate)
            {
                _active = true;
                _clipperDetected = false;
                _clipperReason = "standalone";
                _sourceDir = sourceDir;
                _lastCheckUtc = now;
            }

            EnsureWatcher(sourceDir);
            if (sourceDir == null) return;

            var backupDir = CoachPaths.GetBackupDemosDir(_settings);
            Directory.CreateDirectory(backupDir);

            List<string> demFiles;
            try
            {
                demFiles = Directory.EnumerateFiles(sourceDir, "*.dem", SearchOption.TopDirectoryOnly)
                    .OrderByDescending(File.GetLastWriteTimeUtc)
                    .ToList();
            }
            catch { return; }

            var analyzer = new DemoAnalyzer();
            bool parsedAny = false;
            foreach (var srcFile in demFiles)
            {
                if (ct.IsCancellationRequested) break;
                if (_knownProcessed.Contains(srcFile)) continue;

                var fi = new FileInfo(srcFile);
                if (!fi.Exists || fi.Length < 1024 * 1024) continue; // ignore stub/partial files
                if (!IsFileReadyForRead(srcFile)) continue;

                // 1. Automatic backup copy into standalone backup dir
                var fileName = fi.Name;
                var backupPath = Path.Combine(backupDir, fileName);
                bool copied = false;
                try
                {
                    if (!File.Exists(backupPath) || new FileInfo(backupPath).Length != fi.Length)
                    {
                        var tmp = backupPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
                        File.Copy(srcFile, tmp, overwrite: true);
                        File.Move(tmp, backupPath, overwrite: true);
                        copied = true;
                        lock (_gate) _backedUpCount++;
                    }
                }
                catch (Exception ex)
                {
                    AppLog.Warn($"CoachSharp backup copy failed for {fileName}: {ex.Message}");
                }

                // 2. Parse stats into local SQLite ledger
                try
                {
                    var targetToParse = File.Exists(backupPath) ? backupPath : srcFile;
                    parsedAny = true;
                    var parsed = await analyzer.ParseAsync(targetToParse, ct: ct).ConfigureAwait(false);
                    if (parsed.PlayerStats is { Count: > 0 })
                    {
                        _ledger.UpsertPlayerMatchStats(parsed.PlayerStats);
                        lock (_gate)
                        {
                            _importedCount++;
                            _lastImportedFile = fileName;
                        }
                        AppLog.Info($"CoachSharp auto-imported {fileName} (backup={(copied ? "new" : "exists")}).");
                        try { _onDemoImported?.Invoke(fileName); } catch { }
                    }
                    _knownProcessed.Add(srcFile);
                }
                catch (OperationCanceledException) { break; }
                catch (Exception ex)
                {
                    AppLog.Warn($"CoachSharp auto-import parse failed for {fileName}: {ex.Message}");
                }
            }
            if (parsedAny) MemoryTrim.Run();
        }
        finally
        {
            Interlocked.Exchange(ref _tickBusy, 0);
        }
    }

    private void EnsureWatcher(string? dir)
    {
        lock (_gate)
        {
            if (string.Equals(_watchedDir, dir, StringComparison.OrdinalIgnoreCase)) return;
            StopWatcherInternal();
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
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
        if (_watcher != null)
        {
            try
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Created -= OnWatcherEvent;
                _watcher.Renamed -= OnWatcherEvent;
                _watcher.Dispose();
            }
            catch { }
            _watcher = null;
            _watchedDir = null;
        }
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
        if (loop != null)
        {
            try { loop.Wait(TimeSpan.FromSeconds(2)); } catch { }
        }
        cts?.Dispose();
    }
}
