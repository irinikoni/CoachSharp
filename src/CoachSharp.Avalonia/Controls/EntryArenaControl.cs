using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using CoachSharp.Core.Demos;

namespace CoachSharp.Avalonia.Controls;

/// <summary>
/// Cross-platform Skia 2D Entry Scenarios &amp; Moving-Target Peek Duel arena
/// powered by the pure C# 64 Hz Source2Sim physics engine.
/// </summary>
public sealed class EntryArenaControl : Control
{
    private static readonly IBrush BgBrush = new SolidColorBrush(Color.Parse("#090C12"));
    private static readonly IPen GridMinor = new Pen(new SolidColorBrush(Color.FromArgb(14, 255, 255, 255)), 1);
    private static readonly IPen GridMajor = new Pen(new SolidColorBrush(Color.FromArgb(26, 255, 255, 255)), 1);
    private static readonly IBrush ZoneFill = new SolidColorBrush(Color.FromArgb(20, 56, 189, 248));
    private static readonly IPen ZonePen = new Pen(new SolidColorBrush(Color.FromArgb(120, 56, 189, 248)), 1.5, new DashStyle([5, 4], 0));
    private static readonly IBrush WallFill = new SolidColorBrush(Color.Parse("#171D2A"));
    private static readonly IBrush WallCap = new SolidColorBrush(Color.Parse("#1E2636"));
    private static readonly IPen WallPen = new Pen(new SolidColorBrush(Color.FromArgb(170, 245, 166, 35)), 1.8);
    private static readonly IBrush PlayerBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush EnemyBrush = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly IBrush AmberBrush = new SolidColorBrush(Color.Parse("#F5A623"));
    private static readonly IPen SightPen = new Pen(new SolidColorBrush(Color.FromArgb(180, 245, 166, 35)), 1.8, new DashStyle([5, 4], 0));
    private static readonly IPen TraceHitPen = new Pen(new SolidColorBrush(Color.Parse("#34D399")), 2);
    private static readonly IPen TraceMissPen = new Pen(new SolidColorBrush(Color.Parse("#94A3B8")), 1.6);

    private readonly DispatcherTimer _timer;
    private readonly HashSet<Key> _keys = [];
    private readonly Stopwatch _contactSw = new();
    private readonly Random _rng = new();

    private SimScenario _scenario = Source2Sim.Scenarios[0];
    private SimSpot _spot = Source2Sim.Scenarios[0].Spots[0];
    private double _px, _py, _vx, _vy, _hp = 100, _enemyHp = 100;
    private bool _enemyVisible, _contactStarted, _roundOver, _won;
    private double _enemyX, _enemyY, _enemyBaseX, _enemyDir = 1;
    private bool _movingTarget;
    private Point _aim = new(400, 260);
    private (Point A, Point B, bool Hit, double Alpha)? _trace;
    private double _lastReactionMs;

    public event Action<string>? HudChanged;

    public EntryArenaControl()
    {
        Focusable = true;
        ClipToBounds = true;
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
        _px = _scenario.SpawnX;
        _py = _scenario.SpawnY;
        _vx = _vy = 0;
        _hp = 100;
        _enemyHp = 100;
        _enemyX = _enemyBaseX = _spot.X;
        _enemyY = _spot.Y;
        _enemyDir = 1;
        _enemyVisible = false;
        _contactStarted = false;
        _roundOver = false;
        _won = false;
        _trace = null;
        _lastReactionMs = 0;
        _contactSw.Reset();
        EmitHud();
        InvalidateVisual();
    }

    private void Step()
    {
        double wishX = 0, wishY = 0;
        if (_keys.Contains(Key.A)) wishX -= 1;
        if (_keys.Contains(Key.D)) wishX += 1;
        if (_keys.Contains(Key.W)) wishY -= 1;
        if (_keys.Contains(Key.S)) wishY += 1;

        if (!_roundOver)
        {
            (_vx, _vy) = Source2Sim.StepVelocity(_vx, _vy, wishX, wishY, Source2Sim.MaxRifleSpeed);
            (_px, _py) = Source2Sim.MoveWithSlide(_px, _py, _vx * Source2Sim.FixedDt, _vy * Source2Sim.FixedDt, _scenario.Walls);
            if (_movingTarget)
            {
                _enemyX += _enemyDir * 1.4;
                if (Math.Abs(_enemyX - _enemyBaseX) > 42) _enemyDir *= -1;
            }
            _enemyVisible = Source2Sim.HasLineOfSight(_px, _py, _enemyX, _enemyY, _scenario.Walls);
            if (_enemyVisible && !_contactStarted)
            {
                _contactStarted = true;
                _contactSw.Restart();
            }
            if (_contactStarted && _contactSw.ElapsedMilliseconds > 950)
            {
                _hp = Source2Sim.ApplyDamage(_hp, 100, 28, isHead: false, hasHelmet: true);
                _contactSw.Restart();
                if (_hp <= 0) { _roundOver = true; _won = false; }
            }
        }

        if (_trace is { Alpha: > 0.02 } tr)
            _trace = (tr.A, tr.B, tr.Hit, tr.Alpha - 0.06);
        else
            _trace = null;

        EmitHud();
        InvalidateVisual();
    }

