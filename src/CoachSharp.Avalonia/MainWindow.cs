using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using CoachSharp.Avalonia.Controls;
using CoachSharp.Core.Data;
using CoachSharp.Core.Demos;
using CoachSharp.Core.Steam;
using CoachSharp.Core.Win32;

namespace CoachSharp.Avalonia;

public sealed class MainWindow : Window
{
    private static readonly IBrush BgCanvas = new SolidColorBrush(Color.Parse("#0B0E14"));
    private static readonly IBrush BgSurface = new SolidColorBrush(Color.Parse("#111620"));
    private static readonly IBrush BgElevated = new SolidColorBrush(Color.Parse("#171D2A"));
    private static readonly IBrush BorderHair = new SolidColorBrush(Color.Parse("#14FFFFFF"));
    private static readonly IBrush BorderSubtle = new SolidColorBrush(Color.Parse("#263042"));
    private static readonly IBrush TextPri = new SolidColorBrush(Color.Parse("#E8ECF3"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#8792A4"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F59E0B"));
    private static readonly IBrush Emerald = new SolidColorBrush(Color.Parse("#10B981"));
    private static readonly IBrush Cyan = new SolidColorBrush(Color.Parse("#38BDF8"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#EF4444"));
    private static readonly string[] TierLabels = ["Silver / Nova", "MG / DMG", "LE / FACEIT 6", "FACEIT 10+"];

    private readonly MatchLedgerStore _ledger;
    private readonly Cs2GsiListener _gsi;
    private readonly GsiRoundCoach _roundCoach;
    private readonly List<GsiRoundFeedback> _liveRounds = [];
    private readonly Dictionary<string, Bitmap?> _mapThumbs = new(StringComparer.OrdinalIgnoreCase);

    private readonly ComboBox _playerSel = new() { MinWidth = 148 };
    private readonly ComboBox _mapSel = new() { MinWidth = 112 };
    private readonly ComboBox _limitSel = new() { MinWidth = 88 };
    private readonly ComboBox _rangeSel = new() { MinWidth = 92 };
    private readonly TextBlock _metaText = new() { Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
    private readonly TextBlock _gsiText = new() { Foreground = TextPri, VerticalAlignment = VerticalAlignment.Center, FontSize = 11, FontWeight = FontWeight.SemiBold };
    private readonly Border _gsiDot = new() { Width = 7, Height = 7, CornerRadius = new CornerRadius(4), Background = Emerald, VerticalAlignment = VerticalAlignment.Center };
    private readonly ContentControl _stage = new();
    private readonly Border _drawerOverlay = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(165, 5, 7, 11)) };
    private readonly Border _drawerBody = new() { Width = 620, HorizontalAlignment = HorizontalAlignment.Right, Background = BgSurface, BorderBrush = BorderSubtle, BorderThickness = new Thickness(1, 0, 0, 0) };
    private readonly Dictionary<string, Button> _navBtns = new();

    private string _activeTab = "home";
    private string _mechMode = "spray";
    private int _sprayDistM = 16;
    private string _sprayWeapon = "ak47";
    private bool _sprayGhost = true;
    private string _entryScenarioId = Source2Sim.Scenarios[0].Id;
    private bool _showLineups;
    private string _tacticsSub = "discipline";
    private string _selectedMap = "de_mirage";
    private string _heatLevel = "all";
    private int _benchTier = 2;
    private bool _showAllMatches;
    private List<PlayerMatchStats> _matches = [];
    private CoachReport _report = CoachingEngine.BuildReport([]);
    private bool _loading;
    private ulong _currentSid;
    private readonly Dictionary<string, (CoachReport Report, MatchRoleBadge Role)> _matchCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _heatKinds = ["k", "d", "f", "s"];

    public MainWindow()
    {
        Title = "CoachSharp";
        Width = 1360;
        Height = 840;
        MinWidth = 980;
        MinHeight = 640;
        Background = BgCanvas;
        SystemDecorations = SystemDecorations.BorderOnly;
        ExtendClientAreaToDecorationsHint = true;
        ExtendClientAreaTitleBarHeightHint = 0;

        _ledger = new MatchLedgerStore();
        _roundCoach = new GsiRoundCoach();
        _roundCoach.RoundEnded += fb =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                _liveRounds.Insert(0, fb);
                if (_liveRounds.Count > 30) _liveRounds.RemoveAt(_liveRounds.Count - 1);
                if (_activeTab == "live") RenderStage();
            });
        };
        _gsi = new Cs2GsiListener();
        _gsi.PayloadReceived += payload => _roundCoach.ProcessPayload(payload);
        try
        {
            _gsi.Start(Cs2GsiListener.DefaultCoachPort, Cs2GsiListener.GenerateAuthToken());
            _gsiText.Text = "GSI :30078";
            _gsiDot.Background = Emerald;
        }
        catch
        {
            _gsiText.Text = "GSI offline";
            _gsiDot.Background = TextDim;
        }

        _limitSel.ItemsSource = new[] { "Last 10", "Last 25", "Last 100", "All" };
        _limitSel.SelectedIndex = 1;
        _rangeSel.ItemsSource = new[] { "All time", "30 days", "7 days" };
        _rangeSel.SelectedIndex = 0;
        _playerSel.SelectionChanged += (_, _) => LoadData();
        _mapSel.SelectionChanged += (_, _) => LoadData();
        _limitSel.SelectionChanged += (_, _) => LoadData();
        _rangeSel.SelectionChanged += (_, _) => LoadData();

        var root = new Grid();
        var main = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        main.Children.Add(BuildHeader());
        var filter = BuildFilterBar();
        Grid.SetRow(filter, 1);
        main.Children.Add(filter);
        var scroller = new ScrollViewer
        {
            Content = _stage,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Padding = new Thickness(18, 12, 22, 24),
        };
        Grid.SetRow(scroller, 2);
        main.Children.Add(scroller);
        root.Children.Add(main);

        _drawerOverlay.Child = _drawerBody;
        _drawerOverlay.PointerPressed += (_, e) => { if (ReferenceEquals(e.Source, _drawerOverlay)) _drawerOverlay.IsVisible = false; };
        root.Children.Add(_drawerOverlay);

        Content = root;
        Closed += (_, _) =>
        {
            _gsi.Dispose();
            _ledger.Dispose();
            foreach (var bmp in _mapThumbs.Values) bmp?.Dispose();
            _mapThumbs.Clear();
        };
        LoadData();
    }

    private Bitmap? GetMapThumb(string rawMap)
    {
        var key = string.IsNullOrWhiteSpace(rawMap) ? "de_mirage" : rawMap.ToLowerInvariant();
        if (!key.StartsWith("de_") && !key.StartsWith("cs_")) key = "de_" + key;
        if (_mapThumbs.TryGetValue(key, out var cached)) return cached;
        Bitmap? bmp = null;
        try
        {
            using var s = AssetLoader.Open(new Uri($"avares://CoachSharp/Assets/maps/{key}.webp"));
            bmp = new Bitmap(s);
        }
        catch { }
        _mapThumbs[key] = bmp;
        return bmp;
    }

    private Control BuildHeader()
    {
        var bar = new Border
        {
            Background = new SolidColorBrush(Color.Parse("#0E131C")),
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Height = 40,
            Padding = new Thickness(14, 0, 0, 0),
        };
        bar.PointerPressed += (_, e) =>
        {
            if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed && e.Source is Border or Grid or StackPanel or TextBlock)
                BeginMoveDrag(e);
        };

        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto,Auto") };

