using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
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
    private readonly List<Action> _themeRestorers = new();
    private bool _hardcoreThemeApplied;
    private Rect _previousWindowBounds;
    private NeighborCommunicationWindow? _neighborWindow;

    public MainWindow()
    {
        InitializeComponent();
        DataContext = Engine;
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

    private void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (!SelectGameMode())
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
        StepButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        SpeedLabel.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        SpeedSlider.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TimeFactorReadout.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ResetButton.Content = hardcore ? "Szolgálat lezárása" : "↻  Újraindítás";
        if (hardcore) Engine.TimeFactor = 1;

        ArrivedStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        CollisionStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ModeStatusCard.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        Grid.SetColumnSpan(ActiveStatusCard, hardcore ? 4 : 1);

        ExtraordinaryRequestBar.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TrainDetailsButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        ForcePassButton.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        HelpTab.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        TrainCommandHint.Visibility = hardcore ? Visibility.Collapsed : Visibility.Visible;
        LockDescription.Text = hardcore
            ? "Kézi üzem: a szolgálattevő felel a vágányút szabadságának ellenőrzéséért és a jelző kezeléséért."
            : "Biztonságos üzemben a foglalt vágányút nem nyitható meg, a lezárt váltó nem állítható át.";
        MapHint.Text = hardcore
            ? "Vonat kiválasztása: szolgálati adatok megjelenítése"
            : "Kattints egy vonatra az utastér megnyitásához!";

        if (hardcore)
            foreach (var window in _detailsWindows.Values.ToList()) window.Close();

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
        _hardcoreThemeApplied = true;
    }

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

    private void SignalSelection_Changed(object sender, SelectionChangedEventArgs e)
    {
        bool isEntry = Engine.SelectedSignal?.Code is "N-BE" or "K-BE";
        RouteTrackPicker.IsEnabled = isEntry;
        RouteTrackLabel.Text = isEntry ? "CÉLVÁGÁNY (BEJÁRATI MENET)" : "KIJÁRATI VÁGÁNYÚT";
    }

    private void Signal_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Signal signal }) Engine.SelectedSignal = signal;
    }
    private void SignalGreen_Click(object sender, RoutedEventArgs e) => Engine.RequestRoute(Engine.SelectedSignal, RouteTrackPicker.SelectedIndex);
    private void SignalRed_Click(object sender, RoutedEventArgs e) => Engine.SetSignal(Engine.SelectedSignal, false);
    private void ReleaseRoute_Click(object sender, RoutedEventArgs e) => Engine.ReleaseRoute(Engine.SelectedSignal);

    private void Turnout_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Turnout turnout })
        {
            Engine.SelectedTurnout = turnout;
            Engine.ToggleTurnout(turnout);
        }
    }
    private void ToggleTurnout_Click(object sender, RoutedEventArgs e) => Engine.ToggleTurnout(Engine.SelectedTurnout);

    private void Train_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: Train train })
        {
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
