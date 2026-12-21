using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace CoachSharp.Avalonia.Controls;

public sealed class SparklineControl : Control
{
    private static readonly IPen FlatPen = new Pen(new SolidColorBrush(Color.FromArgb(60, 148, 163, 184)), 1);
    private double[] _values = [];
    private IBrush _dotBrush = new SolidColorBrush(Color.Parse("#F5A623"));
    private IPen _linePen = new Pen(new SolidColorBrush(Color.Parse("#F5A623")), 1.8);
    private bool _invert;

    public void SetSeries(IReadOnlyList<double> values, string hexColor, bool invert = false)
    {
        _values = values.Where(double.IsFinite).ToArray();
        var brush = new SolidColorBrush(Color.Parse(hexColor));
        _dotBrush = brush;
        _linePen = new Pen(brush, 1.8);
        _invert = invert;
        InvalidateVisual();
    }

    public override void Render(DrawingContext ctx)
    {
        base.Render(ctx);
        var w = Bounds.Width;
        var h = Bounds.Height;
        if (w <= 4 || h <= 4 || _values.Length < 2)
        {
            ctx.DrawLine(FlatPen, new Point(0, h / 2), new Point(w, h / 2));
            return;
        }

        var min = _values.Min();
        var max = _values.Max();
        var range = Math.Max(0.001, max - min);
        var padY = 4.0;
        var usH = Math.Max(4, h - padY * 2);

        Point? prev = null;
        for (int i = 0; i < _values.Length; i++)
        {
            var x = (w * i) / (_values.Length - 1);
            var norm = (_values[i] - min) / range;
            if (_invert) norm = 1.0 - norm;
            var y = padY + (1.0 - norm) * usH;
            var cur = new Point(x, y);
            if (prev.HasValue) ctx.DrawLine(_linePen, prev.Value, cur);
            if (i == _values.Length - 1) ctx.DrawEllipse(_dotBrush, null, cur, 3, 3);
            prev = cur;
        }
    }
}