        // Brand mark + COACHSHARP
        var brand = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 18, 0) };
        brand.Children.Add(UiIcons.Stroke(UiIcons.Crosshair, "#F59E0B", 16, 1.9));
        brand.Children.Add(new TextBlock
        {
            Text = "COACHSHARP",
            FontWeight = FontWeight.Bold,
            FontSize = 13.5,
            LetterSpacing = 1.0,
            Foreground = TextPri,
            VerticalAlignment = VerticalAlignment.Center,
        });
        row.Children.Add(brand);

        // Tabs
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        foreach (var (id, lbl) in new[] { ("home", "HOME"), ("mechanics", "MECHANICS"), ("tactics", "TACTICS"), ("maps", "MAPS"), ("live", "LIVE") })
        {
            var btn = new Button { Content = lbl, Classes = { "nav" } };
            btn.Click += (_, _) => SwitchTab(id);
            _navBtns[id] = btn;
            tabs.Children.Add(btn);
        }
        Grid.SetColumn(tabs, 1);
        row.Children.Add(tabs);

        // Status pills
        var pills = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        pills.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(24, 16, 185, 129)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(65, 16, 185, 129)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 3),
            Child = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { _gsiDot, _gsiText } },
        });
        pills.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.Parse("#141925")),
            BorderBrush = BorderSubtle,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 3),
            Child = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = 5,
                Children =
                {
                    new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = Cyan, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = OperatingSystem.IsLinux() ? "Linux native" : "Win64 AOT", FontSize = 11, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center },
                }
            },
        });
        Grid.SetColumn(pills, 3);
        row.Children.Add(pills);

        // Custom window buttons
        var winBtns = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Stretch };
        var btnMin = new Button { Content = UiIcons.Stroke(UiIcons.WinMin, "#8792A4", 10, 1.4), Classes = { "win" } };
        btnMin.Click += (_, _) => WindowState = WindowState.Minimized;
        var btnMax = new Button { Content = UiIcons.Stroke(UiIcons.WinMax, "#8792A4", 9.5, 1.3), Classes = { "win" } };
        btnMax.Click += (_, _) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        var btnClose = new Button { Content = UiIcons.Stroke(UiIcons.WinClose, "#8792A4", 10, 1.4), Classes = { "win", "win-close" } };
        btnClose.Click += (_, _) => Close();
        winBtns.Children.Add(btnMin);
        winBtns.Children.Add(btnMax);
        winBtns.Children.Add(btnClose);
        Grid.SetColumn(winBtns, 4);
        row.Children.Add(winBtns);

        bar.Child = row;
        UpdateNavClasses();
        return bar;
    }

    private Control BuildFilterBar()
    {
        var bar = new Border
        {
            Background = BgCanvas,
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(18, 8),
        };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };

        var scanBtn = new Button { Content = "Scan Archive", Classes = { "primary" } };
        scanBtn.Click += (_, _) => LoadData();
        left.Children.Add(scanBtn);

        var refresh = new Button { Content = "Refresh", Classes = { "pill" } };
        refresh.Click += (_, _) => LoadData();
        left.Children.Add(refresh);

        left.Children.Add(_playerSel);
        left.Children.Add(_mapSel);
        left.Children.Add(_limitSel);
        left.Children.Add(_rangeSel);
        row.Children.Add(left);

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(_metaText);
        var helpBtn = new Button
        {
            Content = "?",
            Classes = { "ghost" },
            Padding = new Thickness(7, 3),
        };
        helpBtn.Click += (_, _) => ShowQuickHelp();
        right.Children.Add(helpBtn);
        Grid.SetColumn(right, 2);
        row.Children.Add(right);

        bar.Child = row;
        return bar;
    }

    private void ShowQuickHelp()
    {
        var body = new StackPanel
        {
            Spacing = 12,
            Children =
            {
                new TextBlock { Text = "COACHSHARP KEYBOARD & TIPS", Classes = { "title" } },
                new TextBlock { Text = "Entry Scenarios / Peek Duel: W/A/S/D to slice cover, click to fire, R to reset round.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "2D Spray: Hold left mouse button and pull down to follow the recoil pattern.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Maps: Click any dot on the radar to inspect sightline distance and coaching tip.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap },
                new TextBlock { Text = "Match Drawer: Click any match row on Home to see role badge, H1/H2 splits, and unused utility.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap },
            }
        };
        var closeBtn = new Button { Content = "Close", Classes = { "pill" }, HorizontalAlignment = HorizontalAlignment.Left };
        closeBtn.Click += (_, _) => _drawerOverlay.IsVisible = false;
        body.Children.Add(closeBtn);
        _drawerBody.Child = new Border { Padding = new Thickness(20), Child = body };
        _drawerOverlay.IsVisible = true;
    }

    private void SwitchTab(string tab)
    {
        _activeTab = tab;
        UpdateNavClasses();
        RenderStage();
    }

    private void UpdateNavClasses()
    {
        foreach (var (id, btn) in _navBtns)
            btn.Classes.Set("active", id == _activeTab);
    }

    private void LoadData()
    {
        if (_loading) return;
        _loading = true;
        try
        {
            var players = _ledger.ListCoachedPlayers();
            if (_playerSel.ItemsSource == null && players.Count > 0)
            {
                _playerSel.ItemsSource = players.Select(p => $"{(string.IsNullOrWhiteSpace(p.Name) ? p.SteamId64.ToString() : p.Name)} ({p.Matches})").ToList();
                _playerSel.SelectedIndex = 0;
            }
            _currentSid = (_playerSel.SelectedIndex >= 0 && _playerSel.SelectedIndex < players.Count)
                ? players[_playerSel.SelectedIndex].SteamId64
                : 0;

            var all = _currentSid > 0 ? _ledger.ListPlayerMatchStats(_currentSid, null, MatchLedgerStore.MaxCoachMatches) : [];
            if (_mapSel.ItemsSource == null)
            {
                var maps = new List<string> { "All maps" };
                maps.AddRange(all.Select(m => m.Map).Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x => x));
                _mapSel.ItemsSource = maps;
                _mapSel.SelectedIndex = 0;
            }

            var mapFilter = (_mapSel.SelectedItem as string) is { Length: > 0 } mf && mf != "All maps" ? mf : null;
            var limit = (_limitSel.SelectedItem as string) switch
            {
                "Last 10" => 10,
                "Last 100" => 100,
                "All" => MatchLedgerStore.MaxCoachMatches,
                _ => 25,
            };
            var minUnix = (_rangeSel.SelectedItem as string) switch
            {
                "7 days" => DateTimeOffset.UtcNow.AddDays(-7).ToUnixTimeSeconds(),
                "30 days" => DateTimeOffset.UtcNow.AddDays(-30).ToUnixTimeSeconds(),
                _ => 0L,
            };

            _matches = (mapFilter != null ? all.Where(m => string.Equals(m.Map, mapFilter, StringComparison.OrdinalIgnoreCase)) : all)
                .Where(m => m.PlayedAtUtc >= minUnix)
                .OrderByDescending(m => m.PlayedAtUtc)
                .Take(limit)
                .ToList();
            _matchCache.Clear();
            _report = CoachingEngine.BuildReport(_matches);
            if (_matches.Count > 0)
            {
                var oldest = DateTimeOffset.FromUnixTimeSeconds(_matches.Min(m => m.PlayedAtUtc)).ToLocalTime().ToString("MMM d, yyyy");
                var newest = DateTimeOffset.FromUnixTimeSeconds(_matches.Max(m => m.PlayedAtUtc)).ToLocalTime().ToString("MMM d, yyyy");
                _metaText.Text = $"{_report.MatchCount} matches · {_report.RoundsPlayed} rounds · {oldest} – {newest}";
            }
            else
            {
                _metaText.Text = "No matches in shared DB yet";
            }
            RenderStage();
        }
        finally { _loading = false; }
    }

    private (CoachReport Report, MatchRoleBadge Role) GetMatchSummary(PlayerMatchStats m)
    {
        if (_matchCache.TryGetValue(m.MatchId, out var cached)) return cached;
        var r = CoachingEngine.BuildReport([m]);
        var role = MatchRoleClassifier.Classify(m, r);
        var entry = (r, role);
        _matchCache[m.MatchId] = entry;
        return entry;
    }

    private void RenderStage()
    {
        _stage.Content = _activeTab switch
        {
            "mechanics" => BuildMechanicsView(),
            "tactics" => BuildTacticsView(),
            "maps" => BuildMapsView(),
            "live" => BuildLiveView(),
            _ => BuildHomeView(),
        };
    }

    private Control BuildHomeView()
    {
        var col = new StackPanel { Spacing = 14 };
        if (_matches.Count == 0)
        {
            col.Children.Add(Card(new StackPanel
            {
                Spacing = 6,
                Children =
                {
                    new TextBlock { Text = "NO COACHING STATS YET", Classes = { "title" } },
                    new TextBlock { Text = $"Looking in {SteamEnvironment.GetAppDataDir(create: false)}. Scan demos in ClipSharp or use Mechanics / Live tabs.", Foreground = TextDim },
                }
            }));
            return col;
        }

        // Combined KPI + 6 Category Pillars panel (matches WebView2 crisp connected card strip)
        var topBlock = new StackPanel { Spacing = 0 };
        var kpis = new UniformGrid { Columns = 8 };
        var kpiItems = new[]
        {
            ("Score", _report.LocalScore.ToString("0.00")),
            ("ADR", _report.Adr.ToString("0.0")),
            ("K/D", _report.Kd.ToString("0.00")),
            ("KAST", $"{_report.KastPct:0}%"),
            ("HS%", $"{_report.HsPct:0}%"),
            ("Strafe", $"{_report.CounterStrafePct:0}%"),
            ("TTD", _report.AvgTtdMs.HasValue ? $"{_report.AvgTtdMs.Value:0}ms" : "—"),
            ("Pre-aim", _report.AvgCrosshairErrDeg.HasValue ? $"{_report.AvgCrosshairErrDeg.Value:0.0}°" : "—"),
        };
        for (int i = 0; i < kpiItems.Length; i++)
        {
            var (lbl, val) = kpiItems[i];
            kpis.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(i == 0 ? 1 : 0, 1, 1, 1),
                Padding = new Thickness(12, 9),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = lbl, FontSize = 10.5, Foreground = TextDim },
                        new TextBlock { Text = val, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } },
                    }
                }
            });
        }
        topBlock.Children.Add(kpis);

        var pillars = new UniformGrid { Columns = 6 };
        var cards = _report.Cards;
        for (int i = 0; i < cards.Count; i++)
        {
            var c = cards[i];
            var colr = c.Score >= 75 ? Emerald : c.Score >= 55 ? TextPri : Red;
            var barCol = c.Score >= 75 ? Emerald : c.Score >= 50 ? Amber : Red;
            var delta = c.Delta;
            var deltaTxt = delta is > 0 ? $"+{delta}" : delta is < 0 ? $"{delta}" : "";
            var deltaBrush = delta is > 0 ? Emerald : delta is < 0 ? Red : TextDim;

            pillars.Children.Add(new Border
            {
                Background = new SolidColorBrush(Color.Parse("#0F141D")),
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(i == 0 ? 1 : 0, 0, 1, 1),
                Child = new StackPanel
                {
                    Children =
                    {
                        new Border { Height = 2, Background = barCol, Width = double.NaN },
                        new StackPanel
                        {
                            Spacing = 4,
                            Margin = new Thickness(12, 10, 12, 11),
                            Children =
                            {
                                new Grid
                                {
                                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto,Auto"),
                                    Children =
                                    {
                                        UiIcons.CategoryIcon(c.Label, 13),
                                        new TextBlock { Text = c.Label, FontSize = 11.5, Foreground = TextDim, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
                                        new TextBlock { Text = $"{c.Score}", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = colr, Classes = { "mono" }, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 2 },
                                        new TextBlock { Text = deltaTxt, FontSize = 10.5, FontWeight = FontWeight.SemiBold, Foreground = deltaBrush, Margin = new Thickness(4, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 3 },
                                    }
                                },
                                new TextBlock { Text = c.Primary, FontSize = 12, FontWeight = FontWeight.SemiBold, Foreground = TextPri },
                                new TextBlock { Text = c.Detail, FontSize = 10.5, Foreground = TextDim, TextTrimming = TextTrimming.CharacterEllipsis },
                            }
                        }
                    }
                }
            });
        }
        topBlock.Children.Add(pillars);
        col.Children.Add(topBlock);

        // Form & Trends sparkline header + 4-up row
        var trendsSection = new StackPanel { Spacing = 8 };
        var trendsHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        trendsHdr.Children.Add(new TextBlock { Text = "Form & Trends", FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = TextPri, VerticalAlignment = VerticalAlignment.Center });
        var expTrends = new Button { Content = "Expand", Classes = { "ghost" } };
        expTrends.Click += (_, _) => SwitchTab("tactics");
        Grid.SetColumn(expTrends, 1);
        trendsHdr.Children.Add(expTrends);
        trendsSection.Children.Add(trendsHdr);

        var trendGrid = new UniformGrid { Columns = 4 };
        var trendsAsc = _report.Trends.ToList();
        AddSpark(trendGrid, "ADR", _report.Adr.ToString("0.0"), trendsAsc.Select(t => t.Adr).ToList(), "#F59E0B", false, true);
        AddSpark(trendGrid, "Counter-Strafe %", $"{_report.CounterStrafePct:0}%", trendsAsc.Select(t => t.CounterStrafePct).ToList(), "#10B981", false, false);
        AddSpark(trendGrid, "HS %", $"{_report.HsPct:0}%", trendsAsc.Select(t => t.HsPct).ToList(), "#38BDF8", false, false);
        AddSpark(trendGrid, "Pre-aim Error (°)", _report.AvgCrosshairErrDeg.HasValue ? $"{_report.AvgCrosshairErrDeg:0.0}°" : "—", trendsAsc.Where(t => t.CrosshairErrDeg.HasValue).Select(t => t.CrosshairErrDeg!.Value).ToList(), "#F87171", true, false);
        trendsSection.Children.Add(trendGrid);
        col.Children.Add(trendsSection);

        // 4 Hub navigation cards (Maps & radar, Spray & weapons, Tactics & discipline, Live overlay)
        var hub = new UniformGrid { Columns = 4 };
        var topMap = _matches.GroupBy(m => m.Map, StringComparer.OrdinalIgnoreCase)
            .OrderByDescending(g => g.Count()).FirstOrDefault();
        var topMapKey = topMap?.Key ?? "de_mirage";
        var topMapWr = topMap != null ? (int)Math.Round(100.0 * topMap.Count(m => m.WonMatch) / topMap.Count()) : 0;
        var mapCount = _matches.Select(m => m.Map).Distinct(StringComparer.OrdinalIgnoreCase).Count();
        var topWpn = _report.Weapons.FirstOrDefault();

        hub.Children.Add(BuildHubCard(
            "Maps & radar",
            $"{PrettyMap(topMapKey)} {topMapWr}% WR",
            $"{mapCount} maps · {(_report.HeatmapPoints?.Count ?? 0)} points",
            GetMapThumb(topMapKey),
            null,
            () => SwitchTab("maps"),
            new Thickness(0, 0, 8, 0)));

        hub.Children.Add(BuildHubCard(
            "Spray & weapons",
            topWpn != null ? topWpn.Weapon.ToUpperInvariant() : "AK-47",
            topWpn != null ? $"{topWpn.Kills}K · {topWpn.HsPct:0}% HS · {topWpn.SprayAccPct:0}% spray" : "Open 2D practice",
            null,
            UiIcons.Fill(UiIcons.Ak47, "#94A3B8", 28, 12),
            () => SwitchTab("mechanics"),
            new Thickness(0, 0, 8, 0)));

        hub.Children.Add(BuildHubCard(
            "Tactics & discipline",
            _report.Discipline != null ? $"{_report.Discipline.Score}/100" : "Review",
            _report.Discipline != null ? $"{_report.Discipline.GreedyRepeeks} re-peeks · {_report.Discipline.BadReloadDeaths} reload" : "Sides, trades & utility",
            null,
            null,
            () => SwitchTab("tactics"),
            new Thickness(0, 0, 8, 0)));

        hub.Children.Add(BuildHubCard(
            "Live overlay",
            _gsiText.Text ?? "Ready",
            $"{_liveRounds.Count} rounds this session",
            null,
            null,
            () => SwitchTab("live"),
            new Thickness(0)));
        col.Children.Add(hub);

        // Main 2-col: Recent Matches + Focus Drills
        var mainGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.28*,18,1*") };

        // Left: Recent Matches with subtle map banners + left WIN/LOSS bar + Clip button
        var matchCol = new StackPanel { Spacing = 8 };
        var mHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto") };
        mHdr.Children.Add(new TextBlock { Text = "Recent Matches", FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = TextPri, VerticalAlignment = VerticalAlignment.Center });
        mHdr.Children.Add(new TextBlock { Text = $"Latest {Math.Min(_matches.Count, _showAllMatches ? 20 : 6)} · click to review", FontSize = 11, Foreground = TextDim, Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 });
        var expMatches = new Button { Content = _showAllMatches ? "Show top 6" : "Expand all", Classes = { "ghost" } };
        expMatches.Click += (_, _) => { _showAllMatches = !_showAllMatches; RenderStage(); };
        Grid.SetColumn(expMatches, 2);
        mHdr.Children.Add(expMatches);
        matchCol.Children.Add(mHdr);

        foreach (var m in _matches.Take(_showAllMatches ? 20 : 6))
        {
            var (r, role) = GetMatchSummary(m);
            var roleBrush = RoleBrush(role.Tone);
            var accent = m.WonMatch ? Emerald : Red;
            var dt = DateTimeOffset.FromUnixTimeSeconds(m.PlayedAtUtc).ToLocalTime().ToString("MMM d");

            var cardInner = new Grid();
            var thumb = GetMapThumb(m.Map);
            if (thumb != null)
            {
                cardInner.Children.Add(new Image
                {
                    Source = thumb,
                    Stretch = Stretch.UniformToFill,
                    Opacity = 0.22,
                    HorizontalAlignment = HorizontalAlignment.Stretch,
                    VerticalAlignment = VerticalAlignment.Stretch,
                });
                cardInner.Children.Add(new Border
                {
                    Background = new LinearGradientBrush
                    {
                        StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                        EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                        GradientStops =
                        [
                            new GradientStop(Color.FromArgb(235, 15, 20, 29), 0),
                            new GradientStop(Color.FromArgb(165, 15, 20, 29), 0.65),
                            new GradientStop(Color.FromArgb(215, 15, 20, 29), 1),
                        ],
                    }
                });
            }

            var rowGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 10) };
            rowGrid.Children.Add(new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new StackPanel
                    {
                        Orientation = Orientation.Horizontal,
                        Spacing = 8,
                        Children =
                        {
                            new Border
                            {
                                Background = m.WonMatch ? new SolidColorBrush(Color.FromArgb(30, 16, 185, 129)) : new SolidColorBrush(Color.FromArgb(30, 239, 68, 68)),
                                CornerRadius = new CornerRadius(2),
                                Padding = new Thickness(6, 1),
                                Child = new TextBlock { Text = m.WonMatch ? "WIN" : "LOSS", Foreground = accent, FontWeight = FontWeight.Bold, FontSize = 10 },
                            },
                            new TextBlock { Text = PrettyMap(m.Map), FontWeight = FontWeight.Bold, Foreground = TextPri, FontSize = 13, VerticalAlignment = VerticalAlignment.Center },
                            RoleBadge(role.Label, roleBrush),
                            new TextBlock { Text = dt, Foreground = TextDim, FontSize = 11, VerticalAlignment = VerticalAlignment.Center },
                        }
                    },
                    new TextBlock { Text = $"{m.Kills}/{m.Deaths}/{m.Assists} K/D/A   {r.LocalScore:0.00} Score   {r.Adr:0} ADR   {r.KastPct:0}% KAST", Foreground = new SolidColorBrush(Color.Parse("#C3CBD8")), FontSize = 11.5, Classes = { "mono" } },
                }
            });

            var openBtn = new Button { Content = "Review ›", Classes = { "ghost" }, VerticalAlignment = VerticalAlignment.Center };
            openBtn.Click += (_, _) => OpenMatchDrawer(m);
            Grid.SetColumn(openBtn, 1);
            rowGrid.Children.Add(openBtn);
            cardInner.Children.Add(rowGrid);

            var card = new Border
            {
                Background = BgSurface,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Height = 60,
                ClipToBounds = true,
                Cursor = new Cursor(StandardCursorType.Hand),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("3,*"),
                    Children =
                    {
                        new Border { Background = accent },
                        new Border { [Grid.ColumnProperty] = 1, Child = cardInner },
                    }
                }
            };
            card.PointerPressed += (_, _) => OpenMatchDrawer(m);
            matchCol.Children.Add(card);
        }
        mainGrid.Children.Add(matchCol);

        // Right: Focus Drills (clean rows with dot + progress bar, no heavy colored boxes)
        var drillsCol = new StackPanel { Spacing = 8 };
        var dHdr = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
        dHdr.Children.Add(new TextBlock { Text = "Focus Drills", FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = TextPri, VerticalAlignment = VerticalAlignment.Center });
        dHdr.Children.Add(new TextBlock { Text = "Top priorities", FontSize = 11, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 });
        drillsCol.Children.Add(dHdr);

        var drillsCard = new StackPanel { Spacing = 0 };
        var weakSpots = _report.WeakSpots.Take(5).ToList();
        for (int i = 0; i < weakSpots.Count; i++)
        {
            var ws = weakSpots[i];
            var sev = ws.Severity == "critical" ? Red : ws.Severity == "warn" ? Amber : Cyan;
            var pct = ws.Severity == "critical" ? 0.85 : ws.Severity == "warn" ? 0.62 : 0.4;
            drillsCard.Children.Add(new Border
            {
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(0, 0, 0, i < weakSpots.Count - 1 ? 1 : 0),
                Padding = new Thickness(14, 11),
                Child = new StackPanel
                {
                    Spacing = 5,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                            Children =
                            {
                                new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = sev, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) },
                                new TextBlock { Text = ws.Title, FontWeight = FontWeight.Bold, Foreground = TextPri, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, [Grid.ColumnProperty] = 1 },
                                new TextBlock { Text = $"{ws.Metric}  ·  {ws.Target}", Foreground = sev, FontSize = 11, Classes = { "mono" }, Margin = new Thickness(8, 0, 0, 0), [Grid.ColumnProperty] = 2 },
                            }
                        },
                        new Border
                        {
                            Height = 2.5,
                            Background = new SolidColorBrush(Color.Parse("#1B2231")),
                            CornerRadius = new CornerRadius(1.5),
                            ClipToBounds = true,
                            Child = new Grid
                            {
                                ColumnDefinitions = new ColumnDefinitions($"{Math.Clamp(pct, 0.05, 0.98):0.##}*,{Math.Clamp(1.0 - pct, 0.02, 0.95):0.##}*"),
                                Children =
                                {
                                    new Border { Background = sev, CornerRadius = new CornerRadius(1.5) },
                                }
                            }
                        },
                        new TextBlock { Text = ws.Advice, Foreground = TextDim, FontSize = 11.5, TextWrapping = TextWrapping.Wrap },
                    }
                }
            });
        }
        drillsCol.Children.Add(new Border
        {
            Background = BgSurface,
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Child = drillsCard,
        });
        Grid.SetColumn(drillsCol, 2);
        mainGrid.Children.Add(drillsCol);
        col.Children.Add(mainGrid);

        // Compact Latest Session strip
        var session = MatchRoleClassifier.BuildSessionRollups(_matches).FirstOrDefault();
        if (session != null)
        {
            col.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(14, 9),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                    Children =
                    {
                        new TextBlock { Text = "LATEST SESSION", FontSize = 10, FontWeight = FontWeight.Bold, LetterSpacing = 0.8, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) },
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 10,
                            [Grid.ColumnProperty] = 1,
                            Children =
                            {
                                new TextBlock { Text = $"{session.Wins}W–{session.Losses}L", FontSize = 12.5, FontWeight = FontWeight.Bold, Foreground = session.Wins >= session.Losses ? Emerald : Red, Classes = { "mono" } },
                                new TextBlock { Text = $"{session.AvgRating:0.00} Score  ·  {session.AvgAdr:0} ADR  ·  {session.TopRole}", Foreground = TextPri, FontSize = 12 },
                            }
                        },
                        new TextBlock { Text = $"Best: {session.BestMap}  ·  Focus: {session.TopLeak}", Foreground = TextDim, FontSize = 11.5, [Grid.ColumnProperty] = 2, VerticalAlignment = VerticalAlignment.Center },
                    }
                }
            });
        }

        return col;
    }

    private Border BuildHubCard(string label, string value, string sub, Bitmap? bgImage, Control? icon, Action onClick, Thickness margin)
    {
        var inner = new Grid();
        if (bgImage != null)
        {
            inner.Children.Add(new Image { Source = bgImage, Stretch = Stretch.UniformToFill, Opacity = 0.24 });
            inner.Children.Add(new Border
            {
                Background = new LinearGradientBrush
                {
                    StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
                    EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
                    GradientStops =
                    [
                        new GradientStop(Color.FromArgb(228, 17, 22, 32), 0),
                        new GradientStop(Color.FromArgb(140, 17, 22, 32), 1),
                    ],
                }
            });
        }

        var valRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 7 };
        if (icon != null) valRow.Children.Add(icon);
        valRow.Children.Add(new TextBlock { Text = value, FontSize = 14.5, FontWeight = FontWeight.Bold, Foreground = TextPri });

        inner.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(12, 10),
            Children =
            {
                new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        new TextBlock { Text = label, FontSize = 11, Foreground = TextDim, FontWeight = FontWeight.SemiBold },
                        valRow,
                        new TextBlock { Text = sub, FontSize = 10.5, Foreground = TextDim, TextTrimming = TextTrimming.CharacterEllipsis },
                    }
                },
                new TextBlock { Text = "›", FontSize = 16, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
            }
        });

        var card = new Border
        {
            Background = BgSurface,
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(3),
            Height = 76,
            Margin = margin,
            ClipToBounds = true,
            Cursor = new Cursor(StandardCursorType.Hand),
            Child = inner,
        };
        card.PointerPressed += (_, _) => onClick();
        return card;
    }

    private void OpenMatchDrawer(PlayerMatchStats m)
    {
        var (r, role) = GetMatchSummary(m);
        var baseline = _matches.Where(x => x.MatchId != m.MatchId).Take(25).ToList();
        var baseReport = baseline.Count > 0 ? CoachingEngine.BuildReport(baseline) : null;
        var deltas = MatchRoleClassifier.BuildBaselineDeltas(r, baseReport).ToDictionary(d => d.Key, d => d);
        var half = MatchRoleClassifier.BuildHalfSplit(m);
        var belt = MatchRoleClassifier.BuildUtilityBeltAudit([m]);
        var roleBrush = RoleBrush(role.Tone);

        var body = new StackPanel { Spacing = 14 };
        var closeBtn = new Button { Content = "Close", Classes = { "ghost" } };
        closeBtn.Click += (_, _) => _drawerOverlay.IsVisible = false;
        body.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                new StackPanel
                {
                    Orientation = Orientation.Horizontal,
                    Spacing = 8,
                    VerticalAlignment = VerticalAlignment.Center,
                    Children =
                    {
                        new TextBlock { Text = PrettyMap(m.Map), FontSize = 16, FontWeight = FontWeight.Bold, Foreground = TextPri },
                        new TextBlock { Text = $"{(m.WonMatch ? "WIN" : "LOSS")} {m.RoundsWon}–{Math.Max(0, m.RoundsPlayed - m.RoundsWon)}", Foreground = m.WonMatch ? Emerald : Red, FontWeight = FontWeight.Bold, Classes = { "mono" } },
                        RoleBadge(role.Label, roleBrush),
                    }
                },
                closeBtn,
            }
        });
        Grid.SetColumn(closeBtn, 1);

        body.Children.Add(new Border
        {
            Background = BgElevated,
            BorderBrush = roleBrush,
            BorderThickness = new Thickness(3, 1, 1, 1),
            CornerRadius = new CornerRadius(3),
            Padding = new Thickness(12, 10),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new TextBlock { Text = role.Tagline, FontSize = 13.5, FontStyle = FontStyle.Italic, Foreground = TextPri, TextWrapping = TextWrapping.Wrap },
                    new TextBlock { Text = role.Reason, FontSize = 11.5, Foreground = TextDim },
                }
            }
        });

        var kpiGrid = new UniformGrid { Columns = 4 };
        foreach (var (key, lbl, val) in new[]
        {
            ("score", "SCORE", r.LocalScore.ToString("0.00")),
            ("kda", "K/D/A", $"{m.Kills}/{m.Deaths}/{m.Assists}"),
            ("adr", "ADR", r.Adr.ToString("0.0")),
            ("kast", "KAST", $"{r.KastPct:0}%"),
            ("hs", "HS%", $"{r.HsPct:0}%"),
            ("strafe", "STRAFE", $"{r.CounterStrafePct:0}%"),
            ("ttd", "TTD", r.AvgTtdMs.HasValue ? $"{r.AvgTtdMs:0}ms" : "—"),
            ("preaim", "PRE-AIM", r.AvgCrosshairErrDeg.HasValue ? $"{r.AvgCrosshairErrDeg:0.0}°" : "—"),
        })
        {
            var sp = new StackPanel { Spacing = 1 };
            sp.Children.Add(new TextBlock { Text = lbl, FontSize = 10, Foreground = TextDim, FontWeight = FontWeight.Bold });
            sp.Children.Add(new TextBlock { Text = val, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } });
            if (deltas.TryGetValue(key, out var d) && d.Delta != 0)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = $"{(d.Delta > 0 ? "+" : "")}{d.Delta}{d.Unit}",
                    FontSize = 10,
                    Foreground = d.Better ? Emerald : Red,
                });
            }
            kpiGrid.Children.Add(new Border
            {
                Background = BgElevated,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(10, 8),
                Child = sp,
            });
        }
        body.Children.Add(kpiGrid);

        if (half.H1Rounds > 0 || half.H2Rounds > 0)
        {
            body.Children.Add(Card(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,*"),
                Children =
                {
                    new StackPanel
                    {
                        Children =
                        {
                            new TextBlock { Text = $"HALF 1 · {half.H1Side} ({half.H1Rounds}R)", FontSize = 10, Foreground = TextDim, FontWeight = FontWeight.Bold },
                            new TextBlock { Text = $"{half.H1Adr:0.0} ADR · {half.H1Kd:0.00} K/D", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } },
                        }
                    },
                    new TextBlock
                    {
                        Text = $"{(half.DeltaAdr >= 0 ? "+" : "")}{half.DeltaAdr:0.0}\n{half.Tag}",
                        TextAlignment = TextAlignment.Center,
                        Foreground = half.DeltaAdr >= 0 ? Emerald : Red,
                        FontWeight = FontWeight.Bold,
                        FontSize = 11.5,
                        Margin = new Thickness(12, 0),
                        [Grid.ColumnProperty] = 1,
                    },
                    new StackPanel
                    {
                        HorizontalAlignment = HorizontalAlignment.Right,
                        Children =
                        {
                            new TextBlock { Text = $"HALF 2 · {half.H2Side} ({half.H2Rounds}R)", FontSize = 10, Foreground = TextDim, FontWeight = FontWeight.Bold },
                            new TextBlock { Text = $"{half.H2Adr:0.0} ADR · {half.H2Kd:0.00} K/D", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } },
                        }
                    },
                }
            }));
        }

        body.Children.Add(Card(new TextBlock
        {
            Text = $"Pre-Round Utility Belt: {belt.TotalUnused} unused nades ({belt.UnusedPerDeath:0.00}/death · ${belt.TotalValue:N0} lost · {belt.EarlyUnused} early)",
            Foreground = belt.UnusedPerDeath >= 1.2 ? Red : TextDim,
            FontSize = 12,
        }));

        if (r.WeakSpots.Count > 0)
        {
            var lk = new StackPanel { Spacing = 6 };
            lk.Children.Add(new TextBlock { Text = "MATCH LEAKS", Classes = { "title" } });
            foreach (var w in r.WeakSpots.Take(4))
                lk.Children.Add(new TextBlock { Text = $"• {w.Title} ({w.Metric}) — {w.Advice}", Foreground = TextDim, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
            body.Children.Add(lk);
        }

        _drawerBody.Child = new ScrollViewer { Content = body, Padding = new Thickness(18, 16) };
        _drawerOverlay.IsVisible = true;
    }

    private Control BuildMechanicsView()
    {
        var root = new StackPanel { Spacing = 10 };

        // Row 1: Mode switcher + sound + weapon pills (matches Screenshot 2)
        var modeBar = new WrapPanel { Orientation = Orientation.Horizontal };
        foreach (var (id, lbl) in new[] { ("spray", "2D Practice"), ("entry", "Entry Scenarios"), ("duel", "Peek Duel") })
        {
            var mb = new Button { Content = lbl, Classes = { "pill" }, Margin = new Thickness(0, 0, 5, 4) };
            if (_mechMode == id) mb.Classes.Add("active");
            mb.Click += (_, _) => { _mechMode = id; RenderStage(); };
            modeBar.Children.Add(mb);
        }
        var audioBtn = new Button { Content = GunAudioSynth.Enabled ? "Sound: ON" : "Sound: OFF", Classes = { "pill" }, Margin = new Thickness(4, 0, 12, 4) };
        if (GunAudioSynth.Enabled) audioBtn.Classes.Add("active");
        audioBtn.Click += (_, _) =>
        {
            GunAudioSynth.Enabled = !GunAudioSynth.Enabled;
            audioBtn.Content = GunAudioSynth.Enabled ? "Sound: ON" : "Sound: OFF";
            audioBtn.Classes.Set("active", GunAudioSynth.Enabled);
        };
        modeBar.Children.Add(audioBtn);

        if (_mechMode == "spray")
        {
            foreach (var (key, spec) in SprayPracticeControl.Patterns)
            {
                var wb = new Button { Content = spec.Official ? spec.Name : $"{spec.Name}*", Classes = { "ghost" }, Margin = new Thickness(0, 0, 4, 4) };
                if (key == _sprayWeapon) wb.Classes.Add("active");
                wb.Click += (_, _) => { _sprayWeapon = key; RenderStage(); };
                modeBar.Children.Add(wb);
            }
        }
        root.Children.Add(modeBar);

        if (_mechMode is "entry" or "duel")
        {
            var isDuel = _mechMode == "duel";
            var arena = new EntryArenaControl { Height = 390 };
            arena.SetScenario(_entryScenarioId, movingTarget: isDuel);
            var hud = new TextBlock { Text = "Click inside arena · A/D strafe to slice cover · W/S depth · Click to shoot · R reset", Foreground = TextPri, FontSize = 11, Classes = { "mono" } };
            arena.HudChanged += msg => hud.Text = msg;

            var scBar = new WrapPanel { Orientation = Orientation.Horizontal };
            foreach (var sc in Source2Sim.Scenarios)
            {
                var sb = new Button { Content = sc.Name, Classes = { "pill" }, Margin = new Thickness(0, 0, 5, 4) };
                if (sc.Id == _entryScenarioId) sb.Classes.Add("active");
                sb.Click += (_, _) =>
                {
                    _entryScenarioId = sc.Id;
                    arena.SetScenario(sc.Id, movingTarget: isDuel);
                    foreach (var c in scBar.Children.OfType<Button>()) c.Classes.Remove("active");
                    sb.Classes.Add("active");
                    arena.Focus();
                };
                scBar.Children.Add(sb);
            }
            var resetBtn = new Button { Content = "Reset (R)", Classes = { "ghost" }, Margin = new Thickness(4, 0, 0, 4) };
            resetBtn.Click += (_, _) => { arena.ResetRound(); arena.Focus(); };
            scBar.Children.Add(resetBtn);

            root.Children.Add(scBar);
            root.Children.Add(new Border
            {
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                ClipToBounds = true,
                Child = arena,
            });
            root.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(12, 6),
                Child = hud,
            });
        }
        else
        {
            var spec = SprayPracticeControl.Patterns.TryGetValue(_sprayWeapon, out var sp) ? sp : SprayPracticeControl.Patterns["ak47"];
            var spray = new SprayPracticeControl { Height = 360 };
            spray.SetWeapon(_sprayWeapon);
            spray.SetDistance(_sprayDistM);
            spray.SetShowGhost(_sprayGhost);

            var hitPctTxt = new TextBlock { Text = "—", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } };
            var hitCntTxt = new TextBlock { Text = $"0 / {spec.Steps.Length}", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } };
            var errTxt = new TextBlock { Text = "—", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } };
            var ammoTxt = new TextBlock { Text = $"{spec.MagSize} rds", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } };
            spray.StatsChanged += st =>
            {
                hitPctTxt.Text = st.Total > 0 ? $"{st.HitPct:0}%" : "—";
                hitCntTxt.Text = $"{st.Hits} / {st.Total}";
                errTxt.Text = st.AvgErrPx > 0 ? $"{st.AvgErrPx:0.0}px" : "—";
                ammoTxt.Text = $"{st.AmmoLeft} left";
            };

            // Row 2: Distance pills + Ghost + Reset (matches Screenshot 2)
            var distBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
            foreach (var (d, lbl) in new[] { (8, "8m Close"), (16, "16m Mid"), (28, "28m Long"), (38, "38m A Long") })
            {
                var db = new Button { Content = lbl, Classes = { "pill" } };
                if (_sprayDistM == d) db.Classes.Add("active");
                db.Click += (_, _) => { _sprayDistM = d; RenderStage(); };
                distBar.Children.Add(db);
            }
            var ghostBtn = new Button { Content = _sprayGhost ? "Ghost: ON" : "Ghost: OFF", Classes = { "pill" }, Margin = new Thickness(8, 0, 0, 0) };
            if (_sprayGhost) ghostBtn.Classes.Add("active");
            ghostBtn.Click += (_, _) => { _sprayGhost = !_sprayGhost; ghostBtn.Classes.Set("active", _sprayGhost); ghostBtn.Content = _sprayGhost ? "Ghost: ON" : "Ghost: OFF"; spray.SetShowGhost(_sprayGhost); };
            distBar.Children.Add(ghostBtn);

            var resetBtn = new Button { Content = "Reset", Classes = { "ghost" } };
            resetBtn.Click += (_, _) => spray.Reset();
            distBar.Children.Add(resetBtn);
            root.Children.Add(distBar);

            // 2-col main practice stage: Canvas + 270px live telemetry sidebar
            var stage = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,272") };
            stage.Children.Add(new Border
            {
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                ClipToBounds = true,
                Child = spray,
            });

            var side = new StackPanel { Spacing = 8 };
            side.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                Children =
                {
                    new TextBlock { Text = $"{spec.Name} · {_sprayDistM}m", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri },
                    new TextBlock { Text = $"{spec.MagSize} rds · {spec.Rpm} RPM", FontSize = 10.5, Foreground = TextDim, Classes = { "mono" }, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
                }
            });

            var statGrid = new UniformGrid { Columns = 2 };
            foreach (var (lbl, ctrl) in new (string, Control)[] { ("Spray Hit %", hitPctTxt), ("Bullets Hit", hitCntTxt), ("Avg Error", errTxt), ("Ammo Left", ammoTxt) })
            {
                statGrid.Children.Add(new Border
                {
                    Background = BgElevated,
                    BorderBrush = BorderHair,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(3),
                    Margin = new Thickness(0, 0, 4, 4),
                    Padding = new Thickness(10, 8),
                    Child = new StackPanel { Spacing = 2, Children = { new TextBlock { Text = lbl, FontSize = 10, Foreground = TextDim }, ctrl } },
                });
            }
            side.Children.Add(statGrid);

            side.Children.Add(new Border
            {
                Background = BgElevated,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(10, 9),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new TextBlock { Text = "Your Real Match Spray Acc", FontSize = 10.5, Foreground = TextDim },
                        new TextBlock { Text = $"{_report.SprayAccPct:0.0}%", FontSize = 17, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } },
                        new TextBlock { Text = "From scanned CS2 demos (bullet 4+)", FontSize = 10, Foreground = TextDim },
                    }
                }
            });

            side.Children.Add(new TextBlock { Text = "Common Losing Sightlines", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = TextDim, Margin = new Thickness(0, 2, 0, 0) });
            var avoidZones = (_report.HeatmapPoints ?? [])
                .Where(p => p.Kind == "d")
                .GroupBy(p => p.Map)
                .OrderByDescending(g => g.Count())
                .Take(3)
                .ToList();
            if (avoidZones.Count == 0)
                side.Children.Add(new TextBlock { Text = "Scan demos in ClipSharp to populate.", FontSize = 11, Foreground = TextDim });
            else
                foreach (var zg in avoidZones)
                {
                    var mapName = PrettyMap(zg.Key);
                    var avgD = zg.Where(x => x.DistM.HasValue).Select(x => (double)x.DistM!.Value).DefaultIfEmpty(22).Average();
                    var item = new Border
                    {
                        Background = BgElevated,
                        BorderBrush = Red,
                        BorderThickness = new Thickness(2, 1, 1, 1),
                        CornerRadius = new CornerRadius(2),
                        Padding = new Thickness(9, 6),
                        Cursor = new Cursor(StandardCursorType.Hand),
                        Child = new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            Children =
                            {
                                new StackPanel
                                {
                                    Children =
                                    {
                                        new TextBlock { Text = mapName, FontSize = 11.5, FontWeight = FontWeight.Bold, Foreground = TextPri },
                                        new TextBlock { Text = $"Drill {spec.Name} @ {avgD:0}m", FontSize = 10, Foreground = TextDim },
                                    }
                                },
                                new TextBlock { Text = $"{zg.Count()}D", FontSize = 11, FontWeight = FontWeight.Bold, Foreground = Red, Classes = { "mono" }, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
                            }
                        }
                    };
                    var targetDist = (int)Math.Clamp(avgD, 8, 38);
                    item.PointerPressed += (_, _) => { _sprayDistM = targetDist; RenderStage(); };
                    side.Children.Add(item);
                }

            var sideCard = Card(side);
            Grid.SetColumn(sideCard, 2);
            stage.Children.Add(sideCard);
            root.Children.Add(stage);
        }

        // Bottom 2-col: Weapon Breakdown (with amber kill bars) + Rank Benchmarks (with gradient scale)
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,14,1*") };

        var wStack = new StackPanel { Spacing = 0 };
        wStack.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Margin = new Thickness(0, 0, 0, 6),
            Children =
            {
                new TextBlock { Text = "Weapon Breakdown", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri },
                new TextBlock { Text = "Click a row to drill", FontSize = 10.5, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
            }
        });
        wStack.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,52,58,56,60,64"),
            Margin = new Thickness(0, 0, 0, 4),
            Children =
            {
                new TextBlock { Text = "WEAPON", FontSize = 9.5, Foreground = TextDim, FontWeight = FontWeight.Bold },
                new TextBlock { Text = "KILLS", FontSize = 9.5, Foreground = Amber, FontWeight = FontWeight.Bold, [Grid.ColumnProperty] = 1 },
                new TextBlock { Text = "ACC%", FontSize = 9.5, Foreground = TextDim, FontWeight = FontWeight.Bold, [Grid.ColumnProperty] = 2 },
                new TextBlock { Text = "HS%", FontSize = 9.5, Foreground = TextDim, FontWeight = FontWeight.Bold, [Grid.ColumnProperty] = 3 },
                new TextBlock { Text = "SPRAY%", FontSize = 9.5, Foreground = TextDim, FontWeight = FontWeight.Bold, [Grid.ColumnProperty] = 4 },
                new TextBlock { Text = "STRAFE%", FontSize = 9.5, Foreground = TextDim, FontWeight = FontWeight.Bold, [Grid.ColumnProperty] = 5 },
            }
        });

        var maxKills = Math.Max(1, _report.Weapons.Select(x => x.Kills).DefaultIfEmpty(1).Max());
        foreach (var w in _report.Weapons.Take(8))
        {
            var ratio = Math.Clamp((double)w.Kills / maxKills, 0.04, 1.0);
            var barBg = new Grid
            {
                ColumnDefinitions = new ColumnDefinitions($"{ratio:0.##}*,{Math.Max(0.01, 1.0 - ratio):0.##}*"),
                Children = { new Border { Background = new SolidColorBrush(Color.FromArgb(46, 245, 158, 11)), CornerRadius = new CornerRadius(2) } }
            };
            wStack.Children.Add(new Border
            {
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(0, 0, 0, 1),
                Padding = new Thickness(0, 5),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,52,58,56,60,64"),
                    Children =
                    {
                        new TextBlock { Text = w.Weapon, Foreground = TextPri, FontWeight = FontWeight.SemiBold, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center },
                        new Grid
                        {
                            [Grid.ColumnProperty] = 1,
                            Margin = new Thickness(0, 0, 6, 0),
                            Children =
                            {
                                barBg,
                                new TextBlock { Text = $"{w.Kills}", Foreground = TextPri, Classes = { "mono" }, FontSize = 11.5, Margin = new Thickness(4, 1), VerticalAlignment = VerticalAlignment.Center },
                            }
                        },
                        new TextBlock { Text = $"{w.AccuracyPct:0.0}%", Foreground = TextDim, Classes = { "mono" }, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 2 },
                        new TextBlock { Text = $"{w.HsPct:0}%", Foreground = Cyan, Classes = { "mono" }, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 3 },
                        new TextBlock { Text = $"{w.SprayAccPct:0}%", Foreground = TextDim, Classes = { "mono" }, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 4 },
                        new TextBlock { Text = $"{w.CounterStrafePct:0}%", Foreground = Emerald, Classes = { "mono" }, FontSize = 11.5, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 5 },
                    }
                }
            });
        }
        bottom.Children.Add(Card(wStack));

        var bStack = new StackPanel { Spacing = 8 };
        bStack.Children.Add(new Grid
        {
            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
            Children =
            {
                new TextBlock { Text = "Rank Benchmarks", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri },
                new TextBlock { Text = TierLabels[_benchTier], FontSize = 10.5, Foreground = Cyan, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
            }
        });
        var gradBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.Parse("#EF4444"), 0),
                new GradientStop(Color.Parse("#F59E0B"), 0.5),
                new GradientStop(Color.Parse("#10B981"), 1),
            ],
        };
        foreach (var (lbl, val, low, high, higher) in new (string, double?, double, double, bool)[]
        {
            ("ADR", _report.Adr, 55, 100, true),
            ("KAST %", _report.KastPct, 58, 82, true),
            ("HS %", _report.RifleHsPct ?? _report.HsPct, 25, 65, true),
            ("Strafe %", _report.CounterStrafePct, 45, 90, true),
            ("Spray %", _report.SprayAccPct, 10, 35, true),
            ("TTD (ms)", _report.AvgTtdMs, 350, 700, false),
            ("Pre-aim (°)", _report.AvgCrosshairErrDeg, 3.0, 12.0, false),
        })
        {
            var norm = val.HasValue
                ? Math.Clamp(higher ? (val.Value - low) / (high - low) : 1.0 - (val.Value - low) / (high - low), 0.03, 0.97)
                : 0.5;
            bStack.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("78,52,*,8"),
                Children =
                {
                    new TextBlock { Text = lbl, FontSize = 11.5, Foreground = TextPri, VerticalAlignment = VerticalAlignment.Center },
                    new TextBlock { Text = val.HasValue ? $"{val.Value:0.0}" : "—", FontSize = 11.5, Foreground = TextPri, Classes = { "mono" }, VerticalAlignment = VerticalAlignment.Center, [Grid.ColumnProperty] = 1 },
                    new Grid
                    {
                        [Grid.ColumnProperty] = 2,
                        VerticalAlignment = VerticalAlignment.Center,
                        Height = 10,
                        Children =
                        {
                            new Border { Height = 3, Background = gradBrush, CornerRadius = new CornerRadius(1.5), VerticalAlignment = VerticalAlignment.Center },
                            new Grid
                            {
                                ColumnDefinitions = new ColumnDefinitions($"{norm:0.##}*,Auto,{Math.Max(0.01, 1.0 - norm):0.##}*"),
                                Children =
                                {
                                    new Border { Width = 3, Height = 10, Background = Brushes.White, CornerRadius = new CornerRadius(1), [Grid.ColumnProperty] = 1 },
                                }
                            },
                        }
                    },
                }
            });
        }
        Grid.SetColumn(bStack, 2);
        bottom.Children.Add(Card(bStack));
        root.Children.Add(bottom);
        return root;
    }

    private Control BuildTacticsView()
    {
        var col = new StackPanel { Spacing = 12 };
        var bar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var (id, lbl) in new[] { ("discipline", "Discipline"), ("trades", "Trades & Clutch"), ("sides", "Sides & Econ"), ("utility", "Utility & Belt Audit") })
        {
            var btn = new Button { Content = lbl, Classes = { "pill" } };
            if (id == _tacticsSub) btn.Classes.Add("active");
            btn.Click += (_, _) => { _tacticsSub = id; RenderStage(); };
            bar.Children.Add(btn);
        }
        col.Children.Add(bar);

        var body = new StackPanel { Spacing = 10 };
        if (_tacticsSub == "utility")
        {
            var audit = MatchRoleClassifier.BuildUtilityBeltAudit(_matches);
            body.Children.Add(new TextBlock { Text = $"PRE-ROUND UTILITY BELT AUDIT — {audit.TotalUnused} unused nades · ${audit.TotalValue:N0} lost · {audit.UnusedPerDeath:0.00}/death", FontWeight = FontWeight.Bold, Foreground = Amber });
            foreach (var row in audit.ByMap)
            {
                body.Children.Add(new Border
                {
                    BorderBrush = BorderHair,
                    BorderThickness = new Thickness(0, 0, 0, 1),
                    Padding = new Thickness(0, 6),
                    Child = new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("150,70,90,90,90"),
                        Children =
                        {
                            new TextBlock { Text = row.MapDisplay, Foreground = TextPri, FontWeight = FontWeight.SemiBold },
                            new TextBlock { Text = $"{row.Matches}M", Foreground = TextDim, Classes = { "mono" }, [Grid.ColumnProperty] = 1 },
                            new TextBlock { Text = $"{row.UnusedPerDeath:0.00}/D", Foreground = row.UnusedPerDeath >= 1.2 ? Red : Emerald, Classes = { "mono" }, [Grid.ColumnProperty] = 2 },
                            new TextBlock { Text = $"${row.ValuePerDeath:0}/D", Foreground = TextDim, Classes = { "mono" }, [Grid.ColumnProperty] = 3 },
                            new TextBlock { Text = $"{row.UnusedCount} total", Foreground = TextDim, Classes = { "mono" }, [Grid.ColumnProperty] = 4 },
                        }
                    }
                });
            }
            body.Children.Add(new TextBlock { Text = audit.Tip, Foreground = TextDim, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
        }
        else if (_tacticsSub == "sides")
        {
            foreach (var s in new[] { _report.SideCt, _report.SideT }.Where(x => x != null))
                body.Children.Add(new TextBlock { Text = $"{s!.Side}: {s.Rounds}R · {s.WinPct:0}% WR · {s.Kills}/{s.Deaths} ({s.Kd:0.00} K/D) · {s.Adr:0.0} ADR · {s.KastPct:0}% KAST", Foreground = TextPri, Classes = { "mono" } });
            foreach (var e in _report.Econ ?? [])
                body.Children.Add(new TextBlock { Text = $"{e.Band}: {e.Kills}K / {e.Deaths}D ({e.Kd:0.00} K/D) · {e.Damage} dmg", Foreground = TextDim, Classes = { "mono" } });
        }
        else if (_tacticsSub == "trades")
        {
            var td = _report.TradeDetail;
            if (td != null)
                body.Children.Add(new TextBlock { Text = $"Trade kills: {td.TradeKills} · Tradeable deaths traded: {td.DeathsTraded}/{td.TotalDeaths} ({td.DeathTradedPct:0}%)", Foreground = TextPri });
            foreach (var ct in _report.ClutchTiers ?? [])
                body.Children.Add(new TextBlock { Text = $"{ct.Tier}: {ct.Wins}/{ct.Attempts} ({ct.WinPct:0}% WR) · {ct.Saves} saves", Foreground = TextDim, Classes = { "mono" } });
        }
        else
        {
            var d = _report.Discipline;
            if (d != null)
            {
                body.Children.Add(new TextBlock { Text = $"Discipline Score: {d.Score}/100", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = d.Score >= 75 ? Emerald : Amber, Classes = { "mono" } });
                body.Children.Add(new TextBlock { Text = $"Greedy re-peeks: {d.GreedyRepeeks} · Bad reloads: {d.BadReloadDeaths} · Caught util/knife/C4: {d.CaughtUtilDeaths}/{d.CaughtKnifeDeaths}/{d.CaughtC4Deaths}", Foreground = TextPri });
                body.Children.Add(new TextBlock { Text = $"Half 1 ADR: {d.H1Adr:0.0} ({d.H1Kd:0.00} K/D)  →  Half 2 ADR: {d.H2Adr:0.0} ({d.H2Kd:0.00} K/D)", Foreground = Cyan, Classes = { "mono" } });
                body.Children.Add(new TextBlock { Text = $"Self-flashes: {d.SelfFlashes} ({d.SelfBlindDeaths} died blinded) · Man-up throw deaths: {d.ManUpDeaths}", Foreground = TextDim });
            }
        }
        col.Children.Add(Card(body));
        return col;
    }

    private Control BuildMapsView()
    {
        var allPts = _report.HeatmapPoints ?? [];
        var maps = allPts.Select(p => p.Map).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (maps.Count == 0)
            return Card(new TextBlock { Text = "No radar coordinates in ledger yet. Scan demos in ClipSharp.", Foreground = TextDim });
        if (!maps.Contains(_selectedMap, StringComparer.OrdinalIgnoreCase)) _selectedMap = maps[0];

        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("220,12,*,12,300"), MinHeight = 580 };
        var rail = new StackPanel { Spacing = 5 };
        rail.Children.Add(new TextBlock { Text = "PLAYED MAPS", Classes = { "title" }, Margin = new Thickness(0, 0, 0, 6) });
        foreach (var map in maps)
        {
            var b = new Button { Content = PrettyMap(map), HorizontalAlignment = HorizontalAlignment.Stretch, Classes = { "pill" } };
            if (string.Equals(map, _selectedMap, StringComparison.OrdinalIgnoreCase)) b.Classes.Add("active");
            b.Click += (_, _) => { _selectedMap = map; _heatLevel = "all"; RenderStage(); };
            rail.Children.Add(b);
        }
        split.Children.Add(Card(rail));

        var radar = new RadarMapControl { MinHeight = 550 };
        var inspector = new TextBlock { Text = "Click any dot on the radar to inspect sightline & coaching note.", Foreground = TextDim, TextWrapping = TextWrapping.Wrap, FontSize = 12 };
        radar.PointSelected += pt =>
        {
            if (pt == null) { inspector.Text = "Click any dot on the radar to inspect sightline & coaching note."; return; }
            inspector.Text = $"[{pt.Kind.ToUpperInvariant()}] R{pt.Round} · {(pt.Side == 3 ? "CT" : "T")} · {pt.Weapon ?? "?"}{(pt.DistM.HasValue ? $" · {pt.DistM}m" : "")}\n{pt.Reason ?? ""}\n{pt.Tip ?? ""}".Trim();
        };

        void RefreshRadar(bool reset)
        {
            var spec = RadarMapControl.Radars.TryGetValue(_selectedMap, out var s) ? s : null;
            var filtered = allPts.Where(p =>
                string.Equals(p.Map, _selectedMap, StringComparison.OrdinalIgnoreCase) &&
                _heatKinds.Contains(p.Kind) &&
                (_heatLevel == "all" || spec?.SplitZ == null || (p.Z.HasValue && (_heatLevel == "upper" ? p.Z >= spec.SplitZ : p.Z < spec.SplitZ))))
                .ToList();
            radar.SetData(_selectedMap, _heatLevel, filtered, reset);
        }

        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Margin = new Thickness(0, 0, 0, 6) };
        foreach (var (k, lbl) in new[] { ("k", "Kill"), ("d", "Death"), ("f", "Flash"), ("s", "Smoke") })
        {
            var tb = new Button { Content = lbl, Classes = { "pill" } };
            if (_heatKinds.Contains(k)) tb.Classes.Add("active");
            tb.Click += (_, _) =>
            {
                if (!_heatKinds.Add(k)) _heatKinds.Remove(k);
                tb.Classes.Set("active", _heatKinds.Contains(k));
                RefreshRadar(false);
            };
            controls.Children.Add(tb);
        }
        if (RadarMapControl.SmokeLineups.TryGetValue(_selectedMap, out var mapLineups))
        {
            var luBtn = new Button { Content = $"Lineups ({mapLineups.Length})", Classes = { "pill" } };
            if (_showLineups) luBtn.Classes.Add("active");
            luBtn.Click += (_, _) =>
            {
                _showLineups = !_showLineups;
                luBtn.Classes.Set("active", _showLineups);
                radar.SetShowLineups(_showLineups);
                inspector.Text = _showLineups
                    ? string.Join("\n", mapLineups.Select(l => $"• {l.Name} ({l.Side} · {l.Kind}): {l.Aim}"))
                    : "Click any dot on the radar to inspect sightline & coaching note.";
            };
            controls.Children.Add(luBtn);
        }
        radar.SetShowLineups(_showLineups);
        if (RadarMapControl.Radars.TryGetValue(_selectedMap, out var rSpec) && rSpec.LowerFile != null)
        {
            foreach (var lvl in new[] { "all", "upper", "lower" })
            {
                var lb = new Button { Content = lvl.ToUpperInvariant(), Classes = { "pill" } };
                if (_heatLevel == lvl) lb.Classes.Add("active");
                lb.Click += (_, _) => { _heatLevel = lvl; RenderStage(); };
                controls.Children.Add(lb);
            }
        }

        RefreshRadar(true);
        var center = new Grid { RowDefinitions = new RowDefinitions("Auto,*") };
        center.Children.Add(controls);
        Grid.SetRow(radar, 1);
        center.Children.Add(new Border { BorderBrush = BorderHair, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), ClipToBounds = true, Child = radar });
        Grid.SetColumn(center, 2);
        split.Children.Add(center);

        var dock = new StackPanel { Spacing = 8 };
        dock.Children.Add(new TextBlock { Text = $"{PrettyMap(_selectedMap).ToUpperInvariant()} INSPECTOR", Classes = { "title" } });
        dock.Children.Add(inspector);
        Grid.SetColumn(dock, 4);
        split.Children.Add(Card(dock));
        return split;
    }

    private Control BuildLiveView()
    {
        var col = new StackPanel { Spacing = 10 };
        col.Children.Add(Card(new StackPanel
        {
            Spacing = 4,
            Children =
            {
                new TextBlock { Text = "LIVE GSI ROUND FEED (127.0.0.1:30078)", Classes = { "title" } },
                new TextBlock { Text = OperatingSystem.IsLinux() ? "Linux mode: live feed active in-app. Click-through GDI overlay is Windows-only." : "Windows mode: live feed active.", Foreground = TextDim, FontSize = 11.5 },
            }
        }));
        if (_liveRounds.Count == 0)
            col.Children.Add(Card(new TextBlock { Text = "Waiting for CS2 rounds via GSI on port 30078…", Foreground = TextDim }));
        else
            foreach (var rd in _liveRounds)
                col.Children.Add(Card(new TextBlock { Text = $"R{rd.Round} ({(rd.Won == true ? "WIN" : rd.Won == false ? "LOSS" : "OVER")}) · {rd.Kills}K · {rd.Damage} DMG — {rd.Headline}", Foreground = TextPri }));
        return col;
    }

    private static void AddSpark(UniformGrid grid, string label, string val, List<double> series, string hex, bool invert, bool first)
    {
        var spark = new SparklineControl { Height = 44 };
        spark.SetSeries(series, hex, invert);
        grid.Children.Add(new Border
        {
            Background = BgSurface,
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(first ? 1 : 0, 1, 1, 1),
            Padding = new Thickness(12, 9),
            Child = new StackPanel
            {
                Spacing = 5,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                        Children =
                        {
                            new TextBlock { Text = label, FontSize = 11, Foreground = TextDim },
                            new TextBlock { Text = val, FontSize = 13.5, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" }, [Grid.ColumnProperty] = 1 },
                        }
                    },
                    spark,
                }
            }
        });
    }

    private static Border Card(Control child) => new()
    {
        Background = BgSurface,
        BorderBrush = BorderHair,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(12),
        Child = child,
    };

    private static Border RoleBadge(string text, IBrush color) => new()
    {
        Background = new SolidColorBrush(Color.FromArgb(24, 255, 255, 255)),
        BorderBrush = color,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(2),
        Padding = new Thickness(6, 1),
        VerticalAlignment = VerticalAlignment.Center,
        Child = new TextBlock { Text = text.ToUpperInvariant(), FontSize = 9.5, FontWeight = FontWeight.Bold, Foreground = color },
    };

    private static string PrettyMap(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return "Unknown";
        var s = raw.StartsWith("de_", StringComparison.OrdinalIgnoreCase) || raw.StartsWith("cs_", StringComparison.OrdinalIgnoreCase)
            ? raw[3..] : raw;
        return s.Length == 0 ? "Unknown" : char.ToUpperInvariant(s[0]) + s[1..];
    }

    private static IBrush RoleBrush(string tone) => tone switch
    {
        "gold" or "amber" => Amber,
        "emerald" => Emerald,
        "cyan" => Cyan,
        "red" => Red,
        _ => TextDim,
    };
}
