using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using CoachSharp.Core.Demos;

namespace CoachSharp.Avalonia.Controls;

public sealed class RadarSpec(string file, double posX, double posY, double scale, string? lowerFile = null, int? splitZ = null)
{
    public string File { get; } = file;
    public double PosX { get; } = posX;
    public double PosY { get; } = posY;
    public double Scale { get; } = scale;
    public string? LowerFile { get; } = lowerFile;
    public int? SplitZ { get; } = splitZ;
}

public sealed record SmokeLineup(string Name, string Side, string Kind, double Sx, double Sy, double Tx, double Ty, string Aim);

public sealed class RadarMapControl : Control
{
    public static readonly Dictionary<string, SmokeLineup[]> SmokeLineups = new(StringComparer.OrdinalIgnoreCase)
    {
        ["de_mirage"] =
        [
            new("Window", "T", "Jump-throw", 878, 342, 468, 452, "From T Spawn trashcan, aim bottom-right of antenna frame"),
            new("Stairs", "T", "Stand", 702, 690, 528, 618, "On T Roof ledge, aim between middle stair & wall crease"),
            new("Jungle", "T", "Stand", 702, 690, 468, 642, "On T Roof, aim top corner of left wall recess"),
            new("CT Spawn", "T", "Jump-throw", 745, 675, 422, 782, "Back against T Roof pillars, aim middle of wood beam"),
            new("A Ramp", "CT", "Stand", 486, 668, 672, 676, "Bank off ramp wall from Stairs/Ticket"),
        ],
        ["de_dust2"] =
        [
            new("Xbox", "T", "Jump-throw", 382, 816, 446, 456, "Back corner of T Spawn, aim top corner of arch"),
            new("CT Spawn", "T", "Stand", 688, 614, 544, 266, "Long corner crate, bank off A site wall edge"),
            new("Long Cross", "T", "Stand", 726, 552, 688, 292, "Behind blue/pit wall, throw deep across Long corner"),
        ],
        ["de_inferno"] =
        [
            new("Coffins", "T", "Stand", 348, 492, 374, 214, "Wood pile top of Banana, aim dark roof corner"),
            new("CT Spawn", "T", "Stand", 348, 492, 482, 238, "Banana log, aim top-left of chimney wire"),
            new("Banana Deep", "CT", "Run-throw", 468, 256, 368, 542, "Early CT round start off right wall arch"),
        ],
        ["de_anubis"] =
        [
            new("Connector", "T", "Jump-throw", 492, 804, 488, 488, "Bridge corner, aim right edge of stone ornament"),
            new("A Heaven", "T", "Stand", 696, 590, 690, 312, "A Main wall seam, aim mid window frame"),
        ],
        ["de_nuke"] =
        [
            new("Garage", "T", "Jump-throw", 362, 690, 562, 618, "T Spawn truck corner, aim right corner of silo"),
            new("Outside Cross", "T", "Jump-throw", 382, 668, 602, 556, "T Roof rail, aim corner of AC unit"),
        ],
    };

    private static readonly IPen LineupTPen = new Pen(new SolidColorBrush(Color.FromArgb(215, 245, 166, 35)), 2.0, new DashStyle([6, 4], 0));
    private static readonly IPen LineupCtPen = new Pen(new SolidColorBrush(Color.FromArgb(215, 56, 189, 248)), 2.0, new DashStyle([6, 4], 0));
    private static readonly IBrush SmokeCloudFill = new SolidColorBrush(Color.FromArgb(56, 56, 189, 248));
    private static readonly IPen SmokeCloudPen = new Pen(new SolidColorBrush(Color.FromArgb(190, 56, 189, 248)), 1.6);
    private bool _showLineups;
    public static readonly Dictionary<string, RadarSpec> Radars = new(StringComparer.OrdinalIgnoreCase)
    {
        ["de_dust2"] = new("de_dust2.webp", -2476, 3239, 4.4),
        ["de_mirage"] = new("de_mirage.webp", -3230, 1713, 5.0),
        ["de_inferno"] = new("de_inferno.webp", -2087, 3870, 4.9),
        ["de_nuke"] = new("de_nuke.webp", -3453, 2887, 7.0, "de_nuke_lower.webp", -495),
        ["de_ancient"] = new("de_ancient.webp", -2953, 2164, 5.0),
        ["de_anubis"] = new("de_anubis.webp", -2796, 3328, 5.22),
        ["de_overpass"] = new("de_overpass.webp", -4831, 1781, 5.2),
        ["de_vertigo"] = new("de_vertigo.webp", -3168, 1762, 4.0, "de_vertigo_lower.webp", 11700),
        ["de_train"] = new("de_train.webp", -2308, 2078, 4.082077),
        ["de_cache"] = new("de_cache.webp", -2000, 3250, 5.5),
        ["cs_office"] = new("cs_office.webp", -1838, 1858, 4.1),
        ["cs_italy"] = new("cs_italy.webp", -2647, 2592, 4.6),
    };

