namespace CoachSharp.Core.Demos;

public readonly record struct LocalDemo(string Path, long Size, long MtimeTicks);

/// <summary>
/// Picks which demos still need reading. Reading one takes seconds, so a match that is already in the
/// database is skipped, the same match in two folders is read once, and a demo that could not be read
/// is left alone until its file changes. Not thread-safe; the importer holds a lock.
/// </summary>
public sealed class DemoImportPlanner
{
    private const long MinDemoBytes = 1024 * 1024; // smaller files are stubs or still downloading
    private readonly Dictionary<string, (long Size, long Ticks)> _handled = new(StringComparer.OrdinalIgnoreCase);

    public List<LocalDemo> Pending(IEnumerable<LocalDemo> files, IReadOnlySet<string> knownMatchIds, bool all = false)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var pending = new List<LocalDemo>();
        foreach (var f in files)
        {
            if (f.Size < MinDemoBytes || System.IO.Path.GetFileName(f.Path).StartsWith("_clip_tmp_", StringComparison.OrdinalIgnoreCase))
                continue;
            var id = DemoAnalyzer.ExtractMatchId(f.Path);
            if (!all && (knownMatchIds.Contains(id) || (_handled.TryGetValue(f.Path, out var h) && h == (f.Size, f.MtimeTicks))))
                continue;
            if (seen.Add(id)) pending.Add(f);
        }
        return pending;
    }

    /// <summary>Remembers a demo that gave no stats or could not be read, so it is not tried again as it is.</summary>
    public void MarkHandled(LocalDemo f) => _handled[f.Path] = (f.Size, f.MtimeTicks);

    /// <summary>Demos in the folders and their subfolders, newest first. Folders that can't be opened are skipped.</summary>
    public static List<LocalDemo> ListFiles(IEnumerable<string> dirs)
    {
        var options = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
        var list = new List<LocalDemo>();
        foreach (var dir in dirs.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var fi in new DirectoryInfo(dir).EnumerateFiles("*.dem", options))
                    list.Add(new LocalDemo(fi.FullName, fi.Length, fi.LastWriteTimeUtc.Ticks));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        return list.OrderByDescending(f => f.MtimeTicks).ToList();
    }
}
