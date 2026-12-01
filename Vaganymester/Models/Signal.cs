using System.Windows.Media;
using System.Windows;

namespace Vaganymester.Models;

public sealed class Signal : BindableBase
{
    private static readonly Geometry RightwardSignalArrow = Geometry.Parse("M 0,0 L 9,6 L 0,12 Z M 10,0 L 19,6 L 10,12 Z");
    private static readonly Geometry LeftwardSignalArrow = Geometry.Parse("M 19,0 L 10,6 L 19,12 Z M 9,0 L 0,6 L 9,12 Z");
    private static readonly Brush HardcoreSelectionBrush = new SolidColorBrush(Color.FromRgb(0, 199, 215));

    public string Code { get; }
    public string Description { get; }
    public double Position { get; }
    public int Direction { get; }
    public int Track { get; }
    public double CanvasLeft { get; }
    public double CanvasTop { get; }

    private bool _isGreen;
    public bool IsGreen
    {
        get => _isGreen;
        set
        {
            if (!Set(ref _isGreen, value)) return;
            Raise(nameof(Aspect));
            Raise(nameof(LampBrush));
            Raise(nameof(HardcoreAspectBrush));
            Raise(nameof(AspectText));
        }
    }

    private string _routeRole = "";
    public string RouteRole
    {
        get => _routeRole;
        set
        {
            if (!Set(ref _routeRole, value)) return;
            Raise(nameof(AspectText));
        }
    }

    private bool _isRouteStartSelected;
    public bool IsRouteStartSelected
    {
        get => _isRouteStartSelected;
        set
        {
            if (!Set(ref _isRouteStartSelected, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    private bool _isSelectableRouteDestination;
    public bool IsSelectableRouteDestination
    {
        get => _isSelectableRouteDestination;
        set
        {
            if (!Set(ref _isSelectableRouteDestination, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    private bool _isSelectedRouteDestination;
    public bool IsSelectedRouteDestination
    {
        get => _isSelectedRouteDestination;
        set
        {
            if (!Set(ref _isSelectedRouteDestination, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    public Brush SelectionBorderBrush => IsRouteStartSelected || IsSelectedRouteDestination
        ? Brushes.Gold
        : IsSelectableRouteDestination ? Brushes.DeepSkyBlue : Brushes.Transparent;

    public Thickness SelectionBorderThickness => IsRouteStartSelected || IsSelectedRouteDestination
        ? new Thickness(3)
        : IsSelectableRouteDestination ? new Thickness(2) : new Thickness(1);

    public string Aspect => IsGreen ? "TOVÁBBHALADÁS" : "MEGÁLLJ!";
    public string AspectText => string.IsNullOrEmpty(RouteRole) ? Aspect : $"{Aspect}  ·  {RouteRole}";
    public Brush LampBrush => IsGreen ? Brushes.LimeGreen : Brushes.OrangeRed;
    public Geometry HardcoreSymbolGeometry => Direction > 0 ? RightwardSignalArrow : LeftwardSignalArrow;
    public Brush HardcoreAspectBrush => IsGreen
        ? Brushes.LimeGreen
        : new SolidColorBrush(Color.FromRgb(104, 104, 104));
    public double HardcoreCanvasLeft => CanvasLeft - 17;
    public double HardcoreCanvasTop => CanvasTop + 31;

    private bool _isSelectedOnMap;
    public bool IsSelectedOnMap
    {
        get => _isSelectedOnMap;
        set
        {
            if (!Set(ref _isSelectedOnMap, value)) return;
            Raise(nameof(HardcoreSelectionBorderBrush));
            Raise(nameof(HardcoreSelectionBorderThickness));
        }
    }

    public Brush HardcoreSelectionBorderBrush => IsSelectedOnMap ? HardcoreSelectionBrush : Brushes.Transparent;
    public Thickness HardcoreSelectionBorderThickness => IsSelectedOnMap ? new Thickness(1.5) : new Thickness(0);

    public Signal(string code, string description, double position, int direction,
        int track, double canvasLeft, double canvasTop)
    {
        Code = code;
        Description = description;
        Position = position;
        Direction = direction;
        Track = track;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
    }
}


