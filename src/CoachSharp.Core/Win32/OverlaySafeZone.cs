namespace CoachSharp.Core.Win32;

public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Math.Max(0, Right - Left);
    public int Height => Math.Max(0, Bottom - Top);
    public bool IsEmpty => Width <= 0 || Height <= 0;

    public bool Intersects(PixelRect other) =>
        !IsEmpty && !other.IsEmpty &&
        Left < other.Right && Right > other.Left &&
        Top < other.Bottom && Bottom > other.Top;

    public long IntersectionArea(PixelRect other)
    {
        if (!Intersects(other)) return 0;
        long w = (long)Math.Min(Right, other.Right) - Math.Max(Left, other.Left);
        long h = (long)Math.Min(Bottom, other.Bottom) - Math.Max(Top, other.Top);
        return w > 0 && h > 0 ? w * h : 0;
    }
}

public enum OverlayPhase
{
    BuyPhase,
    PostDeath,
    RoundOver,
}

public enum AspectClass
{
    Ratio4x3,
    Ratio16x10,
    Ratio16x9,
    Ratio21x9,
}

public sealed record OverlayPlacementResult(
    PixelRect Bounds,
    string ResolvedZone,
    double EffectiveScale,
    bool ShiftedForSafety);

/// <summary>
/// Pure geometry solver that places CoachSharp's external GDI overlay inside CS2's viewport
/// without overlapping any active CS2 HUD element across 4:3, 16:10, 16:9, and 21:9 aspect ratios
/// and 100%-200%+ Windows DPI scaling.
/// </summary>
public static class OverlaySafeZone
{
    private const int MinCardWidth = 180;
    private const int MinCardHeight = 44;

    private readonly record struct CandidateSlot(string ZoneName, PixelRect Rect, SlotAnchor Anchor);

    private enum SlotAnchor
    {
        TopRight,
        MidRight,
        MidLeft,
        BottomCenter,
    }

    public static AspectClass ClassifyAspect(int width, int height)
    {
        if (width <= 0 || height <= 0) return AspectClass.Ratio16x9;
        double ratio = width / (double)height;
        if (ratio <= 1.45) return AspectClass.Ratio4x3;
        if (ratio <= 1.66) return AspectClass.Ratio16x10;
        if (ratio <= 2.05) return AspectClass.Ratio16x9;
        return AspectClass.Ratio21x9;
    }

    public static string FormatAspectLabel(AspectClass aspect) => aspect switch
    {
        AspectClass.Ratio4x3 => "4:3",
        AspectClass.Ratio16x10 => "16:10",
        AspectClass.Ratio16x9 => "16:9",
        AspectClass.Ratio21x9 => "21:9",
        _ => "16:9",
    };

