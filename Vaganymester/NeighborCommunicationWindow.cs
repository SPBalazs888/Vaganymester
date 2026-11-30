using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;

namespace Vaganymester;

/// <summary>Simple UI for viewing and sending messages to neighboring stations.</summary>
public sealed class NeighborCommunicationWindow : Window
{
    private readonly Action<string> _sendMessage;
    private readonly TextBox _messageInput;

    public NeighborCommunicationWindow(ObservableCollection<string> messages, Action<string> sendMessage)
    {
        _sendMessage = sendMessage;
        Title = "Állomásközi kommunikáció";
        Width = 560;
        Height = 420;
        MinWidth = 400;
        MinHeight = 300;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = System.Windows.Media.Brushes.Black;
        Foreground = new System.Windows.Media.SolidColorBrush(
            System.Windows.Media.Color.FromRgb(225, 228, 228));

        var layout = new DockPanel { Margin = new Thickness(12) };
        var composePanel = new DockPanel { LastChildFill = true, Margin = new Thickness(0, 10, 0, 0) };
        DockPanel.SetDock(composePanel, Dock.Bottom);

        var sendButton = new Button
        {
            Content = "Küldés",
            MinWidth = 90,
            Margin = new Thickness(8, 0, 0, 0),
            Padding = new Thickness(10, 5, 10, 5),
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(24, 28, 29)),
            Foreground = Foreground,
            BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(83, 91, 93))
        };
        sendButton.Click += (_, _) => SendCurrentMessage();
        DockPanel.SetDock(sendButton, Dock.Right);
        composePanel.Children.Add(sendButton);

        _messageInput = new TextBox
        {
            MinHeight = 30,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(8, 4, 8, 4),
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(15, 18, 19)),
            Foreground = Foreground,
            BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(83, 91, 93)),
            CaretBrush = Foreground,
            ToolTip = "Írd be a szomszédos állomásnak küldendő üzenetet"
        };
        _messageInput.KeyDown += (_, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Enter)
            {
                SendCurrentMessage();
                e.Handled = true;
            }
        };
        composePanel.Children.Add(_messageInput);
        layout.Children.Add(composePanel);

        var messageList = new ListBox
        {
            ItemsSource = messages,
            Background = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(0, 0, 0)),
            Foreground = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(220, 225, 225)),
            BorderBrush = new System.Windows.Media.SolidColorBrush(
                System.Windows.Media.Color.FromRgb(52, 59, 61)),
            BorderThickness = new Thickness(0, 0, 0, 1),
            Padding = new Thickness(8),
            HorizontalContentAlignment = HorizontalAlignment.Stretch
        };
        layout.Children.Add(messageList);
        Content = layout;
    }

    private void SendCurrentMessage()
    {
        string message = _messageInput.Text.Trim();
        if (message.Length == 0) return;

        _sendMessage(message);
        _messageInput.Clear();
        _messageInput.Focus();
    }
}
