namespace CoachSharp.Core.Demos;

public sealed record SimRect(double X, double Y, double W, double H, string Label = "");

public sealed record SimSpot(double X, double Y, string Label);

public sealed record SimScenario(
    string Id,
    string Name,
    string Callout,
    string Hint,
    double SpawnX,
    double SpawnY,
    SimRect[] Walls,
    SimRect[] SiteZones,
    SimSpot[] Spots);

public sealed record SimRankTier(string Id, string Label, int ReactionMs, int TtkMs, double StrafeTarget);

/// <summary>
/// Pure C# port of CoachSharp's 64 Hz Source 2 movement, LOS occlusion,
/// Entry Scenarios, and Premier/Faceit rank benchmark math.
/// </summary>
public static class Source2Sim
{
    public const double SvFriction = 5.2;
    public const double SvStopSpeed = 80.0;
    public const double SvAccelerate = 5.5;
    public const double MaxRifleSpeed = 215.0;
    public const double AccurateRatio = 0.34;
    public const double FixedDt = 1.0 / 64.0;
    public const double PlayerRadius = 12.0;

    public static readonly SimRankTier[] RankTiers =
    [
        new("p5k", "Premier 5k / FACEIT 2", 470, 820, 48),
        new("p10k", "Premier 10k / FACEIT 4", 390, 680, 62),
        new("p15k", "Premier 15k / FACEIT 6", 330, 560, 74),
        new("p20k", "Premier 20k / FACEIT 8", 275, 460, 82),
        new("p25k", "Premier 25k / FACEIT 10", 235, 390, 88),
        new("p28k", "Premier 28k+ / 2600+ ELO", 205, 330, 92),
    ];

    public static readonly SimScenario[] Scenarios =
    [
        new("mirage_a_ramp", "Mirage A Ramp", "A Ramp", "Clear Stairs, Sandwich, and Firebox one slice at a time.",
            120, 390,
            [new(260, 260, 120, 140, "Ramp Wall"), new(470, 120, 90, 80, "Tetris"), new(590, 270, 90, 110, "Default Box")],
            [new(460, 110, 280, 290, "A Site")],
            [new(530, 235, "Stairs"), new(630, 215, "Firebox"), new(425, 160, "Sandwich")]),
        new("dust2_long_doors", "Dust2 Long Doors", "Long A", "Pre-aim Pit, Corner, and Car before crossing Doors.",
            110, 380,
            [new(240, 200, 95, 190, "Long Doors"), new(460, 290, 110, 90, "Blue Box"), new(600, 140, 85, 85, "Site Car")],
            [new(490, 90, 260, 210, "A Long")],
            [new(420, 165, "Corner"), new(635, 270, "Car"), new(565, 115, "A Cross")]),
        new("inferno_banana_b", "Inferno Banana B", "Banana", "Slice Car, Coffins, and First Oranges with tight strafes.",
            120, 410,
            [new(245, 250, 90, 120, "Half Wall"), new(420, 210, 100, 80, "Newbox"), new(590, 150, 95, 110, "Coffins")],
            [new(430, 95, 310, 230, "B Site")],
            [new(375, 170, "Car"), new(555, 130, "Coffins"), new(645, 300, "Oranges")]),
        new("anubis_a_main", "Anubis A Main", "A Main", "Isolate Heaven, Fountain, and Site Pillar cleanly.",
            125, 395,
            [new(260, 240, 110, 130, "Main Wall"), new(480, 190, 85, 85, "Pillar"), new(610, 280, 95, 90, "Fountain")],
            [new(450, 105, 290, 285, "A Site")],
            [new(595, 145, "Heaven"), new(520, 320, "Fountain"), new(430, 140, "Left Pillar")]),
        new("nuke_ramp_entry", "Nuke Ramp", "Ramp", "Check Headshot box, Trophy corner, and Hell flank.",
            125, 370,
            [new(255, 150, 100, 135, "Radio"), new(470, 260, 110, 95, "Ramp Box"), new(615, 120, 80, 110, "HS Box")],
            [new(445, 95, 300, 280, "Ramp Room")],
            [new(560, 165, "Headshot"), new(655, 295, "Hell"), new(430, 200, "Close Box")]),
    ];

