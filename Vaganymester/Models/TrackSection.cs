using System.Windows.Media;

namespace Vaganymester.Models;

public sealed class TrackSection : BindableBase
{
    private bool _isOccupied;
    private bool _isRouteReserved;
    private string? _trainNumber;

    public string Code { get; }
    public string Description { get; }
    public double StartPosition { get; }
    public double EndPosition { get; }
    public int? Track { get; }
    public double CanvasLeft { get; }
    public double CanvasTop { get; }

    public bool IsOccupied
    {
        get => _isOccupied;
        private set
        {
            if (!Set(ref _isOccupied, value)) return;
            Raise(nameof(StateText));
            Raise(nameof(StatusBrush));
        }
    }

    public bool IsRouteReserved
    {
        get => _isRouteReserved;
        private set
        {
            if (!Set(ref _isRouteReserved, value)) return;
            Raise(nameof(StateText));
            Raise(nameof(StatusBrush));
        }
    }

    public string? TrainNumber
    {
        get => _trainNumber;
        private set
        {
            if (!Set(ref _trainNumber, value)) return;
            Raise(nameof(StateText));
        }
    }

    public string StateText => IsOccupied
        ? IsRouteReserved ? $"FOGLALT · {TrainNumber} · LEZÁRT" : $"FOGLALT · {TrainNumber}"
        : IsRouteReserved ? "SZABAD · ÚTVONAL LEZÁRVA" : "SZABAD";

    public Brush StatusBrush => IsOccupied
        ? new SolidColorBrush(Color.FromRgb(224, 0, 0))
        : IsRouteReserved
            ? new SolidColorBrush(Color.FromRgb(0, 201, 138))
            : new SolidColorBrush(Color.FromRgb(104, 104, 104));

    public TrackSection(string code, string description, double startPosition, double endPosition,
        int? track, double canvasLeft, double canvasTop)
    {
        Code = code;
        Description = description;
        StartPosition = startPosition;
        EndPosition = endPosition;
        Track = track;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
    }

    public void UpdateState(bool isOccupied, string? trainNumber, bool isRouteReserved)
    {
        IsOccupied = isOccupied;
        TrainNumber = isOccupied ? trainNumber : null;
        IsRouteReserved = isRouteReserved;
    }
}

