using System.Runtime.InteropServices;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

/// <summary>Top-down premultiplied BGRA pixels, ready for <c>UpdateLayeredWindow</c>.</summary>
internal sealed record OverlayBitmap(int Width, int Height, byte[] Pixels);

/// <summary>
/// Draws the overlay so it reads as part of CS2's own top row: the numbers are tiles in the rhythm of the
/// avatars, the bar lines up with their health bars, and the outer edges fade like the game's banners.
/// Sizes are in 1080p HUD units times <c>scale</c>.
/// </summary>
internal static class OverlayRenderer
{
    private const int PanelAlpha = 206;
    private const int MinFontPx = 10;
    private const double BarHeight = 3.5;

    private static readonly Rgb White = new(243, 245, 248);
    private static readonly Rgb Soft = new(214, 220, 228);
    private static readonly Rgb Muted = new(184, 192, 203);
    private static readonly Rgb OkColor = new(139, 224, 122);
    private static readonly Rgb WarnColor = new(255, 196, 84);
    private static readonly Rgb ErrColor = new(255, 128, 118);

    // CS2's own team text colours, and its round banner backgrounds darkened for small text
    private static readonly Rgb CtText = new(181, 212, 238), TText = new(234, 209, 138), NoTeamText = new(226, 231, 237);
    private static readonly Rgb CtBack = new(6, 20, 32), TBack = new(30, 22, 7), NoTeamBack = new(12, 14, 18);

    private readonly record struct Rgb(byte R, byte G, byte B);

    private static Rgb Tone(OverlayTone t, Rgb neutral) => t switch
    {
        OverlayTone.Ok => OkColor,
        OverlayTone.Warn => WarnColor,
        OverlayTone.Err => ErrColor,
        _ => neutral,
    };

    private static Rgb TeamText(string team) => team == "CT" ? CtText : team == "T" ? TText : NoTeamText;
    private static Rgb TeamBack(string team) => team == "CT" ? CtBack : team == "T" ? TBack : NoTeamBack;

    /// <summary>One vertical block below the head. The highest <c>Drop</c> goes first when the card is too tall.</summary>
    private readonly record struct Block(int Drop, int Height, Action<int> Draw);

