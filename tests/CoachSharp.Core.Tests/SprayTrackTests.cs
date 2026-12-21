using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class SprayTrackTests
{
    private const ulong A = 1, B = 2;
    private static readonly AimPoint Eye = new(0, 0, 64);
    private static readonly AimPoint SpotA = new(600, 0, 48);
    private static readonly AimPoint SpotB = new(600, 300, 48); // about 27 degrees to the side

    /// <summary>Fires a bullet aimed exactly at <paramref name="at"/>, plus <paramref name="pull"/> degrees of pull-down.</summary>
    private static void Fire(SprayTrack track, int bullet, AimPoint at, double pull, AimPoint? eye = null, params (ulong, AimPoint)[] alive)
    {
        var from = eye ?? Eye;
        SprayTrack.TryAngles(from, at, out var pitch, out var yaw);
        track.AddBullet(bullet, from, pitch + pull, yaw, alive);
    }

    private static void AssertPull(SprayTrack track, params double[] pulls)
    {
        var result = track.Resolve().ToList();
        Assert.Equal(pulls.Length, result.Count);
        for (int i = 0; i < pulls.Length; i++)
        {
            Assert.Equal(i + 1, result[i].BulletIndex);
            Assert.Equal(pulls[i], result[i].DPitch, 6);
            Assert.Equal(0, result[i].DYaw, 6);
        }
    }

    [Fact]
    public void TrackingAMovingEnemy_IsNotCountedAsRecoilControl()
    {
        var track = new SprayTrack(A);
        for (int b = 1; b <= 5; b++)
        {
            var enemy = new AimPoint(600, 40 * b, 48);
            Fire(track, b, enemy, b - 1, alive: (A, enemy));
        }
        AssertPull(track, 0, 1, 2, 3, 4);
    }

    [Fact]
    public void WhenTheEnemyDies_TheirLastPositionStaysTheReference()
    {
        var track = new SprayTrack(A);
        Fire(track, 1, SpotA, 0, alive: (A, SpotA));
        Fire(track, 2, SpotB, 1, alive: (A, SpotB)); // strafed 27 degrees while tracked, then died
        Fire(track, 3, SpotB, 2);
        Fire(track, 4, SpotB, 3, eye: new AimPoint(0, 60, 50)); // the shooter moves and crouches
        AssertPull(track, 0, 1, 2, 3);
    }

    [Fact]
    public void SwitchingToAnotherEnemy_IsFoundFromTheHit_IncludingTheMissesBeforeIt()
    {
        var track = new SprayTrack(A);
        (ulong, AimPoint)[] both = [(A, SpotA), (B, SpotB)];
        Fire(track, 1, SpotA, 0, alive: both);
        Fire(track, 2, SpotA, 1, alive: both);
        track.AddHit(2, A);
        Fire(track, 3, SpotA, 2, alive: both); // still on A, missed
        Fire(track, 4, SpotB, 3, alive: both); // already on B, missed
        Fire(track, 5, SpotB, 4, alive: both);
        track.AddHit(5, B);
        Fire(track, 6, SpotB, 5, alive: both);
        AssertPull(track, 0, 1, 2, 3, 4, 5);
    }

    [Fact]
    public void SwitchingAfterAKill_ContinuesOnTheNewEnemy()
    {
        var track = new SprayTrack(A);
        Fire(track, 1, SpotA, 0, alive: [(A, SpotA), (B, SpotB)]);
        track.AddHit(1, A);
        Fire(track, 2, SpotA, 1, alive: (B, SpotB)); // A is dead
        Fire(track, 3, SpotB, 2, alive: (B, SpotB));
        track.AddHit(3, B);
        AssertPull(track, 0, 1, 2);
    }

    [Fact]
    public void ABulletThatHitsBoth_KeepsTheCurrentEnemy()
    {
        var track = new SprayTrack(A);
        (ulong, AimPoint)[] both = [(A, SpotA), (B, new AimPoint(900, 0, 48))];
        Fire(track, 1, SpotA, 0, alive: both);
        Fire(track, 2, SpotA, 1, alive: both);
        track.AddHit(2, B);
        track.AddHit(2, A);
        AssertPull(track, 0, 1);
    }

    [Fact]
    public void WithoutAVisibleEnemy_ItMeasuresPlainMouseMovement()
    {
        var track = new SprayTrack(0);
        track.AddBullet(1, Eye, 0, 179, []);
        track.AddBullet(2, Eye, 2, -179, []);
        Assert.Equal([(1, 0.0, 0.0), (2, 2.0, -2.0)], track.Resolve().Select(r => (r.BulletIndex, r.DPitch, r.DYaw + 0.0)));
        Assert.Empty(new SprayTrack(A).Resolve());
    }

    [Fact]
    public void StandingOnTheEnemy_KeepsTheLastValue()
    {
        var track = new SprayTrack(A);
        Fire(track, 1, SpotA, 0, alive: (A, SpotA));
        Fire(track, 2, SpotA, 1, alive: (A, SpotA));
        Fire(track, 3, SpotB, 9, alive: (A, new AimPoint(1, 1, 48)));
        AssertPull(track, 0, 1, 1);
    }
}