    public static (double Vx, double Vy) StepVelocity(double vx, double vy, double wishX, double wishY, double maxSpeed, double dt = FixedDt)
    {
        var speed = Math.Sqrt(vx * vx + vy * vy);
        if (speed > 0.001)
        {
            var control = Math.Max(speed, SvStopSpeed);
            var drop = control * SvFriction * dt;
            var newSpeed = Math.Max(0, speed - drop);
            var scale = newSpeed / speed;
            vx *= scale;
            vy *= scale;
        }

        var wLen = Math.Sqrt(wishX * wishX + wishY * wishY);
        if (wLen > 0.001)
        {
            wishX /= wLen;
            wishY /= wLen;
            var cur = vx * wishX + vy * wishY;
            var add = maxSpeed - cur;
            if (add > 0)
            {
                var accel = Math.Min(SvAccelerate * dt * maxSpeed, add);
                vx += accel * wishX;
                vy += accel * wishY;
            }
        }
        return (vx, vy);
    }

    public static (double X, double Y) MoveWithSlide(double x, double y, double dx, double dy, IReadOnlyList<SimRect> walls, double width = 800, double height = 520)
    {
        var nx = Math.Clamp(x + dx, PlayerRadius, width - PlayerRadius);
        if (!CollidesAny(nx, y, walls)) x = nx;
        var ny = Math.Clamp(y + dy, PlayerRadius, height - PlayerRadius);
        if (!CollidesAny(x, ny, walls)) y = ny;
        return (x, y);
    }

    public static bool CollidesAny(double cx, double cy, IReadOnlyList<SimRect> walls)
    {
        foreach (var w in walls)
        {
            var px = Math.Clamp(cx, w.X, w.X + w.W);
            var py = Math.Clamp(cy, w.Y, w.Y + w.H);
            var dx = cx - px;
            var dy = cy - py;
            if (dx * dx + dy * dy < PlayerRadius * PlayerRadius) return true;
        }
        return false;
    }

    public static bool HasLineOfSight(double x1, double y1, double x2, double y2, IReadOnlyList<SimRect> walls)
    {
        foreach (var w in walls)
        {
            if (SegmentIntersectsRect(x1, y1, x2, y2, w)) return false;
        }
        return true;
    }

    public static bool SegmentIntersectsRect(double x1, double y1, double x2, double y2, SimRect r)
    {
        double t0 = 0.0, t1 = 1.0;
        var dx = x2 - x1;
        var dy = y2 - y1;
        double[] p = [-dx, dx, -dy, dy];
        double[] q = [x1 - r.X, r.X + r.W - x1, y1 - r.Y, r.Y + r.H - y1];
        for (int i = 0; i < 4; i++)
        {
            if (Math.Abs(p[i]) < 1e-9)
            {
                if (q[i] < 0) return false;
            }
            else
            {
                var t = q[i] / p[i];
                if (p[i] < 0)
                {
                    if (t > t1) return false;
                    if (t > t0) t0 = t;
                }
                else
                {
                    if (t < t0) return false;
                    if (t < t1) t1 = t;
                }
            }
        }
        return t0 <= t1;
    }

    public static bool IsAccurate(double speed, double maxSpeed = MaxRifleSpeed) => speed <= maxSpeed * AccurateRatio;

    public static double ApplyDamage(double hp, double armor, double baseDamage, bool isHead, bool hasHelmet, double armorPen = 0.775)
    {
        var raw = isHead ? baseDamage * 4.0 : baseDamage;
        if (armor > 0 && (!isHead || hasHelmet))
            raw *= armorPen;
        return Math.Max(0, hp - raw);
    }

    public static SimRankTier MatchRankTier(bool won, double reactionMs, bool counterStrafeOk)
    {
        if (!won) return RankTiers[0];
        foreach (var tier in RankTiers.Reverse())
        {
            if (reactionMs <= tier.ReactionMs && (counterStrafeOk || tier.ReactionMs >= 330))
                return tier;
        }
        return RankTiers[0];
    }
}
