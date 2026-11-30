using System.Windows.Media;
using System.Collections.ObjectModel;

namespace Vaganymester.Models;

public enum TrainType { Szemely, InterCity, Teher }

public sealed class Train : BindableBase
{
    public const double ArcadeLength = 76;
    public const double HardcoreLength = 160;

    public string Number { get; }
    public string Destination { get; }
    public TrainType Type { get; }
    public Driver Driver { get; }
    public int Direction { get; }
    public bool IsHardcore { get; }
    public double Length { get; }
    public double MaxSpeed { get; }
    public string KindText => Type switch
    {
        TrainType.InterCity => "InterCity",
        TrainType.Teher => "Tehervonat",
        _ => "Személyvonat"
    };
    public string DirectionText => Direction > 0 ? "Nyugat → Kelet" : "Kelet → Nyugat";
    public Brush BodyBrush => Type switch
    {
        TrainType.InterCity => IsHardcore ? Brushes.Gainsboro : Brushes.Goldenrod,
        TrainType.Teher => IsHardcore ? Brushes.DarkGray : Brushes.SteelBlue,
        _ => IsHardcore ? Brushes.LightGray : Brushes.MediumTurquoise
    };
    public string DriverName => Driver.Name;

    // Az utasok és helyfoglalások a vonat életciklusa alatt megmaradnak.
    public ObservableCollection<TrainCarriage> Carriages { get; } = new();
    public int SeatCapacity => Carriages.Sum(c => c.Capacity);
    public int PassengerCount => Carriages.Sum(c => c.Occupied);
    public int FreeSeats => SeatCapacity - PassengerCount;
    public string OccupancyText => SeatCapacity == 0 ? "Nincs utastér" : $"{100.0 * PassengerCount / SeatCapacity:0}%";
    public void NotifyPassengerChanged()
    {
        Raise(nameof(SeatCapacity)); Raise(nameof(PassengerCount));
        Raise(nameof(FreeSeats)); Raise(nameof(OccupancyText));
    }


    private double _x;
    public double X { get => _x; set => Set(ref _x, value); }

    private double _speed;
    public double Speed
    {
        get => _speed;
        set
        {
            if (!Set(ref _speed, value)) return;
            Raise(nameof(SpeedLabel));
        }
    }

    private int _track = -1;
    public int Track
    {
        get => _track;
        set
        {
            if (!Set(ref _track, value)) return;
            Raise(nameof(TrackLabel));
        }
    }

    private string _status = "Bejelentkezett";
    public string Status { get => _status; set => Set(ref _status, value); }

    private bool _manualHold;
    public bool ManualHold { get => _manualHold; set => Set(ref _manualHold, value); }

    private bool _emergency;
    public bool Emergency { get => _emergency; set => Set(ref _emergency, value); }

    private bool _ignoreNextRed;
    public bool IgnoreNextRed { get => _ignoreNextRed; set => Set(ref _ignoreNextRed, value); }

    private bool _crashed;
    public bool Crashed { get => _crashed; set => Set(ref _crashed, value); }

    public string? PendingSection { get; set; }
    public string SpeedLabel => $"{Math.Round(IsHardcore ? Speed : Speed * 1.1):0} km/h";
    public string TrackLabel => Track < 0 ? "Nyílt vonal" : $"{Track + 1}. vágány";

    private double _canvasLeft;
    public double CanvasLeft { get => _canvasLeft; private set => Set(ref _canvasLeft, value); }

    private double _canvasTop;
    public double CanvasTop { get => _canvasTop; private set => Set(ref _canvasTop, value); }

    public double CenterY { get; private set; }

    public Train(string number, string destination, TrainType type, Driver driver, int direction,
        double x, bool hardcore = true)
    {
        Number = number;
        Destination = destination;
        Type = type;
        Driver = driver;
        Direction = direction;
        IsHardcore = hardcore;
        Length = hardcore ? HardcoreLength : ArcadeLength;
        X = x;
        MaxSpeed = type switch
        {
            TrainType.InterCity => hardcore ? 120 : 100,
            TrainType.Teher => hardcore ? 80 : 65,
            _ => hardcore ? 100 : 82
        };
        PassengerManifestFactory.Populate(this);
        UpdateLayout();
    }

    public void UpdateLayout()
    {
        // A 2. vágány két kitérőn, folytonos ívvel kapcsolódik a fővágányhoz.
        double y = 195;
        if (Track == 1)
        {
            if (X < 325 || X > 830) y = 195;
            else if (X < 415) y = 195 + (X - 325) / 90.0 * 123;
            else if (X <= 740) y = 318;
            else y = 318 - (X - 740) / 90.0 * 123;
        }

        CenterY = y;
        CanvasLeft = Direction > 0 ? X - Length : X;
        CanvasTop = y - 18;
    }
}