    private void EmitHud()
    {
        var spd = Math.Sqrt(_vx * _vx + _vy * _vy);
        var acc = Source2Sim.IsAccurate(spd);
        var stateTxt = _roundOver
            ? (_won ? $"CLEARED ({_lastReactionMs:0}ms · {Source2Sim.MatchRankTier(true, _lastReactionMs, acc).Label})" : "ELIMINATED · Click Reset")
            : (_enemyVisible ? $"CONTACT · {_spot.Label}" : "HIDDEN · Use W/A/S/D to slice");
        HudChanged?.Invoke($"{_scenario.Name} | HP {_hp:0} | {spd:0} u/s {(acc ? "ACC" : "MOV")} | {stateTxt}");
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
        _aim = e.GetPosition(this);
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        Focus();
        if (_roundOver) { ResetRound(); return; }
        GunAudioSynth.PlayShot("ak47");
        var sx = Bounds.Width / 800.0;
        var sy = Bounds.Height / 520.0;
        var mx = e.GetPosition(this).X / Math.Max(0.1, sx);
        var my = e.GetPosition(this).Y / Math.Max(0.1, sy);
        bool los = Source2Sim.HasLineOfSight(_px, _py, _enemyX, _enemyY, _scenario.Walls);
        var dist = Math.Sqrt(Math.Pow(mx - _enemyX, 2) + Math.Pow(my - _enemyY, 2));
        bool hit = los && dist <= 22;
        if (hit)
        {
            _lastReactionMs = _contactStarted ? _contactSw.Elapsed.TotalMilliseconds : 210;
            bool hs = dist <= 10;
            _enemyHp = Source2Sim.ApplyDamage(_enemyHp, 100, 36, hs, true);
            if (_enemyHp <= 0) { _roundOver = true; _won = true; }
        }
        _trace = (new Point(_px, _py), new Point(mx, my), hit, 1.0);
        EmitHud();
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        ctx.FillRectangle(BgBrush, new Rect(Bounds.Size));
        var sx = Bounds.Width / 800.0;
        var sy = Bounds.Height / 520.0;
        Point P(double x, double y) => new(x * sx, y * sy);

        for (double gx = 40; gx < 800; gx += 40)
            ctx.DrawLine(gx % 160 == 0 ? GridMajor : GridMinor, P(gx, 0), P(gx, 520));
        for (double gy = 40; gy < 520; gy += 40)
            ctx.DrawLine(gy % 160 == 0 ? GridMajor : GridMinor, P(0, gy), P(800, gy));

        foreach (var z in _scenario.SiteZones)
            ctx.DrawRectangle(ZoneFill, ZonePen, new Rect(z.X * sx, z.Y * sy, z.W * sx, z.H * sy), 4, 4);

        foreach (var w in _scenario.Walls)
        {
            var r = new Rect(w.X * sx, w.Y * sy, w.W * sx, w.H * sy);
            ctx.DrawRectangle(WallFill, WallPen, r, 2, 2);
            ctx.DrawRectangle(WallCap, null, r.Deflate(4), 1, 1);
        }

        if (_roundOver)
            ctx.DrawLine(SightPen, P(_px, _py), P(_enemyX, _enemyY));

        if (_enemyVisible || _roundOver)
        {
            ctx.DrawEllipse(_enemyHp > 0 ? EnemyBrush : Brushes.Gray, null, P(_enemyX, _enemyY), 13 * sx, 13 * sy);
            ctx.DrawEllipse(AmberBrush, null, P(_enemyX, _enemyY), 4 * sx, 4 * sy);
        }

        if (_trace is { } tr)
            ctx.DrawLine(tr.Hit ? TraceHitPen : TraceMissPen, P(tr.A.X, tr.A.Y), P(tr.B.X, tr.B.Y));

        ctx.DrawEllipse(PlayerBrush, null, P(_px, _py), 12 * sx, 12 * sy);
        ctx.DrawLine(new Pen(PlayerBrush, 1.5), P(_px, _py), _aim);
    }
}
