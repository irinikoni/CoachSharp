using System.Collections.Concurrent;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoachSharp.App;
using CoachSharp.Core.Config;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Suite;
using CoachSharp.Core.Win32;
using Microsoft.Data.Sqlite;

namespace CoachSharp.App;

/// <summary>
/// Standalone Alt+Tab companion window for CoachSharp.
/// Hosts the WebView2 coaching UI and drives the non-injected click-through end-of-round overlay
/// from live CS2 Game State Integration (GSI) events.
/// </summary>
internal sealed class CoachCompanionWindow : IDisposable
{
    private const string WindowClassName = "CoachSharpMainWindow";
    private const string AppHost = "app.coachsharp.local";
    private const uint WS_OVERLAPPEDWINDOW = 0x00CF0000;
    private const uint WS_VISIBLE = 0x10000000;
    private const int WM_DESTROY = 0x0002;
    private const int WM_SIZE = 0x0005;
    private const int WM_ACTIVATE = 0x0006;
    private const int WM_CLOSE = 0x0010;
    private const int WM_SHOWWINDOW = 0x0018;
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCACTIVATE = 0x0086;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_DPICHANGED = 0x02E0;
    private const int WM_HOTKEY = 0x0312;
    private const uint MONITOR_DEFAULTTOPRIMARY = 0x00000001;
    private const uint MONITOR_DEFAULTTONEAREST = 0x00000002;
    private const int MDT_EFFECTIVE_DPI = 0;
    private const int WM_LBUTTONUP = 0x0202;
    private const int WM_LBUTTONDBLCLK = 0x0203;
    private const int WM_RBUTTONUP = 0x0205;
    private const int WM_NULL = 0x0000;
    private const int WM_APP_DISPATCH = 0x8001;
    private const int WM_APP_TRAY = 0x8004;
    private const int HTCAPTION = 2;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int SW_HIDE = 0;
    private const int SW_SHOW = 5;
    private const int SW_MINIMIZE = 6;
    private const int SW_MAXIMIZE = 3;
    private const int SW_RESTORE = 9;
    private const uint NIM_ADD = 0x00000000;
    private const uint NIM_DELETE = 0x00000002;
    private const uint NIF_MESSAGE = 0x00000001;
    private const uint NIF_ICON = 0x00000002;
    private const uint NIF_TIP = 0x00000004;
    private const uint MF_STRING = 0x00000000;
    private const uint MF_GRAYED = 0x00000001;
    private const uint MF_CHECKED = 0x00000008;
    private const uint MF_SEPARATOR = 0x00000800;
    private const uint TPM_RIGHTBUTTON = 0x0002;
    private const uint TPM_RETURNCMD = 0x0100;
    private const uint TPM_NONOTIFY = 0x0080;
    private const uint IDM_TRAY_OPEN = 1001;
    private const uint IDM_TRAY_OVERLAY = 1002;
    private const uint IDM_TRAY_AUTOIMPORT = 1003;
    private const uint IDM_TRAY_QUIT = 1004;
    private const int HOTKEY_ID_OVERLAY = 1;
    private const int IDI_APPLICATION = 32512;
    private const uint IMAGE_ICON = 1;
    private const uint LR_LOADFROMFILE = 0x0010;
    private const uint SWP_NOSIZE = 0x0001;
    private const uint SWP_NOMOVE = 0x0002;
    private const uint SWP_NOZORDER = 0x0004;
    private const uint SWP_NOACTIVATE = 0x0010;
    private const uint SWP_FRAMECHANGED = 0x0020;
    private const int SM_CXSIZEFRAME = 32;
    private const int SM_CYSIZEFRAME = 33;
    private const int SM_CXPADDEDBORDER = 92;
    private const int DWMWA_USE_IMMERSIVE_DARK_MODE = 20;
    private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    private const int DWMWA_BORDER_COLOR = 34;
    private const int DWMWA_CAPTION_COLOR = 35;
    private const int DWMWCP_ROUND = 2;

    private static CoachCompanionWindow? _instance;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct WNDCLASSEXW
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