    /// <summary>
    /// The head is exactly as tall as the avatar row: title, headline, and a bar in line with the health bars.
    /// Details hang below it on lighter glass, like the equipment the game shows under a player.
    /// </summary>
    /// <param name="numbersInCard">True when there is no separate strip, so the numbers go into the card.</param>
    public static OverlayBitmap RenderCard(OverlayContent c, int width, int maxHeight, double scale, bool numbersInCard)
    {
        using var g = new Canvas(width, maxHeight, scale);
        // The left card fades towards the radar; a single panel right of the scoreboard fades to the right
        int fade = g.S(26), pad = g.S(8);
        int left = numbersInCard ? pad : fade - g.S(6), right = width - (numbersInCard ? fade - g.S(6) : pad), inner = right - left;
        var tone = Tone(c.Tone, White);
        var team = TeamText(c.Team);

        int rowH = Math.Min(maxHeight, (int)Math.Ceiling(Cs2HudLayout.RowHeight * scale)), barH = Math.Max(2, g.S(BarHeight));
        bool numbers = numbersInCard && c.Cells.Count > 0;
        int titleH = g.LineHeight(14), numH = numbers ? g.LineHeight(13) : 0;
        int headSize = 17;
        while (headSize > 13 && (g.Measure(c.Headline, headSize, true) > inner || titleH + g.LineHeight(headSize) + numH > rowH - barH - g.S(3))) headSize--;
        int headH = g.LineHeight(headSize);
        int y = Math.Max(0, (rowH - barH - titleH - headH - numH) / 2);

        void DrawHead()
        {
            var meta = numbersInCard ? c.CompactMeta : c.Meta;
            int metaW = Math.Min(inner / 2, g.Measure(meta, 13, false));
            int top = y;
            g.Text(meta, right - metaW, top, metaW, titleH, 13, false, Soft, Align.Right);
            g.Text(c.Title, left, top, inner - metaW - g.S(6), titleH, 14, true, c.Tone == OverlayTone.Neutral ? team : tone, tracking: 1);
            g.Text(c.Headline, left, top + titleH, inner, headH, headSize, true, White);
            if (numbers) DrawInlineNumbers(g, c.Cells, left, top + titleH + headH, inner, numH);
            // In the buy phase the bar is the money spent; otherwise it just carries the verdict
            int barTop = rowH - barH;
            g.Fill(0, barTop, width, barH, new Rgb(255, 255, 255), c.SpendFraction.HasValue ? 60 : 0);
            g.Fill(0, barTop, (int)Math.Round(width * (c.SpendFraction ?? 1)), barH, tone, 255);
            if (c.KeepFraction is double keep) g.Fill((int)Math.Round((width - 2) * keep), barTop - 1, 2, barH + 1, White, 255);
        }

        var blocks = new List<Block>();
        if (c.Tiles.Count > 0)
        {
            int tileH = g.LineHeight(11) + g.LineHeight(13) + g.S(3);
            blocks.Add(new(1, tileH, top =>
            {
                // Share the row by text length, so the longest value is not cut on narrow cards
                int gapX = g.S(4), n = c.Tiles.Count;
                var want = c.Tiles.Select(t => g.S(10) + Math.Max(g.Measure(t.Label, 11, false), g.Measure(t.Value, 13, true))).ToArray();
                int spare = inner - gapX * (n - 1) - want.Sum(), x2 = left - gapX;
                for (int i = 0; i < n; i++)
                {
                    int x1 = x2 + gapX;
                    x2 = i == n - 1 ? right : x1 + want[i] + spare / n;
                    g.Fill(x1, top, x2 - x1, tileH, new Rgb(150, 156, 166), 40);
                    int tx = x1 + g.S(5), tw = x2 - x1 - g.S(6);
                    g.Text(c.Tiles[i].Label, tx, top + g.S(1), tw, g.LineHeight(11), 11, false, Muted);
                    g.Text(c.Tiles[i].Value, tx, top + g.S(1) + g.LineHeight(11), tw, g.LineHeight(13), 13, true, Tone(c.Tiles[i].Tone, White));
                }
            }));
        }

        int lineH = g.LineHeight(13);
        for (int i = 0; i < Math.Min(3, c.Lines.Count); i++)
        {
            var line = c.Lines[i];
            blocks.Add(new(6 + i, lineH, top =>
            {
                int dot = Math.Max(3, g.S(4));
                g.Fill(left, top + (lineH - dot) / 2, dot, dot, tone, 255);
                g.Text(line, left + dot + g.S(6), top, inner - dot - g.S(6), lineH, 13, false, White);
            }));
        }
        AddNote(c.Action, "NEXT TIME", 2);
        AddNote(c.DemoTip, "FROM YOUR DEMOS", c.AimTipFirst ? 4 : 3);
        AddNote(c.AimTip, "YOUR MISSES, LAST 10 MATCHES", c.AimTipFirst ? 3 : 4);
        AddNote(c.Guard, "THIS MATCH", 5);

        void AddNote(string? text, string label, int drop)
        {
            if (text == null) return;
            int labelH = g.LineHeight(11), textLines = Math.Min(2, g.WrappedLines(text, inner, 13, false));
            blocks.Add(new(drop, labelH + textLines * lineH, top =>
            {
                g.Text(label, left, top, inner, labelH, 11, true, team);
                g.Text(text, left, top + labelH, inner, textLines * lineH, 13, false, White, wrap: textLines > 1);
            }));
        }

        int gap = g.S(4), padTop = g.S(5), padBottom = g.S(8);
        int Body() => blocks.Count == 0 ? 0 : padTop + blocks.Sum(b => b.Height) + gap * (blocks.Count - 1) + padBottom;
        while (blocks.Count > 0 && rowH + Body() > maxHeight)
        {
            if (gap > g.S(2)) { gap--; continue; }
            int drop = blocks.Max(b => b.Drop);
            blocks.RemoveAll(b => b.Drop == drop);
            gap = g.S(4);
        }

        int height = rowH + Body();
        var back = TeamBack(c.Team);
        g.Fill(0, 0, width, rowH, back, PanelAlpha);
        g.Fill(0, rowH, width, height - rowH, back, PanelAlpha - 24);
        DrawHead();
        int cursor = rowH + padTop;
        foreach (var b in blocks)
        {
            b.Draw(cursor);
            cursor += b.Height + gap;
        }
        g.FadeSide(fade, toLeft: !numbersInCard, height);
        if (height > rowH) g.FadeBottom(height, g.S(8));
        return g.ToBitmap(height);
    }

