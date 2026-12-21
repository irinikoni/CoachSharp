using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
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
    private static readonly IBrush BgSurface = new SolidColorBrush(Color.Parse("#11151E"));
    private static readonly IBrush BgElevated = new SolidColorBrush(Color.Parse("#161B26"));
    private static readonly IBrush BorderHair = new SolidColorBrush(Color.Parse("#242B3A"));
    private static readonly IBrush TextPri = new SolidColorBrush(Color.Parse("#E6EDF3"));
    private static readonly IBrush TextDim = new SolidColorBrush(Color.Parse("#8B96A8"));
    private static readonly IBrush Amber = new SolidColorBrush(Color.Parse("#F5A623"));
    private static readonly IBrush Emerald = new SolidColorBrush(Color.Parse("#34D399"));
    private static readonly IBrush Cyan = new SolidColorBrush(Color.Parse("#4FD1C5"));
    private static readonly IBrush Red = new SolidColorBrush(Color.Parse("#F87171"));
    private static readonly string[] TierLabels = ["Silver / Nova", "MG / DMG", "LE / FACEIT 6", "FACEIT 10+"];

    private readonly MatchLedgerStore _ledger;
    private readonly Cs2GsiListener _gsi;
    private readonly GsiRoundCoach _roundCoach;
    private readonly List<GsiRoundFeedback> _liveRounds = [];

    private readonly ComboBox _playerSel = new() { MinWidth = 170 };
    private readonly ComboBox _mapSel = new() { MinWidth = 120 };
    private readonly ComboBox _limitSel = new() { MinWidth = 90 };
    private readonly TextBlock _metaText = new() { Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
    private readonly TextBlock _gsiPill = new() { Foreground = Emerald, VerticalAlignment = VerticalAlignment.Center, FontSize = 11.5 };
    private readonly ContentControl _stage = new();
    private readonly Border _drawerOverlay = new() { IsVisible = false, Background = new SolidColorBrush(Color.FromArgb(160, 5, 7, 11)) };
    private readonly Border _drawerBody = new() { Width = 620, HorizontalAlignment = HorizontalAlignment.Right, Background = BgSurface, BorderBrush = BorderHair, BorderThickness = new Thickness(1, 0, 0, 0) };
    private readonly Dictionary<string, Button> _navBtns = new();

    private string _activeTab = "home";
    private string _mechMode = "spray";
    private string _entryScenarioId = Source2Sim.Scenarios[0].Id;
    private bool _showLineups;
    private string _tacticsSub = "discipline";
    private string _selectedMap = "de_mirage";
    private string _heatLevel = "all";
    private int _benchTier = 2;
    private List<PlayerMatchStats> _matches = [];
    private CoachReport _report = CoachingEngine.BuildReport([]);
    private bool _loading;
    private readonly Dictionary<string, (CoachReport Report, MatchRoleBadge Role)> _matchCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _heatKinds = ["k", "d", "f", "s"];

    public MainWindow()
    {
        Title = "CoachSharp (Avalonia · Cross-Platform)";
        Width = 1360;
        Height = 840;
        MinWidth = 960;
        MinHeight = 620;
        Background = BgCanvas;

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
            _gsiPill.Text = "● GSI :30078";
        }
        catch { _gsiPill.Text = "○ GSI offline"; _gsiPill.Foreground = TextDim; }

        _limitSel.ItemsSource = new[] { "10", "25", "100", "All" };
        _limitSel.SelectedIndex = 1;
        _playerSel.SelectionChanged += (_, _) => LoadData();
        _mapSel.SelectionChanged += (_, _) => LoadData();
        _limitSel.SelectionChanged += (_, _) => LoadData();

        var root = new Grid();
        var main = new Grid { RowDefinitions = new RowDefinitions("Auto,Auto,*") };
        main.Children.Add(BuildHeader());
        var filter = BuildFilterBar();
        Grid.SetRow(filter, 1);
        main.Children.Add(filter);
        var scroller = new ScrollViewer { Content = _stage, Padding = new Thickness(16, 12, 16, 20) };
        Grid.SetRow(scroller, 2);
        main.Children.Add(scroller);
        root.Children.Add(main);

        _drawerOverlay.Child = _drawerBody;
        _drawerOverlay.PointerPressed += (_, e) => { if (ReferenceEquals(e.Source, _drawerOverlay)) _drawerOverlay.IsVisible = false; };
        root.Children.Add(_drawerOverlay);

        Content = root;
        Closed += (_, _) => { _gsi.Dispose(); _ledger.Dispose(); };
        LoadData();
    }

    private Control BuildHeader()
    {
        var bar = new Border { Background = BgSurface, BorderBrush = BorderHair, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(16, 0) };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,*,Auto") };
        row.Children.Add(new TextBlock
        {
            Text = "CS2 COACH",
            FontWeight = FontWeight.Bold,
            FontSize = 14,
            Foreground = TextPri,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 20, 0),
        });

        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var (id, lbl) in new[] { ("home", "HOME"), ("mechanics", "MECHANICS"), ("tactics", "TACTICS"), ("maps", "MAPS"), ("live", "LIVE") })
        {
            var btn = new Button { Content = lbl, Classes = { "nav" } };
            btn.Click += (_, _) => SwitchTab(id);
            _navBtns[id] = btn;
            tabs.Children.Add(btn);
        }
        Grid.SetColumn(tabs, 1);
        row.Children.Add(tabs);

        var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12, VerticalAlignment = VerticalAlignment.Center };
        right.Children.Add(new TextBlock
        {
            Text = OperatingSystem.IsLinux() ? "LINUX" : "WINDOWS",
            FontSize = 10,
            Foreground = Cyan,
            FontWeight = FontWeight.Bold,
            VerticalAlignment = VerticalAlignment.Center,
        });
        right.Children.Add(_gsiPill);
        Grid.SetColumn(right, 3);
        row.Children.Add(right);

        bar.Child = row;
        UpdateNavClasses();
        return bar;
    }

    private Control BuildFilterBar()
    {
        var bar = new Border { Background = BgCanvas, BorderBrush = BorderHair, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(16, 8) };
        var row = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto") };
        var left = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var refresh = new Button { Content = "Refresh", Classes = { "pill" } };
        refresh.Click += (_, _) => LoadData();
        left.Children.Add(refresh);
        left.Children.Add(_playerSel);
        left.Children.Add(_mapSel);
        left.Children.Add(_limitSel);
        row.Children.Add(left);

        Grid.SetColumn(_metaText, 2);
        row.Children.Add(_metaText);
        bar.Child = row;
        return bar;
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
        {
            btn.Classes.Set("active", id == _activeTab);
        }
    }

    private ulong _currentSid;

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
            "10" => 10,
            "100" => 100,
            "All" => MatchLedgerStore.MaxCoachMatches,
            _ => 25,
        };

        _matches = (mapFilter != null ? all.Where(m => string.Equals(m.Map, mapFilter, StringComparison.OrdinalIgnoreCase)) : all)
            .OrderByDescending(m => m.PlayedAtUtc)
            .Take(limit)
            .ToList();
        _matchCache.Clear();
        _report = CoachingEngine.BuildReport(_matches);
        _metaText.Text = _matches.Count > 0
            ? $"{_report.MatchCount} matches · {_report.RoundsPlayed} rounds"
            : "No matches in shared DB yet";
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
                    new TextBlock { Text = "NO COACHING STATS YET", FontWeight = FontWeight.Bold, Foreground = TextPri },
                    new TextBlock { Text = $"Looking in {SteamEnvironment.GetAppDataDir(create: false)}. Scan demos in ClipSharp or use Mechanics / Live tabs.", Foreground = TextDim },
                }
            }));
            return col;
        }

        // KPI strip
        var kpis = new UniformGrid { Columns = 8, Margin = new Thickness(0, 0, 0, 2) };
        foreach (var (lbl, val) in new[]
        {
            ("SCORE", _report.LocalScore.ToString("0.00")),
            ("ADR", _report.Adr.ToString("0.0")),
            ("K/D", _report.Kd.ToString("0.00")),
            ("KAST", $"{_report.KastPct:0}%"),
            ("HS%", $"{_report.HsPct:0}%"),
            ("STRAFE", $"{_report.CounterStrafePct:0}%"),
            ("TTD", _report.AvgTtdMs.HasValue ? $"{_report.AvgTtdMs.Value:0}ms" : "—"),
            ("PRE-AIM", _report.AvgCrosshairErrDeg.HasValue ? $"{_report.AvgCrosshairErrDeg.Value:0.0}°" : "—"),
        })
        {
            kpis.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(10, 8),
                Child = new StackPanel
                {
                    Children =
                    {
                        new TextBlock { Text = lbl, FontSize = 10, Foreground = TextDim, FontWeight = FontWeight.Bold },
                        new TextBlock { Text = val, FontSize = 18, FontWeight = FontWeight.Bold, Foreground = TextPri, Classes = { "mono" } },
                    }
                }
            });
        }
        col.Children.Add(kpis);

        // 6 Pillars
        var pillars = new UniformGrid { Columns = 6 };
        foreach (var c in _report.Cards)
        {
            var topCol = c.Score >= 80 ? Emerald : c.Score < 40 ? Red : Amber;
            pillars.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = topCol,
                BorderThickness = new Thickness(0, 2, 0, 0),
                Margin = new Thickness(0, 0, 8, 0),
                Padding = new Thickness(10, 8),
                Child = new StackPanel
                {
                    Spacing = 2,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            Children =
                            {
                                new TextBlock { Text = c.Label.ToUpperInvariant(), FontSize = 10.5, Foreground = TextDim, FontWeight = FontWeight.Bold },
                                new TextBlock { Text = $"{c.Score}", FontSize = 16, FontWeight = FontWeight.Bold, Foreground = topCol, [Grid.ColumnProperty] = 1 },
                            }
                        },
                        new TextBlock { Text = c.Primary, FontSize = 12, Foreground = TextPri },
                        new TextBlock { Text = c.Detail, FontSize = 10.5, Foreground = TextDim, TextTrimming = TextTrimming.CharacterEllipsis },
                    }
                }
            });
        }
        col.Children.Add(pillars);

        // Form & Trends sparklines
        var trendGrid = new UniformGrid { Columns = 4 };
        var trendsAsc = _report.Trends.ToList();
        AddSpark(trendGrid, "ADR", _report.Adr.ToString("0.0"), trendsAsc.Select(t => t.Adr).ToList(), "#E0922F", false);
        AddSpark(trendGrid, "Counter-Strafe %", $"{_report.CounterStrafePct:0}%", trendsAsc.Select(t => t.CounterStrafePct).ToList(), "#34D399", false);
        AddSpark(trendGrid, "HS %", $"{_report.HsPct:0}%", trendsAsc.Select(t => t.HsPct).ToList(), "#4FD1C5", false);
        AddSpark(trendGrid, "Pre-aim (°)", _report.AvgCrosshairErrDeg.HasValue ? $"{_report.AvgCrosshairErrDeg:0.0}°" : "—", trendsAsc.Where(t => t.CrosshairErrDeg.HasValue).Select(t => t.CrosshairErrDeg!.Value).ToList(), "#F87171", true);
        col.Children.Add(trendGrid);

        // Latest Session Rollup
        var session = MatchRoleClassifier.BuildSessionRollups(_matches).FirstOrDefault();
        if (session != null)
        {
            col.Children.Add(new Border
            {
                Background = BgElevated,
                BorderBrush = Amber,
                BorderThickness = new Thickness(3, 0, 0, 0),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(12, 8),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children =
                    {
                        new StackPanel
                        {
                            Orientation = Orientation.Horizontal,
                            Spacing = 12,
                            Children =
                            {
                                new TextBlock { Text = "LATEST SESSION", FontSize = 10.5, FontWeight = FontWeight.Bold, Foreground = TextDim, VerticalAlignment = VerticalAlignment.Center },
                                new TextBlock { Text = $"{session.Wins}W–{session.Losses}L", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = session.Wins >= session.Losses ? Emerald : Red },
                                new TextBlock { Text = $"{session.AvgRating:0.00} Score · {session.AvgAdr:0} ADR · {session.TopRole}", Foreground = TextPri, FontSize = 12 },
                            }
                        },
                        new TextBlock { Text = $"Best: {session.BestMap}  |  Focus: {session.TopLeak}", Foreground = TextDim, FontSize = 11.5, [Grid.ColumnProperty] = 1, VerticalAlignment = VerticalAlignment.Center },
                    }
                }
            });
        }

        // Main 2-col: Recent Matches + Focus Drills
        var mainGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("1.25*,16,1*") };
        var matchList = new StackPanel { Spacing = 8 };
        matchList.Children.Add(new TextBlock { Text = "RECENT MATCHES (CLICK TO REVIEW)", Classes = { "title" } });
        foreach (var m in _matches.Take(8))
        {
            var (r, role) = GetMatchSummary(m);
            var roleBrush = RoleBrush(role.Tone);
            var card = new Border
            {
                Background = BgSurface,
                BorderBrush = m.WonMatch ? new SolidColorBrush(Color.FromArgb(120, 52, 211, 153)) : new SolidColorBrush(Color.FromArgb(120, 248, 113, 113)),
                BorderThickness = new Thickness(3, 1, 1, 1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(12, 9),
                Cursor = new global::Avalonia.Input.Cursor(global::Avalonia.Input.StandardCursorType.Hand),
                Child = new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                    Children =
                    {
                        new StackPanel
                        {
                            Spacing = 3,
                            Children =
                            {
                                new StackPanel
                                {
                                    Orientation = Orientation.Horizontal,
                                    Spacing = 8,
                                    Children =
                                    {
                                        new TextBlock { Text = m.WonMatch ? "WIN" : "LOSS", Foreground = m.WonMatch ? Emerald : Red, FontWeight = FontWeight.Bold, FontSize = 11 },
                                        new TextBlock { Text = PrettyMap(m.Map), FontWeight = FontWeight.Bold, Foreground = TextPri },
                                        RoleBadge(role.Label, roleBrush),
                                    }
                                },
                                new TextBlock { Text = $"{m.Kills}/{m.Deaths}/{m.Assists} K/D/A  ·  {r.LocalScore:0.00} Score  ·  {r.Adr:0} ADR  ·  {r.KastPct:0}% KAST", Foreground = TextDim, FontSize = 11.5 },
                            }
                        },
                        new TextBlock { Text = DateTimeOffset.FromUnixTimeSeconds(m.PlayedAtUtc).ToLocalTime().ToString("MMM d"), Foreground = TextDim, FontSize = 11, [Grid.ColumnProperty] = 1, VerticalAlignment = VerticalAlignment.Center },
                    }
                }
            };
            card.PointerPressed += (_, _) => OpenMatchDrawer(m);
            matchList.Children.Add(card);
        }
        mainGrid.Children.Add(matchList);

        var drills = new StackPanel { Spacing = 8 };
        drills.Children.Add(new TextBlock { Text = "FOCUS DRILLS", Classes = { "title" } });
        foreach (var ws in _report.WeakSpots.Take(5))
        {
            var sev = ws.Severity == "critical" ? Red : ws.Severity == "warn" ? Amber : Cyan;
            drills.Children.Add(new Border
            {
                Background = BgSurface,
                BorderBrush = sev,
                BorderThickness = new Thickness(3, 1, 1, 1),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(11, 9),
                Child = new StackPanel
                {
                    Spacing = 3,
                    Children =
                    {
                        new Grid
                        {
                            ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                            Children =
                            {
                                new TextBlock { Text = ws.Title, FontWeight = FontWeight.Bold, Foreground = TextPri, FontSize = 12.5 },
                                new TextBlock { Text = $"{ws.Metric} · {ws.Target}", Foreground = sev, FontSize = 11, [Grid.ColumnProperty] = 1 },
                            }
                        },
                        new TextBlock { Text = ws.Advice, Foreground = TextDim, FontSize = 11.5, TextWrapping = TextWrapping.Wrap },
                    }
                }
            });
        }
        Grid.SetColumn(drills, 2);
        mainGrid.Children.Add(drills);
        col.Children.Add(mainGrid);
        return col;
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
        var closeBtn = new Button { Content = "Close", Classes = { "pill" } };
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
                        new TextBlock { Text = $"{(m.WonMatch ? "WIN" : "LOSS")} {m.RoundsWon}–{Math.Max(0, m.RoundsPlayed - m.RoundsWon)}", Foreground = m.WonMatch ? Emerald : Red, FontWeight = FontWeight.Bold },
                        RoleBadge(role.Label, roleBrush),
                    }
                },
                closeBtn,
            }
        });
        Grid.SetColumn(closeBtn, 1);

        // Role hero card with tragic humor tagline
        body.Children.Add(new Border
        {
            Background = BgElevated,
            BorderBrush = roleBrush,
            BorderThickness = new Thickness(3, 1, 1, 1),
            CornerRadius = new CornerRadius(4),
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

        // KPIs + rolling delta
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
            sp.Children.Add(new TextBlock { Text = val, FontSize = 15, FontWeight = FontWeight.Bold, Foreground = TextPri });
            if (deltas.TryGetValue(key, out var d) && d.Delta != 0)
            {
                sp.Children.Add(new TextBlock
                {
                    Text = $"{(d.Delta > 0 ? "+" : "")}{d.Delta}{(d.Unit)}",
                    FontSize = 10,
                    Foreground = d.Better ? Emerald : Red,
                });
            }
            kpiGrid.Children.Add(new Border
            {
                Background = BgElevated,
                BorderBrush = BorderHair,
                BorderThickness = new Thickness(0, 0, 1, 1),
                Padding = new Thickness(10, 7),
                Child = sp,
            });
        }
        body.Children.Add(kpiGrid);

        // H1 vs H2 split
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
                            new TextBlock { Text = $"{half.H1Adr:0.0} ADR · {half.H1Kd:0.00} K/D", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri },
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
                            new TextBlock { Text = $"{half.H2Adr:0.0} ADR · {half.H2Kd:0.00} K/D", FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri },
                        }
                    },
                }
            }));
        }

        // Utility belt summary
        body.Children.Add(Card(new TextBlock
        {
            Text = $"Pre-Round Utility Belt: {belt.TotalUnused} unused nades ({belt.UnusedPerDeath:0.00}/death · ${belt.TotalValue:N0} lost · {belt.EarlyUnused} early)",
            Foreground = belt.UnusedPerDeath >= 1.2 ? Red : TextDim,
            FontSize = 12,
        }));

        // Leaks
        if (r.WeakSpots.Count > 0)
        {
            var lk = new StackPanel { Spacing = 6 };
            lk.Children.Add(new TextBlock { Text = "MATCH LEAKS", Classes = { "title" } });
            foreach (var w in r.WeakSpots.Take(4))
                lk.Children.Add(new TextBlock { Text = $"• {w.Title} ({w.Metric}) — {w.Advice}", Foreground = TextDim, TextWrapping = TextWrapping.Wrap, FontSize = 12 });
            body.Children.Add(lk);
        }

        _drawerBody.Child = new ScrollViewer { Content = body, Padding = new Thickness(18, 14) };
        _drawerOverlay.IsVisible = true;
    }

    private Control BuildMechanicsView()
    {
        var root = new StackPanel { Spacing = 12 };
        var modeBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var (id, lbl) in new[] { ("spray", "2D Spray"), ("entry", "Entry Scenarios"), ("duel", "Peek Duel") })
        {
            var mb = new Button { Content = lbl, Classes = { "pill" } };
            if (_mechMode == id) mb.Classes.Add("active");
            mb.Click += (_, _) => { _mechMode = id; RenderStage(); };
            modeBar.Children.Add(mb);
        }
        var audioBtn = new Button { Content = GunAudioSynth.Enabled ? "Sound: ON" : "Sound: OFF", Classes = { "pill" } };
        if (GunAudioSynth.Enabled) audioBtn.Classes.Add("active");
        audioBtn.Click += (_, _) =>
        {
            GunAudioSynth.Enabled = !GunAudioSynth.Enabled;
            audioBtn.Content = GunAudioSynth.Enabled ? "Sound: ON" : "Sound: OFF";
            audioBtn.Classes.Set("active", GunAudioSynth.Enabled);
        };
        modeBar.Children.Add(audioBtn);
        root.Children.Add(modeBar);

        if (_mechMode is "entry" or "duel")
        {
            var isDuel = _mechMode == "duel";
            var arena = new EntryArenaControl { Height = 380 };
            arena.SetScenario(_entryScenarioId, movingTarget: isDuel);
            var hud = new TextBlock { Text = "Click inside the arena and use W/A/S/D to slice cover. R to reset.", Foreground = TextDim, FontSize = 11.5 };
            arena.HudChanged += msg => hud.Text = msg;

            var scBar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            foreach (var sc in Source2Sim.Scenarios)
            {
                var sb = new Button { Content = sc.Name, Classes = { "pill" } };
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
            var resetBtn = new Button { Content = "Reset (R)", Classes = { "pill" } };
            resetBtn.Click += (_, _) => { arena.ResetRound(); arena.Focus(); };
            scBar.Children.Add(resetBtn);

            root.Children.Add(Card(new StackPanel
            {
                Spacing = 8,
                Children =
                {
                    new TextBlock { Text = isDuel ? "MOVING-TARGET PEEK DUEL (64 HZ SOURCE 2 SIM)" : "ENTRY SCENARIOS (LOS OCCLUSION + SOURCE 2 SIM)", Classes = { "title" } },
                    scBar,
                    new Border { BorderBrush = BorderHair, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Child = arena },
                    hud,
                }
            }));
        }
        else
        {
        var spray = new SprayPracticeControl { Height = 300 };
        var status = new TextBlock { Text = "AK-47 · 600 RPM · Measured CS2 · Hold left mouse & pull down", Foreground = TextDim, FontSize = 11.5 };
        spray.StatusChanged += msg => status.Text = msg;

        var wpnRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        foreach (var (key, spec) in SprayPracticeControl.Patterns)
        {
            var b = new Button { Content = spec.Official ? spec.Name : $"{spec.Name}*", Classes = { "pill" } };
            if (key == "ak47") b.Classes.Add("active");
            b.Click += (_, _) =>
            {
                spray.SetWeapon(key);
                foreach (var c in wpnRow.Children.OfType<Button>()) c.Classes.Remove("active");
                b.Classes.Add("active");
            };
            wpnRow.Children.Add(b);
        }

        root.Children.Add(Card(new StackPanel
        {
            Spacing = 8,
            Children =
            {
                new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("Auto,*,Auto"),
                    Children =
                    {
                        new TextBlock { Text = "2D SPRAY PRACTICE (SKIA)", Classes = { "title" }, VerticalAlignment = VerticalAlignment.Center },
                        new TextBlock { Text = "* community-sourced", FontSize = 10.5, Foreground = TextDim, [Grid.ColumnProperty] = 2, VerticalAlignment = VerticalAlignment.Center },
                    }
                },
                wpnRow,
                new Border { BorderBrush = BorderHair, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(3), Child = spray },
                status,
            }
        }));
        }

        // Bottom 2-col: Weapon Breakdown + Rank Benchmarks
        var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("1.2*,16,1*") };
        var wStack = new StackPanel { Spacing = 4 };
        wStack.Children.Add(new TextBlock { Text = "WEAPON BREAKDOWN", Classes = { "title" }, Margin = new Thickness(0, 0, 0, 6) });
        foreach (var w in _report.Weapons.Take(12))
        {
            wStack.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("140,60,60,60,60,60"),
                Margin = new Thickness(0, 2),
                Children =
                {
                    new TextBlock { Text = w.Weapon, Foreground = TextPri, FontWeight = FontWeight.SemiBold },
                    new TextBlock { Text = $"{w.Kills}K", Foreground = Amber, [Grid.ColumnProperty] = 1 },
                    new TextBlock { Text = $"{w.AccuracyPct:0.0}%", Foreground = TextDim, [Grid.ColumnProperty] = 2 },
                    new TextBlock { Text = $"{w.HsPct:0}% HS", Foreground = Cyan, [Grid.ColumnProperty] = 3 },
                    new TextBlock { Text = $"{w.SprayAccPct:0}% spr", Foreground = TextDim, [Grid.ColumnProperty] = 4 },
                    new TextBlock { Text = $"{w.CounterStrafePct:0}% str", Foreground = Emerald, [Grid.ColumnProperty] = 5 },
                }
            });
        }
        bottom.Children.Add(Card(wStack));

        var bStack = new StackPanel { Spacing = 6 };
        bStack.Children.Add(new TextBlock { Text = $"RANK BENCHMARKS ({TierLabels[_benchTier]})", Classes = { "title" } });
        foreach (var (lbl, val, target, higher) in new (string, double?, double, bool)[]
        {
            ("ADR", _report.Adr, 84, true),
            ("KAST %", _report.KastPct, 73, true),
            ("HS %", _report.RifleHsPct ?? _report.HsPct, 51, true),
            ("Strafe %", _report.CounterStrafePct, 80, true),
            ("Spray %", _report.SprayAccPct, 28, true),
            ("TTD (ms)", _report.AvgTtdMs, 460, false),
            ("Pre-aim (°)", _report.AvgCrosshairErrDeg, 7.0, false),
        })
        {
            var ok = val.HasValue && (higher ? val.Value >= target : val.Value <= target);
            bStack.Children.Add(new Grid
            {
                ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"),
                Children =
                {
                    new TextBlock { Text = lbl, Foreground = TextPri },
                    new TextBlock { Text = val.HasValue ? $"{val.Value:0.0}" : "—", Foreground = TextPri, Margin = new Thickness(0, 0, 10, 0), [Grid.ColumnProperty] = 1 },
                    new TextBlock { Text = ok ? $"▲ {target}" : $"▼ {target}", Foreground = ok ? Emerald : Red, [Grid.ColumnProperty] = 2 },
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

        var body = new StackPanel { Spacing = 8 };
        if (_tacticsSub == "utility")
        {
            var audit = MatchRoleClassifier.BuildUtilityBeltAudit(_matches);
            body.Children.Add(new TextBlock { Text = $"PRE-ROUND UTILITY BELT AUDIT — {audit.TotalUnused} unused nades · ${audit.TotalValue:N0} lost · {audit.UnusedPerDeath:0.00}/death", FontWeight = FontWeight.Bold, Foreground = Amber });
            foreach (var row in audit.ByMap)
            {
                body.Children.Add(new Grid
                {
                    ColumnDefinitions = new ColumnDefinitions("140,70,90,90,90"),
                    Children =
                    {
                        new TextBlock { Text = row.MapDisplay, Foreground = TextPri, FontWeight = FontWeight.SemiBold },
                        new TextBlock { Text = $"{row.Matches}M", Foreground = TextDim, [Grid.ColumnProperty] = 1 },
                        new TextBlock { Text = $"{row.UnusedPerDeath:0.00}/D", Foreground = row.UnusedPerDeath >= 1.2 ? Red : Emerald, [Grid.ColumnProperty] = 2 },
                        new TextBlock { Text = $"${row.ValuePerDeath:0}/D", Foreground = TextDim, [Grid.ColumnProperty] = 3 },
                        new TextBlock { Text = $"{row.UnusedCount} total", Foreground = TextDim, [Grid.ColumnProperty] = 4 },
                    }
                });
            }
            body.Children.Add(new TextBlock { Text = audit.Tip, Foreground = TextDim, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap });
        }
        else if (_tacticsSub == "sides")
        {
            foreach (var s in new[] { _report.SideCt, _report.SideT }.Where(x => x != null))
                body.Children.Add(new TextBlock { Text = $"{s!.Side}: {s.Rounds}R · {s.WinPct:0}% WR · {s.Kills}/{s.Deaths} ({s.Kd:0.00} K/D) · {s.Adr:0.0} ADR · {s.KastPct:0}% KAST", Foreground = TextPri });
            foreach (var e in _report.Econ ?? [])
                body.Children.Add(new TextBlock { Text = $"{e.Band}: {e.Kills}K / {e.Deaths}D ({e.Kd:0.00} K/D) · {e.Damage} dmg", Foreground = TextDim });
        }
        else if (_tacticsSub == "trades")
        {
            var td = _report.TradeDetail;
            if (td != null)
                body.Children.Add(new TextBlock { Text = $"Trade kills: {td.TradeKills} · Tradeable deaths traded: {td.DeathsTraded}/{td.TotalDeaths} ({td.DeathTradedPct:0}%)", Foreground = TextPri });
            foreach (var ct in _report.ClutchTiers ?? [])
                body.Children.Add(new TextBlock { Text = $"{ct.Tier}: {ct.Wins}/{ct.Attempts} ({ct.WinPct:0}% WR) · {ct.Saves} saves", Foreground = TextDim });
        }
        else
        {
            var d = _report.Discipline;
            if (d != null)
            {
                body.Children.Add(new TextBlock { Text = $"Discipline Score: {d.Score}/100", FontWeight = FontWeight.Bold, Foreground = d.Score >= 75 ? Emerald : Amber });
                body.Children.Add(new TextBlock { Text = $"Greedy re-peeks: {d.GreedyRepeeks} · Bad reloads: {d.BadReloadDeaths} · Caught util/knife/C4: {d.CaughtUtilDeaths}/{d.CaughtKnifeDeaths}/{d.CaughtC4Deaths}", Foreground = TextPri });
                body.Children.Add(new TextBlock { Text = $"Half 1 ADR: {d.H1Adr:0.0} ({d.H1Kd:0.00} K/D)  →  Half 2 ADR: {d.H2Adr:0.0} ({d.H2Kd:0.00} K/D)", Foreground = Cyan });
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

        var split = new Grid { ColumnDefinitions = new ColumnDefinitions("220,12,*,12,300"), MinHeight = 560 };
        var rail = new StackPanel { Spacing = 5 };
        rail.Children.Add(new TextBlock { Text = "PLAYED MAPS", Classes = { "title" }, Margin = new Thickness(0, 0, 0, 4) });
        foreach (var map in maps)
        {
            var b = new Button { Content = PrettyMap(map), HorizontalAlignment = HorizontalAlignment.Stretch, Classes = { "pill" } };
            if (string.Equals(map, _selectedMap, StringComparison.OrdinalIgnoreCase)) b.Classes.Add("active");
            b.Click += (_, _) => { _selectedMap = map; _heatLevel = "all"; RenderStage(); };
            rail.Children.Add(b);
        }
        split.Children.Add(Card(rail));

        var radar = new RadarMapControl { MinHeight = 540 };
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
        center.Children.Add(new Border { BorderBrush = BorderHair, BorderThickness = new Thickness(1), Child = radar });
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

    private static void AddSpark(UniformGrid grid, string label, string val, List<double> series, string hex, bool invert)
    {
        var spark = new SparklineControl { Height = 36 };
        spark.SetSeries(series, hex, invert);
        grid.Children.Add(new Border
        {
            Background = BgSurface,
            BorderBrush = BorderHair,
            BorderThickness = new Thickness(0, 0, 1, 1),
            Padding = new Thickness(12, 8),
            Child = new StackPanel
            {
                Spacing = 4,
                Children =
                {
                    new Grid
                    {
                        ColumnDefinitions = new ColumnDefinitions("*,Auto"),
                        Children =
                        {
                            new TextBlock { Text = label, FontSize = 10.5, Foreground = TextDim },
                            new TextBlock { Text = val, FontSize = 13, FontWeight = FontWeight.Bold, Foreground = TextPri, [Grid.ColumnProperty] = 1 },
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
        CornerRadius = new CornerRadius(4),
        Padding = new Thickness(12),
        Child = child,
    };

    private static Border RoleBadge(string text, IBrush color) => new()
    {
        BorderBrush = color,
        BorderThickness = new Thickness(1),
        CornerRadius = new CornerRadius(3),
        Padding = new Thickness(6, 1),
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
