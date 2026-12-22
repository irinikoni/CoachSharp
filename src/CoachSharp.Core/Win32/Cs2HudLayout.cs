using System.Globalization;
using System.Text.RegularExpressions;

namespace CoachSharp.Core.Win32;

/// <summary>
/// HUD settings that move CS2's own HUD, read from the player's <c>cs2_machine_convars.vcfg</c>.
/// </summary>
public sealed partial record Cs2HudSettings(
    double SafeZoneX = 1.0,
    double SafeZoneY = 1.0,
    double HudScale = 1.0,
    double RadarScale = 1.0,
    bool TelemetryAlwaysOn = false)
{
    public static readonly Cs2HudSettings Default = new();

    public static Cs2HudSettings Load(string? cfgDir)
    {
        try
        {
            if (string.IsNullOrEmpty(cfgDir)) return Default;
            var path = Path.Combine(cfgDir, "cs2_machine_convars.vcfg");
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : Default;
        }
        catch { return Default; }
    }

    public static Cs2HudSettings Parse(string? text)
    {
        if (string.IsNullOrEmpty(text)) return Default;
        double sx = 1, sy = 1, scale = 1, radar = 1;
        bool telemetry = false;
        foreach (Match m in ConvarRegex().Matches(text))
        {
            if (!double.TryParse(m.Groups[2].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) || !double.IsFinite(v))
                continue;
            var key = m.Groups[1].Value.ToLowerInvariant();
            switch (key)
            {
                case "safezonex": sx = Math.Clamp(v, 0.2, 1.0); break;
                case "safezoney": sy = Math.Clamp(v, 0.2, 1.0); break;
                case "hud_scaling": scale = Math.Clamp(v, 0.5, 1.5); break;
                case "cl_hud_radar_scale": radar = Math.Clamp(v, 0.5, 1.5); break;
                default:
                    // 0 = never, 1 = only when poor, 2 = always
                    if (key.StartsWith("cl_hud_telemetry_", StringComparison.Ordinal) && v >= 2) telemetry = true;
                    break;
            }
        }
        return new Cs2HudSettings(sx, sy, scale, radar, telemetry);
    }

    // Some keys carry a "$n" suffix, for example "hud_scaling$3".
    [GeneratedRegex("\"(safezonex|safezoney|hud_scaling|cl_hud_radar_scale|cl_hud_telemetry_[a-z_]+_show)(?:\\$\\d+)?\"\\s+\"([^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex ConvarRegex();
}

public enum OverlayLayoutMode
{
    /// <summary>Coach card left of the scoreboard, numbers strip right of it.</summary>
    Split,
    /// <summary>One panel right of the scoreboard (4:3, 5:4, very large radar).</summary>
    CompactRight,
    /// <summary>One panel left of the scoreboard.</summary>
    LeftOnly,
    /// <summary>One panel beside the action, from <see cref="OverlaySafeZone"/>.</summary>
    MidCard,
}

/// <param name="Card">Largest safe area for the card. The drawn panel is top-aligned and may be shorter.</param>
/// <param name="Strip">Largest safe area for the numbers strip, or null when only one panel is shown.</param>
/// <param name="Scale">Pixels per 1080p HUD unit. Panels grow with the game's HUD, not with Windows DPI.</param>
public sealed record OverlayLayout(
    OverlayLayoutMode Mode,
    PixelRect Card,
    PixelRect? Strip,
    double Scale,
    string ZoneName,
    bool FellBack);

/// <summary>
/// Places the overlay in the empty parts of CS2's top row, on both sides of the team counter.
/// <para>
/// CS2 lays its HUD out in units of 1/1080 of the picture height, anchored to the picture edges and centre.
/// The numbers below come from the game's own Panorama styles (<c>panorama/styles/hud/*.vcss_c</c>, 1.42.0.2)
/// and were checked against in-game screenshots at 2560x1440, 1920x1200 and 1920x1440.
/// </para>
/// </summary>
public static class Cs2HudLayout
{
    private const double RefHeight = 1080.0;

    // Measured HUD edges, in 1080p units
    private const double RadarSize = 300;            // panel 300, drawn 5..294
    private const double RadarBottom = 334;          // includes the place name under the radar
    private const double CounterHalfWidth = 330;     // 84 timer + 2 x 5 avatars, outer border at 329
    private const double CounterBottom = 204;        // money, weapon and grenades under each avatar
    private const double KillfeedTop = 70;           // margin-top 72
    private const double KillfeedBottom = 380;
    private const double KillfeedWidth = 580;
    private const double TelemetryWidth = 240;
    private const double WinPanelHalfWidth = 460;    // MVP banner with its faded ends
    private const double WinPanelTop = 180;
    private const double WinPanelBottom = 372;
    private const double ScoreboardHalfWidth = 484;
    private const double ScoreboardTop = 262;
    private const double BuyMenuTop = 178;           // margin-top 180
    private const double BuyAgentTop = 150;          // agent's head, right of centre

    // Overlay sizes, in 1080p units
    private const double Edge = 5;                   // top of the avatars
    private const double Gap = 8;
    private const double Seam = 3;                   // next to the avatars, the same gap as between two of them
    /// <summary>The avatar row ends with the health bars at 64.5; the strip and the card's head end there too.</summary>
    public const double RowHeight = 59.5;
    private const double CardWidth = 320;
    private const double MinCardWidth = 205;
    private const double StripWidth = 430;
    private const double MinStripWidth = 300;
    private const double MinCompactWidth = 250;

    /// <summary>The picture inside the window, with its horizontal and vertical pixels per HUD unit.</summary>
    private readonly record struct Frame(PixelRect Rect, double Ux, double Uy)
    {
        public double CenterX => (Rect.Left + Rect.Right) / 2.0;
    }

    /// <summary>
    /// When the render resolution has another shape than the window, the picture is either stretched or has
    /// black bars. The GPU driver decides that and we cannot see it, so both cases are returned and kept clear.
    /// </summary>
    private static List<Frame> GetFrames(PixelRect window, (int Width, int Height)? render)
    {
        double u = window.Height / RefHeight;
        if (render is { Width: >= 320, Height: >= 240 } r)
        {
            double windowAspect = window.Width / (double)window.Height;
            double renderAspect = r.Width / (double)r.Height;
            if (Math.Abs(windowAspect - renderAspect) / windowAspect > 0.02)
            {
                var stretched = new Frame(window, window.Width / (RefHeight * renderAspect), u);
                Frame bars;
                if (renderAspect < windowAspect)
                {
                    int w = (int)Math.Round(window.Height * renderAspect);
                    int x = window.Left + (window.Width - w) / 2;
                    bars = new Frame(new PixelRect(x, window.Top, x + w, window.Bottom), u, u);
                }
                else
                {
                    int h = (int)Math.Round(window.Width / renderAspect);
                    int y = window.Top + (window.Height - h) / 2;
                    bars = new Frame(new PixelRect(window.Left, y, window.Right, y + h), h / RefHeight, h / RefHeight);
                }
                return [stretched, bars];
            }
        }
        return [new Frame(window, u, u)];
    }

    /// <summary>Areas CS2 draws in during <paramref name="phase"/>, in window pixels.</summary>
    public static IReadOnlyList<PixelRect> GetHudZones(
        PixelRect window,
        OverlayPhase phase,
        Cs2HudSettings? settings = null,
        (int Width, int Height)? render = null)
    {
        if (window.IsEmpty) return [];
        var s = settings ?? Cs2HudSettings.Default;
        double grow = Math.Max(1.0, s.HudScale);
        double shrink = Math.Min(1.0, s.HudScale);
        var zones = new List<PixelRect>();

        foreach (var f in GetFrames(window, render))
        {
            // Safe-zone settings push edge elements inwards. Zones reach from the screen edge to the inset
            // position, so they hold whether or not a given element follows the setting.
            double insetX = f.Rect.Width * (1 - s.SafeZoneX) / 2;
            double insetY = f.Rect.Height * (1 - s.SafeZoneY) / 2;
            double left = f.Rect.Left, right = f.Rect.Right, top = f.Rect.Top, bottom = f.Rect.Bottom, cx = f.CenterX;
            double X(double units) => units * f.Ux * grow;
            double Y(double units) => units * f.Uy * grow;
            double Low(double units) => top + units * f.Uy * shrink; // earliest line an element can start on

            void Add(double x1, double y1, double x2, double y2)
            {
                var r = new PixelRect(
                    Math.Max(window.Left, (int)Math.Floor(x1)),
                    Math.Max(window.Top, (int)Math.Floor(y1)),
                    Math.Min(window.Right, (int)Math.Ceiling(x2)),
                    Math.Min(window.Bottom, (int)Math.Ceiling(y2)));
                if (!r.IsEmpty) zones.Add(r);
            }

            Add(left, top, left + insetX + X(RadarSize * s.RadarScale), top + insetY + Y(RadarBottom * s.RadarScale));
            Add(cx - X(CounterHalfWidth), top, cx + X(CounterHalfWidth), top + insetY + Y(CounterBottom));
            Add(cx - X(140), top + Y(400), cx + X(140), top + Y(680)); // crosshair
            Add(left, bottom - insetY - Y(170), left + insetX + X(420), bottom); // money, health
            Add(right - insetX - X(420), bottom - insetY - Y(420), right, bottom); // weapons, ammo
            if (s.TelemetryAlwaysOn)
                Add(right - insetX - X(TelemetryWidth), top, right, top + insetY + Y(KillfeedTop));

            if (phase == OverlayPhase.BuyPhase)
            {
                Add(left, Low(BuyMenuTop), right, bottom);
                Add(cx, Low(BuyAgentTop), right, bottom);
            }
            else
            {
                Add(right - insetX - X(KillfeedWidth), Low(KillfeedTop), right, top + insetY + Y(KillfeedBottom));
                Add(cx - X(ScoreboardHalfWidth), Low(ScoreboardTop), cx + X(ScoreboardHalfWidth), top + insetY + Y(820));
                if (phase == OverlayPhase.RoundOver)
                    Add(cx - X(WinPanelHalfWidth), Low(WinPanelTop), cx + X(WinPanelHalfWidth), top + insetY + Y(WinPanelBottom));
            }
        }
        return zones;
    }

    public static OverlayLayout Compute(
        PixelRect window,
        double dpiScale,
        string? position,
        OverlayPhase phase,
        Cs2HudSettings? settings = null,
        (int Width, int Height)? render = null)
    {
        var pos = NormalizePosition(position);
        if (window.IsEmpty || pos == "right-mid")
            return MidCard(window, dpiScale, phase, fellBack: false);

        var s = settings ?? Cs2HudSettings.Default;
        double grow = Math.Max(1.0, s.HudScale);
        double shrink = Math.Min(1.0, s.HudScale);
        double leftUnits = phase switch
        {
            OverlayPhase.BuyPhase => BuyMenuTop,
            OverlayPhase.RoundOver => WinPanelTop,
            _ => ScoreboardTop,
        };
        double rightUnits = phase == OverlayPhase.BuyPhase ? BuyAgentTop : KillfeedTop;

        // Intersect the free gaps of every possible picture
        double leftFrom = double.MinValue, leftTo = double.MaxValue, rightFrom = double.MinValue, rightTo = double.MaxValue;
        double top = double.MinValue, leftBottom = double.MaxValue, rightBottom = double.MaxValue;
        double scale = double.MaxValue;
        foreach (var f in GetFrames(window, render))
        {
            double insetX = f.Rect.Width * (1 - s.SafeZoneX) / 2;
            double gap = Gap * f.Uy;
            double uy = f.Uy * shrink;
            leftFrom = Math.Max(leftFrom, f.Rect.Left + insetX + RadarSize * s.RadarScale * f.Ux * grow + gap);
            leftTo = Math.Min(leftTo, f.CenterX - CounterHalfWidth * f.Ux * grow - Seam * f.Uy);
            rightFrom = Math.Max(rightFrom, f.CenterX + CounterHalfWidth * f.Ux * grow + Seam * f.Uy);
            // A black bar is free space, so the window edge is the limit unless telemetry sits in that corner
            rightTo = Math.Min(rightTo, s.TelemetryAlwaysOn
                ? f.Rect.Right - insetX - TelemetryWidth * f.Ux * grow - gap
                : window.Right - gap);
            top = Math.Max(top, f.Rect.Top + Edge * f.Uy);
            leftBottom = Math.Min(leftBottom, f.Rect.Top + (leftUnits - 4) * uy);
            rightBottom = Math.Min(rightBottom, f.Rect.Top + (rightUnits - 4) * uy);
            scale = Math.Min(scale, uy);
        }

        double leftRoom = (leftTo - leftFrom) / scale;
        double rightRoom = (rightTo - rightFrom) / scale;
        double minHeight = 40 * scale;
        bool leftFits = leftRoom >= MinCardWidth && leftBottom - top >= minHeight;
        bool rightFits = rightBottom - top >= minHeight;

        // Both panels hug the team counter, so the eye stays in one place on wide screens too
        var leftRect = Round(leftTo - Math.Min(leftRoom, CardWidth) * scale, top, leftTo, leftBottom);
        var rightRect = Round(rightFrom, top, rightFrom + Math.Min(rightRoom, StripWidth) * scale, rightBottom);

        if (pos == "left-top" && leftFits)
            return new OverlayLayout(OverlayLayoutMode.LeftOnly, leftRect, null, scale, "top-left", false);
        if (pos == "right-top" && leftFits && rightFits && rightRoom >= MinStripWidth)
        {
            // One row high in every phase, so the strip never changes size between phases
            int rowBottom = Math.Min(rightRect.Bottom, (int)Math.Ceiling(top + RowHeight * scale));
            return new OverlayLayout(OverlayLayoutMode.Split, leftRect, rightRect with { Bottom = rowBottom }, scale, "top-split", false);
        }
        if (rightFits && rightRoom >= MinCompactWidth)
            return new OverlayLayout(OverlayLayoutMode.CompactRight, rightRect, null, scale, "top-right-compact", true);
        if (leftFits)
            return new OverlayLayout(OverlayLayoutMode.LeftOnly, leftRect, null, scale, "top-left", true);
        return MidCard(window, dpiScale, phase, fellBack: true);
    }

    /// <summary>
    /// Maps saved <c>overlay_corner</c> values. The stored names are kept so existing settings load unchanged:
    /// <c>right-top</c> (default) = top row, both sides; <c>left-top</c> = top row, left; <c>right-mid</c> = side card.
    /// </summary>
    public static string NormalizePosition(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "right-mid" => "right-mid",
        "left-top" => "left-top",
        _ => "right-top",
    };

    private static OverlayLayout MidCard(PixelRect window, double dpiScale, OverlayPhase phase, bool fellBack)
    {
        var p = OverlaySafeZone.ComputePlacement(window, dpiScale, "right-mid", phase, 320, 230);
        return new OverlayLayout(OverlayLayoutMode.MidCard, p.Bounds, null, p.EffectiveScale, p.ResolvedZone, fellBack || p.ShiftedForSafety);
    }

    private static PixelRect Round(double l, double t, double r, double b) =>
        new((int)Math.Ceiling(l), (int)Math.Ceiling(t), (int)Math.Floor(r), (int)Math.Floor(b));
}
