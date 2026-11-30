using System.Windows.Media;

namespace Vaganymester.Models;

public sealed class Turnout : BindableBase
{
    public string Code { get; }
    public string Description { get; }
    public double CanvasLeft { get; }
    public double CanvasTop { get; }

    private int _track;
    public int Track
    {
        get => _track;
        set
        {
            if (!Set(ref _track, value)) return;
            Raise(nameof(RouteText));
            Raise(nameof(HardcoreRouteText));
            Raise(nameof(StateText));
            Raise(nameof(HardcoreBladePath));
            Raise(nameof(StraightBrush));
            Raise(nameof(BranchBrush));
        }
    }

    private bool _isLocked;
    public bool IsLocked
    {
        get => _isLocked;
        set
        {
            if (!Set(ref _isLocked, value)) return;
            Raise(nameof(LockText));
            Raise(nameof(HardcoreLockText));
            Raise(nameof(StateText));
        }
    }

    private bool _isMoving;
    public bool IsMoving
    {
        get => _isMoving;
        private set
        {
            if (!Set(ref _isMoving, value)) return;
            Raise(nameof(StateText));
            Raise(nameof(LockText));
            Raise(nameof(HardcoreLockText));
        }
    }

    private bool _isHardcoreDisplay;
    public bool IsHardcoreDisplay
    {
        get => _isHardcoreDisplay;
        set => Set(ref _isHardcoreDisplay, value);
    }

    private int _targetTrack;
    public int TargetTrack
    {
        get => _targetTrack;
        private set
        {
            if (!Set(ref _targetTrack, value)) return;
            Raise(nameof(StateText));
        }
    }

    public string RouteText => Track == 0 ? "1. vágány (egyenes)" : "2. vágány (kitérő)";
    public string HardcoreRouteText => Track == 0 ? "I. vágány / egyenes" : "II. vágány / kitérő";
    public string StateText => IsMoving
        ? $"ÁLLÍTÁS ALATT → {(TargetTrack == 0 ? "egyenes" : "kitérő")}"
        : HardcoreRouteText;
    public double HardcoreCanvasLeft => Code == "W1" ? 303 : 808;
    public double HardcoreCanvasTop => 174;
    public Geometry HardcoreSwitchGeometry => Code == "W1"
        ? Geometry.Parse("M 0,20 L 44,20 M 22,20 L 36,32")
        : Geometry.Parse("M 0,20 L 44,20 M 22,20 L 8,32");
    public Geometry HardcoreBladePath => (Code, Track) switch
    {
        ("W1", 0) => Geometry.Parse("M 22,20 L 31,20"),
        ("W1", _) => Geometry.Parse("M 22,20 L 29,26"),
        ("W2", 0) => Geometry.Parse("M 22,20 L 13,20"),
        _ => Geometry.Parse("M 22,20 L 15,26")
    };
    public string LockText => IsLocked ? "LEZÁRVA" : "ÁLLÍTHATÓ";
    public string HardcoreLockText => IsMoving ? "ÁLLÍTÁS ALATT" : IsLocked ? "VÁGÁNYÚTBAN LEZÁRVA" : "ÁLLÍTHATÓ";
    public Brush StraightBrush => Track == 0 ? Brushes.MediumSpringGreen : Brushes.SlateGray;
    public Brush BranchBrush => Track == 1 ? Brushes.MediumSpringGreen : Brushes.SlateGray;

    public bool BeginMovement(int targetTrack)
    {
        if (IsMoving || IsLocked || targetTrack is < 0 or > 1 || targetTrack == Track) return false;
        TargetTrack = targetTrack;
        IsMoving = true;
        return true;
    }

    public void ConfirmMovement()
    {
        if (!IsMoving) return;
        Track = TargetTrack;
        IsMoving = false;
    }

    public Turnout(string code, string description, double canvasLeft, double canvasTop,
        bool hardcoreDisplay = false)
    {
        Code = code;
        Description = description;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
        IsHardcoreDisplay = hardcoreDisplay;
    }
}