    /// <summary>Tiles as wide as a team avatar and a half, separated by the same gap as the avatars.</summary>
    public static OverlayBitmap RenderStrip(OverlayContent c, int width, int height, double scale)
    {
        using var g = new Canvas(width, height, scale);
        const int slots = 4; // a missing number leaves room free instead of stretching the others
        int gap = g.S(4), barH = Math.Max(2, g.S(BarHeight)), boxH = height - barH - g.S(2);
        var back = TeamBack(c.Team);

        int labelH = g.LineHeight(11), subH = g.LineHeight(12), valueSize = 20;
        while (valueSize > 15 && labelH + g.LineHeight(valueSize) + subH > boxH) valueSize--;
        int valueH = g.LineHeight(valueSize);
        // At 720p three readable lines do not fit: drop the note and let the value carry its colour
        bool withSub = labelH + valueH + subH <= boxH;
        if (!withSub) subH = 0;

        for (int i = 0; i < Math.Min(slots, c.Cells.Count); i++)
        {
            var cell = c.Cells[i];
            int x1 = (width + gap) * i / slots, w = (width + gap) * (i + 1) / slots - gap - x1;
            int tx = x1 + g.S(7), tw = w - g.S(9);
            g.Fill(x1, 0, w, boxH, back, PanelAlpha);
            g.Fill(x1, boxH + g.S(2), w, barH, Tone(cell.Tone, TeamText(c.Team)), cell.Tone == OverlayTone.Neutral ? 110 : 255);

            int y = Math.Max(0, boxH - labelH - valueH - subH) / 2;
            g.Text(cell.Label, tx, y, tw, labelH, 11, false, TeamText(c.Team));
            y += labelH;
            if (cell.Pips is { } pips) DrawPips(g, pips, tx, y, tw, valueH);
            else g.Text(cell.Value, tx, y, tw, valueH, valueSize, true, withSub ? White : Tone(cell.Tone, White));
            if (withSub) g.Text(cell.Sub, tx, y + valueH, tw, subH, 12, false, Tone(cell.Tone, Soft));
        }
        return g.ToBitmap(height);
    }

    /// <summary>Won = filled bar, lost = low bar. Shape differs as well as colour.</summary>
    private static void DrawPips(Canvas g, IReadOnlyList<bool?> pips, int x, int y, int w, int h)
    {
        int gap = g.S(3), pw = Math.Min(g.S(12), (w - gap * (OverlayContentBuilder.FormRounds - 1)) / OverlayContentBuilder.FormRounds);
        int full = (int)(h * 0.62), low = Math.Max(3, full / 3), bottom = y + h - (h - full) / 2;
        foreach (var won in pips)
        {
            int ph = won == false ? low : full;
            g.Fill(x, bottom - ph, pw, ph, won switch { true => OkColor, false => ErrColor, _ => Muted }, 255);
            x += pw + gap;
        }
    }

    /// <summary>The outcome numbers on one line, for example "If lost $4,250  Full buy". Whole items only.</summary>
    private static void DrawInlineNumbers(Canvas g, IReadOnlyList<OverlayCell> cells, int x, int y, int w, int h)
    {
        int right = x + w;
        foreach (var cell in cells)
        {
            if (cell.Pips != null || cell.Label is "THIS ROUND" or "CASH LEFT") continue; // already in the header
            int lw = g.Measure(cell.Label, 11, false), vw = g.Measure(cell.Value, 13, true), sw = g.Measure(cell.Sub, 12, false);
            int need = lw + vw + sw + g.S(8);
            bool withSub = x + need <= right;
            if (!withSub) need -= sw + g.S(4);
            if (x + need > right) break;
            g.Text(cell.Label, x, y, lw, h, 11, false, Muted);
            g.Text(cell.Value, x + lw + g.S(4), y, vw, h, 13, true, White);
            if (withSub) g.Text(cell.Sub, x + lw + vw + g.S(8), y, sw, h, 12, false, Tone(cell.Tone, Soft));
            x += need + g.S(12);
        }
    }

    private enum Align { Left, Right }