    public static IReadOnlyList<PixelRect> GetHudExclusionZones(PixelRect viewport, OverlayPhase phase)
    {
        if (viewport.IsEmpty) return [];

        var aspect = ClassifyAspect(viewport.Width, viewport.Height);
        var zones = new List<PixelRect>(8);

        // 1. Radar (Top-Left)
        double radarW = aspect switch
        {
            AspectClass.Ratio4x3 => 0.28,
            AspectClass.Ratio21x9 => 0.19,
            _ => 0.24,
        };
        zones.Add(NormExclusion(viewport, 0.00, 0.00, radarW, 0.36));

        // 2. Timer / Avatars / Score (Top-Center)
        (double timerL, double timerR) = aspect switch
        {
            AspectClass.Ratio4x3 => (0.25, 0.75),
            AspectClass.Ratio21x9 => (0.36, 0.64),
            _ => (0.32, 0.68),
        };
        zones.Add(NormExclusion(viewport, timerL, 0.00, timerR, 0.12));

        // 3. Killfeed (Top-Right) - active in PostDeath & RoundOver
        if (phase is OverlayPhase.PostDeath or OverlayPhase.RoundOver)
        {
            double killL = aspect switch
            {
                AspectClass.Ratio4x3 => 0.62,
                AspectClass.Ratio21x9 => 0.74,
                _ => 0.68,
            };
            zones.Add(NormExclusion(viewport, killL, 0.03, 1.00, 0.29));
        }

        // 4. Crosshair / Center Aim
        zones.Add(NormExclusion(viewport, 0.36, 0.34, 0.64, 0.66));

        // 5. Health / Armor / Money (Bottom-Left)
        double healthW = aspect == AspectClass.Ratio4x3 ? 0.28 : 0.24;
        zones.Add(NormExclusion(viewport, 0.00, 0.85, healthW, 1.00));

        // 6. Ammo / Weapon Belt (Bottom-Right)
        double ammoL = aspect == AspectClass.Ratio4x3 ? 0.70 : 0.75;
        zones.Add(NormExclusion(viewport, ammoL, 0.83, 1.00, 1.00));

        // 7. Buy Menu (Center Grid) - active in BuyPhase
        if (phase == OverlayPhase.BuyPhase)
        {
            (double buyL, double buyR) = aspect switch
            {
                AspectClass.Ratio4x3 => (0.05, 0.95),
                AspectClass.Ratio16x10 => (0.11, 0.89),
                AspectClass.Ratio16x9 => (0.14, 0.86),
                AspectClass.Ratio21x9 => (0.22, 0.78),
                _ => (0.14, 0.86),
            };
            zones.Add(NormExclusion(viewport, buyL, 0.12, buyR, 0.88));
        }

        // 8. Spectator Nameplate / Card (Bottom-Center) - active in PostDeath
        if (phase == OverlayPhase.PostDeath)
        {
            zones.Add(NormExclusion(viewport, 0.25, 0.80, 0.75, 0.98));
        }

        return zones;
    }

