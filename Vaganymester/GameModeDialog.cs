using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Vaganymester;

public sealed class GameModeDialog : Window
{
    private readonly RadioButton _hardcoreOption;

    public bool IsHardcore => _hardcoreOption.IsChecked == true;

    public GameModeDialog(bool isHardcore)
    {
        Title = "Forgalmi üzemmód kiválasztása";
        Width = 470;
        Height = 310;
        MinWidth = 430;
        MinHeight = 290;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.FromRgb(9, 23, 35));
        Foreground = new SolidColorBrush(Color.FromRgb(240, 246, 252));

        var arcadeOption = new RadioButton
        {
            Content = "Felügyelt üzem — vágányút-ellenőrzéssel",
            GroupName = "GameMode",
            IsChecked = !isHardcore,
            FontSize = 15,
            Margin = new Thickness(0, 8, 0, 8)
        };
        _hardcoreOption = new RadioButton
        {
            Content = "Kézi üzem — automatikus vágányút-ellenőrzés nélkül",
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
        void UpdateDescription(object? sender, RoutedEventArgs e) =>
            description.Text = IsHardcore
                ? "Menetrend szerinti szolgálat valós időben. A jelző- és váltókezelés a forgalmi szolgálattevő felelőssége; a hibás beavatkozás balesetet okozhat."
                : "A biztosítóberendezés ellenőrzi a vágányutat, és megakadályozza az ütközést okozó beállításokat.";
        arcadeOption.Checked += UpdateDescription;
        _hardcoreOption.Checked += UpdateDescription;
        UpdateDescription(this, new RoutedEventArgs());

        var startButton = new Button
        {
            Content = "Szolgálat megkezdése",
            MinWidth = 140,
            IsDefault = true,
            Style = (Style)Application.Current.FindResource("AccentButton")
        };
        startButton.Click += (_, _) => DialogResult = true;

        var cancelButton = new Button
        {
            Content = "Mégse",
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
        content.Children.Add(new TextBlock
        {
            Text = "FORGALMI ÜZEMMÓD",
            FontSize = 20,
            FontWeight = FontWeights.Bold,
            Margin = new Thickness(0, 0, 0, 10)
        });
        content.Children.Add(arcadeOption);
        content.Children.Add(_hardcoreOption);
        content.Children.Add(description);
        content.Children.Add(actions);
        Content = content;
    }
}
