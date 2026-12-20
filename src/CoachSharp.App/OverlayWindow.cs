using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CoachSharp.Core.Steam;

namespace CoachSharp.App;

/// <summary>
/// Zero-injection, 100% VAC-safe native Win32 click-through end-of-round overlay.
/// Uses <c>WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED</c>
/// with pure GDI drawing (~0 MB RAM overhead, instant show/hide, never steals focus, never covers the buy menu).
/// </summary>
internal sealed unsafe class OverlayWindow : IDisposable
{
    private const string ClassName = "CoachSharpRoundOverlay";
    private const uint WS_POPUP = 0x80000000;
    private const uint WS_EX_TOPMOST = 0x00000008;
    private const uint WS_EX_TOOLWINDOW = 0x00000080;
    private const uint WS_EX_TRANSPARENT = 0x00000020;
    private const uint WS_EX_NOACTIVATE = 0x08000000;
    private const uint WS_EX_LAYERED = 0x00080000;
    private const uint LWA_ALPHA = 0x00000002;
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const int WM_PAINT = 0x000F;
    private const int WM_ERASEBKGND = 0x0014;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWCP_ROUND = 2;
    private const int TRANSPARENT = 1;
    private const uint DT_LEFT = 0x0000;
    private const uint DT_RIGHT = 0x0002;
    private const uint DT_WORDBREAK = 0x0010;
    private const uint DT_SINGLELINE = 0x0020;
    private const uint DT_VCENTER = 0x0004;
    private const int FW_NORMAL = 400;
    private const int FW_SEMIBOLD = 600;
    private const int FW_BOLD = 700;
    private const int CLEARTYPE_QUALITY = 5;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const int OverlayWidth = 340;
    private const int OverlayMinHeight = 108;

