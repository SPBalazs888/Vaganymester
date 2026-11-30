using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Vaganymester.Models;

namespace Vaganymester;

public sealed class GameModeDialog : Window
{
    private readonly RadioButton _hardcoreOption;
    private readonly ComboBox? _mapPicker;

    public bool IsHardcore => _hardcoreOption.IsChecked == true;
    public StationMap? SelectedMap => _mapPicker?.SelectedItem as StationMap;

    public GameModeDialog(bool isHardcore, bool isStartup = false)
    {
        Width = 470;
        SizeToContent = SizeToContent.Height;
        MinWidth = 430;
        MinHeight = 290;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = isStartup ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(9, 23, 35));
        Foreground = new SolidColorBrush(Color.FromRgb(240, 246, 252));

        var arcadeOption = new RadioButton
        {
            GroupName = "GameMode",
            IsChecked = !isHardcore,
            FontSize = 15,
            Margin = new Thickness(0, 8, 0, 8)
        };
        _hardcoreOption = new RadioButton
        {
            GroupName = "GameMode",
            IsChecked = isHardcore,
            FontSize = 15,
            Margin = new Thickness(0, 8, 0, 8)
        };

        var description = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            Foreground = new SolidColorBrush(Color.FromRgb(178, 200, 216)),
            Margin = new Thickness(0, 10, 0, 18),
            MinHeight = 42
        };
        void UpdateDescription() =>
            description.Text = IsHardcore
                ? UiLanguage.Text("A vágányút-ellenőrzés kikapcsol. A hibás utasítás balesetet okozhat.", "Route checks are disabled. An incorrect instruction can cause an accident.")
                : UiLanguage.Text("A játék ellenőrzi a vágányutat, és megakadályozza a veszélyes utasításokat.", "The simulator checks routes and blocks unsafe instructions.");
        arcadeOption.Checked += (_, _) => UpdateDescription();
        _hardcoreOption.Checked += (_, _) => UpdateDescription();

        var startButton = new Button
        {
            MinWidth = 140,
            IsDefault = true,
            Style = (Style)Application.Current.FindResource("AccentButton")
        };
        startButton.Click += (_, _) => DialogResult = true;

        var cancelButton = new Button
        {
            MinWidth = 90,
            IsCancel = true
        };

        var actions = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right
        };
        actions.Children.Add(cancelButton);
        actions.Children.Add(startButton);

        var content = new StackPanel { Margin = new Thickness(24) };
        var heading = new TextBlock
        {
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        };
        content.Children.Add(heading);
        Label? mapLabel = null;
        if (isStartup)
        {
            var languagePicker = new ComboBox
            {
                MinWidth = 140,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 0, 0, 8),
                ItemsSource = new[] { "Magyar", "English" },
                SelectedIndex = UiLanguage.IsEnglish ? 1 : 0
            };
            System.Windows.Automation.AutomationProperties.SetName(languagePicker, "Nyelv / Language");
            languagePicker.SelectionChanged += (_, _) =>
            {
                UiLanguage.IsEnglish = languagePicker.SelectedIndex == 1;
                UpdateLabels();
            };
            content.Children.Add(languagePicker);

            _mapPicker = new ComboBox
            {
                ItemsSource = StationMap.Available,
                DisplayMemberPath = nameof(StationMap.Name),
                SelectedIndex = 0,
                Margin = new Thickness(0, 0, 0, 8)
            };
            mapLabel = new Label
            {
                Target = _mapPicker,
                Foreground = Foreground,
                Padding = new Thickness(0, 4, 0, 4)
            };
            content.Children.Add(mapLabel);
            content.Children.Add(_mapPicker);
            startButton.IsEnabled = SelectedMap is not null;
            _mapPicker.SelectionChanged += (_, _) => startButton.IsEnabled = SelectedMap is not null;
        }
        content.Children.Add(arcadeOption);
        content.Children.Add(_hardcoreOption);
        content.Children.Add(description);
        content.Children.Add(actions);
        Content = content;
        UpdateLabels();

        void UpdateLabels()
        {
            Title = isStartup
                ? UiLanguage.Text("Pálya és játékmód", "Map and game mode")
                : UiLanguage.Text("Válassz játékmódot", "Choose a game mode");
            heading.Text = isStartup
                ? UiLanguage.Text("PÁLYA ÉS JÁTÉKMÓD", "MAP AND GAME MODE")
                : UiLanguage.Text("VÁLASSZ JÁTÉKMÓDOT", "CHOOSE A GAME MODE");
            if (mapLabel is not null) mapLabel.Content = UiLanguage.Text("_Pálya", "_Map");
            arcadeOption.Content = UiLanguage.Text("Arcade — biztonsági ellenőrzéssel", "Arcade — with safety checks");
            _hardcoreOption.Content = UiLanguage.Text("Hardcore — biztonsági ellenőrzés nélkül", "Hardcore — without safety checks");
            startButton.Content = UiLanguage.Text("Játék indítása", "Start game");
            cancelButton.Content = UiLanguage.Text("Mégse", "Cancel");
            UpdateDescription();
        }
    }
}
