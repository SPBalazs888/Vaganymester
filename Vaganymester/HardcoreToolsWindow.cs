using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Media;
using Vaganymester.Models;
using Vaganymester.Simulation;

namespace Vaganymester;

public sealed class HardcoreToolsWindow : Window
{
    private readonly DispatchEngine _engine;
    private readonly ListBox _signals;
    private readonly ListBox _turnouts;
    private readonly ListBox _trains;

    public HardcoreToolsWindow(DispatchEngine engine)
    {
        _engine = engine;
        Title = "Állomási adatok és kezelőszervek";
        Width = 1000;
        Height = 680;
        MinWidth = 760;
        MinHeight = 500;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(0, 0, 0));
        Foreground = new SolidColorBrush(Color.FromRgb(220, 225, 225));
        DataContext = engine;
        AddDarkControlStyles();

        var tabs = new TabControl { Margin = new Thickness(8), Background = Brushes.Black };
        tabs.Items.Add(CreateTab("MENETREND", CreateSchedule()));
        tabs.Items.Add(CreateTab("FORGALMI NAPLÓ", CreateJournal()));

        _signals = new ListBox { ItemsSource = engine.Signals, DisplayMemberPath = "Code", MinHeight = 130 };
        _signals.SelectionChanged += (_, _) => engine.SelectedSignal = _signals.SelectedItem as Signal;
        _turnouts = new ListBox { ItemsSource = engine.Turnouts, DisplayMemberPath = "Code", MinHeight = 100 };
        _trains = new ListBox { ItemsSource = engine.Trains, DisplayMemberPath = "Number", MinHeight = 130 };
        _signals.SelectedItem = engine.SelectedSignal;
        _turnouts.SelectedItem = engine.SelectedTurnout;
        tabs.Items.Add(CreateTab("JELZŐK, VÁLTÓK, VONATOK", CreateControls()));
        tabs.Items.Add(CreateTab("SZEMÉLYZET", CreateStaff()));
        Content = tabs;
    }

    private static TabItem CreateTab(string header, UIElement content) => new()
    {
        Header = header,
        Content = content,
        Padding = new Thickness(12, 8, 12, 8)
    };

    private UIElement CreateSchedule()
    {
        var grid = new DataGrid
        {
            ItemsSource = _engine.Timetable,
            AutoGenerateColumns = false,
            IsReadOnly = true,
            CanUserAddRows = false,
            Background = Brushes.Black,
            Foreground = Brushes.Gainsboro,
            RowHeaderWidth = 0,
            RowBackground = new SolidColorBrush(Color.FromRgb(12, 14, 15)),
            AlternatingRowBackground = new SolidColorBrush(Color.FromRgb(20, 22, 23)),
            GridLinesVisibility = DataGridGridLinesVisibility.Horizontal,
            HeadersVisibility = DataGridHeadersVisibility.Column,
            Margin = new Thickness(10)
        };
        AddColumn(grid, "MENETREND", "DueTime", 100);
        AddColumn(grid, "JÁRATSZÁM", "Number", 110);
        AddColumn(grid, "TÍPUS", "KindText", 130);
        AddColumn(grid, "IRÁNY", "Origin", 100);
        AddColumn(grid, "CÉLÁLLOMÁS", "Destination", 180);
        AddColumn(grid, "ÁLLAPOT", "Status", 180);
        return grid;
    }

    private static void AddColumn(DataGrid grid, string header, string path, double width) =>
        grid.Columns.Add(new DataGridTextColumn
        {
            Header = header,
            Binding = new Binding(path),
            Width = width,
            CellStyle = DarkCellStyle()
        });

    private static Style DarkCellStyle() => new(typeof(DataGridCell))
    {
        Setters =
        {
            new Setter(Control.BackgroundProperty, Brushes.Black),
            new Setter(Control.ForegroundProperty, Brushes.Gainsboro),
            new Setter(Control.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(50, 56, 58))),
            new Setter(Control.PaddingProperty, new Thickness(6, 3, 6, 3))
        }
    };

    private void AddDarkControlStyles()
    {
        var panel = new SolidColorBrush(Color.FromRgb(8, 10, 11));
        var control = new SolidColorBrush(Color.FromRgb(18, 21, 22));
        var border = new SolidColorBrush(Color.FromRgb(66, 73, 75));
        AddDarkStyle(typeof(ListBox), control, Foreground, border);
        AddDarkStyle(typeof(ListBoxItem), control, Foreground, border);
        AddDarkStyle(typeof(ComboBox), control, Foreground, border);
        AddDarkStyle(typeof(ComboBoxItem), control, Foreground, border);
        AddDarkStyle(typeof(TextBox), control, Foreground, border);
        AddDarkStyle(typeof(DataGrid), panel, Foreground, border);
        AddDarkStyle(typeof(DataGridRow), panel, Foreground, border);
        AddDarkStyle(typeof(DataGridCell), panel, Foreground, border);
        AddDarkStyle(typeof(DataGridColumnHeader), control, Foreground, border);
        AddDarkStyle(typeof(TabItem), control, Foreground, border);
    }

    private void AddDarkStyle(Type controlType, Brush background, Brush foreground, Brush border)
    {
        var style = new Style(controlType);
        style.Setters.Add(new Setter(Control.BackgroundProperty, background));
        style.Setters.Add(new Setter(Control.ForegroundProperty, foreground));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, border));
        Resources.Add(controlType, style);
    }

    private UIElement CreateJournal()
    {
        var list = new ListBox
        {
            ItemsSource = _engine.Journal,
            Background = Brushes.Black,
            Foreground = Brushes.Gainsboro,
            BorderThickness = new Thickness(0),
            Margin = new Thickness(10)
        };
        var template = new DataTemplate(typeof(JournalEntry));
        var row = new FrameworkElementFactory(typeof(DockPanel));
        var time = new FrameworkElementFactory(typeof(TextBlock));
        time.SetBinding(TextBlock.TextProperty, new Binding(nameof(JournalEntry.Time)));
        time.SetValue(TextBlock.ForegroundProperty, Brushes.Gray);
        time.SetValue(FrameworkElement.WidthProperty, 85.0);
        time.SetValue(DockPanel.DockProperty, Dock.Left);
        row.AppendChild(time);
        var message = new FrameworkElementFactory(typeof(TextBlock));
        message.SetBinding(TextBlock.TextProperty, new Binding(nameof(JournalEntry.Message)));
        message.SetBinding(TextBlock.ForegroundProperty, new Binding(nameof(JournalEntry.MessageBrush)));
        message.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap);
        row.AppendChild(message);
        template.VisualTree = row;
        list.ItemTemplate = template;
        return list;
    }

    private UIElement CreateControls()
    {
        var panel = new Grid { Margin = new Thickness(12) };
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        panel.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var signalPanel = new StackPanel { Margin = new Thickness(8) };
        signalPanel.Children.Add(Heading("JELZŐ / VÁGÁNYÚT PARANCS"));
        signalPanel.Children.Add(_signals);
        var actions = new WrapPanel();
        actions.Children.Add(ActionButton("VONATVÁGÁNYÚT", (_, _) =>
            _engine.PrepareTrainRouteCommand()));
        actions.Children.Add(ActionButton("KÜLDÉS", (_, _) =>
            _engine.SendTrainRouteCommand()));
        actions.Children.Add(ActionButton("MÉGSE", (_, _) =>
            _engine.CancelSelectedRouteCommand()));
        actions.Children.Add(ActionButton("JELZŐ MEGÁLLJ!", (_, _) => ConfirmSignalStop()));
        actions.Children.Add(ActionButton("ÚTVONAL OLDÁSA", (_, _) =>
            _engine.ReleaseRoute(_signals.SelectedItem as Signal)));
        signalPanel.Children.Add(actions);
        var routeStatus = new TextBlock
        {
            Foreground = new SolidColorBrush(Color.FromRgb(255, 212, 94)),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4, 8, 4, 0)
        };
        routeStatus.SetBinding(TextBlock.TextProperty, new Binding(nameof(DispatchEngine.RouteSummary)));
        signalPanel.Children.Add(routeStatus);
        Grid.SetColumn(signalPanel, 0);
        Grid.SetRow(signalPanel, 0);
        panel.Children.Add(signalPanel);

        var turnoutPanel = new StackPanel { Margin = new Thickness(8) };
        turnoutPanel.Children.Add(Heading("VÁLTÓK"));
        turnoutPanel.Children.Add(_turnouts);
        turnoutPanel.Children.Add(ActionButton("VÁLTÓ ÁTÁLLÍTÁSA", (_, _) =>
            _engine.ToggleTurnout(_turnouts.SelectedItem as Turnout)));
        Grid.SetColumn(turnoutPanel, 1);
        Grid.SetRow(turnoutPanel, 0);
        panel.Children.Add(turnoutPanel);

        var trainPanel = new StackPanel { Margin = new Thickness(8) };
        trainPanel.Children.Add(Heading("VONATOK / SZOLGÁLATI UTASÍTÁSOK"));
        trainPanel.Children.Add(_trains);
        trainPanel.Children.Add(ActionButton("MEGÁLLÁSI UTASÍTÁS", (_, _) =>
        {
            _engine.SelectedTrain = _trains.SelectedItem as Train;
            _engine.StopSelected();
        }));
        trainPanel.Children.Add(ActionButton("VÉSZFÉK ELRENDELÉSE", (_, _) =>
        {
            _engine.SelectedTrain = _trains.SelectedItem as Train;
            _engine.EmergencySelected();
        }));
        Grid.SetColumn(trainPanel, 0);
        Grid.SetRow(trainPanel, 1);
        panel.Children.Add(trainPanel);

        var statePanel = new StackPanel { Margin = new Thickness(8), VerticalAlignment = VerticalAlignment.Center };
        statePanel.Children.Add(Heading("ÁLLOMÁSI ÁLLAPOT"));
        statePanel.Children.Add(new TextBlock { Text = "A jelzők és a váltók állapotát a fő vágányrajz követi." , TextWrapping = TextWrapping.Wrap });
        statePanel.Children.Add(ActionButton("SZOLGÁLAT SZÜNETELTETÉSE / FOLYTATÁSA", (_, _) =>
            _engine.IsRunning = !_engine.IsRunning));
        Grid.SetColumn(statePanel, 1);
        Grid.SetRow(statePanel, 1);
        panel.Children.Add(statePanel);
        return panel;
    }

    private UIElement CreateStaff()
    {
        var list = new ItemsControl { ItemsSource = _engine.Drivers, Margin = new Thickness(12) };
        var template = new DataTemplate(typeof(Driver));
        var row = new FrameworkElementFactory(typeof(StackPanel));
        row.SetValue(StackPanel.OrientationProperty, Orientation.Horizontal);
        var name = new FrameworkElementFactory(typeof(TextBlock));
        name.SetBinding(TextBlock.TextProperty, new Binding(nameof(Driver.Name)));
        name.SetValue(FrameworkElement.WidthProperty, 220.0);
        row.AppendChild(name);
        var status = new FrameworkElementFactory(typeof(TextBlock));
        status.SetBinding(TextBlock.TextProperty, new Binding(nameof(Driver.RadioStatus)));
        row.AppendChild(status);
        var root = new FrameworkElementFactory(typeof(Border));
        root.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromRgb(65, 70, 72)));
        root.SetValue(Border.BorderThicknessProperty, new Thickness(0, 0, 0, 1));
        root.SetValue(Border.PaddingProperty, new Thickness(8));
        root.AppendChild(row);
        template.VisualTree = root;
        list.ItemTemplate = template;
        return list;
    }

    private void ConfirmSignalStop()
    {
        if (_signals.SelectedItem is not Signal signal || !signal.IsGreen) return;
        var result = MessageBox.Show(this,
            $"Visszaállítod a(z) {signal.Code} főjelzőt Megállj! állásba? A vágányút lezárása külön marad.",
            "Jelző Megállj! – megerősítés", MessageBoxButton.YesNo, MessageBoxImage.Warning);
        if (result == MessageBoxResult.Yes) _engine.SetSignal(signal, false);
    }

    private static TextBlock Heading(string text) => new()
    {
        Text = text,
        FontWeight = FontWeights.Bold,
        Foreground = Brushes.Gray,
        Margin = new Thickness(0, 0, 0, 8)
    };

    private static Button ActionButton(string text, RoutedEventHandler action)
    {
        var button = new Button
        {
            Content = text,
            Margin = new Thickness(3),
            Padding = new Thickness(9, 6, 9, 6),
            Background = new SolidColorBrush(Color.FromRgb(30, 34, 36)),
            Foreground = Brushes.Gainsboro,
            BorderBrush = Brushes.Gray
        };
        button.Click += action;
        return button;
    }
}