    private static OverlayWindow? _active;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct WNDCLASSEXW
    {
        public uint cbSize;
        public uint style;
        public delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr, IntPtr, IntPtr> lpfnWndProc;
        public int cbClsExtra;
        public int cbWndExtra;
        public IntPtr hInstance;
        public IntPtr hIcon;
        public IntPtr hCursor;
        public IntPtr hbrBackground;
        public char* lpszMenuName;
        public char* lpszClassName;
        public IntPtr hIconSm;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PAINTSTRUCT
    {
        public IntPtr hdc;
        public int fErase;
        public RECT rcPaint;
        public int fRestore;
        public int fIncUpdate;
        public fixed byte rgbReserved[32];
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool SetLayeredWindowAttributes(IntPtr hwnd, uint crKey, byte bAlpha, uint dwFlags);
    [DllImport("user32.dll")] private static extern bool InvalidateRect(IntPtr hwnd, IntPtr rect, bool erase);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern int FillRect(IntPtr hdc, ref RECT rect, IntPtr hbr);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int DrawTextW(IntPtr hdc, string text, int count, ref RECT rect, uint format);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint colorRef);
    [DllImport("gdi32.dll")] private static extern IntPtr CreatePen(int style, int width, uint colorRef);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr hdc, uint colorRef);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int h, int w, int esc, int ori, int weight, uint it, uint ul, uint so, uint cs, uint op, uint cp, uint q, uint paf, string face);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private static uint Rgb(int r, int g, int b) => (uint)(r | (g << 8) | (b << 16));

    private IntPtr _hwnd;
    private GsiRoundFeedback? _feedback;
    private string _corner = "right-top";
    private bool _disposed;

    public OverlayWindow()
    {
        _active = this;
        var hInst = GetModuleHandleW(null);
        fixed (char* pClass = ClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = hInst,
                lpszClassName = pClass,
            };
            RegisterClassExW(ref wc);
        }

        _hwnd = CreateWindowExW(
            WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED,
            ClassName,
            "CoachSharp Round Overlay",
            WS_POPUP,
            0, 0, OverlayWidth, OverlayMinHeight,
            IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            SetLayeredWindowAttributes(_hwnd, 0, 238, LWA_ALPHA);
            int round = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
    }

    public void SetCorner(string corner)
    {
        _corner = string.IsNullOrWhiteSpace(corner) ? "right-top" : corner;
        if (_hwnd != IntPtr.Zero && _feedback != null)
            PositionWindow(ComputeHeight(_feedback));
    }

    public void ShowFeedback(GsiRoundFeedback fb)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        _feedback = fb;
        int h = ComputeHeight(fb);
        PositionWindow(h);
        InvalidateRect(_hwnd, IntPtr.Zero, true);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void Hide()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        ShowWindow(_hwnd, SW_HIDE);
    }

    private int ComputeHeight(GsiRoundFeedback fb)
    {
        int lines = Math.Max(1, fb.Issues.Count);
        int extraTip = string.IsNullOrWhiteSpace(fb.Tip) ? 0 : 28;
        return Math.Max(OverlayMinHeight, 62 + lines * 22 + extraTip + 14);
    }

    private void PositionWindow(int h)
    {
        int sw = Math.Max(800, GetSystemMetrics(SM_CXSCREEN));
        int sh = Math.Max(600, GetSystemMetrics(SM_CYSCREEN));
        int x = _corner == "left-top" ? 20 : sw - OverlayWidth - 20;
        int y = _corner == "right-mid" ? Math.Max(120, (sh - h) / 2 - 40) : 132;
        SetWindowPos(_hwnd, HWND_TOPMOST, x, y, OverlayWidth, h, SWP_NOACTIVATE);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_NCHITTEST) return new IntPtr(HTTRANSPARENT);
        if (msg == WM_ERASEBKGND) return new IntPtr(1);
        if (msg == WM_PAINT)
        {
            var self = _active;
            if (self != null) self.Paint(hwnd);
            return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private void Paint(IntPtr hwnd)
    {
        var hdc = BeginPaint(hwnd, out var ps);
        try
        {
            var fb = _feedback;
            int w = OverlayWidth;
            int h = fb != null ? ComputeHeight(fb) : OverlayMinHeight;

            var bg = CreateSolidBrush(Rgb(11, 14, 20)); // #0B0E14
            var full = new RECT { Left = 0, Top = 0, Right = w, Bottom = h };
            FillRect(hdc, ref full, bg);
            DeleteObject(bg);

            // Crisp 1px border so the card never blends into bright CS2 maps
            var borderBrush = CreateSolidBrush(Rgb(35, 43, 56));
            var bTop = new RECT { Left = 0, Top = 0, Right = w, Bottom = 1 };
            var bBot = new RECT { Left = 0, Top = h - 1, Right = w, Bottom = h };
            var bLeft = new RECT { Left = 0, Top = 0, Right = 1, Bottom = h };
            var bRight = new RECT { Left = w - 1, Top = 0, Right = w, Bottom = h };
            FillRect(hdc, ref bTop, borderBrush);
            FillRect(hdc, ref bBot, borderBrush);
            FillRect(hdc, ref bLeft, borderBrush);
            FillRect(hdc, ref bRight, borderBrush);
            DeleteObject(borderBrush);

            var accentColor = fb?.Severity switch
            {
                "ok" => Rgb(16, 185, 129),   // #10B981
                "err" => Rgb(239, 68, 68),   // #EF4444
                _ => Rgb(245, 158, 11),      // #F59E0B
            };
            var stripe = CreateSolidBrush(accentColor);
            var bar = new RECT { Left = 1, Top = 1, Right = w - 1, Bottom = 4 };
            FillRect(hdc, ref bar, stripe);
            DeleteObject(stripe);

            if (fb == null) return;

            SetBkMode(hdc, TRANSPARENT);
            var fontHead = CreateFontW(-13, 0, 0, 0, FW_BOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
            var fontBody = CreateFontW(-12, 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
            var fontMeta = CreateFontW(-11, 0, 0, 0, FW_NORMAL, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");

            // Header row: Round + outcome + K / DMG
            var prevFont = SelectObject(hdc, fontHead);
            SetTextColor(hdc, accentColor);
            var outcome = fb.Won == true ? "WON" : fb.Won == false ? "LOST" : "OVER";
            var rcHead = new RECT { Left = 14, Top = 10, Right = w - 14, Bottom = 30 };
            DrawTextW(hdc, $"ROUND {fb.Round} · {outcome}", -1, ref rcHead, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

            SetTextColor(hdc, Rgb(226, 232, 240));
            DrawTextW(hdc, $"{fb.Kills}K · {fb.Damage} DMG", -1, ref rcHead, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

            // Divider
            var divBrush = CreateSolidBrush(Rgb(35, 43, 56));
            var rcDiv = new RECT { Left = 14, Top = 33, Right = w - 14, Bottom = 34 };
            FillRect(hdc, ref rcDiv, divBrush);
            DeleteObject(divBrush);

            // Issues or clean round headline
            SelectObject(hdc, fontBody);
            int y = 42;
            if (fb.Issues.Count == 0)
            {
                SetTextColor(hdc, Rgb(226, 232, 240));
                var rcLine = new RECT { Left = 14, Top = y, Right = w - 14, Bottom = y + 22 };
                DrawTextW(hdc, fb.Headline, -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER);
                y += 24;
            }
            else
            {
                SetTextColor(hdc, Rgb(241, 245, 249));
                foreach (var issue in fb.Issues)
                {
                    var rcLine = new RECT { Left = 14, Top = y, Right = w - 14, Bottom = y + 21 };
                    DrawTextW(hdc, $"• {issue}", -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER);
                    y += 22;
                }
            }

            if (!string.IsNullOrWhiteSpace(fb.Tip))
            {
                SelectObject(hdc, fontMeta);
                SetTextColor(hdc, Rgb(245, 158, 11));
                var rcTipLbl = new RECT { Left = 14, Top = y + 2, Right = w - 14, Bottom = h - 8 };
                DrawTextW(hdc, "ACTION:", -1, ref rcTipLbl, DT_LEFT | DT_SINGLELINE);
                SetTextColor(hdc, Rgb(148, 163, 184));
                var rcTip = new RECT { Left = 64, Top = y + 2, Right = w - 14, Bottom = h - 8 };
                DrawTextW(hdc, fb.Tip, -1, ref rcTip, DT_LEFT | DT_WORDBREAK);
            }

            SelectObject(hdc, prevFont);
            DeleteObject(fontHead);
            DeleteObject(fontBody);
            DeleteObject(fontMeta);
        }
        finally
        {
            EndPaint(hwnd, ref ps);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_active == this) _active = null;
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }
    }
}