    public static OverlayPlacementResult ComputePlacement(
        PixelRect viewport,
        double dpiScale,
        string? preferredCorner,
        OverlayPhase phase,
        int baseCardWidth = 320,
        int desiredContentHeight = 148)
    {
        if (viewport.IsEmpty)
        {
            var emptyRect = new PixelRect(viewport.Left, viewport.Top, viewport.Left + 1, viewport.Top + 1);
            return new OverlayPlacementResult(emptyRect, "fallback", 1.0, ShiftedForSafety: true);
        }

        double clampedDpi = Math.Clamp(double.IsNaN(dpiScale) || double.IsInfinity(dpiScale) ? 1.0 : dpiScale, 1.0, 2.5);
        int baseW = Math.Max(180, baseCardWidth);
        int baseH = Math.Max(64, desiredContentHeight);
        string corner = preferredCorner?.Trim().ToLowerInvariant() switch
        {
            "right-mid" => "right-mid",
            "left-top" => "left-top",
            _ => "right-top",
        };

        var aspect = ClassifyAspect(viewport.Width, viewport.Height);
        var exclusions = GetHudExclusionZones(viewport, phase);

        double maxWidthFraction = aspect switch
        {
            AspectClass.Ratio4x3 => 0.26,
            AspectClass.Ratio21x9 => 0.22,
            _ => 0.27,
        };
        if (phase == OverlayPhase.BuyPhase && corner == "right-top")
            maxWidthFraction = Math.Min(maxWidthFraction, 0.23);

        var candidates = BuildCandidates(viewport, aspect, corner, phase);
        string primaryDesiredZone = candidates.Count > 0 ? candidates[0].ZoneName : "right-top-header";

        OverlayPlacementResult? bestFallback = null;
        long bestFallbackArea = -1;

        foreach (var cand in candidates)
        {
            if (cand.Rect.IsEmpty || cand.Rect.Height < MinCardHeight)
                continue;

            int minW = Math.Min(MinCardWidth, Math.Max(64, viewport.Width - 16));
            if (cand.Rect.Width < minW)
                continue;

            // Allow wider cards inside bottom-center-strip or clear side panels if needed,
            // while respecting aspect maxWidthFraction where the slot itself allows.
            int aspectCapW = Math.Max(minW, (int)Math.Floor(viewport.Width * maxWidthFraction));
            int maxSlotW = cand.Anchor == SlotAnchor.BottomCenter
                ? cand.Rect.Width
                : Math.Min(cand.Rect.Width, Math.Max(aspectCapW, Math.Min(cand.Rect.Width, minW)));

            int targetW = (int)Math.Round(baseW * clampedDpi);
            int w = Math.Clamp(targetW, minW, maxSlotW);

            double widthScale = Math.Clamp(w / (double)baseW, 0.65, clampedDpi);
            double effectiveScale = widthScale;

            int targetH = (int)Math.Round(baseH * effectiveScale);
            int h;
            if (targetH <= cand.Rect.Height)
            {
                h = targetH;
            }
            else
            {
                // Constrained by slot height (e.g. right-top-header at 720p or 1080p@200%):
                // fit full slot height and adjust EffectiveScale so compact layout never clips.
                h = cand.Rect.Height;
                double heightScale = cand.Rect.Height / Math.Max(72.0, baseH * 0.55);
                effectiveScale = Math.Clamp(Math.Min(widthScale, heightScale), 0.72, clampedDpi);
            }

            h = Math.Clamp(h, Math.Min(MinCardHeight, cand.Rect.Height), cand.Rect.Height);

            var bounds = PlaceInSlot(cand, w, h);
            if (!IsStrictlySafe(bounds, viewport, exclusions))
                continue;

            bool shifted = !string.Equals(cand.ZoneName, primaryDesiredZone, StringComparison.Ordinal);
            if (cand.ZoneName == "right-top-header" && corner != "right-top")
                shifted = true;
            else if (cand.ZoneName == "right-mid-clear" && corner == "left-top")
                shifted = true;
            else if (cand.ZoneName == "left-mid-clear" && corner != "left-top")
                shifted = true;

            var result = new OverlayPlacementResult(
                Bounds: bounds,
                ResolvedZone: cand.ZoneName,
                EffectiveScale: Math.Round(effectiveScale, 3),
                ShiftedForSafety: shifted);

            // For BuyPhase right-top, right-top-header is our intentional non-blocking slot even when compact.
            return result;
        }

        // Emergency fallback: find largest non-intersecting sub-box among PostDeath/safe side slots
        foreach (var cand in BuildFallbackCandidates(viewport))
        {
            if (cand.Rect.IsEmpty || cand.Rect.Width < 120 || cand.Rect.Height < MinCardHeight)
                continue;

            int w = Math.Min(cand.Rect.Width, (int)Math.Round(baseW * clampedDpi));
            int h = Math.Min(cand.Rect.Height, (int)Math.Round(baseH * clampedDpi));
            var bounds = PlaceInSlot(cand, w, h);
            if (!IsStrictlySafe(bounds, viewport, exclusions))
                continue;

            long area = (long)bounds.Width * bounds.Height;
            if (area > bestFallbackArea)
            {
                bestFallbackArea = area;
                double eff = Math.Clamp(Math.Min(w / (double)baseW, h / (double)baseH), 0.65, clampedDpi);
                bestFallback = new OverlayPlacementResult(bounds, cand.ZoneName, Math.Round(eff, 3), ShiftedForSafety: true);
            }
        }

        if (bestFallback != null)
            return bestFallback;

        // Absolute last resort: clamp inside viewport (should never happen for any standard >=640x480 viewport)
        int fbW = Math.Clamp((int)Math.Round(baseW * clampedDpi), 1, viewport.Width);
        int fbH = Math.Clamp((int)Math.Round(baseH * clampedDpi), 1, viewport.Height);
        var fbRect = new PixelRect(viewport.Right - fbW, viewport.Top, viewport.Right, viewport.Top + fbH);
        return new OverlayPlacementResult(fbRect, "viewport-clamped", 1.0, ShiftedForSafety: true);
    }

