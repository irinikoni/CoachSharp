using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CoachSharp.Avalonia.Controls;

public sealed class SparklineControl : Control
{
    private static readonly IPen FlatPen = new Pen(new SolidColorBrush(Color.FromArgb(40, 148, 163, 184)), 1, new DashStyle([3, 3], 0));
    private double[] _values = [];
    private Color _color = Color.Parse("#F59E0B");
    private IBrush _dotBrush = new SolidColorBrush(Color.Parse("#F59E0B"));
    private IBrush _haloBrush = new SolidColorBrush(Color.FromArgb(55, 245, 158, 11));
    private IBrush _fillBrush = new LinearGradientBrush
    {
        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
        EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
        GradientStops =
        [
            new GradientStop(Color.FromArgb(42, 245, 158, 11), 0),
            new GradientStop(Color.FromArgb(0, 245, 158, 11), 1),
        ],
    };
    private IPen _linePen = new Pen(new SolidColorBrush(Color.Parse("#F59E0B")), 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    private bool _invert;

    public void SetSeries(IReadOnlyList<double> values, string hexColor, bool invert = false)
    {
        _values = values.Where(double.IsFinite).ToArray();
        _color = Color.Parse(hexColor);
        _dotBrush = new SolidColorBrush(_color);
        _haloBrush = new SolidColorBrush(Color.FromArgb(58, _color.R, _color.G, _color.B));
        _fillBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(36, _color.R, _color.G, _color.B), 0),
                new GradientStop(Color.FromArgb(0, _color.R, _color.G, _color.B), 1),
            ],
        };
        _linePen = new Pen(_dotBrush, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        _invert = invert;
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 8 || h <= 6 || _values.Length < 2)
        {
            ctx.DrawLine(FlatPen, new Point(0, h / 2), new Point(w, h / 2));
            return;
        }

        var min = _values.Min();
        var max = _values.Max();
        var range = Math.Max(0.001, max - min);
        var padX = 5.0;
        var padY = 5.0;
        var usW = Math.Max(4, w - padX * 2);
        var usH = Math.Max(4, h - padY * 2);

        // Baseline average guide
        var avg = _values.Average();
        var avgNorm = _invert ? 1.0 - (avg - min) / range : (avg - min) / range;
        var avgY = padY + (1.0 - avgNorm) * usH;
        ctx.DrawLine(FlatPen, new Point(padX, avgY), new Point(w - padX, avgY));

        var pts = new Point[_values.Length];
        for (int i = 0; i < _values.Length; i++)
        {
            var x = padX + (usW * i) / (_values.Length - 1);
            var norm = (_values[i] - min) / range;
            if (_invert) norm = 1.0 - norm;
            pts[i] = new Point(x, padY + (1.0 - norm) * usH);
        }

        // Soft vertical gradient wash
        var area = new StreamGeometry();
        using (var gc = area.Open())
        {
            gc.BeginFigure(new Point(pts[0].X, h), true);
            for (int i = 0; i < pts.Length; i++) gc.LineTo(pts[i]);
            gc.LineTo(new Point(pts[^1].X, h));
            gc.EndFigure(true);
        }
        ctx.DrawGeometry(_fillBrush, null, area);

        // Crisp trend polyline
        var line = new StreamGeometry();
        using (var gc = line.Open())
        {
            gc.BeginFigure(pts[0], false);
            for (int i = 1; i < pts.Length; i++) gc.LineTo(pts[i]);
        }
        ctx.DrawGeometry(null, _linePen, line);

        // Glowing end-point marker
        var last = pts[^1];
        ctx.DrawEllipse(_haloBrush, null, last, 5.5, 5.5);
        ctx.DrawEllipse(_dotBrush, null, last, 2.7, 2.7);
    }
}
