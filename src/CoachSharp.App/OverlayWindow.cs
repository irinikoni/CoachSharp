using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Win32;

namespace CoachSharp.App;

internal sealed record OverlayDisplaySnapshot(
    int MonitorWidth,
    int MonitorHeight,
    double DpiScale,
    int DpiPct,
    bool Cs2Detected,
    int ViewportWidth,
    int ViewportHeight,
    string AspectLabel,
    string ResolvedZone,
    double EffectiveScale,
    bool ShiftedForSafety,
    string? Cs2VideoRes);

/// <summary>
/// Zero-injection, 100% VAC-safe native Win32 click-through overlay.
/// Uses <c>WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED</c>
/// with pure GDI drawing (~0 MB RAM overhead, instant show/hide, never steals focus, never covers CS2 HUD elements).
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
    private const uint DT_END_ELLIPSIS = 0x00008000;
    private const int FW_NORMAL = 400;
    private const int FW_SEMIBOLD = 600;
    private const int FW_BOLD = 700;
    private const int CLEARTYPE_QUALITY = 5;
    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int MDT_EFFECTIVE_DPI = 0;
    private const double BaseDpi = 96.0;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const int BaseOverlayWidth = 320;
    private const int BaseOverlayMinHeight = 112;
    private const int BaseTipHeight = 46;
    private const long Cs2HwndRefreshMs = 2000;
    private const long VideoInfoRefreshMs = 5000;

    private static OverlayWindow? _active;

    private enum ActiveCardMode
    {
        None,
        RoundFeedback,
        BuyAdvice,
        PostDeath,
        FreezetimeTip,
    }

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
    private struct POINT { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public uint cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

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
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetClientRect(IntPtr hwnd, out RECT lpRect);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool ClientToScreen(IntPtr hwnd, ref POINT lpPoint);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT ps);
    [DllImport("user32.dll")] private static extern int FillRect(IntPtr hdc, ref RECT rect, IntPtr hbr);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int DrawTextW(IntPtr hdc, string text, int count, ref RECT rect, uint format);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(uint colorRef);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")] private static extern int SetBkMode(IntPtr hdc, int mode);
    [DllImport("gdi32.dll")] private static extern uint SetTextColor(IntPtr hdc, uint colorRef);
    [DllImport("gdi32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateFontW(int h, int w, int esc, int ori, int weight, uint it, uint ul, uint so, uint cs, uint op, uint cp, uint q, uint paf, string face);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private static uint Rgb(int r, int g, int b) => (uint)(r | (g << 8) | (b << 16));

    private readonly record struct ViewportResolution(
        PixelRect Viewport,
        PixelRect MonitorRect,
        double DpiScale,
        bool Cs2Detected);

    private IntPtr _hwnd;
    private IntPtr _cachedCs2Hwnd;
    private long _lastCs2LookupTick;
    private string? _cachedVideoRes;
    private long _lastVideoLookupTick;

    private ActiveCardMode _mode = ActiveCardMode.None;
    private GsiRoundFeedback? _feedback;
    private GsiBuyPhaseAdvice? _buyAdvice;
    private GsiPostDeathSummary? _deathSummary;
    private string? _freezetimeTip;

    private string _corner = "right-top";
    private double _dpiScale = 1.0;
    private int _currentWidth = BaseOverlayWidth;
    private int _currentHeight = BaseOverlayMinHeight;
    private OverlayPlacementResult? _lastPlacement;
    private OverlayDisplaySnapshot? _lastDisplaySnapshot;
    private readonly object _snapshotGate = new();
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
            0, 0, BaseOverlayWidth, BaseOverlayMinHeight,
            IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            SetLayeredWindowAttributes(_hwnd, 0, 238, LWA_ALPHA);
            int round = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        }
    }

    public OverlayDisplaySnapshot GetDisplaySnapshot()
    {
        var vr = ResolveTargetViewport();
        var phase = _mode switch
        {
            ActiveCardMode.BuyAdvice or ActiveCardMode.FreezetimeTip => OverlayPhase.BuyPhase,
            ActiveCardMode.PostDeath => OverlayPhase.PostDeath,
            _ => OverlayPhase.RoundOver,
        };
        var placement = _lastPlacement ?? OverlaySafeZone.ComputePlacement(
            vr.Viewport,
            vr.DpiScale,
            _corner,
            phase,
            BaseOverlayWidth,
            148);
        var aspect = OverlaySafeZone.ClassifyAspect(vr.Viewport.Width, vr.Viewport.Height);
        var snap = new OverlayDisplaySnapshot(
            MonitorWidth: vr.MonitorRect.Width,
            MonitorHeight: vr.MonitorRect.Height,
            DpiScale: Math.Round(vr.DpiScale, 2),
            DpiPct: (int)Math.Round(vr.DpiScale * 100),
            Cs2Detected: vr.Cs2Detected,
            ViewportWidth: vr.Viewport.Width,
            ViewportHeight: vr.Viewport.Height,
            AspectLabel: OverlaySafeZone.FormatAspectLabel(aspect),
            ResolvedZone: placement.ResolvedZone,
            EffectiveScale: Math.Round(placement.EffectiveScale, 2),
            ShiftedForSafety: placement.ShiftedForSafety,
            Cs2VideoRes: ReadCachedCs2VideoRes());
        lock (_snapshotGate) _lastDisplaySnapshot = snap;
        return snap;
    }

    public void SetCorner(string corner)
    {
        _corner = string.IsNullOrWhiteSpace(corner) ? "right-top" : corner;
        if (_hwnd == IntPtr.Zero) return;

        switch (_mode)
        {
            case ActiveCardMode.BuyAdvice when _buyAdvice != null:
                PositionWindow(OverlayPhase.BuyPhase, ComputeBaseBuyHeight(_buyAdvice));
                InvalidateRect(_hwnd, IntPtr.Zero, true);
                break;
            case ActiveCardMode.PostDeath when _deathSummary != null:
                PositionWindow(OverlayPhase.PostDeath, ComputeBaseDeathHeight(_deathSummary));
                InvalidateRect(_hwnd, IntPtr.Zero, true);
                break;
            case ActiveCardMode.RoundFeedback when _feedback != null:
                PositionWindow(OverlayPhase.RoundOver, ComputeBaseFeedbackHeight(_feedback));
                InvalidateRect(_hwnd, IntPtr.Zero, true);
                break;
            case ActiveCardMode.FreezetimeTip:
                PositionWindow(OverlayPhase.BuyPhase, BaseTipHeight);
                InvalidateRect(_hwnd, IntPtr.Zero, true);
                break;
            default:
                _lastPlacement = null;
                break;
        }
    }

    public void ShowBuyAdvice(GsiBuyPhaseAdvice advice)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        _mode = ActiveCardMode.BuyAdvice;
        _buyAdvice = advice;
        _freezetimeTip = null;
        _deathSummary = null;
        _feedback = null;
        PositionWindow(OverlayPhase.BuyPhase, ComputeBaseBuyHeight(advice));
        InvalidateRect(_hwnd, IntPtr.Zero, true);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void HideBuyAdvice()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        if (_mode is not (ActiveCardMode.BuyAdvice or ActiveCardMode.FreezetimeTip)) return;
        _mode = ActiveCardMode.None;
        _buyAdvice = null;
        _freezetimeTip = null;
        ShowWindow(_hwnd, SW_HIDE);
    }

    public void ShowPostDeath(GsiPostDeathSummary summary)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        _mode = ActiveCardMode.PostDeath;
        _deathSummary = summary;
        _buyAdvice = null;
        _freezetimeTip = null;
        _feedback = null;
        PositionWindow(OverlayPhase.PostDeath, ComputeBaseDeathHeight(summary));
        InvalidateRect(_hwnd, IntPtr.Zero, true);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void ShowFeedback(GsiRoundFeedback fb)
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        _mode = ActiveCardMode.RoundFeedback;
        _feedback = fb;
        _buyAdvice = null;
        _deathSummary = null;
        _freezetimeTip = null;
        PositionWindow(OverlayPhase.RoundOver, ComputeBaseFeedbackHeight(fb));
        InvalidateRect(_hwnd, IntPtr.Zero, true);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void ShowFreezetimeTip(string text)
    {
        if (_disposed || _hwnd == IntPtr.Zero || string.IsNullOrWhiteSpace(text)) return;
        _mode = ActiveCardMode.FreezetimeTip;
        _feedback = null;
        _buyAdvice = null;
        _deathSummary = null;
        _freezetimeTip = text.Trim();
        PositionWindow(OverlayPhase.BuyPhase, BaseTipHeight);
        InvalidateRect(_hwnd, IntPtr.Zero, true);
        ShowWindow(_hwnd, SW_SHOWNOACTIVATE);
    }

    public void HideFreezetimeTip()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        if (_mode is not (ActiveCardMode.FreezetimeTip or ActiveCardMode.BuyAdvice)) return;
        _mode = ActiveCardMode.None;
        _freezetimeTip = null;
        _buyAdvice = null;
        ShowWindow(_hwnd, SW_HIDE);
    }

    public void Hide()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        _mode = ActiveCardMode.None;
        _freezetimeTip = null;
        _buyAdvice = null;
        ShowWindow(_hwnd, SW_HIDE);
    }

    private int S(int px) => Math.Max(1, (int)Math.Round(px * _dpiScale));

    private static int ComputeBaseBuyHeight(GsiBuyPhaseAdvice advice)
    {
        int lines = Math.Clamp(advice.Checklist.Count, 1, 4);
        int tipExtra = string.IsNullOrWhiteSpace(advice.HistoricalTip) ? 0 : 24;
        return 100 + lines * 18 + tipExtra;
    }

    private static int ComputeBaseDeathHeight(GsiPostDeathSummary summary)
    {
        int lines = Math.Max(1, Math.Min(4, summary.Issues.Count));
        int tipExtra = string.IsNullOrWhiteSpace(summary.Tip) ? 0 : 28;
        return 92 + lines * 20 + tipExtra;
    }

    private static int ComputeBaseFeedbackHeight(GsiRoundFeedback fb)
    {
        int lines = Math.Max(1, Math.Min(4, fb.Issues.Count));
        int extraTip = string.IsNullOrWhiteSpace(fb.Tip) ? 0 : 28;
        return Math.Max(BaseOverlayMinHeight, 62 + lines * 22 + extraTip + 14);
    }

    private void PositionWindow(OverlayPhase phase, int desiredBaseHeight)
    {
        var vr = ResolveTargetViewport();
        var placement = OverlaySafeZone.ComputePlacement(
            vr.Viewport,
            vr.DpiScale,
            _corner,
            phase,
            BaseOverlayWidth,
            desiredBaseHeight);

        _lastPlacement = placement;
        _dpiScale = placement.EffectiveScale;
        _currentWidth = Math.Max(1, placement.Bounds.Width);
        _currentHeight = Math.Max(1, placement.Bounds.Height);

        var aspect = OverlaySafeZone.ClassifyAspect(vr.Viewport.Width, vr.Viewport.Height);
        var snap = new OverlayDisplaySnapshot(
            MonitorWidth: vr.MonitorRect.Width,
            MonitorHeight: vr.MonitorRect.Height,
            DpiScale: Math.Round(vr.DpiScale, 2),
            DpiPct: (int)Math.Round(vr.DpiScale * 100),
            Cs2Detected: vr.Cs2Detected,
            ViewportWidth: vr.Viewport.Width,
            ViewportHeight: vr.Viewport.Height,
            AspectLabel: OverlaySafeZone.FormatAspectLabel(aspect),
            ResolvedZone: placement.ResolvedZone,
            EffectiveScale: Math.Round(placement.EffectiveScale, 2),
            ShiftedForSafety: placement.ShiftedForSafety,
            Cs2VideoRes: ReadCachedCs2VideoRes());
        lock (_snapshotGate) _lastDisplaySnapshot = snap;

        SetWindowPos(_hwnd, HWND_TOPMOST, placement.Bounds.Left, placement.Bounds.Top, _currentWidth, _currentHeight, SWP_NOACTIVATE);
    }

    private ViewportResolution ResolveTargetViewport()
    {
        var cs2Hwnd = ResolveCs2MainWindow();
        if (cs2Hwnd != IntPtr.Zero && !IsIconic(cs2Hwnd))
        {
            var hMon = MonitorFromWindow(cs2Hwnd, MONITOR_DEFAULTTONEAREST);
            uint dpi = TryGetMonitorDpi(hMon);
            double scale = Math.Clamp(dpi / BaseDpi, 1.0, 2.5);
            TryGetMonitorRects(hMon, out var monRect, out var workRect);

            if (TryGetClientScreenRect(cs2Hwnd, out var clientViewport) &&
                clientViewport.Width >= 320 && clientViewport.Height >= 240)
            {
                var monPx = monRect.Right > monRect.Left ? ToPixelRect(monRect) : clientViewport;
                return new ViewportResolution(clientViewport, monPx, scale, Cs2Detected: true);
            }

            if (monRect.Right > monRect.Left && monRect.Bottom > monRect.Top)
            {
                var monPx = ToPixelRect(monRect);
                return new ViewportResolution(monPx, monPx, scale, Cs2Detected: true);
            }
            if (workRect.Right > workRect.Left && workRect.Bottom > workRect.Top)
            {
                var workPx = ToPixelRect(workRect);
                return new ViewportResolution(workPx, workPx, scale, Cs2Detected: true);
            }
        }

        // Primary monitor fallback with real DPI detection (never hardcode 1.0)
        var hPrimary = MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);
        uint primaryDpi = TryGetMonitorDpi(hPrimary);
        double primaryScale = Math.Clamp(primaryDpi / BaseDpi, 1.0, 2.5);
        if (TryGetMonitorRects(hPrimary, out var pMon, out var pWork))
        {
            var vp = pWork.Right > pWork.Left && pWork.Bottom > pWork.Top ? ToPixelRect(pWork) : ToPixelRect(pMon);
            var mon = pMon.Right > pMon.Left && pMon.Bottom > pMon.Top ? ToPixelRect(pMon) : vp;
            return new ViewportResolution(vp, mon, primaryScale, Cs2Detected: false);
        }

        int sw = Math.Max(800, GetSystemMetrics(SM_CXSCREEN));
        int sh = Math.Max(600, GetSystemMetrics(SM_CYSCREEN));
        var fallbackRect = new PixelRect(0, 0, sw, sh);
        return new ViewportResolution(fallbackRect, fallbackRect, primaryScale, Cs2Detected: false);
    }

    private string? ReadCachedCs2VideoRes()
    {
        long now = Environment.TickCount64;
        if (_cachedVideoRes != null && now - _lastVideoLookupTick < VideoInfoRefreshMs)
            return _cachedVideoRes;
        _lastVideoLookupTick = now;
        try
        {
            var steamPath = SteamEnvironment.FindSteamPath();
            var cfgDir = SteamEnvironment.FindActiveCs2CfgDir(steamPath);
            if (!string.IsNullOrEmpty(cfgDir))
            {
                var info = SteamEnvironment.ReadCs2VideoInfo(cfgDir);
                if (info.Width > 0 && info.Height > 0)
                {
                    _cachedVideoRes = $"{info.Width}x{info.Height} ({info.AspectLabel})";
                    return _cachedVideoRes;
                }
            }
        }
        catch { }
        return _cachedVideoRes;
    }

    private static PixelRect ToPixelRect(RECT r) => new(r.Left, r.Top, r.Right, r.Bottom);

    private static bool TryGetClientScreenRect(IntPtr hwnd, out PixelRect rect)
    {
        rect = default;
        if (hwnd == IntPtr.Zero) return false;
        try
        {
            if (!GetClientRect(hwnd, out var client)) return false;
            if (client.Right <= client.Left || client.Bottom <= client.Top) return false;
            var pt = new POINT { X = client.Left, Y = client.Top };
            if (!ClientToScreen(hwnd, ref pt)) return false;
            rect = new PixelRect(pt.X, pt.Y, pt.X + (client.Right - client.Left), pt.Y + (client.Bottom - client.Top));
            return true;
        }
        catch
        {
            return false;
        }
    }

    private IntPtr ResolveCs2MainWindow()
    {
        long now = Environment.TickCount64;
        if (_cachedCs2Hwnd != IntPtr.Zero && IsWindow(_cachedCs2Hwnd) && now - _lastCs2LookupTick < Cs2HwndRefreshMs)
            return _cachedCs2Hwnd;

        _lastCs2LookupTick = now;
        IntPtr found = IntPtr.Zero;
        try
        {
            var procs = Process.GetProcessesByName("cs2");
            foreach (var p in procs)
            {
                try
                {
                    if (found == IntPtr.Zero && p.MainWindowHandle != IntPtr.Zero && IsWindow(p.MainWindowHandle))
                        found = p.MainWindowHandle;
                }
                catch { }
                finally
                {
                    p.Dispose();
                }
            }
        }
        catch { }

        _cachedCs2Hwnd = found;
        return found;
    }

    private static bool TryGetMonitorRects(IntPtr hMonitor, out RECT rcMonitor, out RECT rcWork)
    {
        rcMonitor = default;
        rcWork = default;
        if (hMonitor == IntPtr.Zero) return false;
        try
        {
            var mi = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
            if (!GetMonitorInfoW(hMonitor, ref mi)) return false;
            rcMonitor = mi.rcMonitor;
            rcWork = (mi.rcWork.Right > mi.rcWork.Left && mi.rcWork.Bottom > mi.rcWork.Top)
                ? mi.rcWork
                : mi.rcMonitor;
            return rcMonitor.Right > rcMonitor.Left && rcMonitor.Bottom > rcMonitor.Top;
        }
        catch
        {
            return false;
        }
    }

    private static uint TryGetMonitorDpi(IntPtr hMonitor)
    {
        if (hMonitor == IntPtr.Zero) return (uint)BaseDpi;
        try
        {
            int hr = GetDpiForMonitor(hMonitor, MDT_EFFECTIVE_DPI, out uint dpiX, out _);
            if (hr == 0 && dpiX is >= 48 and <= 480)
                return dpiX;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        catch { }
        return (uint)BaseDpi;
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg == WM_NCHITTEST) return new IntPtr(HTTRANSPARENT);
        if (msg == WM_ERASEBKGND) return new IntPtr(1);
        if (msg == WM_PAINT)
        {
            try
            {
                var self = _active;
                if (self != null) self.Paint(hwnd);
            }
            catch (Exception ex)
            {
                SafeLog.Warn($"Overlay WM_PAINT error: {ex.Message}");
            }
            return IntPtr.Zero;
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private uint SeverityColor(string? severity) => severity switch
    {
        "ok" => Rgb(16, 185, 129),   // #10B981
        "err" => Rgb(239, 68, 68),   // #EF4444
        _ => Rgb(245, 158, 11),      // #F59E0B
    };

    private void Paint(IntPtr hwnd)
    {
        var hdc = BeginPaint(hwnd, out var ps);
        try
        {
            int w = _currentWidth;
            int h = _currentHeight;
            int borderPx = S(1);

            switch (_mode)
            {
                case ActiveCardMode.FreezetimeTip when !string.IsNullOrWhiteSpace(_freezetimeTip):
                    PaintFreezetimeTip(hdc, w, h, borderPx, _freezetimeTip);
                    return;
                case ActiveCardMode.BuyAdvice when _buyAdvice != null:
                    PaintBuyAdvice(hdc, w, h, borderPx, _buyAdvice);
                    return;
                case ActiveCardMode.PostDeath when _deathSummary != null:
                    PaintPostDeath(hdc, w, h, borderPx, _deathSummary);
                    return;
                default:
                    PaintRoundFeedback(hdc, w, h, borderPx, _feedback);
                    return;
            }
        }
        finally
        {
            EndPaint(hwnd, ref ps);
        }
    }

    private void PaintCardChrome(IntPtr hdc, int w, int h, int borderPx, uint accentColor)
    {
        var bg = CreateSolidBrush(Rgb(11, 14, 20)); // #0B0E14
        var full = new RECT { Left = 0, Top = 0, Right = w, Bottom = h };
        FillRect(hdc, ref full, bg);
        DeleteObject(bg);

        var borderBrush = CreateSolidBrush(Rgb(35, 43, 56));
        FillBorder(hdc, w, h, borderPx, borderBrush);
        DeleteObject(borderBrush);

        var stripe = CreateSolidBrush(accentColor);
        var bar = new RECT { Left = borderPx, Top = borderPx, Right = w - borderPx, Bottom = borderPx + S(3) };
        FillRect(hdc, ref bar, stripe);
        DeleteObject(stripe);
    }

    private void PaintBuyAdvice(IntPtr hdc, int w, int h, int borderPx, GsiBuyPhaseAdvice advice)
    {
        var accent = SeverityColor(advice.Severity);
        PaintCardChrome(hdc, w, h, borderPx, accent);
        SetBkMode(hdc, TRANSPARENT);

        bool compact = h < S(128);
        int padX = S(10);

        if (compact)
        {
            var fontHead = CreateFontW(-S(11), 0, 0, 0, FW_BOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
            var fontBody = CreateFontW(-S(10), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
            var prev = SelectObject(hdc, fontHead);

            int row1Top = S(6);
            int row1Bot = S(24);
            SetTextColor(hdc, accent);
            var rcLeft = new RECT { Left = padX, Top = row1Top, Right = w - padX, Bottom = row1Bot };
            DrawTextW(hdc, $"{advice.BuyCall} · ${advice.CurrentMoney:N0}", -1, ref rcLeft, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

            SetTextColor(hdc, Rgb(148, 163, 184));
            var rightTag = advice.ReserveFloor > 0
                ? $"Floor ${advice.ReserveFloor:N0}"
                : $"Gear ${advice.EquipValue:N0}";
            DrawTextW(hdc, rightTag, -1, ref rcLeft, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

            // Live spend gauge bar
            int barTop = S(26);
            int barH = Math.Max(3, S(4));
            PaintSpendGauge(hdc, padX, barTop, Math.Max(20, w - padX * 2), barH, advice, accent);

            // Row 2: primary action + optional tip
            SelectObject(hdc, fontBody);
            SetTextColor(hdc, Rgb(241, 245, 249));
            var line2 = string.IsNullOrWhiteSpace(advice.HistoricalTip)
                ? advice.ActionHeadline
                : $"{advice.ActionHeadline} · {advice.HistoricalTip}";
            var rcRow2 = new RECT { Left = padX, Top = barTop + barH + S(4), Right = w - padX, Bottom = h - S(4) };
            DrawTextW(hdc, line2, -1, ref rcRow2, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);

            SelectObject(hdc, prev);
            DeleteObject(fontHead);
            DeleteObject(fontBody);
            return;
        }

        var fHead = CreateFontW(-S(13), 0, 0, 0, FW_BOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fBody = CreateFontW(-S(12), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fMeta = CreateFontW(-S(11), 0, 0, 0, FW_NORMAL, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var prevFont = SelectObject(hdc, fHead);

        SetTextColor(hdc, accent);
        var rcHead = new RECT { Left = padX, Top = S(9), Right = w - padX, Bottom = S(28) };
        DrawTextW(hdc, $"BUY · {advice.BuyCall}", -1, ref rcHead, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

        SetTextColor(hdc, Rgb(226, 232, 240));
        DrawTextW(hdc, $"R{advice.Round} · {advice.Team}", -1, ref rcHead, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

        // Live spend gauge bar
        int gaugeY = S(32);
        int gaugeH = Math.Max(4, S(5));
        PaintSpendGauge(hdc, padX, gaugeY, Math.Max(20, w - padX * 2), gaugeH, advice, accent);

        SelectObject(hdc, fMeta);
        SetTextColor(hdc, Rgb(148, 163, 184));
        var rcMoney = new RECT { Left = padX, Top = gaugeY + gaugeH + S(3), Right = w - padX, Bottom = gaugeY + gaugeH + S(19) };
        var moneyLine = advice.ReserveFloor > 0
            ? $"Cash ${advice.CurrentMoney:N0} · Floor ${advice.ReserveFloor:N0}"
            : $"Cash ${advice.CurrentMoney:N0} · Gear ${advice.EquipValue:N0}";
        DrawTextW(hdc, moneyLine, -1, ref rcMoney, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);

        int y = rcMoney.Bottom + S(4);
        SelectObject(hdc, fBody);
        SetTextColor(hdc, Rgb(241, 245, 249));
        var rcAct = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(20) };
        DrawTextW(hdc, advice.ActionHeadline, -1, ref rcAct, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
        y += S(22);

        SelectObject(hdc, fMeta);
        SetTextColor(hdc, Rgb(203, 213, 225));
        int tipReserve = string.IsNullOrWhiteSpace(advice.HistoricalTip) ? S(6) : S(28);
        foreach (var item in advice.Checklist)
        {
            if (y + S(16) > h - tipReserve) break;
            var rcItem = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(17) };
            DrawTextW(hdc, $"• {item}", -1, ref rcItem, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
            y += S(18);
        }

        if (!string.IsNullOrWhiteSpace(advice.HistoricalTip) && y + S(14) <= h - S(4))
        {
            SetTextColor(hdc, Rgb(245, 195, 100));
            var rcTip = new RECT { Left = padX, Top = Math.Max(y + S(2), h - S(24)), Right = w - padX, Bottom = h - S(4) };
            DrawTextW(hdc, advice.HistoricalTip, -1, ref rcTip, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
        }

        SelectObject(hdc, prevFont);
        DeleteObject(fHead);
        DeleteObject(fBody);
        DeleteObject(fMeta);
    }

    private static void PaintSpendGauge(IntPtr hdc, int x, int y, int width, int height, GsiBuyPhaseAdvice advice, uint accent)
    {
        var trackBrush = CreateSolidBrush(Rgb(28, 36, 48));
        var rcTrack = new RECT { Left = x, Top = y, Right = x + width, Bottom = y + height };
        FillRect(hdc, ref rcTrack, trackBrush);
        DeleteObject(trackBrush);

        int denom = Math.Max(1, Math.Max(advice.StartWealth, advice.EquipValue + advice.CurrentMoney));
        int spent = Math.Max(0, advice.StartWealth - advice.CurrentMoney);
        if (spent == 0 && advice.EquipValue > 0) spent = advice.EquipValue;
        double frac = Math.Clamp(spent / (double)denom, 0.0, 1.0);
        int fillW = (int)Math.Round(width * frac);
        if (fillW > 0)
        {
            var fillBrush = CreateSolidBrush(accent);
            var rcFill = new RECT { Left = x, Top = y, Right = Math.Min(x + width, x + fillW), Bottom = y + height };
            FillRect(hdc, ref rcFill, fillBrush);
            DeleteObject(fillBrush);
        }

        if (advice.ReserveFloor > 0 && denom > 0)
        {
            double floorSpentFrac = Math.Clamp((denom - advice.ReserveFloor) / (double)denom, 0.05, 0.95);
            int mx = x + (int)Math.Round(width * floorSpentFrac);
            var markerBrush = CreateSolidBrush(Rgb(248, 250, 252));
            var rcMark = new RECT { Left = mx, Top = Math.Max(0, y - 1), Right = Math.Min(x + width, mx + 2), Bottom = y + height + 1 };
            FillRect(hdc, ref rcMark, markerBrush);
            DeleteObject(markerBrush);
        }
    }

    private void PaintPostDeath(IntPtr hdc, int w, int h, int borderPx, GsiPostDeathSummary summary)
    {
        var accent = SeverityColor(summary.Severity);
        PaintCardChrome(hdc, w, h, borderPx, accent);
        SetBkMode(hdc, TRANSPARENT);

        int padX = S(12);
        var fHead = CreateFontW(-S(13), 0, 0, 0, FW_BOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fBody = CreateFontW(-S(12), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fMeta = CreateFontW(-S(11), 0, 0, 0, FW_NORMAL, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var prevFont = SelectObject(hdc, fHead);

        SetTextColor(hdc, accent);
        var rcHead = new RECT { Left = padX, Top = S(9), Right = w - padX, Bottom = S(28) };
        DrawTextW(hdc, $"DOWN · R{summary.Round}", -1, ref rcHead, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

        SetTextColor(hdc, Rgb(226, 232, 240));
        DrawTextW(hdc, $"{summary.Kills}K · {summary.Damage} DMG", -1, ref rcHead, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

        // Economy forecast line
        SelectObject(hdc, fMeta);
        SetTextColor(hdc, Rgb(56, 189, 248)); // #38BDF8
        var rcEcon = new RECT { Left = padX, Top = S(30), Right = w - padX, Bottom = S(48) };
        DrawTextW(hdc, $"Next: ${summary.ProjectedNextCash:N0} ({summary.NextBuyForecast}) · +${summary.NextLossBonus:N0}", -1, ref rcEcon, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);

        var divBrush = CreateSolidBrush(Rgb(35, 43, 56));
        var rcDiv = new RECT { Left = padX, Top = S(51), Right = w - padX, Bottom = S(51) + borderPx };
        FillRect(hdc, ref rcDiv, divBrush);
        DeleteObject(divBrush);

        SelectObject(hdc, fBody);
        int y = S(57);
        int tipReserve = string.IsNullOrWhiteSpace(summary.Tip) ? S(6) : S(30);
        if (summary.Issues.Count == 0)
        {
            SetTextColor(hdc, Rgb(226, 232, 240));
            var rcLine = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(20) };
            DrawTextW(hdc, summary.Headline, -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
            y += S(22);
        }
        else
        {
            SetTextColor(hdc, Rgb(241, 245, 249));
            foreach (var issue in summary.Issues)
            {
                if (y + S(18) > h - tipReserve) break;
                var rcLine = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(19) };
                DrawTextW(hdc, $"• {issue}", -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
                y += S(20);
            }
        }

        if (!string.IsNullOrWhiteSpace(summary.Tip) && y + S(16) <= h - S(4))
        {
            SelectObject(hdc, fMeta);
            SetTextColor(hdc, Rgb(245, 158, 11));
            var rcTipLbl = new RECT { Left = padX, Top = y + S(2), Right = w - padX, Bottom = h - S(6) };
            DrawTextW(hdc, "ACTION:", -1, ref rcTipLbl, DT_LEFT | DT_SINGLELINE);
            SetTextColor(hdc, Rgb(148, 163, 184));
            var rcTip = new RECT { Left = S(62), Top = y + S(2), Right = w - padX, Bottom = h - S(6) };
            DrawTextW(hdc, summary.Tip, -1, ref rcTip, DT_LEFT | DT_WORDBREAK | DT_END_ELLIPSIS);
        }

        SelectObject(hdc, prevFont);
        DeleteObject(fHead);
        DeleteObject(fBody);
        DeleteObject(fMeta);
    }

    private void PaintRoundFeedback(IntPtr hdc, int w, int h, int borderPx, GsiRoundFeedback? fb)
    {
        var accentColor = SeverityColor(fb?.Severity);
        PaintCardChrome(hdc, w, h, borderPx, accentColor);

        if (fb == null) return;

        int padX = S(14);
        SetBkMode(hdc, TRANSPARENT);
        var fontHead = CreateFontW(-S(13), 0, 0, 0, FW_BOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fontBody = CreateFontW(-S(12), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var fontMeta = CreateFontW(-S(11), 0, 0, 0, FW_NORMAL, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");

        var prevFont = SelectObject(hdc, fontHead);
        SetTextColor(hdc, accentColor);
        var outcome = fb.Won == true ? "WON" : fb.Won == false ? "LOST" : "OVER";
        var rcHead = new RECT { Left = padX, Top = S(10), Right = w - padX, Bottom = S(30) };
        DrawTextW(hdc, $"ROUND {fb.Round} · {outcome}", -1, ref rcHead, DT_LEFT | DT_SINGLELINE | DT_VCENTER);

        SetTextColor(hdc, Rgb(226, 232, 240));
        DrawTextW(hdc, $"{fb.Kills}K · {fb.Damage} DMG", -1, ref rcHead, DT_RIGHT | DT_SINGLELINE | DT_VCENTER);

        var divBrush = CreateSolidBrush(Rgb(35, 43, 56));
        var rcDiv = new RECT { Left = padX, Top = S(33), Right = w - padX, Bottom = S(33) + borderPx };
        FillRect(hdc, ref rcDiv, divBrush);
        DeleteObject(divBrush);

        SelectObject(hdc, fontBody);
        int y = S(42);
        int tipReserve = string.IsNullOrWhiteSpace(fb.Tip) ? S(8) : S(34);
        if (fb.Issues.Count == 0)
        {
            SetTextColor(hdc, Rgb(226, 232, 240));
            var rcLine = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(22) };
            DrawTextW(hdc, fb.Headline, -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
            y += S(24);
        }
        else
        {
            SetTextColor(hdc, Rgb(241, 245, 249));
            foreach (var issue in fb.Issues)
            {
                if (y + S(18) > h - tipReserve) break;
                var rcLine = new RECT { Left = padX, Top = y, Right = w - padX, Bottom = y + S(21) };
                DrawTextW(hdc, $"• {issue}", -1, ref rcLine, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);
                y += S(22);
            }
        }

        if (!string.IsNullOrWhiteSpace(fb.Tip) && y + S(16) <= h - S(6))
        {
            SelectObject(hdc, fontMeta);
            SetTextColor(hdc, Rgb(245, 158, 11));
            var rcTipLbl = new RECT { Left = padX, Top = y + S(2), Right = w - padX, Bottom = h - S(8) };
            DrawTextW(hdc, "ACTION:", -1, ref rcTipLbl, DT_LEFT | DT_SINGLELINE);
            SetTextColor(hdc, Rgb(148, 163, 184));
            var rcTip = new RECT { Left = S(64), Top = y + S(2), Right = w - padX, Bottom = h - S(8) };
            DrawTextW(hdc, fb.Tip, -1, ref rcTip, DT_LEFT | DT_WORDBREAK | DT_END_ELLIPSIS);
        }

        SelectObject(hdc, prevFont);
        DeleteObject(fontHead);
        DeleteObject(fontBody);
        DeleteObject(fontMeta);
    }

    private void PaintFreezetimeTip(IntPtr hdc, int w, int h, int borderPx, string tip)
    {
        var bg = CreateSolidBrush(Rgb(19, 17, 13));
        var full = new RECT { Left = 0, Top = 0, Right = w, Bottom = h };
        FillRect(hdc, ref full, bg);
        DeleteObject(bg);

        var borderBrush = CreateSolidBrush(Rgb(92, 68, 28));
        FillBorder(hdc, w, h, borderPx, borderBrush);
        DeleteObject(borderBrush);

        int stripeW = S(3);
        var stripe = CreateSolidBrush(Rgb(217, 155, 45));
        var bar = new RECT { Left = borderPx, Top = borderPx, Right = borderPx + stripeW, Bottom = h - borderPx };
        FillRect(hdc, ref bar, stripe);
        DeleteObject(stripe);

        SetBkMode(hdc, TRANSPARENT);
        var fontTip = CreateFontW(-S(11), 0, 0, 0, FW_SEMIBOLD, 0, 0, 0, 0, 0, 0, CLEARTYPE_QUALITY, 0, "Segoe UI");
        var prevFont = SelectObject(hdc, fontTip);
        SetTextColor(hdc, Rgb(245, 215, 150));

        var rcText = new RECT
        {
            Left = borderPx + stripeW + S(10),
            Top = borderPx,
            Right = w - S(10),
            Bottom = h - borderPx,
        };
        DrawTextW(hdc, tip, -1, ref rcText, DT_LEFT | DT_SINGLELINE | DT_VCENTER | DT_END_ELLIPSIS);

        SelectObject(hdc, prevFont);
        DeleteObject(fontTip);
    }

    private static void FillBorder(IntPtr hdc, int w, int h, int t, IntPtr brush)
    {
        var bTop = new RECT { Left = 0, Top = 0, Right = w, Bottom = t };
        var bBot = new RECT { Left = 0, Top = h - t, Right = w, Bottom = h };
        var bLeft = new RECT { Left = 0, Top = 0, Right = t, Bottom = h };
        var bRight = new RECT { Left = w - t, Top = 0, Right = w, Bottom = h };
        FillRect(hdc, ref bTop, brush);
        FillRect(hdc, ref bBot, brush);
        FillRect(hdc, ref bLeft, brush);
        FillRect(hdc, ref bRight, brush);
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
