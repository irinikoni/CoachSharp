using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class DemoImportPlannerTests
{
    private const string Id = "003787000000000000001_0000000001_123";
    private static readonly HashSet<string> None = [];
    private static LocalDemo File(string name, long size = 5_000_000, long ticks = 1) => new(Path.Combine("d", name), size, ticks);

    [Fact]
    public void SkipsMatchesTheDatabaseAlreadyHas()
    {
        var planner = new DemoImportPlanner();
        var pending = planner.Pending([File($"match730_{Id}.dem"), File("scrim.dem")], new HashSet<string> { Id });
        Assert.Equal(["scrim.dem"], pending.Select(f => Path.GetFileName(f.Path)));
    }

    [Fact]
    public void ReadsAMatchOnce_WhenItIsInTwoFolders()
    {
        var a = new LocalDemo(Path.Combine("replays", $"match730_{Id}.dem"), 5_000_000, 1);
        var b = new LocalDemo(Path.Combine("backup", $"match730_{Id}.dem"), 5_000_000, 2);
        Assert.Single(new DemoImportPlanner().Pending([a, b], None));
    }

    [Fact]
    public void ABrokenDemoIsNotRetried_UntilTheFileChanges()
    {
        var planner = new DemoImportPlanner();
        planner.MarkHandled(File("bad.dem"));
        Assert.Empty(planner.Pending([File("bad.dem")], None));
        Assert.Single(planner.Pending([File("bad.dem", size: 6_000_000)], None));
    }

    [Fact]
    public void ReadAllAgain_IncludesKnownAndHandledDemos()
    {
        var planner = new DemoImportPlanner();
        planner.MarkHandled(File("bad.dem"));
        Assert.Equal(2, planner.Pending([File($"match730_{Id}.dem"), File("bad.dem")], new HashSet<string> { Id }, all: true).Count);
    }

    [Theory]
    [InlineData("_clip_tmp_1.dem", 5_000_000)] // ClipSharp's working copy while it records
    [InlineData("match.dem", 1000)] // still downloading
    public void IgnoresFilesThatAreNotFinishedMatches(string name, long size) =>
        Assert.Empty(new DemoImportPlanner().Pending([File(name, size)], None, all: true));

    [Fact]
    public void ListFiles_SurvivesMissingFolders() =>
        Assert.Empty(DemoImportPlanner.ListFiles([Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"))]));
}

public sealed class LedgerMergeTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("coach-merge").FullName;

    private static PlayerMatchStats Row(string match, int kills) => new() { MatchId = match, SteamId64 = 76561198000000001, PlayerName = "a", Map = "de_nuke", PlayedAtUtc = 1_700_000_000, Kills = kills };

    [Fact]
    public void BringsOwnMatchesIntoTheSharedDatabase_WithoutOverwritingIt()
    {
        var own = Path.Combine(_dir, "own.db");
        var shared = Path.Combine(_dir, "shared.db");
        using (var a = new MatchLedgerStore(own)) a.UpsertPlayerMatchStats([Row("m1", 5), Row("m2", 7)]);
        using var b = new MatchLedgerStore(shared);
        b.UpsertPlayerMatchStats([Row("m2", 99)]);

        Assert.Equal(1, LedgerMerge.CopyMissingStats(own, shared));
        Assert.Equal(0, LedgerMerge.CopyMissingStats(own, shared));

        var rows = b.ListPlayerMatchStats(76561198000000001).ToDictionary(r => r.MatchId, r => r.Kills);
        Assert.Equal(5, rows["m1"]);
        Assert.Equal(99, rows["m2"]);
    }

    [Fact]
    public void DoesNothing_WhenThereIsNothingToMerge() =>
        Assert.Equal(0, LedgerMerge.CopyMissingStats(Path.Combine(_dir, "none.db"), Path.Combine(_dir, "shared.db")));

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        Directory.Delete(_dir, true);
    }
}
