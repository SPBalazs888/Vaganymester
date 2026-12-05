using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Vaganymester.Models;
using Vaganymester.Simulation;

namespace Vaganymester;

public partial class MainWindow : Window
{
    public DispatchEngine Engine { get; } = new();
    public ObservableCollection<string> NeighborMessages { get; } = new();
    private readonly DispatcherTimer _timer;
    private readonly Dictionary<Train, TrainDetailsWindow> _detailsWindows = new();
    private DateTime _previousTick = DateTime.UtcNow;
    private bool _isFullScreen;
    private bool _wasHardcoreMode;
    private double _arcadeTimeFactor = 1;
    private readonly List<Action> _themeRestorers = new();
    private bool _hardcoreThemeApplied;
    private bool _modeWasSelectedBeforeWindowCreation;
    private Rect _previousWindowBounds;
    private NeighborCommunicationWindow? _neighborWindow;
    private HardcoreToolsWindow? _toolsWindow;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = Engine;
        Engine.PropertyChanged += Engine_PropertyChanged;
        _previousWindowBounds = new Rect(Left, Top, Width, Height);
        NeighborMessages.Add("Állomásközi üzenetek: a szomszédos állomások elérhetők.");
        AddNeighborCommunicationButton();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (_, _) =>
        {
            DateTime now = DateTime.UtcNow;
            double dt = Math.Clamp((now - _previousTick).TotalSeconds, 0, 0.10);
            _previousTick = now;
            AdvanceSimulation(() => Engine.Tick(dt));
        };
        Engine.Trains.CollectionChanged += (_, e) =>
        {
            if (e.OldItems is null) return;
            foreach (Train oldTrain in e.OldItems)
                if (_detailsWindows.TryGetValue(oldTrain, out var window)) window.Close();
        };
    }

    public MainWindow(bool isHardcore) : this()
    {
        Engine.SafetyEnabled = !isHardcore;
        ApplyModePresentation(isHardcore);
        _modeWasSelectedBeforeWindowCreation = true;
    }

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!_modeWasSelectedBeforeWindowCreation && !SelectGameMode())
        {
            Close();
            return;
        }
        _timer.Start();
    }

    private bool SelectGameMode()
    {
        var selector = new GameModeDialog(isHardcore: !Engine.SafetyEnabled)
        {
            Owner = this
        };
        if (selector.ShowDialog() != true) return false;
        Engine.SafetyEnabled = !selector.IsHardcore;
        ApplyModePresentation(selector.IsHardcore);
        return true;
    }

    private void ApplyModePresentation(bool hardcore)
    {
        RestoreHardcoreTheme();
        if (hardcore)
        {
            if (!_wasHardcoreMode) _arcadeTimeFactor = Engine.TimeFactor;
            Engine.TimeFactor = 1;
        }
        else if (_wasHardcoreMode)
        {
            Engine.TimeFactor = _arcadeTimeFactor;
        }
        _wasHardcoreMode = hardcore;
        HardcoreHeader.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HardcoreClock.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HeaderBrand.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HeaderGrid.Margin = hardcore ? new Thickness(0) : new Thickness(0, 0, 0, 12);
        StepButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        SpeedLabel.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        SpeedSlider.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TimeFactorReadout.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        RunPauseButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ClockPrefix.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ClockReadout.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ClockReadout.FontSize = hardcore ? 15 : 23;
        ClockReadout.Margin = hardcore ? new Thickness(0, 0, 12, 0) : new Thickness(0, 0, 18, 0);
        ResetButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ResetButton.Content = hardcore ? "Szolgálat lezárása" : "↻  Újraindítás";
        ArrivedStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        CollisionStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ModeStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        SummaryGrid.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(ActiveStatusCard, hardcore ? 4 : 1);

        ExtraordinaryRequestBar.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TrainDetailsButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ForcePassButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HelpTab.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TrainCommandHint.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ArcadeSignalGreenButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ReleaseRouteButton.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        RouteSummaryText.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HardcoreRouteLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeTrackRails.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreTrackRails.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HardcoreTurnoutConnectionsLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HardcoreSignalGaps.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeSignalsLayer.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreSignalsLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeLegend.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreLegend.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeTurnoutPaths.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ArcadeWestTurnoutNode.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ArcadeEastTurnoutNode.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        LineExitsLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        HardcoreLineBlocksLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeTurnoutsLayer.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreTurnoutsLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeWestSectionLabel.Visibility = Visibility.Collapsed;
        ArcadeEastSectionLabel.Visibility = Visibility.Collapsed;
        ArcadeTrack1SectionLabel.Visibility = Visibility.Collapsed;
        ArcadeTrack2SectionLabel.Visibility = Visibility.Collapsed;
        ArcadeTrack1Heading.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreTrack1Heading.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ArcadeTrack2Heading.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreTrack2Heading.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        ApplyHardcoreMapPalette(hardcore);
        foreach (Turnout turnout in Engine.Turnouts) turnout.IsHardcoreDisplay = hardcore;
        ArcadeTrainsLayer.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HardcoreTrainsLayer.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        TurnoutActionButton.Content = hardcore ? "ÁLLÍTÁS" : "⇄  Váltó átállítása";
        MapTitle.Text = hardcore ? "ÉLŐ VÁGÁNYRAJZ / KÖRZETI ÁLLAPOT" : "ÉLŐ VÁGÁNYRAJZ";
        LockDescription.Text = hardcore
            ? "Kézi üzem: a szolgálattevő felel a vágányút szabadságának ellenőrzéséért és a jelző kezeléséért."
            : "Biztonságos üzemben a foglalt vágányút nem nyitható meg, a lezárt váltó nem állítható át.";
        MapHint.Text = hardcore
            ? Engine.RouteInteractionHint
            : "Kattints egy vonatra az utastér megnyitásához!";

        if (hardcore)
            foreach (var window in _detailsWindows.Values.ToList()) window.Close();

        HardcoreToolsButton.Visibility = hardcore ? Visibility.Visible : Visibility.Collapsed;
        MainLayout.Margin = hardcore ? new Thickness(0) : new Thickness(16);
        MainLayout.RowDefinitions[0].Height = hardcore ? GridLength.Auto : new GridLength(70);
        MainLayout.RowDefinitions[1].Height = hardcore ? new GridLength(1, GridUnitType.Star) : new GridLength(78);
        MainLayout.RowDefinitions[2].Height = hardcore ? new GridLength(0) : new GridLength(1, GridUnitType.Star);
        MainLayout.RowDefinitions[3].Height = hardcore ? new GridLength(0) : new GridLength(236);
        Grid.SetRow(MainArea, hardcore ? 1 : 2);
        MainArea.Margin = hardcore ? new Thickness(0) : new Thickness(0, 0, 0, 12);
        MainArea.ColumnDefinitions[1].Width = hardcore ? new GridLength(0) : new GridLength(398);
        OperationsPanel.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TimetableLogPanel.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(TrackPanel, hardcore ? 2 : 1);
        TrackPanel.Margin = hardcore ? new Thickness(0) : new Thickness(0, 0, 12, 0);
        TrackPanel.Padding = hardcore ? new Thickness(0) : new Thickness(12);
        MapHeading.Visibility = Visibility.Visible;
        TrackPanelGridRows(hardcore);
        SystemMessageBar.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        MapHint.Visibility = Visibility.Visible;
        UpdateRouteCommandArea();
        WaitingSummaryText.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        WindowStyle = hardcore ? WindowStyle.None : WindowStyle.SingleBorderWindow;
        ResizeMode = hardcore ? ResizeMode.NoResize : ResizeMode.CanResize;
        if (hardcore)
        {
            WindowState = WindowState.Maximized;
            Title = "VÁGÁNYMESTER | Kőröspatak állomás – biztosítóberendezés";
        }
        else
        {
            _toolsWindow?.Close();
            WindowState = WindowState.Normal;
            Width = 1580;
            Height = 950;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Title = "VÁGÁNYMESTER | Forgalmi szolgálattevő szimulátor";
        }

        if (!hardcore) return;

        Title = "VÁGÁNYMESTER | Kőröspatak állomás – biztosítóberendezés";
        ThemeWindow();
        foreach (var element in Descendants(MainLayout))
        {
            if (element is Border border && border.CornerRadius.TopLeft >= 6)
            {
                var radius = border.CornerRadius;
                var background = border.Background;
                var borderBrush = border.BorderBrush;
                _themeRestorers.Add(() =>
                {
                    border.CornerRadius = radius;
                    border.Background = background;
                    border.BorderBrush = borderBrush;
                });
                border.CornerRadius = new CornerRadius(1);
                border.BorderBrush = new SolidColorBrush(Color.FromRgb(74, 80, 81));
                border.Background = new SolidColorBrush(Color.FromRgb(8, 10, 11));
            }
            else if (element is Canvas canvas && canvas.Background is SolidColorBrush)
            {
                var background = canvas.Background;
                _themeRestorers.Add(() => canvas.Background = background);
                canvas.Background = new SolidColorBrush(Color.FromRgb(0, 0, 0));
            }
            else if (element is Button button && button.Background is SolidColorBrush fill && fill.Color.A > 0)
            {
                var background = button.Background;
                var borderBrush = button.BorderBrush;
                var fontFamily = button.FontFamily;
                _themeRestorers.Add(() =>
                {
                    button.Background = background;
                    button.BorderBrush = borderBrush;
                    button.FontFamily = fontFamily;
                });
                button.Background = new SolidColorBrush(Color.FromRgb(48, 54, 55));
                button.BorderBrush = new SolidColorBrush(Color.FromRgb(104, 111, 112));
                button.FontFamily = new FontFamily("Consolas");
            }
            else if (element is TabControl tabs)
            {
                var background = tabs.Background;
                var borderBrush = tabs.BorderBrush;
                _themeRestorers.Add(() =>
                {
                    tabs.Background = background;
                    tabs.BorderBrush = borderBrush;
                });
                tabs.Background = new SolidColorBrush(Color.FromRgb(25, 29, 30));
                tabs.BorderBrush = new SolidColorBrush(Color.FromRgb(74, 80, 81));
            }
        }
        CornerRadius previousTrackRadius = TrackPanel.CornerRadius;
        Thickness previousTrackBorder = TrackPanel.BorderThickness;
        Brush? previousTrackBackground = TrackPanel.Background;
        Brush? previousTrackBorderBrush = TrackPanel.BorderBrush;
        _themeRestorers.Add(() =>
        {
            TrackPanel.CornerRadius = previousTrackRadius;
            TrackPanel.BorderThickness = previousTrackBorder;
            TrackPanel.Background = previousTrackBackground;
            TrackPanel.BorderBrush = previousTrackBorderBrush;
        });
        TrackPanel.CornerRadius = new CornerRadius(0);
        TrackPanel.BorderThickness = new Thickness(0);
        TrackPanel.Background = Brushes.Black;
        TrackPanel.BorderBrush = Brushes.Black;
        _hardcoreThemeApplied = true;
    }

    private void TrackPanelGridRows(bool hardcore)
    {
        var rows = ((Grid)TrackPanel.Child).RowDefinitions;
        rows[0].Height = GridLength.Auto;
        rows[1].Height = new GridLength(1, GridUnitType.Star);
        rows[2].Height = hardcore ? new GridLength(0) : GridLength.Auto;
        rows[3].Height = hardcore ? new GridLength(0) : GridLength.Auto;
    }

    private void ApplyHardcoreMapPalette(bool hardcore)
    {
        TrackMapCanvas.Background = PaletteBrush(hardcore ? "#000000" : "#0D1922");
        MapGuideLineTop.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        MapGuideLineBottom.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;

        WestLineHeading.Foreground = PaletteBrush(hardcore ? "#858585" : "#7999AB");
        EastLineHeading.Foreground = PaletteBrush(hardcore ? "#858585" : "#7999AB");
        StationHeading.Foreground = PaletteBrush(hardcore ? "#8A8A8A" : "#C9E1EF");
        WestRouteName.Foreground = PaletteBrush(hardcore ? "#777777" : "#7894A5");
        EastRouteName.Foreground = PaletteBrush(hardcore ? "#777777" : "#7894A5");
        Platform1.Fill = PaletteBrush(hardcore ? "#3D3D3D" : "#415667");
        Platform2.Fill = PaletteBrush(hardcore ? "#3D3D3D" : "#415667");
        Platform1Label.Foreground = PaletteBrush(hardcore ? "#858585" : "#AEC7D8");
        Platform2Label.Foreground = PaletteBrush(hardcore ? "#858585" : "#AEC7D8");
        MapHint.Foreground = PaletteBrush(hardcore ? "#888888" : "#85A3B6");
    }

    private static Brush PaletteBrush(string color) =>
        (Brush)new BrushConverter().ConvertFromString(color)!;

    private void ThemeWindow()
    {
        var oldBackground = Background;
        var oldForeground = Foreground;
        _themeRestorers.Add(() =>
        {
            Background = oldBackground;
            Foreground = oldForeground;
            Title = "VÁGÁNYMESTER | Forgalmi szolgálattevő szimulátor";
        });
        Background = new SolidColorBrush(Color.FromRgb(0, 0, 0));
        Foreground = new SolidColorBrush(Color.FromRgb(221, 225, 224));
    }

    private void RestoreHardcoreTheme()
    {
        if (!_hardcoreThemeApplied) return;
        foreach (Action restore in _themeRestorers.AsEnumerable().Reverse()) restore();
        _themeRestorers.Clear();
        _hardcoreThemeApplied = false;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject parent)
    {
        foreach (object child in LogicalTreeHelper.GetChildren(parent))
        {
            if (child is not DependencyObject dependency) continue;
            yield return dependency;
            foreach (var descendant in Descendants(dependency)) yield return descendant;
        }
    }

    private void AddNeighborCommunicationButton()
    {
        if (Content is not Grid root) return;
        var header = root.Children.OfType<Grid>().FirstOrDefault(grid => Grid.GetRow(grid) == 0);
        var controls = header?.Children.OfType<StackPanel>()
            .FirstOrDefault(panel => Grid.GetColumn(panel) == 1);
        if (controls == null) return;

        var button = new Button
        {
            Content = "ÁLLOMÁSKÖZI TELEFON",
            Margin = new Thickness(0, 0, 8, 0),
            Padding = new Thickness(10, 5, 10, 5),
            ToolTip = "Üzenetek megtekintése és küldése a szomszédos állomásoknak"
        };
        button.Click += (_, _) => ShowNeighborCommunication();
        controls.Children.Insert(0, button);
    }

    private void ShowNeighborCommunication()
    {
        if (_neighborWindow is { IsVisible: true })
        {
            _neighborWindow.Activate();
            return;
        }

        _neighborWindow = new NeighborCommunicationWindow(NeighborMessages, AddNeighborMessage)
        {
            Owner = this
        };
        _neighborWindow.Closed += (_, _) => _neighborWindow = null;
        _neighborWindow.Show();
    }

    private void Tools_Click(object sender, RoutedEventArgs e)
    {
        if (_toolsWindow is { IsVisible: true })
        {
            _toolsWindow.Activate();
            return;
        }

        _toolsWindow = new HardcoreToolsWindow(Engine) { Owner = this };
        _toolsWindow.Closed += (_, _) => _toolsWindow = null;
        _toolsWindow.Show();
    }

    private void AddNeighborMessage(string message)
    {
        if (string.IsNullOrWhiteSpace(message)) return;
        NeighborMessages.Insert(0, $"{Engine.ClockText} — {message.Trim()}");
        while (NeighborMessages.Count > 100)
            NeighborMessages.RemoveAt(NeighborMessages.Count - 1);
    }

    private void AdvanceSimulation(Action advance)
    {
        var previousPositions = Engine.Trains.ToDictionary(train => train, train => train.X);
        advance();
        NotifyDepartures(previousPositions);
    }

    private void NotifyDepartures(IReadOnlyDictionary<Train, double> previousPositions)
    {
        foreach (var (train, oldX) in previousPositions)
        {
            if (!Engine.Trains.Contains(train) || train.Track < 0) continue;

            double exitSignalPosition = train.Direction > 0 ? 745 : 430;
            bool hasPassedExit = train.Direction > 0
                ? oldX < exitSignalPosition && train.X >= exitSignalPosition
                : oldX > exitSignalPosition && train.X <= exitSignalPosition;
            if (!hasPassedExit) continue;

            string direction = train.Direction > 0 ? "kelet" : "nyugat";
            AddNeighborMessage($"A(z) {train.Number} számú vonat elindult {direction} felé, a(z) {train.Track + 1}. vágányról.");
        }
    }

    private void ToggleFullScreen()
    {
        if (_isFullScreen)
        {
            WindowStyle = WindowStyle.SingleBorderWindow;
            ResizeMode = ResizeMode.CanResize;
            WindowState = WindowState.Normal;
            Left = _previousWindowBounds.Left;
            Top = _previousWindowBounds.Top;
            Width = _previousWindowBounds.Width;
            Height = _previousWindowBounds.Height;
            _isFullScreen = false;
            return;
        }

        _previousWindowBounds = new Rect(Left, Top, Width, Height);

        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        WindowState = WindowState.Maximized;
        _isFullScreen = true;
    }

    private void PlayPause_Click(object sender, RoutedEventArgs e) => Engine.IsRunning = !Engine.IsRunning;
    private void Reset_Click(object sender, RoutedEventArgs e)
    {
        if (SelectGameMode()) ResetSimulation();
    }

    private void ResetSimulation()
    {
        foreach (var window in _detailsWindows.Values.ToList()) window.Close();
        Engine.Reset();
    }

    private void HardcoreMode_Checked(object sender, RoutedEventArgs e)
    {
        Engine.SafetyEnabled = false;
    }

    private void Step_Click(object sender, RoutedEventArgs e)
    {
        if (!Engine.SafetyEnabled) return;
        Engine.IsRunning = false;
        AdvanceSimulation(Engine.Step);
    }

    private void TrackMapCanvas_PreviewMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (Engine.SafetyEnabled || IsInsideButton(e.OriginalSource as DependencyObject)) return;
        ClearHardcoreMapSelection();
    }

    private static bool IsInsideButton(DependencyObject? source)
    {
        while (source != null)
        {
            if (source is Button) return true;
            source = source is Visual
                ? VisualTreeHelper.GetParent(source)
                : source is FrameworkContentElement content ? content.Parent : null;
        }
        return false;
    }

    private void ClearHardcoreMapSelection()
    {
        if (Engine.SafetyEnabled) return;

        if (Engine.RouteStartSignal != null || Engine.SelectedRouteDestinationCode != null || Engine.IsRouteCommandArmed)
            Engine.CancelSelectedRouteCommand();

        Engine.SelectedSignal = null;
        Engine.SelectedTurnout = null;
        foreach (Signal signal in Engine.Signals) signal.IsSelectedOnMap = false;
        foreach (Turnout turnout in Engine.Turnouts) turnout.IsSelectedOnMap = false;
    }

    private void Signal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Signal signal }) return;
        if (Engine.SafetyEnabled) Engine.SelectedSignal = signal;
        else
        {
            Engine.SelectedTurnout = null;
            Engine.SelectSignalOnMap(signal);
        }
        signal.IsSelectedOnMap = true;
    }

    private void SignalGreen_Click(object sender, RoutedEventArgs e) => Engine.SetSignal(Engine.SelectedSignal, true);

    private void LineExit_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LineExit lineExit }) Engine.SelectLineExitOnMap(lineExit);
    }

    private void LineBlock_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: LineBlock block }) Engine.SelectLineBlockOnMap(block);
        UpdateRouteCommandArea();
    }

    private void ApproveBlockRequest_Click(object sender, RoutedEventArgs e)
    {
        Engine.ApproveSelectedBlockRequest();
        UpdateRouteCommandArea();
    }

    private static ContextMenu CreateObjectMenu(Button button, string code, string description)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = button,
            Placement = PlacementMode.Bottom,
            Background = Brushes.Black,
            Foreground = new SolidColorBrush(Color.FromRgb(225, 228, 228)),
            BorderBrush = new SolidColorBrush(Color.FromRgb(82, 91, 93))
        };
        var header = CreateMenuItem($"{code}  /  {description}", enabled: false);
        header.Foreground = new SolidColorBrush(Color.FromRgb(255, 212, 94));
        menu.Items.Add(header);
        return menu;
    }

    private static MenuItem CreateMenuItem(string text, bool enabled = true) => new()
    {
        Header = text,
        IsEnabled = enabled,
        Background = Brushes.Black,
        Foreground = new SolidColorBrush(Color.FromRgb(225, 228, 228)),
        Padding = new Thickness(12, 6, 28, 6)
    };

    private void ConfirmStopSignal(Signal signal)
    {
        if (!signal.IsGreen) return;
        var answer = MessageBox.Show(this,
            $"Visszaállítod a(z) {signal.Code} főjelzőt Megállj! állásba? A vágányút ettől még lezárva marad.",
            "Jelző Megállj! – megerősítés", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (answer == MessageBoxResult.Yes) Engine.SetSignal(signal, false);
    }

    private void PrepareRouteCommand_Click(object sender, RoutedEventArgs e)
    {
        Engine.PrepareTrainRouteCommand();
        UpdateRouteCommandArea();
    }

    private void SendRouteCommand_Click(object sender, RoutedEventArgs e)
    {
        Engine.SendTrainRouteCommand();
        UpdateRouteCommandArea();
    }

    private void WithdrawRouteCommand_Click(object sender, RoutedEventArgs e)
    {
        Engine.WithdrawSelectedRouteCommand();
        UpdateRouteCommandArea();
    }

    private void CancelRouteCommand_Click(object sender, RoutedEventArgs e)
    {
        Engine.CancelSelectedRouteCommand();
        UpdateRouteCommandArea();
    }

    private void Engine_PropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(DispatchEngine.HasSelectedRoute) or
            nameof(DispatchEngine.IsRouteCommandArmed) or
            nameof(DispatchEngine.IsSelectedRouteWithdrawal) or
            nameof(DispatchEngine.CanApproveSelectedBlockRequest) or
            nameof(DispatchEngine.HasPendingIncomingBlockRequest) or
            nameof(DispatchEngine.RouteStartSignal) or
            nameof(DispatchEngine.SelectedRouteDestinationCode) or
            nameof(DispatchEngine.PendingRouteStatusText))
            UpdateRouteCommandArea();
    }

    private void UpdateRouteCommandArea()
    {
        bool hardcore = !Engine.SafetyEnabled;
        bool hasPair = hardcore && Engine.HasSelectedRoute;
        bool approvingBlockRequest = hardcore && Engine.CanApproveSelectedBlockRequest;
        RouteCommandPanel.Visibility = hasPair && !approvingBlockRequest ? Visibility.Visible : Visibility.Collapsed;
        BlockCommandPanel.Visibility = approvingBlockRequest ? Visibility.Visible : Visibility.Collapsed;
        MapHint.Visibility = hasPair || approvingBlockRequest ? Visibility.Collapsed : Visibility.Visible;
        MapHint.Text = !hardcore
            ? "Kattints egy vonatra az utastér megnyitásához!"
            : Engine.HasPendingIncomingBlockRequest
                ? "Kattints a villogó blokknyílra a befelé iránykérés jóváhagyásához."
                : Engine.RouteInteractionHint;
        PendingRouteStatusDisplay.Visibility = hardcore && !string.IsNullOrWhiteSpace(Engine.PendingRouteStatusText)
            ? Visibility.Visible
            : Visibility.Collapsed;
        bool withdrawing = hardcore && Engine.IsSelectedRouteWithdrawal;
        WithdrawRouteCommandButton.Visibility = withdrawing ? Visibility.Visible : Visibility.Collapsed;
        PrepareRouteCommandButton.Visibility = !withdrawing && !Engine.IsRouteCommandArmed ? Visibility.Visible : Visibility.Collapsed;
        SendRouteCommandButton.Visibility = !withdrawing && Engine.IsRouteCommandArmed ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SignalRed_Click(object sender, RoutedEventArgs e)
    {
        if (Engine.SelectedSignal is not Signal signal) return;
        if (Engine.SafetyEnabled) Engine.SetSignal(signal, false);
        else ConfirmStopSignal(signal);
    }
    private void ReleaseRoute_Click(object sender, RoutedEventArgs e) => Engine.ReleaseRoute(Engine.SelectedSignal);

    private void Turnout_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: Turnout turnout } button) return;
        if (!Engine.SafetyEnabled) ClearHardcoreMapSelection();
        Engine.SelectedTurnout = turnout;
        turnout.IsSelectedOnMap = true;
        if (Engine.SafetyEnabled)
        {
            Engine.ToggleTurnout(turnout);
            return;
        }
        var menu = CreateObjectMenu(button, turnout.Code, turnout.Description);
        menu.Items.Add(CreateMenuItem($"Állás: {turnout.StateText}", enabled: false));
        menu.Items.Add(CreateMenuItem($"Visszajelzés: {turnout.HardcoreLockText}", enabled: false));
        var set = CreateMenuItem("Állítás", enabled: !turnout.IsLocked && !turnout.IsMoving);
        set.Click += (_, _) => Engine.ToggleTurnout(turnout);
        menu.Items.Add(set);
        menu.IsOpen = true;
    }
    private void ToggleTurnout_Click(object sender, RoutedEventArgs e) => Engine.ToggleTurnout(Engine.SelectedTurnout);

    private void Train_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Train train })
        {
            if (!Engine.SafetyEnabled) ClearHardcoreMapSelection();
            Engine.SelectedTrain = train;
            if (Engine.SafetyEnabled) ShowTrainDetails(train);
        }
    }
    private void TrainDetails_Click(object sender, RoutedEventArgs e)
    {
        if (Engine.SafetyEnabled && Engine.SelectedTrain is Train train) ShowTrainDetails(train);
    }

    private void TrainList_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (Engine.SafetyEnabled && Engine.SelectedTrain is Train train) ShowTrainDetails(train);
    }

    private void ShowTrainDetails(Train train)
    {
        if (_detailsWindows.TryGetValue(train, out var existing))
        {
            existing.Activate();
            return;
        }
        var window = new TrainDetailsWindow(train) { Owner = this };
        _detailsWindows.Add(train, window);
        window.Closed += (_, _) => _detailsWindows.Remove(train);
        window.Show();
    }

    private void ResumeTrain_Click(object sender, RoutedEventArgs e) => Engine.ResumeSelected();
    private void StopTrain_Click(object sender, RoutedEventArgs e) => Engine.StopSelected();
    private void EmergencyTrain_Click(object sender, RoutedEventArgs e) => Engine.EmergencySelected();
    private void ForcePass_Click(object sender, RoutedEventArgs e) => Engine.PassRedSelected();

    private void AddTrain_Click(object sender, RoutedEventArgs e)
    {
        if (!Engine.SafetyEnabled) return;
        int direction = DirectionPicker.SelectedIndex == 1 ? -1 : +1;
        TrainType type = TrainTypePicker.SelectedIndex switch
        {
            1 => TrainType.InterCity,
            2 => TrainType.Teher,
            _ => TrainType.Szemely
        };
        Engine.AddManualTrain(direction, type);
    }

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Space:
                Engine.IsRunning = !Engine.IsRunning;
                e.Handled = true;
                break;
            case Key.F2:
                if (Engine.SafetyEnabled) Engine.AddManualTrain(+1, TrainType.Szemely);
                e.Handled = true;
                break;
            case Key.F3:
                if (Engine.SafetyEnabled) Engine.AddManualTrain(-1, TrainType.Szemely);
                e.Handled = true;
                break;
            case Key.F5:
                if (Engine.SafetyEnabled)
                {
                    Engine.IsRunning = false;
                    AdvanceSimulation(Engine.Step);
                }
                e.Handled = true;
                break;
            case Key.F9:
                Reset_Click(this, new RoutedEventArgs());
                e.Handled = true;
                break;
            case Key.F11:
                ToggleFullScreen();
                e.Handled = true;
                break;
        }
    }
}


