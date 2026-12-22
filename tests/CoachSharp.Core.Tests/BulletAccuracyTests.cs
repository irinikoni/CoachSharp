using CoachSharp.Core.Demos;
using Xunit;

namespace CoachSharp.Core.Tests;

public sealed class BulletAccuracyTests
{
    private const uint Pawn = 42;
    private const double Ak47Limit = 73.1;

    [Theory]
    [InlineData(0f, 0f, 75.0, true)]       // just over the speed limit, but the game applied no penalty
    [InlineData(0.0027f, 0f, 73.0, false)] // just under the limit, but the bullet was already less accurate
    [InlineData(0f, 0.2f, 0.0, false)]     // jumping straight up: no sideways speed, still inaccurate
    [InlineData(0.1f, 0f, 200.0, false)]
    [InlineData(0.0001f, 0f, 73.0, true)]  // rounding noise
    public void GameInaccuracy_DecidesInsteadOfSpeed(float move, float air, double speed, bool stopped)
    {
        var telemetry = new CoachingTelemetryAccumulator();
        telemetry.OnFireBullets(Pawn, 100, move, air);
        Assert.Equal(stopped, telemetry.IsStoppedShot(Pawn, 100, speed, Ak47Limit));
    }

    [Theory]
    [InlineData(73.0, true)]
    [InlineData(75.0, false)]
    public void WithoutABulletRecordForThisShot_SpeedDecides(double speed, bool stopped)
    {
        var telemetry = new CoachingTelemetryAccumulator();
        Assert.Equal(stopped, telemetry.IsStoppedShot(Pawn, 100, speed, Ak47Limit));

        // Records from an earlier tick, another player or with a broken value must not be used.
        float opposite = stopped ? 0.1f : 0f;
        telemetry.OnFireBullets(Pawn, 99, opposite, 0f);
        telemetry.OnFireBullets(Pawn + 1, 100, opposite, 0f);
        telemetry.OnFireBullets(Pawn, 100, float.NaN, 0f);
        Assert.Equal(stopped, telemetry.IsStoppedShot(Pawn, 100, speed, Ak47Limit));
    }

    [Fact]
    public void OneBulletThroughTwoEnemies_IsOneHit()
    {
        var telemetry = new CoachingTelemetryAccumulator();
        Assert.True(telemetry.TryCountHit(shooter: 1, shotTick: 100));
        Assert.False(telemetry.TryCountHit(shooter: 1, shotTick: 100));
        Assert.True(telemetry.TryCountHit(shooter: 2, shotTick: 100));
        Assert.True(telemetry.TryCountHit(shooter: 1, shotTick: 107));
    }
}