    /// <summary>A premultiplied pixel buffer plus a GDI bitmap that text is rasterised into before blending.</summary>
    private sealed unsafe class Canvas : IDisposable
    {
        private const uint DT_RIGHT = 0x2, DT_VCENTER = 0x4, DT_WORDBREAK = 0x10, DT_SINGLELINE = 0x20,
            DT_CALCRECT = 0x400, DT_NOPREFIX = 0x800, DT_EDITCONTROL = 0x2000, DT_END_ELLIPSIS = 0x8000;
        private const int ANTIALIASED_QUALITY = 4;

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFO
        {
            public uint biSize;
            public int biWidth, biHeight;
            public ushort biPlanes, biBitCount;
            public uint biCompression, biSizeImage;
            public int biXPelsPerMeter, biYPelsPerMeter;
            public uint biClrUsed, biClrImportant, colors;
        }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
        [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr hdc, uint color);
        [DllImport("gdi32.dll")] private static extern bool GdiFlush();
        [DllImport("gdi32.dll")] private static extern int SetTextCharacterExtra(IntPtr hdc, int extra);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr CreateFontW(int h, int w, int esc, int ori, int weight, uint it, uint ul, uint so, uint cs, uint op, uint cp, uint q, uint paf, string face);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern int GetTextFaceW(IntPtr hdc, int count, char* name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int DrawTextW(IntPtr hdc, string text, int count, ref RECT rect, uint format);

        private readonly int _width, _height;
        private readonly double _scale;
        private readonly byte[] _pixels;
        private readonly IntPtr _dc, _dib, _oldBitmap, _oldFont;
        private readonly byte* _mask;
        private readonly Dictionary<(int Px, bool Bold), IntPtr> _fonts = [];

        public Canvas(int width, int height, double scale)
        {
            _width = Math.Max(1, width);
            _height = Math.Max(1, height);
            _scale = scale;
            _pixels = new byte[_width * _height * 4];
            _dc = CreateCompatibleDC(IntPtr.Zero);
            var bmi = new BITMAPINFO { biSize = 40, biWidth = _width, biHeight = -_height, biPlanes = 1, biBitCount = 32 };
            _dib = CreateDIBSection(_dc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
            if (_dc == IntPtr.Zero || _dib == IntPtr.Zero) throw new InvalidOperationException("Overlay bitmap could not be created.");
            _mask = (byte*)bits;
            _oldBitmap = SelectObject(_dc, _dib);
            _oldFont = SelectObject(_dc, Font(13, false));
            SetBkMode(_dc, 1);
            SetTextColor(_dc, 0x00FFFFFF);
        }

        public int S(double units) => Math.Max(1, (int)Math.Round(units * _scale));

        private int FontPx(double units) => Math.Max(MinFontPx, (int)Math.Round(units * _scale));

        public int LineHeight(double units) => (int)Math.Ceiling(FontPx(units) * 1.2);

        // Bahnschrift ships with Windows 10 and 11 and is close to CS2's own condensed HUD type
        private IntPtr Font(double units, bool bold)
        {
            var key = (FontPx(units), bold);
            if (_fonts.TryGetValue(key, out var f)) return f;
            f = Create(bold ? "Bahnschrift SemiBold Condensed" : "Bahnschrift SemiCondensed");
            var prev = SelectObject(_dc, f);
            var name = stackalloc char[64];
            int len = GetTextFaceW(_dc, 64, name);
            SelectObject(_dc, prev);
            if (!new string(name, 0, Math.Max(0, len - 1)).StartsWith("Bahnschrift", StringComparison.OrdinalIgnoreCase))
            {
                DeleteObject(f);
                f = Create("Segoe UI");
            }
            _fonts[key] = f;
            return f;

            IntPtr Create(string face) => CreateFontW(-key.Item1, 0, 0, 0, bold ? 600 : 400, 0, 0, 0, 1, 0, 0, ANTIALIASED_QUALITY, 0, face);
        }

        public int Measure(string text, double units, bool bold)
        {
            SelectObject(_dc, Font(units, bold));
            var rc = new RECT { Right = 10000 };
            DrawTextW(_dc, text, -1, ref rc, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX);
            return rc.Right - rc.Left + 1;
        }

        public int WrappedLines(string text, int width, double units, bool bold)
        {
            SelectObject(_dc, Font(units, bold));
            var one = new RECT { Right = 10000 };
            int lineH = Math.Max(1, DrawTextW(_dc, "Ag", -1, ref one, DT_CALCRECT | DT_SINGLELINE | DT_NOPREFIX));
            var rc = new RECT { Right = width };
            return Math.Max(1, DrawTextW(_dc, text, -1, ref rc, DT_CALCRECT | DT_WORDBREAK | DT_NOPREFIX) / lineH);
        }

        public void Text(string text, int x, int y, int w, int h, double units, bool bold, Rgb color, Align align = Align.Left, bool wrap = false, double tracking = 0)
        {
            int x1 = Math.Max(0, x), y1 = Math.Max(0, y), x2 = Math.Min(_width, x + w), y2 = Math.Min(_height, y + h);
            if (x2 <= x1 || y2 <= y1 || text.Length == 0) return;
            for (int row = y1; row < y2; row++)
                new Span<byte>(_mask + (row * _width + x1) * 4, (x2 - x1) * 4).Clear();

            SelectObject(_dc, Font(units, bold));
            var rc = new RECT { Left = x, Top = y, Right = x + w, Bottom = y + h };
            uint flags = DT_NOPREFIX | DT_END_ELLIPSIS | (align == Align.Right ? DT_RIGHT : 0) |
                         (wrap ? DT_WORDBREAK | DT_EDITCONTROL : DT_SINGLELINE | DT_VCENTER);
            if (tracking > 0) SetTextCharacterExtra(_dc, S(tracking));
            DrawTextW(_dc, text, -1, ref rc, flags);
            if (tracking > 0) SetTextCharacterExtra(_dc, 0);
            GdiFlush();

            // The game puts a soft shadow under its HUD text; it keeps thin strokes readable over snow and sky
            int drop = Math.Max(1, (int)Math.Round(_scale));
            for (int pass = 0; pass < 2; pass++)
            {
                int shift = pass == 0 ? drop : 0;
                for (int row = y1; row < y2 && row + shift < _height; row++)
                {
                    byte* m = _mask + (row * _width + x1) * 4;
                    for (int col = x1; col < x2 && col + shift < _width; col++, m += 4)
                        if (m[1] != 0) Blend(((row + shift) * _width + col + shift) * 4, pass == 0 ? default : color, pass == 0 ? m[1] * 3 / 5 : m[1]);
                }
            }
        }

        public void Fill(int x, int y, int w, int h, Rgb color, int alpha)
        {
            int x1 = Math.Max(0, x), y1 = Math.Max(0, y), x2 = Math.Min(_width, x + w), y2 = Math.Min(_height, y + h);
            for (int row = y1; row < y2; row++)
                for (int col = x1; col < x2; col++)
                    Blend((row * _width + col) * 4, color, alpha);
        }

        /// <summary>Fades the panel out over its outer <paramref name="length"/> pixels.</summary>
        public void FadeSide(int length, bool toLeft, int height)
        {
            for (int i = 0; i < Math.Min(length, _width); i++)
            {
                int keep = Ease((i + 0.5) / length), col = toLeft ? i : _width - 1 - i;
                for (int row = 0; row < height; row++) Scale((row * _width + col) * 4, keep);
            }
        }

        public void FadeBottom(int height, int length)
        {
            for (int i = 0; i < Math.Min(length, height); i++)
            {
                int keep = Ease((i + 0.5) / length), row = height - 1 - i;
                for (int col = 0; col < _width; col++) Scale((row * _width + col) * 4, keep);
            }
        }

        private static int Ease(double t) => (int)Math.Round(255 * t * t * (3 - 2 * t));

        private void Scale(int p, int keep)
        {
            for (int k = 0; k < 4; k++) _pixels[p + k] = (byte)((_pixels[p + k] * keep + 127) / 255);
        }

        private void Blend(int p, Rgb c, int a)
        {
            int inv = 255 - a;
            _pixels[p] = (byte)((c.B * a + _pixels[p] * inv + 127) / 255);
            _pixels[p + 1] = (byte)((c.G * a + _pixels[p + 1] * inv + 127) / 255);
            _pixels[p + 2] = (byte)((c.R * a + _pixels[p + 2] * inv + 127) / 255);
            _pixels[p + 3] = (byte)((255 * a + _pixels[p + 3] * inv + 127) / 255);
        }

        public OverlayBitmap ToBitmap(int height)
        {
            int h = Math.Clamp(height, 1, _height);
            return new OverlayBitmap(_width, h, _pixels.AsSpan(0, _width * h * 4).ToArray());
        }

        public void Dispose()
        {
            SelectObject(_dc, _oldFont);
            foreach (var f in _fonts.Values) DeleteObject(f);
            SelectObject(_dc, _oldBitmap);
            DeleteObject(_dib);
            DeleteDC(_dc);
        }
    }
}