    private static readonly IBrush BgBrush = new SolidColorBrush(Color.Parse("#0B0E14"));
    private static readonly IBrush KillBrush = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush DeathBrush = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly IBrush FlashBrush = new SolidColorBrush(Color.Parse("#F5A623"));
    private static readonly IBrush SmokeBrush = new SolidColorBrush(Color.Parse("#4FD1C5"));
    private static readonly IPen DotStroke = new Pen(new SolidColorBrush(Color.FromArgb(210, 11, 14, 20)), 1.6);
    private static readonly IPen SelectedPen = new Pen(Brushes.White, 2.5);
    private static readonly IPen SightPen = new Pen(new SolidColorBrush(Color.FromArgb(180, 245, 166, 35)), 2.0);

    private Bitmap? _bitmap;
    private string _loadedAsset = "";
    private string _map = "";
    private string _level = "all";
    private List<CoachHeatmapPoint> _points = [];
    private CoachHeatmapPoint? _selected;
    private double _zoom = 1.0;
    private double _panX;
    private double _panY;
    private bool _dragging;
    private Point _lastDrag;
    private bool _dragMoved;

    public event Action<CoachHeatmapPoint?>? PointSelected;

    public RadarMapControl()
    {
        ClipToBounds = true;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _bitmap?.Dispose();
        _bitmap = null;
        _loadedAsset = "";
    }

    public void SetShowLineups(bool show)
    {
        _showLineups = show;
        InvalidateVisual();
    }

    public void SetData(string map, string level, IReadOnlyList<CoachHeatmapPoint> points, bool resetView)
    {
        _map = map;
        _level = level;
        _points = points.ToList();
        if (resetView)
        {
            _zoom = 1.0;
            _panX = 0;
            _panY = 0;
            _selected = null;
        }
        LoadBitmap();
        InvalidateVisual();
    }

    private void LoadBitmap()
    {
        if (!Radars.TryGetValue(_map, out var spec))
        {
            _bitmap?.Dispose();
            _bitmap = null;
            _loadedAsset = "";
            return;
        }
        var file = (_level == "lower" && spec.LowerFile != null) ? spec.LowerFile : spec.File;
        var uri = $"avares://CoachSharp/Assets/radars/{file}";
        if (uri == _loadedAsset) return;
        _bitmap?.Dispose();
        _bitmap = null;
        _loadedAsset = uri;
        try
        {
            using var stream = AssetLoader.Open(new Uri(uri));
            _bitmap = new Bitmap(stream);
        }
        catch { }
    }

    private (Rect dest, double scale) GetMapTransform()
    {
        var side = Math.Max(100, Math.Min(Bounds.Width, Bounds.Height));
        var zoomed = side * _zoom;
        var baseX = (Bounds.Width - side) / 2.0;
        var baseY = (Bounds.Height - side) / 2.0;
        var maxPan = Math.Max(0, zoomed - side);
        _panX = Math.Clamp(_panX, -maxPan, 0);
        _panY = Math.Clamp(_panY, -maxPan, 0);
        var dest = new Rect(baseX + _panX, baseY + _panY, zoomed, zoomed);
        return (dest, zoomed / 1024.0);
    }

