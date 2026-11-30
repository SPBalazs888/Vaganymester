using System.Windows;
using System.Windows.Media;

namespace Vaganymester.Models;

public sealed class LineExit : BindableBase
{
    public string Code { get; }
    public string Description { get; }
    public string DirectionText { get; }
    public double CanvasLeft { get; }
    public double CanvasTop { get; }

    private bool _isSelectableDestination;
    public bool IsSelectableDestination
    {
        get => _isSelectableDestination;
        set
        {
            if (!Set(ref _isSelectableDestination, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    private bool _isSelectedDestination;
    public bool IsSelectedDestination
    {
        get => _isSelectedDestination;
        set
        {
            if (!Set(ref _isSelectedDestination, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    public Brush SelectionBorderBrush => IsSelectedDestination
        ? Brushes.Gold
        : IsSelectableDestination ? Brushes.DeepSkyBlue : Brushes.SlateGray;

    public Thickness SelectionBorderThickness => IsSelectedDestination
        ? new Thickness(3)
        : IsSelectableDestination ? new Thickness(2) : new Thickness(1);

    public LineExit(string code, string description, string directionText, double canvasLeft, double canvasTop)
    {
        Code = code;
        Description = description;
        DirectionText = directionText;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
    }
}
