using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PathShape = Avalonia.Controls.Shapes.Path;

namespace CoachSharp.Avalonia.Controls;

/// <summary>Zero-dependency vector icons matching the WebView2 UI chrome and category cards.</summary>
public static class UiIcons
{
    public const string Crosshair = "M12,2 A10,10 0 1,1 11.99,2 M12,5 A7,7 0 1,0 12.01,5 M12,1 L12,7 M12,17 L12,23 M1,12 L7,12 M17,12 L23,12";
    public const string Aim = "M12,4 A8,8 0 1,1 11.99,4 M12,8 A4,4 0 1,1 11.99,8 M12,1 L12,5 M12,19 L12,23 M1,12 L5,12 M19,12 L23,12";
    public const string Movement = "M5,12 L19,12 M9,8 L5,12 L9,16 M15,8 L19,12 L15,16";
    public const string Spray = "M12,4 L12,6 M12,10 L12,12 M10,15 L14,15 M9,19 L15,19 M12,21 L12,22";
    public const string Utility = "M9,3 L15,3 M10,3 L10,6 L7,10 L7,19 A2,2 0 0,0 9,21 L15,21 A2,2 0 0,0 17,19 L17,10 L14,6 L14,3";
    public const string Opening = "M13,2 L4,14 L11,14 L10,22 L20,10 L13,10 Z";
    public const string Teamplay = "M12,2 L4,6 L4,12 C4,17 7.5,20.5 12,22 C16.5,20.5 20,17 20,12 L20,6 Z";
    public const string Ak47 = "M2,11 L8,11 L10,9 L17,9 L18,10 L29,10 L29,11.5 L20,11.5 L19,13 L15,13 L16,17 L13.5,17.5 L12,13 L9,13 L8,16 L6,16 L6.8,12.5 L2,14 Z";
    public const string Help = "M12,2 A10,10 0 1,1 11.99,2 M9.5,9 A2.5,2.5 0 1,1 12.5,11.5 C12,12 12,13 12,13.5 M12,16.5 L12,17";
    public const string WinMin = "M1,6 L11,6";
    public const string WinMax = "M1.5,1.5 L10.5,1.5 L10.5,10.5 L1.5,10.5 Z";
    public const string WinClose = "M2,2 L10,10 M10,2 L2,10";
    public const string Download = "M12,3 L12,15 M7,10 L12,15 L17,10 M4,20 L20,20";

    public static Control Stroke(string data, string hex, double size = 14, double thickness = 1.6) => new PathShape
    {
        Data = Geometry.Parse(data),
        Stroke = new SolidColorBrush(Color.Parse(hex)),
        StrokeThickness = thickness,
        StrokeLineCap = PenLineCap.Round,
        StrokeJoin = PenLineJoin.Round,
        Stretch = Stretch.Uniform,
        Width = size,
        Height = size,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    public static Control Fill(string data, string hex, double width = 16, double height = 16) => new PathShape
    {
        Data = Geometry.Parse(data),
        Fill = new SolidColorBrush(Color.Parse(hex)),
        Stretch = Stretch.Uniform,
        Width = width,
        Height = height,
        VerticalAlignment = global::Avalonia.Layout.VerticalAlignment.Center,
    };

    public static Control CategoryIcon(string label, double size = 13) => (label ?? "").ToLowerInvariant() switch
    {
        var s when s.Contains("aim") => Stroke(Aim, "#64748B", size, 1.6),
        var s when s.Contains("move") => Stroke(Movement, "#64748B", size, 1.6),
        var s when s.Contains("spray") => Stroke(Spray, "#64748B", size, 2.0),
        var s when s.Contains("util") => Stroke(Utility, "#64748B", size, 1.5),
        var s when s.Contains("open") => Fill(Opening, "#64748B", size, size),
        _ => Stroke(Teamplay, "#64748B", size, 1.5),
    };
}
