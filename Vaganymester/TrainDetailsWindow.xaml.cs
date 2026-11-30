using System.Windows;
using System.Windows.Controls;
using Vaganymester.Models;

namespace Vaganymester;

public partial class TrainDetailsWindow : Window
{
    private readonly Train _train;
    private TrainSeat? _selectedSeat;

    public TrainDetailsWindow(Train train)
    {
        InitializeComponent();
        _train = train;
        DataContext = train;
        Title = (UiLanguage.IsEnglish ? $"{train.Number} – interior | VÁGÁNYMESTER" : $"{train.Number} – utastér | VÁGÁNYMESTER");
        if (train.Type == TrainType.Teher)
        {
            PassengerLayout.Visibility = Visibility.Collapsed;
            FreightBanner.Visibility = Visibility.Visible;
        }
        else
        {
            CarriageList.SelectedIndex = 0;
        }
    }

    private void CarriageList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        _selectedSeat = null;
        SeatInfo.Text = UiLanguage.Text("Válassz egy ülést a rajzon!", "Select a seat on the diagram");
        PassengerNameBox.Clear();
    }

    private void Seat_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { DataContext: TrainSeat seat }) return;
        _selectedSeat = seat;
        PassengerNameBox.Text = seat.Passenger?.Name ?? "";
        SeatInfo.Text = seat.Passenger is null
            ? (UiLanguage.IsEnglish ? $"{seat.Label} – empty seat. Enter a passenger name." : $"{seat.Label} – szabad ülés. Írj be egy utasnevet.")
            : $"{seat.Label} – {seat.Passenger.Name} • {seat.Passenger.Ticket}.";
    }

    private void Board_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSeat is null || CarriageList.SelectedItem is not TrainCarriage carriage)
        {
            MessageBox.Show(this, UiLanguage.Text("Először kattints egy ülésre!", "Select a seat first."), UiLanguage.Text("Ülésválasztás", "Seat selection"));
            return;
        }
        string name = PassengerNameBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name))
        {
            MessageBox.Show(this, UiLanguage.Text("Add meg az utas nevét!", "Enter the passenger name."), UiLanguage.Text("Hiányzó név", "Missing name"));
            return;
        }
        string from = _train.Direction > 0 ? UiLanguage.Text("Nyugati végállomás", "West terminus") : UiLanguage.Text("Keleti végállomás", "East terminus");
        carriage.Assign(_selectedSeat, new Passenger(name, from, _train.Destination, UiLanguage.Text("Teljes árú", "Full fare")));
        SeatInfo.Text = (UiLanguage.IsEnglish ? $"{_selectedSeat.Label} – {name} • Full fare." : $"{_selectedSeat.Label} – {name} • Teljes árú.");
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedSeat is null || CarriageList.SelectedItem is not TrainCarriage carriage)
        {
            MessageBox.Show(this, UiLanguage.Text("Először kattints egy ülésre!", "Select a seat first."), UiLanguage.Text("Ülésválasztás", "Seat selection"));
            return;
        }
        carriage.Assign(_selectedSeat, null);
        PassengerNameBox.Clear();
        SeatInfo.Text = (UiLanguage.IsEnglish ? $"{_selectedSeat.Label} – empty seat." : $"{_selectedSeat.Label} – szabad ülés.");
    }
}