    public static PixelRect ClampCompanionBounds(
        int? savedX,
        int? savedY,
        int savedW,
        int savedH,
        PixelRect workArea,
        double dpiScale)
    {
        if (workArea.IsEmpty)
            workArea = new PixelRect(0, 0, 1280, 720);

        double s = Math.Clamp(double.IsNaN(dpiScale) || double.IsInfinity(dpiScale) ? 1.0 : dpiScale, 1.0, 2.5);
        int minW = Math.Min((int)Math.Round(760 * s), Math.Max(480, workArea.Width - 24));
        int minH = Math.Min((int)Math.Round(540 * s), Math.Max(360, workArea.Height - 24));
        minW = Math.Min(minW, workArea.Width);
        minH = Math.Min(minH, workArea.Height);

        int w = Math.Clamp(savedW, minW, Math.Max(minW, workArea.Width));
        int h = Math.Clamp(savedH, minH, Math.Max(minH, workArea.Height));

        int x;
        int y;
        if (!savedX.HasValue || !savedY.HasValue)
        {
            x = workArea.Left + Math.Max(0, (workArea.Width - w) / 2);
            y = workArea.Top + Math.Max(0, (workArea.Height - h) / 2);
        }
        else
        {
            int sx = savedX.Value;
            int sy = savedY.Value;
            int overlapX = Math.Min(sx + w, workArea.Right) - Math.Max(sx, workArea.Left);
            int overlapY = Math.Min(sy + h, workArea.Bottom) - Math.Max(sy, workArea.Top);
            if (overlapX < Math.Min(120, w) || overlapY < Math.Min(120, h))
            {
                x = workArea.Left + Math.Max(0, (workArea.Width - w) / 2);
                y = workArea.Top + Math.Max(0, (workArea.Height - h) / 2);
            }
            else
            {
                int maxX = Math.Max(workArea.Left, workArea.Right - w);
                int maxY = Math.Max(workArea.Top, workArea.Bottom - h);
                x = Math.Clamp(sx, workArea.Left, maxX);
                y = Math.Clamp(sy, workArea.Top, maxY);
            }
        }

        return new PixelRect(x, y, x + w, y + h);
    }

    private static List<CandidateSlot> BuildCandidates(
        PixelRect vp,
        AspectClass aspect,
        string corner,
        OverlayPhase phase)
    {
        var list = new List<CandidateSlot>(4);

        if (phase == OverlayPhase.BuyPhase)
        {
            (double buyL, double buyR) = aspect switch
            {
                AspectClass.Ratio4x3 => (0.05, 0.95),
                AspectClass.Ratio16x10 => (0.11, 0.89),
                AspectClass.Ratio16x9 => (0.14, 0.86),
                AspectClass.Ratio21x9 => (0.22, 0.78),
                _ => (0.14, 0.86),
            };
            double ammoL = aspect == AspectClass.Ratio4x3 ? 0.70 : 0.75;

            var rightTopHeader = new CandidateSlot(
                "right-top-header",
                NormSlot(vp, 0.76, 0.01, 0.99, 0.115),
                SlotAnchor.TopRight);

            double rightMidFrac = 0.992 - (buyR + 0.005);
            CandidateSlot? rightMidMargin = vp.Width * rightMidFrac >= MinCardWidth
                ? new CandidateSlot("right-mid-margin", NormSlot(vp, buyR + 0.005, 0.13, 0.992, 0.82), SlotAnchor.MidRight)
                : null;

            double bottomRightLim = Math.Min(0.71, ammoL - 0.005);
            var bottomCenterStrip = new CandidateSlot(
                "bottom-center-strip",
                NormSlot(vp, 0.29, 0.885, bottomRightLim, 0.992),
                SlotAnchor.BottomCenter);

            double leftMidFrac = (buyL - 0.005) - 0.008;
            CandidateSlot? leftMidMargin = vp.Width * leftMidFrac >= MinCardWidth
                ? new CandidateSlot("left-mid-margin", NormSlot(vp, 0.008, 0.37, buyL - 0.005, 0.84), SlotAnchor.MidLeft)
                : null;

            if (corner == "left-top")
            {
                if (leftMidMargin != null) list.Add(leftMidMargin.Value);
                list.Add(rightTopHeader);
                list.Add(bottomCenterStrip);
                if (rightMidMargin != null) list.Add(rightMidMargin.Value);
            }
            else if (corner == "right-mid")
            {
                if (rightMidMargin != null) list.Add(rightMidMargin.Value);
                list.Add(rightTopHeader);
                list.Add(bottomCenterStrip);
                if (leftMidMargin != null) list.Add(leftMidMargin.Value);
            }
            else
            {
                list.Add(rightTopHeader);
                if (rightMidMargin != null) list.Add(rightMidMargin.Value);
                list.Add(bottomCenterStrip);
                if (leftMidMargin != null) list.Add(leftMidMargin.Value);
            }
        }
        else
        {
            var rightMidClear = new CandidateSlot(
                "right-mid-clear",
                NormSlot(vp, 0.66, 0.30, 0.99, 0.79),
                SlotAnchor.MidRight);

            var leftMidClear = new CandidateSlot(
                "left-mid-clear",
                NormSlot(vp, 0.01, 0.37, 0.34, 0.79),
                SlotAnchor.MidLeft);

            if (corner == "left-top")
            {
                list.Add(leftMidClear);
                list.Add(rightMidClear);
            }
            else
            {
                list.Add(rightMidClear);
                list.Add(leftMidClear);
            }
        }

        return list;
    }

