using System.Text.Json;
using CoachSharp.Core.Config;
using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class AimReviewTests
{
    private const ulong Me = 1, Foe = 2, Other = 3;
    private const uint MyPawn = 40, FoePawn = 41;
    private static readonly AimPoint Eye = new(0, 0, 64);

    private static List<(ulong, string, bool)> Enemies(bool seen = true) => [(Foe, "Foe", seen)];

    private static AimReviewTracker TrackerWithFoeAt(double x, double y, int from = 0, int to = 200)
    {
        var t = new AimReviewTracker();
        for (int i = from; i <= to; i++) t.AddPose(Foe, i, new AimPoint(x, y, 0), 0);
        return t;
    }

    private static void Fire(AimReviewTracker t, int tick, double pitch, double yaw, int bullet = 1, bool moving = false, bool seen = true, double? render = null)
    {
        t.AddBullet(MyPawn, tick, Eye, pitch, yaw, render ?? tick);
        t.AddShot(Me, 3, MyPawn, 1, tick, "ak47", bullet, moving, Enemies(seen));
    }

    [Theory]
    [InlineData(0, 0, 0, 64)]        // level aim passes at eye height
    [InlineData(0, -2.862, 50, 64)]  // yaw grows to the left, so a smaller yaw lands right
    [InlineData(0, 2.862, -50, 64)]
    [InlineData(-1.146, 0, 0, 84)]   // negative pitch looks up
    public void AimLine_IsMeasuredFromTheShootersView(double pitch, double yaw, double x, double y)
    {
        Assert.True(AimReviewTracker.TryOffset(Eye, pitch, yaw, new AimPoint(1000, 0, 0), 0, out var o));
        Assert.Equal(x, o.X, 0);
        Assert.Equal(y, o.Y, 0);
    }

    [Fact]
    public void CrouchedEnemy_IsScaledToAStandingBody()
    {
        Assert.True(AimReviewTracker.TryOffset(new AimPoint(0, 0, 54), 0, 0, new AimPoint(1000, 0, 0), 1, out var o));
        Assert.Equal(72, o.Y, 3); // top of a 54-unit crouched body
    }

    [Fact]
    public void RunningEnemy_IsJudgedWhereTheShooterSawThem()
    {
        var t = new AimReviewTracker();
        for (int i = 0; i <= 100; i++) t.AddPose(Foe, i, new AimPoint(1000, i * 4, 0), 0); // 4 units per tick
        double yawAtTick90 = Math.Atan2(89 * 4, 1000) * 180 / Math.PI;                     // screen of tick 90 = pose 89
        Fire(t, 100, 0, yawAtTick90, render: 90);
        t.EndRound();
        var shot = Assert.Single(Assert.Single(t.GetFights(Me)).Shots);
        Assert.InRange(shot.X, -1, 1);
        Assert.Equal("s", shot.Cause);
    }

    [Theory]
    [InlineData(0, 1, true, "m")]
    [InlineData(0, 1, false, "s")]
    [InlineData(-3, 2, false, "a")]
    [InlineData(-3, 6, false, "r")]
    [InlineData(-3, 6, true, "r")] // moving did not cause a miss that was aimed beside the enemy
    public void MissCause_ChecksTheAimFirst(double yaw, int bullet, bool moving, string cause)
    {
        var t = TrackerWithFoeAt(1000, 0);
        Fire(t, 100, 0.3, yaw, bullet, moving);
        t.EndRound();
        Assert.Equal(cause, t.GetFights(Me)[0].Shots[0].Cause);
    }

    [Fact]
    public void Hits_AreStoredForBothPlayers_WithTheResult()
    {
        var t = TrackerWithFoeAt(1000, 0);
        Fire(t, 100, 0, 0);
        t.AddHit(Me, "Me", 3, Foe, "Foe", "ak47", 1, 100, 1, 100);
        t.AddKill(Me, Foe, 100);
        t.EndRound();
        var mine = Assert.Single(t.GetFights(Me));
        Assert.True(mine.Killed && !mine.Died);
        Assert.Equal((1, 100), (mine.Shots[0].HitGroup, mine.Shots[0].Damage));
        Assert.Null(mine.Shots[0].Cause);
        Assert.Equal(25, mine.DistM);
        var theirs = Assert.Single(t.GetFights(Foe));
        Assert.True(theirs.Died);
        Assert.Equal("ak47", theirs.EnemyWeapon);
        Assert.Equal(2, theirs.Side);
        Assert.Equal(new AimHitTaken(1, 100), Assert.Single(theirs.HitsTaken));
    }

    [Fact]
    public void ShotgunShell_IsOneShot_AndKeepsTheHead()
    {
        var t = TrackerWithFoeAt(300, 0);
        Fire(t, 100, 0, 0);
        foreach (var (group, dmg) in new[] { (2, 20), (1, 60), (3, 10) }) t.AddHit(Me, "Me", 3, Foe, "Foe", "nova", group, dmg, 1, 100);
        t.EndRound();
        var shot = Assert.Single(t.GetFights(Me)[0].Shots);
        Assert.Equal((1, 90), (shot.HitGroup, shot.Damage));
    }

    [Fact]
    public void HitOnAnotherEnemy_MovesTheShotToThatFight()
    {
        var t = TrackerWithFoeAt(1000, 0);
        for (int i = 0; i <= 200; i++) t.AddPose(Other, i, new AimPoint(1000, 60, 0), 0);
        Fire(t, 100, 0, 0.5);
        t.AddHit(Me, "Me", 3, Other, "Other", "ak47", 2, 27, 1, 100);
        t.EndRound();
        var f = Assert.Single(t.GetFights(Me));
        Assert.Equal("Other", f.Enemy);
        Assert.Single(f.Shots);
    }

    [Fact]
    public void WallSpamAndAimlessShots_AreIgnored()
    {
        var t = TrackerWithFoeAt(1000, 0);
        Fire(t, 100, 0, 0, seen: false);  // never saw each other
        Fire(t, 110, 0, 40);              // far off
        t.AddShot(Me, 3, FoePawn, 1, 120, "ak47", 1, false, Enemies()); // no bullet record
        t.EndRound();
        Assert.Empty(t.GetFights(Me));
    }

    [Fact]
    public void LongPauseAndNewRound_StartANewFight()
    {
        var t = TrackerWithFoeAt(1000, 0, 90, 200);
        Fire(t, 100, 0, 0);
        for (int i = 390; i <= 500; i++) t.AddPose(Foe, i, new AimPoint(1000, 0, 0), 0);
        Fire(t, 400, 0, 0);
        t.EndRound();
        Fire(t, 410, 0, 0);
        t.EndRound();
        Assert.Equal(3, t.GetFights(Me).Count);
    }

    [Theory]
    [InlineData(0, 30, "on")]
    [InlineData(13, 30, "on")]
    [InlineData(13, 65, "right")] // beside the head, above the shoulder
    [InlineData(-30, 50, "left")]
    [InlineData(4, 90, "high")]
    [InlineData(4, -9, "low")]
    public void Direction_FollowsTheBodyOutline(int x, int y, string expected) => Assert.Equal(expected, AimReview.Direction(x, y));

    private static PlayerMatchStats Match(int onHigh, int onSide, long at = 0) => new()
    {
        PlayedAtUtc = at,
        AimFights = [new AimFight { Shots = [
            .. Enumerable.Range(0, onHigh).Select(_ => new AimShot(6, 0, 0, 0, 90, "r")),
            .. Enumerable.Range(0, onSide).Select(i => new AimShot(6, 0, 0, i % 3 * 30 - 30, 40, "r"))] }],
    };

    [Fact]
    public void Tip_NeedsEnoughBullets_AndAClearHabit()
    {
        Assert.Contains("high after bullet 3", AimReview.BuildTip([Match(30, 70)]));
        Assert.Null(AimReview.BuildTip([Match(10, 20)]));
        Assert.Null(AimReview.BuildTip([Match(6, 94)]));
        Assert.Null(AimReview.BuildTip([new PlayerMatchStats { AimFights = [new AimFight { Shots = [.. Enumerable.Range(0, 100).Select(i => new AimShot(6, 0, 0, i % 2 * 60 - 30, 40, "r"))] }] }]));
        Assert.Null(AimReview.BuildTip([new PlayerMatchStats(), new PlayerMatchStats { AimFights = [] }]));
    }

    [Fact]
    public void OldRows_LoadWithoutAimData_AndNewRowsSurviveStorage()
    {
        var old = JsonSerializer.Deserialize("""{"match_id":"a","kills":3}""", CoreJsonContext.Default.PlayerMatchStats)!;
        Assert.Null(old.AimFights);
        Assert.Null(AimReview.Build(old.AimFights));
        Assert.DoesNotContain("aim_fights", JsonSerializer.Serialize(old, CoreJsonContext.Default.PlayerMatchStats));

        var json = JsonSerializer.Serialize(Match(2, 3), CoreJsonContext.Default.PlayerMatchStats);
        var back = AimReview.Build(JsonSerializer.Deserialize(json, CoreJsonContext.Default.PlayerMatchStats)!.AimFights)!;
        Assert.Equal(5, back.Spray.Misses);
        Assert.Equal(2, back.Spray.High);
    }
}
