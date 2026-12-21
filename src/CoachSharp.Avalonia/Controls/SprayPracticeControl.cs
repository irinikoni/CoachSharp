using System.Diagnostics;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;

namespace CoachSharp.Avalonia.Controls;

public sealed record SprayStats(double HitPct, int Hits, int Total, int AmmoLeft, double AvgErrPx);

/// <summary>
/// Cross-platform Skia 2D Spray Practice canvas matching the WebView2 target silhouette,
/// angular-radius rings, distance scaling, and dashed recoil ghost curve.
/// </summary>
public sealed class SprayPracticeControl : Control
{
    public sealed record PatternSpec(string Name, int Rpm, int MagSize, bool Official, (double X, double Y)[] Steps);

    public static readonly Dictionary<string, PatternSpec> Patterns = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ak47"] = new("AK-47", 600, 30, true, [
            (0,0),(0,14),(0,30),(1,48),(0,66),(-2,82),(-4,92),(-10,96),(-18,98),(-28,96),
            (-24,98),(-10,100),(10,100),(26,98),(34,94),(30,94),(18,96),(4,98),(-12,96),(-26,94),
        ]),
        ["m4a1s"] = new("M4A1-S", 600, 20, true, [
            (0,0),(0,10),(0,22),(1,36),(0,50),(-1,62),(-4,70),(-10,72),(-14,72),(-10,74),
            (-2,76),(8,76),(16,74),(18,72),(14,72),(6,74),(-4,74),(-12,72),
        ]),
        ["m4a4"] = new("M4A4", 666, 30, true, [
            (0,0),(0,12),(0,26),(1,42),(0,58),(-2,72),(-6,80),(-14,82),(-20,82),(-16,84),
            (-6,86),(8,86),(20,84),(26,82),(22,82),(10,84),(-4,84),(-18,82),(-22,80),(-14,78),
        ]),
        ["galilar"] = new("Galil AR", 666, 35, false, [
            (0,0),(0,12),(1,26),(0,42),(-2,58),(-6,72),(-12,80),(-18,82),(-12,84),(2,84),
            (14,82),(24,80),(20,78),(8,80),(-6,80),(-18,78),
        ]),
        ["famas"] = new("FAMAS", 666, 25, false, [
            (0,0),(0,12),(-1,26),(0,40),(2,54),(6,64),(10,70),(6,72),(-4,74),(-16,74),(-20,72),(-12,72),(2,74),
        ]),
        ["mp9"] = new("MP9", 857, 30, false, [
            (0,0),(0,10),(2,22),(4,36),(2,50),(-4,62),(-12,68),(-16,68),(-10,70),(4,70),(16,68),(20,66),
        ]),
    };

    private static readonly IBrush BgBrush = new SolidColorBrush(Color.Parse("#080B10"));
    private static readonly IPen GridMinor = new Pen(new SolidColorBrush(Color.FromArgb(16, 255, 255, 255)), 1);
    private static readonly IPen GridMajor = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 1);
    private static readonly IPen GuidePen = new Pen(new SolidColorBrush(Color.FromArgb(145, 56, 189, 248)), 1.6, new DashStyle([4, 4], 0));
    private static readonly IBrush HitBrush = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush MissBrush = new SolidColorBrush(Color.Parse("#EF4444"));
    private static readonly IBrush TargetFill = new SolidColorBrush(Color.FromArgb(34, 16, 185, 129));
    private static readonly IPen TargetPen = new Pen(new SolidColorBrush(Color.FromArgb(170, 16, 185, 129)), 1.4);
    private static readonly IPen OuterRingPen = new Pen(new SolidColorBrush(Color.FromArgb(95, 245, 158, 11)), 1.3);
    private static readonly IBrush HeadDotBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly Typeface Mono = new("JetBrains Mono, Cascadia Mono, Consolas, monospace");

    private string _weapon = "ak47";
    private int _distanceM = 16;
    private bool _showGhost = true;
    private bool _firing;
    private int _shotIdx;
    private Point _start;
    private Point _cursor;
    private readonly List<(Point Pt, bool Hit, double Err)> _shots = [];
    private readonly Stopwatch _sw = new();
    private readonly DispatcherTimer _timer;

    public event Action<string>? StatusChanged;
    public event Action<SprayStats>? StatsChanged;

    public SprayPracticeControl()
    {
        ClipToBounds = true;
        Cursor = new Cursor(StandardCursorType.Cross);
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

    public void SetDistance(int meters)
    {
        _distanceM = Math.Clamp(meters, 8, 40);
        Reset();
    }

    public void SetShowGhost(bool show)
    {
        _showGhost = show;
        InvalidateVisual();
    }

    public void Reset()
    {
        _firing = false;
        _timer.Stop();
        _shots.Clear();
        _shotIdx = 0;
        var spec = Patterns[_weapon];
        StatsChanged?.Invoke(new SprayStats(0, 0, spec.Steps.Length, spec.MagSize, 0));
        StatusChanged?.Invoke($"{spec.Name} · {_distanceM}m · {spec.Rpm} RPM · Hold left mouse & pull down");
        InvalidateVisual();
    }

    private double TargetScale() => Math.Clamp(16.0 / _distanceM, 0.55, 1.55);

    private void OnTick()
    {
        if (!_firing) return;
        var spec = Patterns[_weapon];
        var intervalMs = 60_000.0 / spec.Rpm;
        var expected = Math.Min(spec.Steps.Length, (int)(_sw.Elapsed.TotalMilliseconds / intervalMs) + 1);
        var hitRadius = 28.0 * TargetScale();
        while (_shotIdx < expected)
        {
            var step = spec.Steps[_shotIdx];
            var pullX = _cursor.X - _start.X;
            var pullY = _cursor.Y - _start.Y;
            var land = new Point(_start.X + step.X * 1.45 + pullX, _start.Y - step.Y * 1.45 + pullY);
            var dist = Math.Sqrt(Math.Pow(land.X - _start.X, 2) + Math.Pow(land.Y - _start.Y, 2));
            _shots.Add((land, dist <= hitRadius, dist));
            GunAudioSynth.PlayShot(_weapon);
            _shotIdx++;
        }

        var hits = _shots.Count(s => s.Hit);
        var avgErr = _shots.Count > 0 ? _shots.Average(s => s.Err) : 0;
        StatsChanged?.Invoke(new SprayStats(_shots.Count > 0 ? hits * 100.0 / _shots.Count : 0, hits, spec.Steps.Length, Math.Max(0, spec.MagSize - _shotIdx), avgErr));

        if (_shotIdx >= spec.Steps.Length)
        {
            _firing = false;
            _timer.Stop();
            StatusChanged?.Invoke($"{spec.Name} complete: {hits}/{_shots.Count} hit ({(hits * 100.0 / Math.Max(1, _shots.Count)):0}%) · Click to retry");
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
        StatusChanged?.Invoke($"{Patterns[_weapon].Name}: {hits}/{_shots.Count} hit ({(hits * 100.0 / Math.Max(1, _shots.Count)):0}%)");
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        var w = Bounds.Width;
        var h = Bounds.Height;
        ctx.FillRectangle(BgBrush, new Rect(Bounds.Size));

        for (double x = 36; x < w; x += 36)
            ctx.DrawLine(((int)x % 144 == 0) ? GridMajor : GridMinor, new Point(x, 0), new Point(x, h));
        for (double y = 36; y < h; y += 36)
            ctx.DrawLine(((int)y % 144 == 0) ? GridMajor : GridMinor, new Point(0, y), new Point(w, y));

        var origin = _shots.Count > 0 || _firing ? _start : new Point(w * 0.5, h * 0.42);
        var sc = TargetScale();

        // Outer angular-radius ring + torso silhouette + head circle (matches Screenshot 2)
        ctx.DrawEllipse(null, OuterRingPen, origin, 38 * sc, 38 * sc);
        var torso = new Rect(origin.X - 24 * sc, origin.Y + 12 * sc, 48 * sc, 62 * sc);
        ctx.DrawRectangle(TargetFill, TargetPen, torso, 12 * sc, 12 * sc);
        ctx.DrawEllipse(TargetFill, TargetPen, origin, 10 * sc, 10 * sc);
        ctx.DrawEllipse(HeadDotBrush, null, origin, 3.2 * sc, 3.2 * sc);

        // Ghost recoil curve
        var spec = Patterns[_weapon];
        if (_showGhost)
        {
            Point? prev = null;
            foreach (var step in spec.Steps)
            {
                var gp = new Point(origin.X - step.X * 1.45, origin.Y + step.Y * 1.45);
                if (prev.HasValue) ctx.DrawLine(GuidePen, prev.Value, gp);
                prev = gp;
            }
        }

        foreach (var (pt, hit, _) in _shots)
            ctx.DrawEllipse(hit ? HitBrush : MissBrush, null, pt, 4, 4);

        // Minimal HUD matching Screenshot 2
        var ammoTxt = new FormattedText($"AMMO {Math.Max(0, spec.MagSize - _shotIdx)}/{spec.MagSize} · {_distanceM}m", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 11, new SolidColorBrush(Color.Parse("#8792A4")));
        ctx.DrawText(ammoTxt, new Point(12, 9));

        var rTxt = new FormattedText(_firing ? "FIRING · COMPENSATE" : "CLICK & HOLD TO SPRAY", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Mono, 10.5, new SolidColorBrush(Color.Parse(_firing ? "#F59E0B" : "#10B981")));
        ctx.DrawText(rTxt, new Point(w - rTxt.Width - 12, 9));
    }
}