    private Point WorldToScreen(int wx, int wy, RadarSpec spec, Rect dest, double s)
    {
        var rx = Math.Clamp((wx - spec.PosX) / spec.Scale, 0, 1024);
        var ry = Math.Clamp((spec.PosY - wy) / spec.Scale, 0, 1024);
        return new Point(dest.X + rx * s, dest.Y + ry * s);
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        ctx.FillRectangle(BgBrush, new Rect(Bounds.Size));
        if (!Radars.TryGetValue(_map, out var spec)) return;

        var (dest, s) = GetMapTransform();
        if (_bitmap != null)
            ctx.DrawImage(_bitmap, dest);

        if (_showLineups && SmokeLineups.TryGetValue(_map, out var lineups))
        {
            foreach (var l in lineups)
            {
                var sp = new Point(dest.X + l.Sx * s, dest.Y + l.Sy * s);
                var tp = new Point(dest.X + l.Tx * s, dest.Y + l.Ty * s);
                var mp = new Point((sp.X + tp.X) * 0.5, Math.Min(sp.Y, tp.Y) - 42 * s);
                var pen = l.Side == "CT" ? LineupCtPen : LineupTPen;
                var geo = new StreamGeometry();
                using (var gc = geo.Open())
                {
                    gc.BeginFigure(sp, false);
                    gc.QuadraticBezierTo(mp, tp);
                }
                ctx.DrawGeometry(null, pen, geo);
                ctx.DrawEllipse(BgBrush, pen, sp, Math.Max(4, 7 * s), Math.Max(4, 7 * s));
                ctx.DrawEllipse(SmokeCloudFill, SmokeCloudPen, tp, Math.Max(10, 22 * s), Math.Max(10, 22 * s));
            }
        }

        if (_selected is { OtherX: not null, OtherY: not null } sel)
        {
            var p1 = WorldToScreen(sel.X, sel.Y, spec, dest, s);
            var p2 = WorldToScreen(sel.OtherX.Value, sel.OtherY.Value, spec, dest, s);
            ctx.DrawLine(SightPen, p1, p2);
            ctx.DrawEllipse(null, SightPen, p2, 6, 6);
        }

        foreach (var p in _points)
        {
            var pt = WorldToScreen(p.X, p.Y, spec, dest, s);
            var r = p.Kind is "k" or "d" ? 6.0 : 4.5;
            var brush = p.Kind switch
            {
                "k" => KillBrush,
                "d" => DeathBrush,
                "f" => FlashBrush,
                _ => SmokeBrush,
            };
            var isSel = ReferenceEquals(p, _selected);
            ctx.DrawEllipse(brush, isSel ? SelectedPen : DotStroke, pt, isSel ? r + 2.5 : r, isSel ? r + 2.5 : r);
        }
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        var oldZoom = _zoom;
        _zoom = Math.Clamp(_zoom * (e.Delta.Y > 0 ? 1.25 : 0.8), 1.0, 5.0);
        if (Math.Abs(_zoom - oldZoom) > 0.001)
        {
            var side = Math.Max(100, Math.Min(Bounds.Width, Bounds.Height));
            var ratio = _zoom / oldZoom;
            _panX = _panX * ratio - (side * (ratio - 1)) * 0.5;
            _panY = _panY * ratio - (side * (ratio - 1)) * 0.5;
            InvalidateVisual();
        }
        e.Handled = true;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        _dragging = true;
        _dragMoved = false;
        _lastDrag = e.GetPosition(this);
        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_dragging) return;
        var pos = e.GetPosition(this);
        var dx = pos.X - _lastDrag.X;
        var dy = pos.Y - _lastDrag.Y;
        if (Math.Abs(dx) + Math.Abs(dy) > 2) _dragMoved = true;
        _panX += dx;
        _panY += dy;
        _lastDrag = pos;
        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _dragging = false;
        e.Pointer.Capture(null);
        if (!_dragMoved && Radars.TryGetValue(_map, out var spec))
        {
            var pos = e.GetPosition(this);
            var (dest, s) = GetMapTransform();
            CoachHeatmapPoint? best = null;
            double bestDist = 14.0;
            foreach (var p in _points)
            {
                var pt = WorldToScreen(p.X, p.Y, spec, dest, s);
                var d = Math.Sqrt(Math.Pow(pt.X - pos.X, 2) + Math.Pow(pt.Y - pos.Y, 2));
                if (d < bestDist)
                {
                    bestDist = d;
                    best = p;
                }
            }
            _selected = best;
            InvalidateVisual();
            PointSelected?.Invoke(_selected);
        }
    }
}
