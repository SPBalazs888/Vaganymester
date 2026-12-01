using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vaganymester;

public sealed class GameModeDialog : Window
{
    private readonly RadioButton _hardcoreOption;

    public bool IsHardcore => _hardcoreOption.IsChecked == true;

    public GameModeDialog(bool isHardcore, bool chooseLanguage = false)
    {
        Width = 470;
        SizeToContent = SizeToContent.Height;
        MinWidth = 430;
        MinHeight = 290;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = chooseLanguage ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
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
                ? UiLanguage.Text("Menetrend szerinti szolgálat valós időben. A jelző- és váltókezelés a forgalmi szolgálattevő felelőssége; a hibás beavatkozás balesetet okozhat.", "Route checks are disabled. An incorrect instruction can cause an accident.")
                : UiLanguage.Text("A biztosítóberendezés ellenőrzi a vágányutat, és megakadályozza az ütközést okozó beállításokat.", "The simulator checks routes and blocks unsafe instructions.");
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
        if (chooseLanguage)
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
        }
        content.Children.Add(arcadeOption);
        content.Children.Add(_hardcoreOption);
        content.Children.Add(description);
        content.Children.Add(actions);
        Content = content;
        UpdateLabels();

        void UpdateLabels()
        {
            Title = UiLanguage.Text("Forgalmi üzemmód kiválasztása", "Choose a game mode");
            heading.Text = UiLanguage.Text("VÁLASSZ JÁTÉKMÓDOT", "CHOOSE A GAME MODE");
            arcadeOption.Content = UiLanguage.Text("Felügyelt üzem — vágányút-ellenőrzéssel", "Arcade — with safety checks");
            _hardcoreOption.Content = UiLanguage.Text("Kézi üzem — automatikus vágányút-ellenőrzés nélkül", "Hardcore — without safety checks");
            startButton.Content = UiLanguage.Text("Szolgálat megkezdése", "Start game");
            cancelButton.Content = UiLanguage.Text("Mégse", "Cancel");
            UpdateDescription();
        }
    }
}