    [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x, y; }
    [StructLayout(LayoutKind.Sequential)] private struct RECT { public int left, top, right, bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)] private struct MINMAXINFO { public POINT ptReserved, ptMaxSize, ptMaxPosition, ptMinTrackSize, ptMaxTrackSize; }
    [StructLayout(LayoutKind.Sequential)] private struct NCCALCSIZE_PARAMS { public RECT rgrc0, rgrc1, rgrc2; public IntPtr lppos; }
    [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public uint cbSize; public RECT rcMonitor; public RECT rcWork; public uint dwFlags; }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private unsafe struct NOTIFYICONDATAW
    {
        public uint cbSize;
        public IntPtr hWnd;
        public uint uID;
        public uint uFlags;
        public uint uCallbackMessage;
        public IntPtr hIcon;
        public fixed char szTip[128];
        public uint dwState;
        public uint dwStateMask;
        public fixed char szInfo[256];
        public uint uTimeoutOrVersion;
        public fixed char szInfoTitle[64];
        public uint dwInfoFlags;
        public Guid guidItem;
        public IntPtr hBalloonIcon;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string? name);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern ushort RegisterClassExW(ref WNDCLASSEXW wc);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(uint exStyle, string cls, string title, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32.dll")] private static extern bool GetMessageW(out MSG msg, IntPtr hwnd, uint min, uint max);
    [DllImport("user32.dll")] private static extern bool TranslateMessage(ref MSG msg);
    [DllImport("user32.dll")] private static extern IntPtr DispatchMessageW(ref MSG msg);
    [DllImport("user32.dll")] private static extern IntPtr DefWindowProcW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern void PostQuitMessage(int code);
    [DllImport("user32.dll")] private static extern bool PostMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern IntPtr SendMessageW(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool ReleaseCapture();
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT pt);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int nIndex, uint dpi);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, uint dwFlags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool GetMonitorInfoW(IntPtr hMonitor, ref MONITORINFO lpmi);
    [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
    [DllImport("user32.dll")] private static extern IntPtr LoadIconW(IntPtr hInstance, IntPtr lpIconName);
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr LoadImageW(IntPtr hInst, string name, uint type, int cx, int cy, uint fuLoad);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyIcon(IntPtr hIcon);
    [DllImport("user32.dll")] private static extern IntPtr CreatePopupMenu();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool AppendMenuW(IntPtr hMenu, uint uFlags, UIntPtr uIDNewItem, string? lpNewItem);
    [DllImport("user32.dll")] private static extern uint TrackPopupMenuEx(IntPtr hMenu, uint uFlags, int x, int y, IntPtr hWnd, IntPtr lptpm);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool DestroyMenu(IntPtr hMenu);
    [DllImport("user32.dll")] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
    [DllImport("user32.dll", SetLastError = true)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] [return: MarshalAs(UnmanagedType.Bool)] private static extern bool Shell_NotifyIconW(uint dwMessage, ref NOTIFYICONDATAW lpData);
    [DllImport("shell32.dll", CharSet = CharSet.Unicode)] private static extern uint ExtractIconExW(string lpszFile, int nIconIndex, out IntPtr phiconLarge, out IntPtr phiconSmall, uint nIcons);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly CoachAppSettings _settings;
    private readonly MatchLedgerStore _ledger;
    private readonly Cs2GsiListener _gsi = new();
    private readonly GsiRoundCoach _roundCoach = new();
    private readonly OverlayWindow _overlay = new();
    private WebView2Host _webView = new();
    private bool _webViewStarted;
    private bool _webViewWasClosed;
    private string _wwwDir = "";
    private readonly LocalDemoWatcherService _watcher;
    private readonly CoachIpcHandler _ipc;
    private readonly object _liveGate = new();
    private readonly List<CoachLiveRoundDto> _liveRounds = new();
    private readonly Queue<SuiteActionDto> _pendingSuiteActions = new();
    private readonly object _suiteGate = new();
    private readonly object _hotkeyGate = new();
    private readonly object _tipCacheGate = new();
    private string? _cachedTipKey;
    private string? _cachedTipValue;
    private string? _cachedAimTip;
    private bool _hasCachedTip;
    private int _tipCacheVersion;
    private EventWaitHandle? _actionReadyEvent;
    private RegisteredWaitHandle? _actionReadyWaitHandle;
    private EventWaitHandle? _ledgerUpdatedEvent;
    private RegisteredWaitHandle? _ledgerUpdatedWaitHandle;
    private bool _webViewReadyForSuite;
    private IntPtr _hwnd;
    private IntPtr _iconLarge;
    private IntPtr _iconSmall;
    private bool _ownsLargeIcon;
    private bool _ownsSmallIcon;
    private bool _trayAdded;
    private bool _hiddenToTray;
    private bool _hotkeyRegistered;
    private string _hotkeyStatus = "disabled";
    private string _hotkeyText = "Ctrl+Alt+O";
    private double _dpiScale = 1.0;
    private bool _disposed;

    public CoachCompanionWindow(SuiteActionDto? initialAction = null)
    {
        _instance = this;
        if (initialAction != null)
            _pendingSuiteActions.Enqueue(initialAction);
        _settings = CoachPaths.LoadSettings();
        _ledger = new MatchLedgerStore(CoachPaths.GetSharedLedgerDbPath());
        _overlay.SetCorner(_settings.OverlayCorner);

        _watcher = new LocalDemoWatcherService(
            _ledger,
            _settings,
            CoachIpcHandler.FindLiveCsgoDir,
            fileName =>
            {
                InvalidateFreezetimeTipCache();
                var evt = new JsonObject { ["type"] = "evt", ["name"] = "demo.imported", ["file"] = fileName };
                PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));
            });

        _ipc = new CoachIpcHandler(
            _ledger,
            _settings,
            _gsi,
            _watcher,
            fb => PostUi(() => _overlay.ShowFeedback(fb, OverlaySamples.Rounds)),
            () => PostUi(_overlay.Hide),
            corner => PostUi(() => _overlay.SetCorner(corner)),
            ApplyGsiSettings,
            (done, total) =>
            {
                var evt = new JsonObject { ["type"] = "evt", ["name"] = "scan.progress", ["done"] = done, ["total"] = total };
                PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));
            },
            GetLiveRoundsSnapshot,
            GetHotkeyState,
            () => PostUi(_overlay.HideBuyAdvice),
            InvalidateFreezetimeTipCache,
            advice => PostUi(() => _overlay.ShowBuyAdvice(advice, OverlaySamples.Rounds, _settings.FreezetimeTipEnabled ? OverlaySamples.AimTip : null)),
            summary => PostUi(() => _overlay.ShowPostDeath(summary, OverlaySamples.Rounds)),
            () => _overlay.GetDisplaySnapshot(),
            () => PostUi(RefreshActiveBuyAdviceOverlay));

        _roundCoach.FreezetimeTipProvider = (map, team) =>
            _settings.OverlayEnabled && _settings.FreezetimeTipEnabled
                ? GetCachedFreezetimeTip(map, team)
                : null;
        _gsi.PayloadReceived += _roundCoach.ProcessPayload;
        _roundCoach.RoundEnded += OnRoundEnded;
        _roundCoach.RoundStarted += OnRoundStarted;
        _roundCoach.FreezetimeEntered += OnFreezetimeEntered;
        _roundCoach.FreezetimeEnded += OnFreezetimeEnded;
        _roundCoach.BuyAdviceUpdated += OnBuyAdviceUpdated;
        _roundCoach.PlayerDied += OnPlayerDied;
    }

    public unsafe int Run()
    {
        _wwwDir = ExtractWwwroot();
        LoadAppIcons(_wwwDir);

        var hInst = GetModuleHandleW(null);
        fixed (char* pClass = WindowClassName)
        {
            var wc = new WNDCLASSEXW
            {
                cbSize = (uint)sizeof(WNDCLASSEXW),
                lpfnWndProc = &WndProc,
                hInstance = hInst,
                hIcon = _iconLarge,
                hIconSm = _iconSmall,
                lpszClassName = pClass,
            };
            RegisterClassExW(ref wc);
        }

        var (workArea, initialScale) = QueryTargetMonitorWorkAndScale(IntPtr.Zero, _settings.WinX, _settings.WinY);
        _dpiScale = initialScale;
        var initialBounds = OverlaySafeZone.ClampCompanionBounds(
            _settings.WinX,
            _settings.WinY,
            Math.Max(760, _settings.WinW),
            Math.Max(540, _settings.WinH),
            workArea,
            initialScale);
        _hwnd = CreateWindowExW(
            0,
            WindowClassName,
            "CoachSharp",
            WS_OVERLAPPEDWINDOW,
            initialBounds.Left,
            initialBounds.Top,
            initialBounds.Width,
            initialBounds.Height,
            IntPtr.Zero,
            IntPtr.Zero,
            hInst,
            IntPtr.Zero);

        if (_hwnd != IntPtr.Zero)
        {
            int dark = 1;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_USE_IMMERSIVE_DARK_MODE, ref dark, sizeof(int));
            int round = DWMWCP_ROUND;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
            // COLORREF is 0x00BBGGRR: #2a303d border, #161920 caption (identical to ClipSharp)
            int border = 0x003D302A;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_BORDER_COLOR, ref border, sizeof(int));
            int cap = 0x00201916;
            _ = DwmSetWindowAttribute(_hwnd, DWMWA_CAPTION_COLOR, ref cap, sizeof(int));
            SetWindowPos(_hwnd, IntPtr.Zero, 0, 0, 0, 0, SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            AddTrayIcon();
            RegisterOverlayHotkey();
            ShowWindow(_hwnd, SW_SHOW);
        }

        ApplyGsiSettings();
        _watcher.Start();
        SuiteBridge.WritePointer();
        StartSuiteEventListeners();

        EnsureWebView();

        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0))
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
        return 0;
    }

    private void EnsureWebView()
    {
        if (_webViewStarted || _disposed || _hwnd == IntPtr.Zero) return;
        _webViewStarted = true;
        var userData = Path.Combine(CoachPaths.GetCoachDataDir(), "webview2");
        _webView.Initialize(_hwnd, userData, OnWebMessage, () =>
        {
            _webViewReadyForSuite = false;
            _webView.ConfigureSettings(allowDevToolsAndMenus: false);
            _webView.SetVirtualHostNameToFolderMapping(AppHost, _wwwDir);
            _webView.Navigate($"https://{AppHost}/index.html" + (_webViewWasClosed ? "?resume=1" : ""));
            ResizeWebView();
        }, err =>
        {
            SafeLog.Error($"CoachSharp WebView2 error: {err}");
            PostUi(CloseWebView); // start fresh the next time the window is shown
        });
    }

    /// <summary>
    /// Closes the embedded browser while in the tray, so it uses no memory during a match. The overlay,
    /// GSI listener and demo watcher are native and keep running; messages to the page are dropped.
    /// </summary>
    private void CloseWebView()
    {
        _webView.Dispose();
        _webView = new WebView2Host();
        _webViewStarted = false;
        _webViewReadyForSuite = false;
        _webViewWasClosed = true;
    }

    private void ApplyGsiSettings()
    {
        var csgoDir = CoachIpcHandler.FindLiveCsgoDir();
        if (!_settings.GsiEnabled)
        {
            _gsi.Stop();
            _gsi.SetError(null);
            if (!string.IsNullOrEmpty(csgoDir))
                try { Cs2GsiListener.RemoveConfig(csgoDir, Cs2GsiListener.CoachConfigFileName); } catch { }
            return;
        }

        try
        {
            int port = Math.Clamp(_settings.GsiPort, 1024, 65535);
            if (string.IsNullOrWhiteSpace(_settings.GsiToken))
            {
                _settings.GsiToken = Cs2GsiListener.GenerateAuthToken();
                CoachPaths.SaveSettings(_settings);
            }
            _gsi.Start(port, _settings.GsiToken);
            if (!string.IsNullOrEmpty(csgoDir))
            {
                if (!Cs2GsiListener.InstallConfig(csgoDir, port, _settings.GsiToken, Cs2GsiListener.CoachConfigFileName, "CoachSharp GSI v1"))
                    _gsi.SetError("Couldn't find CS2's cfg folder.");
                else
                    _gsi.SetError(null);
            }
            else
            {
                _gsi.SetError("Couldn't find CS2. Listening on 127.0.0.1:" + port);
            }
        }
        catch (Exception ex)
        {
            _gsi.SetError(ex.Message);
        }
    }

    private List<CoachLiveRoundDto> GetLiveRoundsSnapshot()
    {
        lock (_liveGate) return [.. _liveRounds];
    }

    /// <summary>Finished rounds of the match on <paramref name="map"/>, for the overlay's form and Live Guard.</summary>
    private List<OverlayRoundMark> GetRoundMarks(string map, int round)
    {
        lock (_liveGate)
        {
            // The feed keeps the previous match until a new round ends, so ignore rounds that cannot be from this one
            if (_liveRounds.Count > 0 && (_liveRounds[^1].Round > round ||
                !string.Equals(_liveRounds[^1].Map, map, StringComparison.OrdinalIgnoreCase)))
                return [];
            return _liveRounds.Select(r => new OverlayRoundMark(r.Won, r.Damage, r.Died, r.Issues)).ToList();
        }
    }

    private static CoachLiveRoundDto ToLiveRoundDto(GsiRoundFeedback fb) => new(
        Round: fb.Round,
        Map: fb.MapName,
        Team: fb.Team,
        Won: fb.Won,
        Kills: fb.Kills,
        Headshots: fb.Headshots,
        Damage: fb.Damage,
        Died: fb.Died,
        Severity: fb.Severity,
        Headline: fb.Headline,
        Issues: fb.Issues.ToList(),
        Tip: fb.Tip);

    private void OnRoundEnded(GsiRoundFeedback fb)
    {
        var dto = ToLiveRoundDto(fb);
        lock (_liveGate)
        {
            if (_liveRounds.Count > 0)
            {
                var prev = _liveRounds[^1];
                if ((!string.IsNullOrWhiteSpace(dto.Map) && !string.Equals(prev.Map, dto.Map, StringComparison.OrdinalIgnoreCase)) ||
                    (dto.Round <= 1 && _liveRounds.Count > 1))
                {
                    _liveRounds.Clear();
                }
            }
            _liveRounds.Add(dto);
            if (_liveRounds.Count > 40) _liveRounds.RemoveAt(0);
        }

        var evt = new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.round",
            ["round"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveRoundDto),
        };
        PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));

        if (!_settings.OverlayEnabled) return;
        var marks = GetRoundMarks(fb.MapName, fb.Round);
        PostUi(() => _overlay.ShowFeedback(fb, marks));
    }

    private void OnRoundStarted()
    {
        PostUi(_overlay.Hide);
    }

    private void OnFreezetimeEntered(string map, string team)
    {
        // Freezetime overlay rendering is routed exclusively through BuyAdviceUpdated -> _overlay.ShowBuyAdvice
        // so historical tips embed inside the live buy-phase card without clobbering it.
    }

    private void OnFreezetimeEnded()
    {
        PostUi(_overlay.HideBuyAdvice);
    }

    private void OnBuyAdviceUpdated(GsiBuyPhaseAdvice advice)
    {
        var effective = _settings.FreezetimeTipEnabled
            ? advice
            : advice with { HistoricalTip = null };

        var dto = new CoachLiveBuyDto(
            Round: effective.Round,
            Map: effective.MapName,
            Team: effective.Team,
            IsPistolRound: effective.IsPistolRound,
            StartWealth: effective.StartWealth,
            CurrentMoney: effective.CurrentMoney,
            EquipValue: effective.EquipValue,
            TargetSpend: effective.TargetSpend,
            ReserveFloor: effective.ReserveFloor,
            LossStreak: effective.LossStreak,
            NextLossBonus: effective.NextLossBonus,
            BuyCall: effective.BuyCall,
            Severity: effective.Severity,
            ActionHeadline: effective.ActionHeadline,
            Checklist: effective.Checklist.ToList(),
            HistoricalTip: effective.HistoricalTip);

        var evt = new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.buy",
            ["buy"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveBuyDto),
        };
        PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));

        if (!_settings.OverlayEnabled) return;
        var marks = GetRoundMarks(effective.MapName, effective.Round);
        var aimTip = GetAimTip();
        PostUi(() => _overlay.ShowBuyAdvice(effective, marks, aimTip));
    }

    private void RefreshActiveBuyAdviceOverlay()
    {
        if (!_settings.OverlayEnabled) return;
        var cur = _roundCoach.CurrentBuyAdvice;
        if (cur == null) return;
        var effective = cur with
        {
            HistoricalTip = _settings.FreezetimeTipEnabled ? _roundCoach.ActiveFreezetimeTip : null,
        };
        _overlay.ShowBuyAdvice(effective, GetRoundMarks(effective.MapName, effective.Round), GetAimTip());
    }

    private void OnPlayerDied(GsiPostDeathSummary summary)
    {
        var dto = new CoachLiveDeathDto(
            Round: summary.Round,
            Map: summary.MapName,
            Team: summary.Team,
            Kills: summary.Kills,
            Damage: summary.Damage,
            Money: summary.Money,
            LossStreak: summary.LossStreak,
            NextLossBonus: summary.NextLossBonus,
            ProjectedNextCash: summary.ProjectedNextCash,
            NextBuyForecast: summary.NextBuyForecast,
            Severity: summary.Severity,
            Headline: summary.Headline,
            Issues: summary.Issues.ToList(),
            Tip: summary.Tip);

        var evt = new JsonObject
        {
            ["type"] = "evt",
            ["name"] = "gsi.death",
            ["death"] = JsonSerializer.SerializeToNode(dto, CoachJsonContext.Default.CoachLiveDeathDto),
        };
        PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));

        if (!_settings.OverlayEnabled) return;
        var marks = GetRoundMarks(summary.MapName, summary.Round);
        PostUi(() => _overlay.ShowPostDeath(summary, marks));
    }

    private string? GetCachedFreezetimeTip(string map, string team)
    {
        var normMap = map.Trim().ToLowerInvariant();
        var normTeam = team.Trim().ToUpperInvariant();
        if (normMap.Length == 0 || normTeam is not ("CT" or "T")) return null;
        var key = $"{normMap}|{normTeam}";

        int version;
        lock (_tipCacheGate)
        {
            if (_hasCachedTip && string.Equals(_cachedTipKey, key, StringComparison.Ordinal))
                return _cachedTipValue;
            version = _tipCacheVersion;
        }

        var (tip, aimTip) = ReadTipsFromDb(normMap, normTeam);
        lock (_tipCacheGate)
        {
            if (_tipCacheVersion == version)
            {
                _cachedTipKey = key;
                _cachedTipValue = tip;
                _cachedAimTip = aimTip;
                _hasCachedTip = true;
            }
        }
        return tip;
    }

    /// <summary>The player's usual miss, read together with the map tip when freeze time starts.</summary>
    private string? GetAimTip()
    {
        if (!_settings.FreezetimeTipEnabled) return null;
        lock (_tipCacheGate) return _cachedAimTip;
    }

    private void InvalidateFreezetimeTipCache()
    {
        lock (_tipCacheGate)
        {
            _tipCacheVersion++;
            _cachedTipKey = null;
            _cachedTipValue = null;
            _cachedAimTip = null;
            _hasCachedTip = false;
        }
    }

    private static (string? MapTip, string? AimTip) ReadTipsFromDb(string normMap, string normTeam)
    {
        var dbPath = CoachPaths.GetSharedLedgerDbPath();
        if (!File.Exists(dbPath)) return (null, null);
        try
        {
            var connStr = new SqliteConnectionStringBuilder
            {
                DataSource = dbPath,
                Mode = SqliteOpenMode.ReadOnly,
            }.ToString();
            using var conn = new SqliteConnection(connStr);
            conn.Open();
            using (var pragma = conn.CreateCommand())
            {
                pragma.CommandText = "PRAGMA busy_timeout=5000;";
                pragma.ExecuteNonQuery();
            }

            var players = new List<(ulong Sid, int Count)>();
            using (var cmd = conn.CreateCommand())
            {
                cmd.CommandText = "SELECT steamid64, COUNT(*) AS cnt FROM player_match_stats GROUP BY steamid64 ORDER BY cnt DESC;";
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                {
                    if (ulong.TryParse(rd.GetString(0), NumberStyles.Integer, CultureInfo.InvariantCulture, out var sid))
                        players.Add((sid, rd.GetInt32(1)));
                }
            }
            if (players.Count == 0) return (null, null);

            ulong targetSid = 0;
            try
            {
                var localSids = SteamEnvironment.DetectSteamAccounts(SteamEnvironment.FindSteamPath())
                    .Select(a => a.SteamId64)
                    .ToHashSet();
                targetSid = players.FirstOrDefault(p => localSids.Contains(p.Sid)).Sid;
            }
            catch { }
            if (targetSid == 0) targetSid = players[0].Sid;

            List<PlayerMatchStats> ReadMatches(string? map, int limit)
            {
                var matches = new List<PlayerMatchStats>();
                using var cmd = conn.CreateCommand();
                cmd.CommandText = $"""
                    SELECT stats_json FROM player_match_stats
                    WHERE steamid64 = $sid{(map == null ? "" : " AND LOWER(map) = LOWER($map)")}
                    ORDER BY played_at_utc DESC, match_id DESC
                    LIMIT {limit};
                    """;
                cmd.Parameters.AddWithValue("$sid", targetSid.ToString(CultureInfo.InvariantCulture));
                if (map != null) cmd.Parameters.AddWithValue("$map", map);
                using var rd = cmd.ExecuteReader();
                while (rd.Read())
                {
                    try
                    {
                        var s = JsonSerializer.Deserialize(rd.GetString(0), CoreJsonContext.Default.PlayerMatchStats);
                        if (s != null) matches.Add(s);
                    }
                    catch { }
                }
                return matches;
            }

            return (FreezetimeTipBuilder.Build(ReadMatches(normMap, 50), normMap, normTeam), AimReview.BuildTip(ReadMatches(null, 10)));
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Freezetime tip read skipped: {ex.Message}");
            return (null, null);
        }
    }

    private void OnWebMessage(string sourceUrl, string rawJson, string[] additionalPaths)
    {
        if (string.IsNullOrEmpty(sourceUrl) ||
            !sourceUrl.StartsWith($"https://{AppHost}/", StringComparison.OrdinalIgnoreCase))
            return;

        _ = Task.Run(async () =>
        {
            string? id = null;
            try
            {
                using var doc = JsonDocument.Parse(rawJson);
                var root = doc.RootElement;
                id = root.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                var method = root.TryGetProperty("method", out var mEl) ? mEl.GetString() ?? "" : "";
                var args = root.TryGetProperty("args", out var aEl) ? aEl.Clone() : default;
                JsonNode? result;
                if (method.StartsWith("window.", StringComparison.Ordinal))
                {
                    HandleWindowCommand(method);
                    result = new JsonObject { ["ok"] = true };
                }
                else if (string.Equals(method, "coach.suite.ready", StringComparison.Ordinal))
                {
                    PostUi(OnWebViewSuiteReady);
                    result = new JsonObject { ["ok"] = true };
                }
                else
                {
                    result = await _ipc.HandleAsync(method, args).ConfigureAwait(false);
                }
                var resp = new JsonObject { ["type"] = "res", ["id"] = id, ["ok"] = true, ["data"] = result };
                PostUi(() => _webView.PostWebMessageAsJson(resp.ToJsonString()));
            }
            catch (Exception ex)
            {
                SafeLog.Warn($"Coach IPC error ({id ?? "?"}): {ex.Message}");
                var resp = new JsonObject { ["type"] = "res", ["id"] = id, ["ok"] = false, ["error"] = ex.Message };
                PostUi(() => _webView.PostWebMessageAsJson(resp.ToJsonString()));
            }
        });
    }

    private void StartSuiteEventListeners()
    {
        try
        {
            _actionReadyEvent = new EventWaitHandle(false, EventResetMode.AutoReset, SuiteProtocol.CoachActionReadyEventName);
            _actionReadyWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _actionReadyEvent,
                static (state, _) =>
                {
                    var win = (CoachCompanionWindow)state!;
                    if (!win._disposed && win._hwnd != IntPtr.Zero)
                        win.PostUi(win.OnActionReadySignaled);
                },
                this,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"ActionReady listener unavailable: {ex.Message}");
        }

        try
        {
            _ledgerUpdatedEvent = new EventWaitHandle(false, EventResetMode.AutoReset, SuiteProtocol.LedgerUpdatedEventName);
            _ledgerUpdatedWaitHandle = ThreadPool.RegisterWaitForSingleObject(
                _ledgerUpdatedEvent,
                static (state, _) =>
                {
                    var win = (CoachCompanionWindow)state!;
                    if (!win._disposed && win._hwnd != IntPtr.Zero)
                        win.PostUi(win.OnLedgerUpdatedSignaled);
                },
                this,
                Timeout.Infinite,
                executeOnlyOnce: false);
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"LedgerUpdated listener unavailable: {ex.Message}");
        }
    }

    private (string Status, string Text) GetHotkeyState()
    {
        lock (_hotkeyGate) return (_hotkeyStatus, _hotkeyText);
    }

    private void SetHotkeyState(string status, string text)
    {
        lock (_hotkeyGate)
        {
            _hotkeyStatus = status;
            _hotkeyText = text;
        }
    }

    private void LoadAppIcons(string wwwDir)
    {
        try
        {
            var exePath = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(exePath) && ExtractIconExW(exePath, 0, out var lg, out var sm, 1) > 0)
            {
                if (lg != IntPtr.Zero) { _iconLarge = lg; _ownsLargeIcon = true; }
                if (sm != IntPtr.Zero) { _iconSmall = sm; _ownsSmallIcon = true; }
            }
        }
        catch { }

        if (_iconSmall == IntPtr.Zero)
        {
            try
            {
                var icoPath = Path.Combine(wwwDir, "favicon.ico");
                if (File.Exists(icoPath))
                {
                    var loaded = LoadImageW(IntPtr.Zero, icoPath, IMAGE_ICON, 16, 16, LR_LOADFROMFILE);
                    if (loaded != IntPtr.Zero) { _iconSmall = loaded; _ownsSmallIcon = true; }
                }
            }
            catch { }
        }

        if (_iconLarge == IntPtr.Zero)
            _iconLarge = LoadIconW(IntPtr.Zero, new IntPtr(IDI_APPLICATION));
        if (_iconSmall == IntPtr.Zero)
            _iconSmall = _iconLarge;
    }

    private unsafe void AddTrayIcon()
    {
        if (_trayAdded || _hwnd == IntPtr.Zero) return;
        try
        {
            var nid = new NOTIFYICONDATAW
            {
                cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(),
                hWnd = _hwnd,
                uID = 1,
                uFlags = NIF_MESSAGE | NIF_ICON | NIF_TIP,
                uCallbackMessage = WM_APP_TRAY,
                hIcon = _iconSmall,
            };
            CopyFixed("CoachSharp", nid.szTip, 128);
            _trayAdded = Shell_NotifyIconW(NIM_ADD, ref nid);
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Tray icon init failed: {ex.Message}");
        }
    }

    private void RemoveTrayIcon()
    {
        if (!_trayAdded) return;
        try
        {
            var nid = new NOTIFYICONDATAW { cbSize = (uint)Marshal.SizeOf<NOTIFYICONDATAW>(), hWnd = _hwnd, uID = 1 };
            Shell_NotifyIconW(NIM_DELETE, ref nid);
        }
        catch { }
        _trayAdded = false;
    }

    private static unsafe void CopyFixed(string src, char* dst, int maxChars)
    {
        int n = Math.Min(src.Length, maxChars - 1);
        for (int i = 0; i < n; i++) dst[i] = src[i];
        dst[n] = '\0';
    }

    private void RegisterOverlayHotkey()
    {
        UnregisterOverlayHotkey();
        var raw = (_settings.OverlayHotkey ?? "").Trim();
        if (raw.Length == 0)
        {
            SetHotkeyState("disabled", "");
            return;
        }
        if (!HotkeyParser.TryParse(raw, out uint mods, out uint vk))
        {
            SetHotkeyState("invalid", raw);
            SafeLog.Warn($"Invalid overlay hotkey: {raw}");
            return;
        }
        if (_hwnd == IntPtr.Zero)
        {
            SetHotkeyState("disabled", raw);
            return;
        }
        try
        {
            if (RegisterHotKey(_hwnd, HOTKEY_ID_OVERLAY, mods | HotkeyParser.MOD_NOREPEAT, vk))
            {
                _hotkeyRegistered = true;
                SetHotkeyState("active", raw);
            }
            else
            {
                int err = Marshal.GetLastWin32Error();
                SetHotkeyState("conflict", raw);
                SafeLog.Warn($"Overlay hotkey '{raw}' already in use (Win32 {err}).");
            }
        }
        catch (Exception ex)
        {
            SetHotkeyState("conflict", raw);
            SafeLog.Warn($"Overlay hotkey '{raw}' failed: {ex.Message}");
        }
    }

    private void UnregisterOverlayHotkey()
    {
        if (!_hotkeyRegistered || _hwnd == IntPtr.Zero) return;
        try { UnregisterHotKey(_hwnd, HOTKEY_ID_OVERLAY); } catch { }
        _hotkeyRegistered = false;
    }

    private void ToggleOverlayFromHost()
    {
        _settings.OverlayEnabled = !_settings.OverlayEnabled;
        CoachPaths.SaveSettings(_settings);
        if (!_settings.OverlayEnabled) _overlay.Hide();
        if (!_hiddenToTray) NotifyOverlayStateChanged();
    }

    private void NotifyOverlayStateChanged()
    {
        if (!_webView.IsReady || _disposed) return;
        var evt = new JsonObject { ["type"] = "evt", ["name"] = "overlay.state" };
        _webView.PostWebMessageAsJson(evt.ToJsonString());
    }

    private void HideToTray()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        SaveBounds();
        _hiddenToTray = true;
        ShowWindow(_hwnd, SW_HIDE);
        CloseWebView();
        MemoryTrim.Run();
    }

    private void ShowFromTray()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        bool wasHidden = _hiddenToTray;
        _hiddenToTray = false;
        ShowWindow(_hwnd, IsZoomed(_hwnd) ? SW_MAXIMIZE : (IsIconic(_hwnd) ? SW_RESTORE : SW_SHOW));
        SetForegroundWindow(_hwnd);
        EnsureWebView();
        ResizeWebView();
        if (wasHidden) NotifyOverlayStateChanged();
    }

    /// <summary>Reopens the page when something other than the tray icon shows the window.</summary>
    private void OnShownFromTray()
    {
        if (!_hiddenToTray) return;
        _hiddenToTray = false;
        // A second launch shows this window from its own process, and WebView2 cannot be created
        // inside such a cross-process call, so do it from the message queue.
        PostUi(EnsureWebView);
    }

    private void ShowTrayMenu()
    {
        if (_hwnd == IntPtr.Zero || _disposed) return;
        try
        {
            var menu = CreatePopupMenu();
            if (menu == IntPtr.Zero) return;
            try
            {
                AppendMenuW(menu, MF_STRING, new UIntPtr(IDM_TRAY_OPEN), "Open CoachSharp");
                var overlayLabel = _settings.OverlayEnabled ? "Overlay: On" : "Overlay: Off";
                AppendMenuW(menu, MF_STRING | (_settings.OverlayEnabled ? MF_CHECKED : 0u), new UIntPtr(IDM_TRAY_OVERLAY), overlayLabel);
                var imp = _watcher.GetStatus();
                var autoLabel = imp.ClipperDetected
                    ? "Auto-import: off (ClipSharp)"
                    : _settings.AutoImportEnabled
                        ? "Auto-import: on"
                        : "Auto-import: off";
                AppendMenuW(menu, MF_STRING | MF_GRAYED, new UIntPtr(IDM_TRAY_AUTOIMPORT), autoLabel);
                AppendMenuW(menu, MF_SEPARATOR, UIntPtr.Zero, null);
                AppendMenuW(menu, MF_STRING, new UIntPtr(IDM_TRAY_QUIT), "Quit");

                GetCursorPos(out var pt);
                SetForegroundWindow(_hwnd);
                uint cmd = TrackPopupMenuEx(menu, TPM_RIGHTBUTTON | TPM_RETURNCMD | TPM_NONOTIFY, pt.x, pt.y, _hwnd, IntPtr.Zero);
                PostMessageW(_hwnd, WM_NULL, IntPtr.Zero, IntPtr.Zero);
                if (cmd == IDM_TRAY_OPEN) ShowFromTray();
                else if (cmd == IDM_TRAY_OVERLAY) ToggleOverlayFromHost();
                else if (cmd == IDM_TRAY_QUIT) PostMessageW(_hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
            }
            finally
            {
                DestroyMenu(menu);
            }
        }
        catch (Exception ex)
        {
            SafeLog.Warn($"Tray menu error: {ex.Message}");
        }
    }

    private void OnActionReadySignaled()
    {
        if (_disposed || _hwnd == IntPtr.Zero) return;
        ShowFromTray();
        if (SuiteBridge.TryConsumePendingAction(out var action) && action != null)
        {
            lock (_suiteGate) _pendingSuiteActions.Enqueue(action);
        }
        FlushPendingSuiteActions();
    }

    private void OnLedgerUpdatedSignaled()
    {
        InvalidateFreezetimeTipCache();
        if (_disposed || !_webViewReadyForSuite || !_webView.IsReady) return;
        var evt = new JsonObject { ["type"] = "evt", ["name"] = "suite.ledger_updated" };
        _webView.PostWebMessageAsJson(evt.ToJsonString());
    }

    private void OnWebViewSuiteReady()
    {
        if (_disposed) return;
        _webViewReadyForSuite = true;
        if (SuiteBridge.TryConsumePendingAction(out var action) && action != null)
        {
            lock (_suiteGate) _pendingSuiteActions.Enqueue(action);
        }
        FlushPendingSuiteActions();
    }

    private void FlushPendingSuiteActions()
    {
        if (!_webViewReadyForSuite || !_webView.IsReady) return;
        while (true)
        {
            SuiteActionDto? action;
            lock (_suiteGate)
            {
                if (_pendingSuiteActions.Count == 0) return;
                action = _pendingSuiteActions.Dequeue();
            }
            if (action.Action == SuiteProtocol.OpenMatchAction && SuiteActionValidator.IsSafeMatchId(action.MatchId))
            {
                var evt = new JsonObject
                {
                    ["type"] = "evt",
                    ["name"] = "suite.open_match",
                    ["match_id"] = action.MatchId,
                };
                _webView.PostWebMessageAsJson(evt.ToJsonString());
            }
        }
    }

    private void PostUi(Action action)
    {
        _uiQueue.Enqueue(action);
        if (_hwnd != IntPtr.Zero) PostMessageW(_hwnd, WM_APP_DISPATCH, IntPtr.Zero, IntPtr.Zero);
    }

    private void HandleWindowCommand(string method)
    {
        switch (method)
        {
            case "window.drag":
                PostUi(() => BeginNonClient(HTCAPTION));
                break;
            case "window.dragTop":
                PostUi(() => BeginNonClient(HTTOP));
                break;
            case "window.dragTopLeft":
                PostUi(() => BeginNonClient(HTTOPLEFT));
                break;
            case "window.dragTopRight":
                PostUi(() => BeginNonClient(HTTOPRIGHT));
                break;
            case "window.tray":
                PostUi(HideToTray);
                break;
            case "window.minimize":
                PostUi(() => { if (_hwnd != IntPtr.Zero) ShowWindow(_hwnd, SW_MINIMIZE); });
                break;
            case "window.toggleMaximize":
                PostUi(() => { if (_hwnd != IntPtr.Zero) ShowWindow(_hwnd, IsZoomed(_hwnd) ? SW_RESTORE : SW_MAXIMIZE); });
                break;
            case "window.close":
                PostUi(() => { if (_hwnd != IntPtr.Zero) PostMessageW(_hwnd, WM_CLOSE, IntPtr.Zero, IntPtr.Zero); });
                break;
        }
    }

    private void BeginNonClient(int hitTest)
    {
        if (_hwnd == IntPtr.Zero || _disposed) return;
        GetCursorPos(out var pt);
        var lParam = new IntPtr((pt.y << 16) | (pt.x & 0xFFFF));
        ReleaseCapture();
        SendMessageW(_hwnd, WM_NCLBUTTONDOWN, new IntPtr(hitTest), lParam);
    }

    private void PostWindowState()
    {
        if (_hwnd == IntPtr.Zero || !_webView.IsReady) return;
        var evt = new JsonObject { ["event_type"] = "window_state", ["maximized"] = IsZoomed(_hwnd) };
        _webView.PostWebMessageAsJson(evt.ToJsonString());
    }

    private void ResizeWebView()
    {
        if (_hwnd == IntPtr.Zero || !GetClientRect(_hwnd, out var rc)) return;
        _webView.Resize(Math.Max(1, rc.right - rc.left), Math.Max(1, rc.bottom - rc.top));
        PostWindowState();
    }

    private static (PixelRect WorkArea, double DpiScale) QueryTargetMonitorWorkAndScale(IntPtr hwnd, int? savedX, int? savedY)
    {
        IntPtr hMon = IntPtr.Zero;
        if (hwnd != IntPtr.Zero)
            hMon = MonitorFromWindow(hwnd, MONITOR_DEFAULTTONEAREST);
        else if (savedX.HasValue && savedY.HasValue)
            hMon = MonitorFromPoint(new POINT { x = savedX.Value, y = savedY.Value }, MONITOR_DEFAULTTONEAREST);
        if (hMon == IntPtr.Zero)
            hMon = MonitorFromPoint(default, MONITOR_DEFAULTTOPRIMARY);

        double scale = 1.0;
        if (hMon != IntPtr.Zero)
        {
            try
            {
                if (GetDpiForMonitor(hMon, MDT_EFFECTIVE_DPI, out uint dpiX, out _) == 0 && dpiX is >= 48 and <= 480)
                    scale = Math.Clamp(dpiX / 96.0, 1.0, 2.5);
            }
            catch { }

            try
            {
                var mi = new MONITORINFO { cbSize = (uint)Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfoW(hMon, ref mi))
                {
                    var rc = (mi.rcWork.right > mi.rcWork.left && mi.rcWork.bottom > mi.rcWork.top) ? mi.rcWork : mi.rcMonitor;
                    if (rc.right > rc.left && rc.bottom > rc.top)
                        return (new PixelRect(rc.left, rc.top, rc.right, rc.bottom), scale);
                }
            }
            catch { }
        }

        int sw = Math.Max(800, GetSystemMetrics(0));
        int sh = Math.Max(600, GetSystemMetrics(1));
        return (new PixelRect(0, 0, sw, sh), scale);
    }

    private void SaveBounds()
    {
        if (_hwnd == IntPtr.Zero || IsZoomed(_hwnd) || IsIconic(_hwnd) || !GetWindowRect(_hwnd, out var rc)) return;
        int w = rc.right - rc.left;
        int h = rc.bottom - rc.top;
        if (w < 400 || h < 300) return;
        _settings.WinX = rc.left;
        _settings.WinY = rc.top;
        _settings.WinW = w;
        _settings.WinH = h;
        CoachPaths.SaveSettings(_settings);
    }

    [UnmanagedCallersOnly(CallConvs = new[] { typeof(CallConvStdcall) })]
    private static unsafe IntPtr WndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        // Native callback boundary: escaping managed exceptions terminate the process under Native AOT.
        try
        {
            var self = _instance;
            if (self == null) return DefWindowProcW(hwnd, msg, wParam, lParam);
            switch (msg)
            {
                case WM_APP_DISPATCH:
                    while (self._uiQueue.TryDequeue(out var a))
                    {
                        try { a(); } catch (Exception ex) { SafeLog.Warn($"UI dispatch error: {ex.Message}"); }
                    }
                    return IntPtr.Zero;
                case WM_NCCALCSIZE:
                    if (wParam != IntPtr.Zero && lParam != IntPtr.Zero)
                    {
                        var ncp = (NCCALCSIZE_PARAMS*)lParam;
                        int fx = GetSystemMetrics(SM_CXSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
                        int fy = GetSystemMetrics(SM_CYSIZEFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
                        ncp->rgrc0.left += fx;
                        ncp->rgrc0.right -= fx;
                        ncp->rgrc0.bottom -= fy;
                        if (IsZoomed(hwnd))
                            ncp->rgrc0.top += fy;
                    }
                    return IntPtr.Zero;
                case WM_NCACTIVATE:
                    return (IntPtr)1;
                case WM_SIZE:
                {
                    bool minimized = (wParam.ToInt64() & 0xFFFF) == 1; // SIZE_MINIMIZED
                    self._webView.SetVisible(!minimized);
                    self._webView.SetLowMemoryUsage(minimized);
                    if (!minimized) self.ResizeWebView(); // minimized is reported as 0x0; keep the layout for restore
                    return IntPtr.Zero;
                }
                case WM_ACTIVATE:
                    bool active = (wParam.ToInt64() & 0xFFFF) != 0;
                    self._webView.SetLowMemoryUsage(!active);
                    // Restoring a minimized window sends no WM_SHOWWINDOW; the tray menu activates it while hidden.
                    if (active && IsWindowVisible(hwnd)) self.OnShownFromTray();
                    break;
                case WM_GETMINMAXINFO:
                {
                    var mmi = (MINMAXINFO*)lParam;
                    var (workArea, dpiScale) = QueryTargetMonitorWorkAndScale(hwnd, null, null);
                    double s = hwnd != IntPtr.Zero ? self._dpiScale : dpiScale;
                    int minW = Math.Min((int)Math.Round(760 * s), Math.Max(480, workArea.Width - 24));
                    int minH = Math.Min((int)Math.Round(540 * s), Math.Max(360, workArea.Height - 24));
                    mmi->ptMinTrackSize = new POINT { x = Math.Min(minW, workArea.Width), y = Math.Min(minH, workArea.Height) };
                    return IntPtr.Zero;
                }
                case WM_DPICHANGED:
                {
                    uint newDpi = (uint)(wParam.ToInt64() & 0xFFFF);
                    if (newDpi is >= 48 and <= 480)
                        self._dpiScale = Math.Clamp(newDpi / 96.0, 1.0, 2.5);
                    if (lParam != IntPtr.Zero)
                    {
                        var suggested = (RECT*)lParam;
                        SetWindowPos(
                            hwnd,
                            IntPtr.Zero,
                            suggested->left,
                            suggested->top,
                            Math.Max(1, suggested->right - suggested->left),
                            Math.Max(1, suggested->bottom - suggested->top),
                            SWP_NOZORDER | SWP_NOACTIVATE);
                    }
                    self.ResizeWebView();
                    return IntPtr.Zero;
                }
                case WM_SHOWWINDOW:
                    if (wParam != IntPtr.Zero) self.OnShownFromTray();
                    break;
                case WM_HOTKEY:
                    if (wParam.ToInt32() == HOTKEY_ID_OVERLAY)
                        self.ToggleOverlayFromHost();
                    return IntPtr.Zero;
                case WM_APP_TRAY:
                    int trayMsg = (int)(lParam.ToInt64() & 0xFFFF);
                    if (trayMsg is WM_LBUTTONUP or WM_LBUTTONDBLCLK)
                        self.ShowFromTray();
                    else if (trayMsg == WM_RBUTTONUP)
                        self.ShowTrayMenu();
                    return IntPtr.Zero;
                case WM_CLOSE:
                    self.SaveBounds();
                    self.UnregisterOverlayHotkey();
                    self.RemoveTrayIcon();
                    DestroyWindow(hwnd);
                    return IntPtr.Zero;
                case WM_DESTROY:
                    PostQuitMessage(0);
                    return IntPtr.Zero;
            }
        }
        catch (Exception ex)
        {
            SafeLog.Error($"WndProc exception for message 0x{msg:X4}", ex);
        }
        return DefWindowProcW(hwnd, msg, wParam, lParam);
    }

    private static string ExtractWwwroot()
    {
        var dstDir = Path.Combine(CoachPaths.GetCoachDataDir(), "wwwroot");
        var stampPath = Path.Combine(dstDir, ".stamp");
        var asm = typeof(CoachCompanionWindow).Assembly;
        var resNames = asm.GetManifestResourceNames()
            .Where(n => n.Replace('\\', '/').StartsWith("wwwroot/", StringComparison.OrdinalIgnoreCase))
            .OrderBy(n => n, StringComparer.OrdinalIgnoreCase)
            .ToList();

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var payloads = new List<(string Rel, byte[] Bytes)>(resNames.Count);
        foreach (var resName in resNames)
        {
            var rel = resName.Replace('\\', '/')["wwwroot/".Length..].Replace('/', Path.DirectorySeparatorChar);
            using var s = asm.GetManifestResourceStream(resName);
            if (s == null) continue;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            var b = ms.ToArray();
            sha.AppendData(Encoding.UTF8.GetBytes(rel));
            sha.AppendData(b);
            payloads.Add((rel, b));
        }
        var stamp = Convert.ToHexString(sha.GetHashAndReset());
        if (File.Exists(stampPath) && File.ReadAllText(stampPath).Trim() == stamp && File.Exists(Path.Combine(dstDir, "index.html")))
            return dstDir;

        Directory.CreateDirectory(dstDir);
        foreach (var (rel, b) in payloads)
        {
            var outPath = Path.Combine(dstDir, rel);
            Directory.CreateDirectory(Path.GetDirectoryName(outPath)!);
            File.WriteAllBytes(outPath, b);
        }
        File.WriteAllText(stampPath, stamp);
        return dstDir;
    }

    private static void UnregisterAndDisposeWait(ref RegisteredWaitHandle? registration, ref EventWaitHandle? waitHandle)
    {
        var reg = Interlocked.Exchange(ref registration, null);
        var evt = Interlocked.Exchange(ref waitHandle, null);
        if (reg != null)
        {
            using var done = new ManualResetEvent(false);
            try
            {
                if (reg.Unregister(done) && !done.WaitOne(TimeSpan.FromSeconds(1)))
                    SafeLog.Warn("Wait handle callback did not drain within 1s during shutdown.");
            }
            catch (ObjectDisposedException) { }
            catch (Exception ex)
            {
                SafeLog.Warn($"Wait handle unregister failed: {ex.Message}");
            }
        }
        try { evt?.Dispose(); } catch (ObjectDisposedException) { } catch { }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        UnregisterAndDisposeWait(ref _actionReadyWaitHandle, ref _actionReadyEvent);
        UnregisterAndDisposeWait(ref _ledgerUpdatedWaitHandle, ref _ledgerUpdatedEvent);
        UnregisterOverlayHotkey();
        RemoveTrayIcon();
        if (_ownsSmallIcon && _iconSmall != IntPtr.Zero)
        {
            try { DestroyIcon(_iconSmall); } catch { }
            if (_iconLarge == _iconSmall) _ownsLargeIcon = false;
            _iconSmall = IntPtr.Zero;
            _ownsSmallIcon = false;
        }
        if (_ownsLargeIcon && _iconLarge != IntPtr.Zero)
        {
            try { DestroyIcon(_iconLarge); } catch { }
            _iconLarge = IntPtr.Zero;
            _ownsLargeIcon = false;
        }
        SuiteBridge.DeletePointerIfOwned();
        _gsi.PayloadReceived -= _roundCoach.ProcessPayload;
        _roundCoach.RoundEnded -= OnRoundEnded;
        _roundCoach.RoundStarted -= OnRoundStarted;
        _roundCoach.FreezetimeEntered -= OnFreezetimeEntered;
        _roundCoach.FreezetimeEnded -= OnFreezetimeEnded;
        _roundCoach.BuyAdviceUpdated -= OnBuyAdviceUpdated;
        _roundCoach.PlayerDied -= OnPlayerDied;
        _roundCoach.FreezetimeTipProvider = null;
        _gsi.Dispose();
        _watcher.Dispose();
        _overlay.Dispose();
        _webView.Dispose();
        _ledger.Dispose();
        if (_instance == this) _instance = null;
    }
}
