using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using CoachSharp.Core.Demos;

namespace CoachSharp.Avalonia.Controls;

/// <summary>
/// First-person POV Entry Scenarios &amp; Moving-Target Peek Duel arena.
/// Uses Source2Sim 64 Hz velocity/friction/accuracy physics:
///   - A/D strafe camera horizontally with parallax to slice cover open
///   - W/S move forward/back (changes target angular size &amp; distance)
///   - Mouse aims crosshair, left-click fires (with moving inaccuracy)
///   - R resets round
/// </summary>
public sealed class EntryArenaControl : Control
{
    private static readonly IBrush SkyBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.Parse("#090D16"), 0),
            new GradientStop(Color.Parse("#131B2A"), 0.52),
            new GradientStop(Color.Parse("#0E131D"), 1),
        ],
    };
    private static readonly IBrush FloorBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.Parse("#0E131E"), 0),
            new GradientStop(Color.Parse("#161E2E"), 1),
        ],
    };
    private static readonly IBrush BackWallBrush = new SolidColorBrush(Color.Parse("#101724"));
    private static readonly IBrush SideWallBrush = new SolidColorBrush(Color.Parse("#0C121D"));
    private static readonly IBrush CoverBodyBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.Parse("#1A2334"), 0),
            new GradientStop(Color.Parse("#121926"), 1),
        ],
    };
    private static readonly IPen CoverEdgePen = new Pen(new SolidColorBrush(Color.FromArgb(180, 245, 158, 11)), 2);
    private static readonly IPen StructLinePen = new Pen(new SolidColorBrush(Color.FromArgb(35, 148, 163, 184)), 1);
    private static readonly IPen HatchPen = new Pen(new SolidColorBrush(Color.FromArgb(20, 255, 255, 255)), 1);
    private static readonly IBrush EnemyBodyFill = new SolidColorBrush(Color.FromArgb(185, 239, 68, 68));
    private static readonly IPen EnemyOutline = new Pen(new SolidColorBrush(Color.Parse("#F87171")), 1.6);
    private static readonly IBrush HeadFill = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush DeadFill = new SolidColorBrush(Color.FromArgb(90, 100, 116, 139));
    private static readonly IPen RingPen = new Pen(new SolidColorBrush(Color.FromArgb(80, 245, 158, 11)), 1.2);
    private static readonly IPen CrosshairPen = new Pen(new SolidColorBrush(Color.Parse("#10B981")), 1.8);
    private static readonly IPen CrosshairMovingPen = new Pen(new SolidColorBrush(Color.Parse("#F59E0B")), 1.8);
    private static readonly IBrush FlashBrush = new RadialGradientBrush
    {
        Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
        GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
        RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
        RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.FromArgb(190, 251, 191, 36), 0),
            new GradientStop(Color.FromArgb(0, 251, 191, 36), 1),
        ],
    };
    private static readonly Typeface Mono = new("JetBrains Mono, Cascadia Mono, Consolas, monospace");

    private readonly DispatcherTimer _timer;
    private readonly HashSet<Key> _keys = [];
    private readonly Stopwatch _contactSw = new();
    private readonly Random _rng = new();

    private SimScenario _scenario = Source2Sim.Scenarios[0];
    private SimSpot _spot = Source2Sim.Scenarios[0].Spots[0];

    // Player camera in normalized POV space: camX (-1.4..1.4), depth (12..34m)
    private double _camX = -0.82;
    private double _depthM = 20.0;
    private double _vx;
    private double _vz;
    private double _hp = 100;
    private double _enemyHp = 100;
    private double _enemyWorldX = 0.25;
    private double _enemyBaseX = 0.25;
    private double _enemyDir = 1;
    private bool _movingTarget;
    private bool _enemyVisible;
    private bool _contactStarted;
    private bool _roundOver;
    private bool _won;
    private int _ammo = 30;
    private double _lastReactionMs;
    private double _flashAlpha;
    private double _hitFeedbackAlpha;
    private bool _lastHitHead;
    private Point _crosshair;
    private bool _hasPointer;
    private string _resultText = "";

    public event Action<string>? HudChanged;

    public EntryArenaControl()
    {
        Focusable = true;
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.None);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => Step();
        ResetRound();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer.Stop();
        _keys.Clear();
    }

    public void SetScenario(string id, bool movingTarget)
    {
        _scenario = Source2Sim.Scenarios.FirstOrDefault(s => s.Id == id) ?? Source2Sim.Scenarios[0];
        _movingTarget = movingTarget;
        ResetRound();
    }

    public void ResetRound()
    {
        _spot = _scenario.Spots[_rng.Next(_scenario.Spots.Length)];
        // Derive deterministic horizontal angle from scenario spot coordinates
        var normX = Math.Clamp((_spot.X - 540.0) / 220.0, -0.55, 0.72);
        _enemyBaseX = normX;
        _enemyWorldX = normX;
        _enemyDir = _rng.Next(2) == 0 ? 1 : -1;
        _camX = -0.82; // Start tucked safely behind left cover wall
        _depthM = 20.0;
        _vx = _vz = 0;
        _hp = 100;
        _enemyHp = 100;
        _ammo = 30;
        _enemyVisible = false;
        _contactStarted = false;
        _roundOver = false;
        _won = false;
        _lastReactionMs = 0;
        _flashAlpha = 0;
        _hitFeedbackAlpha = 0;
        _resultText = "";
        _contactSw.Reset();
        EmitHud();
        InvalidateVisual();
    }

    private void Step()
    {
        double wishX = 0, wishZ = 0;
        if (_keys.Contains(Key.A)) wishX -= 1;
        if (_keys.Contains(Key.D)) wishX += 1;
        if (_keys.Contains(Key.W)) wishZ -= 1;
        if (_keys.Contains(Key.S)) wishZ += 1;

        if (!_roundOver)
        {
            (_vx, _vz) = Source2Sim.StepVelocity(_vx, _vz, wishX, wishZ, Source2Sim.MaxRifleSpeed);
            _camX = Math.Clamp(_camX + (_vx / 215.0) * Source2Sim.FixedDt * 1.45, -1.2, 1.2);
            _depthM = Math.Clamp(_depthM + (_vz / 215.0) * Source2Sim.FixedDt * 8.0, 9.0, 36.0);

            if (_movingTarget)
            {
                _enemyWorldX += _enemyDir * 0.0085;
                if (Math.Abs(_enemyWorldX - _enemyBaseX) > 0.28) _enemyDir *= -1;
            }

            // Cover edge slides with strong parallax relative to camera
            var w = Math.Max(1, Bounds.Width);
            var enemyScreenX = EnemyScreenX(w);
            var coverRightX = CoverRightEdgeX(w);
            _enemyVisible = enemyScreenX > coverRightX + 6;

            if (_enemyVisible && !_contactStarted)
            {
                _contactStarted = true;
                _contactSw.Restart();
            }
            if (_enemyVisible && _contactStarted && _contactSw.ElapsedMilliseconds > 920)
            {
                _hp = Source2Sim.ApplyDamage(_hp, 100, 29, isHead: false, hasHelmet: true);
                _contactSw.Restart();
                if (_hp <= 0)
                {
                    _roundOver = true;
                    _won = false;
                    _resultText = "ELIMINATED · Click or R to retry";
                }
            }
        }

        if (_flashAlpha > 0) _flashAlpha = Math.Max(0, _flashAlpha - 0.18);
        if (_hitFeedbackAlpha > 0) _hitFeedbackAlpha = Math.Max(0, _hitFeedbackAlpha - 0.05);

        EmitHud();
        InvalidateVisual();
    }

    private double EnemyScreenX(double w) => w * 0.5 + (_enemyWorldX - _camX) * (w * 0.42);
    private double CoverRightEdgeX(double w) => w * 0.5 + (-0.28 - _camX * 1.75) * (w * 0.42);
    private double EnemyScale(double h) => Math.Clamp((20.0 / _depthM) * (h / 420.0), 0.42, 1.55);

    private void EmitHud()
    {
        var spd = Math.Sqrt(_vx * _vx + _vz * _vz);
        var acc = Source2Sim.IsAccurate(spd);
        var state = _roundOver
            ? _resultText
            : (_enemyVisible ? $"CONTACT · {_spot.Label}" : "HIDDEN · Strafe right (D) to slice cover");
        HudChanged?.Invoke($"{_scenario.Name}  ·  {_depthM:0.0}m  ·  HP {_hp:0}  ·  {spd:0} u/s {(acc ? "ACC" : "MOV")}  ·  {state}");
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key is Key.W or Key.A or Key.S or Key.D) { _keys.Add(e.Key); e.Handled = true; }
        else if (e.Key == Key.R) { ResetRound(); e.Handled = true; }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        _keys.Remove(e.Key);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        _crosshair = e.GetPosition(this);
        _hasPointer = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (_roundOver) { ResetRound(); return; }
        if (_ammo <= 0) return;

        var pos = e.GetPosition(this);
        _crosshair = pos;
        _hasPointer = true;
        _ammo--;
        _flashAlpha = 1.0;
        GunAudioSynth.PlayShot("ak47");

        var w = Math.Max(1, Bounds.Width);
        var h = Math.Max(1, Bounds.Height);
        var spd = Math.Sqrt(_vx * _vx + _vz * _vz);
        var accurate = Source2Sim.IsAccurate(spd);
        var spread = accurate ? 0.0 : Math.Min(36.0, spd * 0.16);
        var shotX = pos.X + (_rng.NextDouble() * 2 - 1) * spread;
        var shotY = pos.Y + (_rng.NextDouble() * 2 - 1) * spread;

        var ex = EnemyScreenX(w);
        var coverRight = CoverRightEdgeX(w);
        var horizon = h * 0.45;
        var sc = EnemyScale(h);
        var headCenter = new Point(ex, horizon - 4 * sc);
        var torsoRect = new Rect(ex - 20 * sc, horizon + 8 * sc, 40 * sc, 64 * sc);

        bool canSee = shotX > coverRight + 2 && ex > coverRight + 4;
        var headDist = Math.Sqrt(Math.Pow(shotX - headCenter.X, 2) + Math.Pow(shotY - headCenter.Y, 2));
        bool hitHead = canSee && headDist <= 15 * sc;
        bool hitBody = canSee && !hitHead && torsoRect.Contains(new Point(shotX, shotY));

        if (hitHead || hitBody)
        {
            _lastReactionMs = _contactStarted ? _contactSw.Elapsed.TotalMilliseconds : 195;
            _enemyHp = Source2Sim.ApplyDamage(_enemyHp, 100, hitHead ? 100 : 34, hitHead, true);
            _lastHitHead = hitHead;
            _hitFeedbackAlpha = 1.0;
            if (_enemyHp <= 0)
            {
                _roundOver = true;
                _won = true;
                var tier = Source2Sim.MatchRankTier(true, _lastReactionMs, accurate);
                _resultText = $"{(hitHead ? "HEADSHOT" : "KILL")} ({_lastReactionMs:0}ms · {tier.Label}) · Click or R";
            }
        }
        EmitHud();
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w < 10 || h < 10) return;

        var horizon = h * 0.45;
        var vanishX = w * 0.5 - _camX * w * 0.08;

        // 1. Sky / ceiling gradient
        ctx.FillRectangle(SkyBrush, new Rect(0, 0, w, horizon));
        // 2. Floor perspective plane
        ctx.FillRectangle(FloorBrush, new Rect(0, horizon, w, h - horizon));
        // 3. Back wall corridor plane
        ctx.FillRectangle(BackWallBrush, new Rect(0, horizon * 0.42, w, horizon * 0.58 + h * 0.14));

        // 4. Perspective floor grid converging on vanishing point
        for (int i = -8; i <= 8; i++)
        {
            var bottomX = w * 0.5 + i * (w * 0.11) - _camX * 60;
            ctx.DrawLine(StructLinePen, new Point(vanishX, horizon), new Point(bottomX, h));
        }
        for (int r = 1; r <= 6; r++)
        {
            var t = (r * r) / 36.0;
            var fy = horizon + (h - horizon) * t;
            ctx.DrawLine(StructLinePen, new Point(0, fy), new Point(w, fy));
        }

        // Horizon accent line
        ctx.DrawLine(new Pen(new SolidColorBrush(Color.FromArgb(65, 56, 189, 248)), 1), new Point(0, horizon), new Point(w, horizon));

        // Right-hand angled wall (site framing)
        var rightWall = new StreamGeometry();
        using (var gc = rightWall.Open())
        {
            gc.BeginFigure(new Point(w, 0), true);
            gc.LineTo(new Point(w * 0.86 - _camX * 35, horizon * 0.42));
            gc.LineTo(new Point(w * 0.86 - _camX * 35, horizon + h * 0.14));
            gc.LineTo(new Point(w, h));
            gc.EndFigure(true);
        }
        ctx.DrawGeometry(SideWallBrush, StructLinePen, rightWall);

        // 5. Enemy CT/T silhouette (rendered behind foreground cover!)
        var ex = EnemyScreenX(w);
        var sc = EnemyScale(h);
        var headCenter = new Point(ex, horizon - 4 * sc);
        var bodyBrush = _enemyHp > 0 ? EnemyBodyFill : DeadFill;
        if (_enemyHp > 0)
        {
            ctx.DrawEllipse(null, RingPen, headCenter, 22 * sc, 22 * sc);
        }
        // Torso capsule
        var torso = new Rect(ex - 19 * sc, horizon + 8 * sc, 38 * sc, 60 * sc);
        ctx.DrawRectangle(bodyBrush, _enemyHp > 0 ? EnemyOutline : null, torso, 10 * sc, 10 * sc);
        // Legs
        ctx.DrawRectangle(bodyBrush, null, new Rect(ex - 16 * sc, horizon + 68 * sc, 12 * sc, 36 * sc), 3, 3);
        ctx.DrawRectangle(bodyBrush, null, new Rect(ex + 4 * sc, horizon + 68 * sc, 12 * sc, 36 * sc), 3, 3);
        // Head
        ctx.DrawEllipse(bodyBrush, _enemyHp > 0 ? EnemyOutline : null, headCenter, 12.5 * sc, 12.5 * sc);
        if (_enemyHp > 0)
            ctx.DrawEllipse(HeadFill, null, headCenter, 3.6 * sc, 3.6 * sc);

        // Enemy HP bar above head
        if (_enemyHp > 0)
        {
            var bw = 42 * sc;
            var bx = ex - bw * 0.5;
            var by = headCenter.Y - 26 * sc;
            ctx.FillRectangle(new SolidColorBrush(Color.FromArgb(180, 11, 14, 20)), new Rect(bx, by, bw, 4), 2);
            ctx.FillRectangle(new SolidColorBrush(Color.Parse("#EF4444")), new Rect(bx, by, bw * Math.Clamp(_enemyHp / 100.0, 0, 1), 4), 2);
        }

        // 6. Foreground Cover Wall (strong parallax — blocks enemy until you strafe right!)
        var coverRight = CoverRightEdgeX(w);
        if (coverRight > 0)
        {
            var coverRect = new Rect(0, 0, Math.Min(w, coverRight), h);
            ctx.FillRectangle(CoverBodyBrush, coverRect);
            using (ctx.PushClip(coverRect))
            {
                for (double d = -h; d < coverRect.Width + h; d += 22)
                    ctx.DrawLine(HatchPen, new Point(d, 0), new Point(d - h, h));
            }
            ctx.DrawLine(CoverEdgePen, new Point(coverRect.Width, 0), new Point(coverRect.Width, h));
            // Wall label
            var lbl = new FormattedText(_scenario.Name.ToUpperInvariant(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 11, new SolidColorBrush(Color.FromArgb(115, 245, 158, 11)));
            ctx.DrawText(lbl, new Point(Math.Max(14, coverRect.Width - lbl.Width - 16), h * 0.14));
        }

        // 7. Muzzle flash overlay
        if (_flashAlpha > 0.01)
            ctx.FillRectangle(FlashBrush, new Rect(w * 0.58, h * 0.62, 160, 120));

        // 8. Top-left & top-right minimal POV HUD
        var topLeft = new FormattedText($"AMMO {_ammo}/30  ·  {_depthM:0}m  ·  HP {_hp:0}", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 11, new SolidColorBrush(Color.Parse("#C3CBD8")));
        ctx.DrawText(topLeft, new Point(14, 10));

        var spd = Math.Sqrt(_vx * _vx + _vz * _vz);
        var acc = Source2Sim.IsAccurate(spd);
        var badgeCol = _roundOver ? (_won ? "#10B981" : "#EF4444") : acc ? "#10B981" : "#F59E0B";
        var topRightTxt = _roundOver ? (_won ? "ROUND CLEARED" : "ELIMINATED") : (acc ? "STILL · ACCURATE" : $"MOVING {spd:0} u/s");
        var topRight = new FormattedText(topRightTxt, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 11, new SolidColorBrush(Color.Parse(badgeCol)));
        ctx.DrawText(topRight, new Point(w - topRight.Width - 14, 10));

        // Hit marker flash
        if (_hitFeedbackAlpha > 0.02 && _hasPointer)
        {
            var hmPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(_hitFeedbackAlpha * 240), _lastHitHead ? (byte)245 : (byte)255, _lastHitHead ? (byte)158 : (byte)255, _lastHitHead ? (byte)11 : (byte)255)), 2);
            const double o = 6, l = 13;
            ctx.DrawLine(hmPen, _crosshair + new Vector(-l, -l), _crosshair + new Vector(-o, -o));
            ctx.DrawLine(hmPen, _crosshair + new Vector(l, -l), _crosshair + new Vector(o, -o));
            ctx.DrawLine(hmPen, _crosshair + new Vector(-l, l), _crosshair + new Vector(-o, o));
            ctx.DrawLine(hmPen, _crosshair + new Vector(l, l), _crosshair + new Vector(o, o));
        }

        // 9. CS2 dynamic crosshair (expands when moving!)
        var ch = _hasPointer ? _crosshair : new Point(w * 0.5, horizon);
        var gap = acc ? 4.0 : 4.0 + Math.Min(14.0, spd * 0.055);
        var len = 7.0;
        var cp = acc ? CrosshairPen : CrosshairMovingPen;
        ctx.DrawLine(cp, ch + new Vector(-gap - len, 0), ch + new Vector(-gap, 0));
        ctx.DrawLine(cp, ch + new Vector(gap, 0), ch + new Vector(gap + len, 0));
        ctx.DrawLine(cp, ch + new Vector(0, -gap - len), ch + new Vector(0, -gap));
        ctx.DrawLine(cp, ch + new Vector(0, gap), ch + new Vector(0, gap + len));
    }
}