    private static List<CandidateSlot> BuildFallbackCandidates(PixelRect vp) =>
    [
        new("right-mid-clear", NormSlot(vp, 0.66, 0.30, 0.99, 0.79), SlotAnchor.MidRight),
        new("left-mid-clear", NormSlot(vp, 0.01, 0.37, 0.34, 0.79), SlotAnchor.MidLeft),
    ];

    private static PixelRect PlaceInSlot(CandidateSlot slot, int w, int h)
    {
        var r = slot.Rect;
        int left;
        int top;
        switch (slot.Anchor)
        {
            case SlotAnchor.TopRight:
                left = r.Right - w;
                top = r.Top;
                break;
            case SlotAnchor.MidRight:
                left = r.Right - w;
                top = r.Top + Math.Max(0, (r.Height - h) / 3);
                break;
            case SlotAnchor.MidLeft:
                left = r.Left;
                top = r.Top + Math.Max(0, (r.Height - h) / 3);
                break;
            case SlotAnchor.BottomCenter:
                left = r.Left + Math.Max(0, (r.Width - w) / 2);
                top = r.Bottom - h;
                break;
            default:
                left = r.Right - w;
                top = r.Top;
                break;
        }

        left = Math.Clamp(left, r.Left, Math.Max(r.Left, r.Right - w));
        top = Math.Clamp(top, r.Top, Math.Max(r.Top, r.Bottom - h));
        return new PixelRect(left, top, left + w, top + h);
    }

    private static bool IsStrictlySafe(PixelRect bounds, PixelRect viewport, IReadOnlyList<PixelRect> exclusions)
    {
        if (bounds.IsEmpty) return false;
        if (bounds.Left < viewport.Left || bounds.Top < viewport.Top ||
            bounds.Right > viewport.Right || bounds.Bottom > viewport.Bottom)
            return false;

        for (int i = 0; i < exclusions.Count; i++)
        {
            if (bounds.IntersectionArea(exclusions[i]) != 0)
                return false;
        }
        return true;
    }

    private static PixelRect NormExclusion(PixelRect vp, double x1, double y1, double x2, double y2) => new(
        vp.Left + (int)Math.Floor(vp.Width * x1),
        vp.Top + (int)Math.Floor(vp.Height * y1),
        vp.Left + (int)Math.Ceiling(vp.Width * x2),
        vp.Top + (int)Math.Ceiling(vp.Height * y2));

    private static PixelRect NormSlot(PixelRect vp, double x1, double y1, double x2, double y2) => new(
        vp.Left + (int)Math.Ceiling(vp.Width * x1),
        vp.Top + (int)Math.Ceiling(vp.Height * y1),
        vp.Left + (int)Math.Floor(vp.Width * x2),
        vp.Top + (int)Math.Floor(vp.Height * y2));
}
