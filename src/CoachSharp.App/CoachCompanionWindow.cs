using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using CoachSharp.App;
using CoachSharp.Core.Data;
using CoachSharp.Core.Steam;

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
    private const int WM_CLOSE = 0x0010;
    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCACTIVATE = 0x0086;
    private const int WM_NCLBUTTONDOWN = 0x00A1;
    private const int WM_APP_DISPATCH = 0x8001;
    private const int HTCAPTION = 2;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int SW_SHOW = 5;
    private const int SW_MINIMIZE = 6;
    private const int SW_MAXIMIZE = 3;
    private const int SW_RESTORE = 9;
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
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT pt);
    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
    [DllImport("user32.dll")] private static extern bool DestroyWindow(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr hwnd, out RECT rect);
    [DllImport("dwmapi.dll")] private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    private readonly ConcurrentQueue<Action> _uiQueue = new();
    private readonly CoachAppSettings _settings;
    private readonly MatchLedgerStore _ledger;
    private readonly Cs2GsiListener _gsi = new();
    private readonly GsiRoundCoach _roundCoach = new();
    private readonly OverlayWindow _overlay = new();
    private readonly WebView2Host _webView = new();
    private readonly LocalDemoWatcherService _watcher;
    private readonly CoachIpcHandler _ipc;
    private readonly object _liveGate = new();
    private readonly List<CoachLiveRoundDto> _liveRounds = new();
    private IntPtr _hwnd;
    private bool _disposed;

    public CoachCompanionWindow()
    {
        _instance = this;
        _settings = CoachPaths.LoadSettings();
        _ledger = new MatchLedgerStore(CoachPaths.GetSharedLedgerDbPath());
        _overlay.SetCorner(_settings.OverlayCorner);

        _watcher = new LocalDemoWatcherService(
            _ledger,
            _settings,
            CoachIpcHandler.FindLiveCsgoDir,
            fileName =>
            {
                var evt = new JsonObject { ["type"] = "evt", ["name"] = "demo.imported", ["file"] = fileName };
                PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));
            });

        _ipc = new CoachIpcHandler(
            _ledger,
            _settings,
            _gsi,
            _watcher,
            fb => PostUi(() => _overlay.ShowFeedback(fb)),
            () => PostUi(_overlay.Hide),
            corner => PostUi(() => _overlay.SetCorner(corner)),
            ApplyGsiSettings,
            (done, total) =>
            {
                var evt = new JsonObject { ["type"] = "evt", ["name"] = "scan.progress", ["done"] = done, ["total"] = total };
                PostUi(() => _webView.PostWebMessageAsJson(evt.ToJsonString()));
            },
            GetLiveRoundsSnapshot);

        _gsi.PayloadReceived += _roundCoach.ProcessPayload;
        _roundCoach.RoundEnded += OnRoundEnded;
        _roundCoach.RoundStarted += OnRoundStarted;
    }

    public unsafe int Run()
    {
        var hInst = GetModuleHandleW(null);
        fixed (char* pClass = WindowClassName)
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

        int x = _settings.WinX ?? 120;
        int y = _settings.WinY ?? 90;
        int w = Math.Max(900, _settings.WinW);
        int h = Math.Max(600, _settings.WinH);
        _hwnd = CreateWindowExW(0, WindowClassName, "CoachSharp — Companion", WS_OVERLAPPEDWINDOW, x, y, w, h, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);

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
            ShowWindow(_hwnd, SW_SHOW);
        }

        ApplyGsiSettings();
        _watcher.Start();

        var wwwDir = ExtractWwwroot();
        var userData = Path.Combine(CoachPaths.GetCoachDataDir(), "webview2");
        _webView.Initialize(_hwnd, userData, OnWebMessage, () =>
        {
            _webView.ConfigureSettings(allowDevToolsAndMenus: false);
            _webView.SetVirtualHostNameToFolderMapping(AppHost, wwwDir);
            _webView.Navigate($"https://{AppHost}/index.html");
            ResizeWebView();
        }, err => SafeLog.Error($"CoachSharp WebView2 error: {err}"));

        while (GetMessageW(out var msg, IntPtr.Zero, 0, 0))
        {
            TranslateMessage(ref msg);
            DispatchMessageW(ref msg);
        }
        return 0;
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
                    _gsi.SetError("CS2 cfg folder not found.");
                else
                    _gsi.SetError(null);
            }
            else
            {
                _gsi.SetError("Live CS2 folder not found; listener ready on 127.0.0.1:" + port);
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
        PostUi(() => _overlay.ShowFeedback(fb));
    }

    private void OnRoundStarted()
    {
        PostUi(_overlay.Hide);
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
            case "window.minimize":
                PostUi(() => { if (_hwnd != IntPtr.Zero) ShowWindow(_hwnd, SW_MINIMIZE); });
                break;
            case "window.toggleMaximize":
                PostUi(() => { if (_hwnd != IntPtr.Zero) ShowWindow(_hwnd, IsZoomed(_hwnd) ? SW_RESTORE : SW_MAXIMIZE); });
                break;
            case "window.close":
                PostUi(() => { if (_hwnd != IntPtr.Zero) { SaveBounds(); DestroyWindow(_hwnd); } });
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
                self.ResizeWebView();
                return IntPtr.Zero;
            case WM_GETMINMAXINFO:
                var mmi = (MINMAXINFO*)lParam;
                mmi->ptMinTrackSize = new POINT { x = 760, y = 540 };
                return IntPtr.Zero;
            case WM_CLOSE:
                self.SaveBounds();
                DestroyWindow(hwnd);
                return IntPtr.Zero;
            case WM_DESTROY:
                PostQuitMessage(0);
                return IntPtr.Zero;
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

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _gsi.PayloadReceived -= _roundCoach.ProcessPayload;
        _roundCoach.RoundEnded -= OnRoundEnded;
        _roundCoach.RoundStarted -= OnRoundStarted;
        _gsi.Dispose();
        _watcher.Dispose();
        _overlay.Dispose();
        _webView.Dispose();
        _ledger.Dispose();
        if (_instance == this) _instance = null;
    }
}
