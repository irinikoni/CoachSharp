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
/// External click-through overlay: up to two see-through panels in the free parts of CS2's top row.
/// Uses <c>WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED</c> windows and
/// never touches the game. <see cref="Cs2HudLayout"/> places the panels, <see cref="OverlayRenderer"/> draws them.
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
    private const int SW_HIDE = 0;
    private const int SW_SHOWNOACTIVATE = 4;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOSIZE = 0x0001;
    private const int WM_NCHITTEST = 0x0084;
    private const int HTTRANSPARENT = -1;
    private const int SM_CXSCREEN = 0;
    private const int SM_CYSCREEN = 1;
    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int MDT_EFFECTIVE_DPI = 0;
    private const double BaseDpi = 96.0;
    private static readonly IntPtr HWND_TOPMOST = new(-1);

    private const long Cs2HwndRefreshMs = 2000;
    private const long VideoInfoRefreshMs = 5000;

    private const uint ULW_ALPHA = 2;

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
    private struct SIZE { public int Cx, Cy; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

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

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT dst, ref SIZE size, IntPtr hdcSrc, ref POINT src, uint key, ref BLENDFUNCTION blend, uint flags);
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
    [DllImport("gdi32.dll")] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr hdc);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO bmi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32.dll")] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);

    private readonly record struct ViewportResolution(
        PixelRect Viewport,
        PixelRect MonitorRect,
        double DpiScale,
        bool Cs2Detected);

    private readonly record struct GameConfig(int Width, int Height, string Label, Cs2HudSettings Hud);

    private IntPtr _cardHwnd;
    private IntPtr _stripHwnd;
    private IntPtr _cachedCs2Hwnd;
    private long _lastCs2LookupTick;
    private GameConfig? _gameConfig;
    private long _lastConfigLookupTick = long.MinValue;

    private OverlayContent? _content;
    private string _corner = "right-top";
    private bool _disposed;

    public OverlayWindow()
    {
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
        _cardHwnd = CreatePanel("CoachSharp Overlay", hInst);
        _stripHwnd = CreatePanel("CoachSharp Overlay Numbers", hInst);
    }

    private static IntPtr CreatePanel(string title, IntPtr hInst) => CreateWindowExW(
        WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE | WS_EX_LAYERED,
        ClassName, title, WS_POPUP, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

    public OverlayDisplaySnapshot GetDisplaySnapshot()
    {
        var vr = ResolveTargetViewport();
        var layout = ComputeLayout(vr, _content?.Phase ?? OverlayPhase.RoundOver);
        return new OverlayDisplaySnapshot(
            MonitorWidth: vr.MonitorRect.Width,
            MonitorHeight: vr.MonitorRect.Height,
            DpiScale: Math.Round(vr.DpiScale, 2),
            DpiPct: (int)Math.Round(vr.DpiScale * 100),
            Cs2Detected: vr.Cs2Detected,
            ViewportWidth: vr.Viewport.Width,
            ViewportHeight: vr.Viewport.Height,
            AspectLabel: OverlaySafeZone.FormatAspectLabel(OverlaySafeZone.ClassifyAspect(vr.Viewport.Width, vr.Viewport.Height)),
            ResolvedZone: layout.ZoneName,
            EffectiveScale: Math.Round(layout.Scale, 2),
            ShiftedForSafety: layout.FellBack,
            Cs2VideoRes: ReadGameConfig()?.Label);
    }

    public void SetCorner(string corner)
    {
        _corner = Cs2HudLayout.NormalizePosition(corner);
        if (_content != null) Show(_content);
    }

    public void ShowBuyAdvice(GsiBuyPhaseAdvice advice, IReadOnlyList<OverlayRoundMark> rounds, string? aimTip = null) =>
        Show(OverlayContentBuilder.ForBuy(advice, rounds, aimTip));

    public void ShowPostDeath(GsiPostDeathSummary summary, IReadOnlyList<OverlayRoundMark> rounds) =>
        Show(OverlayContentBuilder.ForDeath(summary, rounds));

    /// <param name="rounds">Finished rounds, including this one.</param>
    public void ShowFeedback(GsiRoundFeedback fb, IReadOnlyList<OverlayRoundMark> rounds) =>
        Show(OverlayContentBuilder.ForRound(fb, rounds));

    public void HideBuyAdvice()
    {
        if (_content?.Phase == OverlayPhase.BuyPhase) Hide();
    }

    public void Hide()
    {
        _content = null;
        if (_disposed) return;
        ShowWindow(_cardHwnd, SW_HIDE);
        ShowWindow(_stripHwnd, SW_HIDE);
    }

    private OverlayLayout ComputeLayout(ViewportResolution vr, OverlayPhase phase)
    {
        var cfg = ReadGameConfig();
        return Cs2HudLayout.Compute(
            vr.Viewport, vr.DpiScale, _corner, phase, cfg?.Hud, cfg is { } c ? (c.Width, c.Height) : null);
    }

    private void Show(OverlayContent content)
    {
        if (_disposed || _cardHwnd == IntPtr.Zero) return;
        _content = content;
        try
        {
            var layout = ComputeLayout(ResolveTargetViewport(), content.Phase);
            var card = OverlayRenderer.RenderCard(content, layout.Card.Width, layout.Card.Height, layout.Scale, numbersInCard: layout.Strip == null);
            Present(_cardHwnd, card, layout.Card.Left, layout.Card.Top);
            if (layout.Strip is { } s && content.Cells.Count > 0)
                Present(_stripHwnd, OverlayRenderer.RenderStrip(content, s.Width, s.Height, layout.Scale), s.Left, s.Top);
            else
                ShowWindow(_stripHwnd, SW_HIDE);
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Overlay draw error: {ex.Message}");
        }
    }

    private static void Present(IntPtr hwnd, OverlayBitmap bmp, int x, int y)
    {
        if (hwnd == IntPtr.Zero) return;
        var dc = CreateCompatibleDC(IntPtr.Zero);
        var bmi = new BITMAPINFO { biSize = 40, biWidth = bmp.Width, biHeight = -bmp.Height, biPlanes = 1, biBitCount = 32 };
        var dib = CreateDIBSection(dc, ref bmi, 0, out var bits, IntPtr.Zero, 0);
        try
        {
            if (dib == IntPtr.Zero) return;
            Marshal.Copy(bmp.Pixels, 0, bits, bmp.Pixels.Length);
            var old = SelectObject(dc, dib);
            var dst = new POINT { X = x, Y = y };
            var src = new POINT();
            var size = new SIZE { Cx = bmp.Width, Cy = bmp.Height };
            var blend = new BLENDFUNCTION { SourceConstantAlpha = 255, AlphaFormat = 1 };
            if (!UpdateLayeredWindow(hwnd, IntPtr.Zero, ref dst, ref size, dc, ref src, 0, ref blend, ULW_ALPHA))
                SafeLog.Warn($"Overlay update failed (Win32 {Marshal.GetLastPInvokeError()}).");
            SelectObject(dc, old);
        }
        finally
        {
            if (dib != IntPtr.Zero) DeleteObject(dib);
            DeleteDC(dc);
        }
        SetWindowPos(hwnd, HWND_TOPMOST, 0, 0, 0, 0, SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE);
        ShowWindow(hwnd, SW_SHOWNOACTIVATE);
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
        if (TryGetMonitorRects(hPrimary, out var pMon, out _))
        {
            // CS2 covers the taskbar, so previews without the game use the whole monitor too
            var mon = ToPixelRect(pMon);
            return new ViewportResolution(mon, mon, primaryScale, Cs2Detected: false);
        }

        int sw = Math.Max(800, GetSystemMetrics(SM_CXSCREEN));
        int sh = Math.Max(600, GetSystemMetrics(SM_CYSCREEN));
        var fallbackRect = new PixelRect(0, 0, sw, sh);
        return new ViewportResolution(fallbackRect, fallbackRect, primaryScale, Cs2Detected: false);
    }

    private GameConfig? ReadGameConfig()
    {
        long now = Environment.TickCount64;
        if (_lastConfigLookupTick != long.MinValue && now - _lastConfigLookupTick < VideoInfoRefreshMs)
            return _gameConfig;
        _lastConfigLookupTick = now;
        try
        {
            var cfgDir = SteamEnvironment.FindActiveCs2CfgDir(SteamEnvironment.FindSteamPath());
            if (!string.IsNullOrEmpty(cfgDir) && File.Exists(Path.Combine(cfgDir, "cs2_video.txt")))
            {
                var info = SteamEnvironment.ReadCs2VideoInfo(cfgDir);
                if (info.Width > 0 && info.Height > 0)
                    _gameConfig = new GameConfig(info.Width, info.Height, $"{info.Width}x{info.Height} ({info.AspectLabel})", Cs2HudSettings.Load(cfgDir));
            }
        }
        catch { }
        return _gameConfig;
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
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_cardHwnd != IntPtr.Zero) DestroyWindow(_cardHwnd);
        if (_stripHwnd != IntPtr.Zero) DestroyWindow(_stripHwnd);
        _cardHwnd = _stripHwnd = IntPtr.Zero;
    }
}
