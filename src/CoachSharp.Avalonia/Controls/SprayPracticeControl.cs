using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace CoachSharp.Avalonia.Controls;

/// <summary>
/// Cross-platform Skia 2D Spray Practice canvas (works on Windows &amp; Linux, no WebView).
/// </summary>
public sealed class SprayPracticeControl : Control
{
    public sealed record PatternSpec(string Name, int Rpm, bool Official, (double X, double Y)[] Steps);

    public static readonly Dictionary<string, PatternSpec> Patterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ak47"] = new("AK-47", 600, true, [
            (0,0),(0,14),(0,30),(1,48),(0,66),(-2,82),(-4,92),(-10,96),(-18,98),(-28,96),
            (-24,98),(-10,100),(10,100),(26,98),(34,94),(30,94),(18,96),(4,98),(-12,96),(-26,94),
        ]),
        ["m4a4"] = new("M4A4", 666, true, [
            (0,0),(0,12),(0,26),(1,42),(0,58),(-2,72),(-6,80),(-14,82),(-20,82),(-16,84),
            (-6,86),(8,86),(20,84),(26,82),(22,82),(10,84),(-4,84),(-18,82),(-22,80),(-14,78),
        ]),
        ["m4a1s"] = new("M4A1-S", 600, true, [
            (0,0),(0,10),(0,22),(1,36),(0,50),(-1,62),(-4,70),(-10,72),(-14,72),(-10,74),
            (-2,76),(8,76),(16,74),(18,72),(14,72),(6,74),(-4,74),(-12,72),
        ]),
        ["galilar"] = new("Galil AR", 666, false, [
            (0,0),(0,12),(1,26),(0,42),(-2,58),(-6,72),(-12,80),(-18,82),(-12,84),(2,84),
            (14,82),(24,80),(20,78),(8,80),(-6,80),(-18,78),
        ]),
        ["famas"] = new("FAMAS", 666, false, [
            (0,0),(0,12),(-1,26),(0,40),(2,54),(6,64),(10,70),(6,72),(-4,74),(-16,74),(-20,72),(-12,72),(2,74),
        ]),
        ["mp9"] = new("MP9", 857, false, [
            (0,0),(0,10),(2,22),(4,36),(2,50),(-4,62),(-12,68),(-16,68),(-10,70),(4,70),(16,68),(20,66),
        ]),
    };

    private static readonly IBrush BgBrush = new SolidColorBrush(Color.Parse("#0B0E14"));
    private static readonly IPen GridPen = new Pen(new SolidColorBrush(Color.FromArgb(40, 148, 163, 184)), 1);
    private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Color.FromArgb(140, 79, 209, 197)), 2, new DashStyle([4, 4], 0));
    private static readonly IBrush HitBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush MissBrush = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly IBrush TargetBrush = new SolidColorBrush(Color.FromArgb(45, 52, 211, 153));
    private static readonly IPen TargetPen = new Pen(new SolidColorBrush(Color.FromArgb(160, 52, 211, 153)), 1.5);

    private string _weapon = "ak47";
    private bool _firing;
    private int _shotIdx;
    private Point _start;
    private Point _cursor;
    private readonly List<(Point Pt, bool Hit)> _shots = [];
    private readonly Stopwatch _sw = new();
    private readonly DispatcherTimer _timer;

    public event Action<string>? StatusChanged;

    public SprayPracticeControl()
    {
        ClipToBounds = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => OnTick();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _firing = false;
        _timer.Stop();
    }

    public void SetWeapon(string weapon)
    {
        _weapon = Patterns.ContainsKey(weapon) ? weapon : "ak47";
        Reset();
    }

    public void Reset()
    {
        _firing = false;
        _timer.Stop();
        _shots.Clear();
        _shotIdx = 0;
        InvalidateVisual();
        var spec = Patterns[_weapon];
        StatusChanged?.Invoke($"{spec.Name} · {spec.Rpm} RPM · {(spec.Official ? "Measured CS2" : "Community-sourced")} · Hold left mouse & pull down");
    }

    private void OnTick()
    {
        if (!_firing) return;
        var spec = Patterns[_weapon];
        var intervalMs = 60_000.0 / spec.Rpm;
        var expected = Math.Min(spec.Steps.Length, (int)(_sw.Elapsed.TotalMilliseconds / intervalMs) + 1);
        while (_shotIdx < expected)
        {
            var step = spec.Steps[_shotIdx];
            // Bullet lands where recoil kicks minus user pull-down compensation
            var pullX = _cursor.X - _start.X;
            var pullY = _cursor.Y - _start.Y;
            var land = new Point(_start.X + step.X * 1.4 + pullX, _start.Y - step.Y * 1.4 + pullY);
            var dist = Math.Sqrt(Math.Pow(land.X - _start.X, 2) + Math.Pow(land.Y - _start.Y, 2));
            _shots.Add((land, dist <= 28));
            GunAudioSynth.PlayShot(_weapon);
            _shotIdx++;
        }
        if (_shotIdx >= spec.Steps.Length)
        {
            _firing = false;
            _timer.Stop();
            var hits = _shots.Count(s => s.Hit);
            StatusChanged?.Invoke($"{spec.Name} complete: {hits}/{_shots.Count} on target ({(hits * 100.0 / Math.Max(1, _shots.Count)):0}%) · Release or click to retry");
        }
        InvalidateVisual();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) return;
        _start = e.GetPosition(this);
        _cursor = _start;
        _shots.Clear();
        _shotIdx = 0;
        _firing = true;
        _sw.Restart();
        _timer.Start();
        OnTick();
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (_firing)
        {
            _cursor = e.GetPosition(this);
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (!_firing) return;
        _firing = false;
        _timer.Stop();
        var hits = _shots.Count(s => s.Hit);
        StatusChanged?.Invoke($"{Patterns[_weapon].Name}: {hits}/{_shots.Count} on target ({(hits * 100.0 / Math.Max(1, _shots.Count)):0}%)");
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        ctx.FillRectangle(BgBrush, new Rect(Bounds.Size));
        for (double x = 40; x < Bounds.Width; x += 40)
            ctx.DrawLine(GridPen, new Point(x, 0), new Point(x, Bounds.Height));
        for (double y = 40; y < Bounds.Height; y += 40)
            ctx.DrawLine(GridPen, new Point(0, y), new Point(Bounds.Width, y));

        var origin = _shots.Count > 0 || _firing ? _start : new Point(Bounds.Width / 2, Bounds.Height * 0.34);
        ctx.DrawEllipse(TargetBrush, TargetPen, origin, 28, 28);
        ctx.DrawEllipse(null, TargetPen, origin, 10, 10);

        var spec = Patterns[_weapon];
        Point? prev = null;
        foreach (var step in spec.Steps)
        {
            var gp = new Point(origin.X - step.X * 1.4, origin.Y + step.Y * 1.4);
            if (prev.HasValue) ctx.DrawLine(GuidePen, prev.Value, gp);
            prev = gp;
        }

        foreach (var (pt, hit) in _shots)
            ctx.DrawEllipse(hit ? HitBrush : MissBrush, null, pt, 4, 4);
    }
}
