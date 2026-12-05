using System.Windows;
using System.Windows.Media;

namespace Vaganymester.Models;

public enum LineBlockState
{
    Neutral,
    OutboundRequestPending,
    InboundRequestPending,
    OutboundGranted,
    InboundGranted,
    OutboundOccupied,
    InboundOccupied
}

/// <summary>Single-track block indication at one station boundary, viewed from this station.</summary>
public sealed class LineBlock : BindableBase
{
    private LineBlockState _state;
    private int _flowDirection;
    private bool _isSelected;

    public string Code { get; }
    public string Description { get; }
    public string TrackSectionCode { get; }
    public int OutboundDirection { get; }
    public double CanvasLeft { get; }
    public double CanvasTop { get; }

    public LineBlockState State => _state;
    public int FlowDirection => _flowDirection;
    public bool IsRequestPending => State is LineBlockState.OutboundRequestPending or LineBlockState.InboundRequestPending;
    public bool IsIncomingRequest => State == LineBlockState.InboundRequestPending;
    public bool IsOccupied => State is LineBlockState.OutboundOccupied or LineBlockState.InboundOccupied;
    public bool IsGranted => State is LineBlockState.OutboundGranted or LineBlockState.InboundGranted;
    public string ArrowText => FlowDirection == 0 ? "↔" : FlowDirection > 0 ? "→" : "←";
    public string StateText => State switch
    {
        LineBlockState.OutboundRequestPending => "KIFELÉ KÉRÉS",
        LineBlockState.InboundRequestPending => "BEFELÉ KÉRÉS",
        LineBlockState.OutboundGranted => "KIFELÉ ENGEDÉLYEZVE",
        LineBlockState.InboundGranted => "BEFELÉ ENGEDÉLYEZVE",
        LineBlockState.OutboundOccupied => "FOGLALT · KIFELÉ",
        LineBlockState.InboundOccupied => "FOGLALT · BEFELÉ",
        _ => "SEMLEGES"
    };

    public Brush StateBrush => State switch
    {
        LineBlockState.OutboundRequestPending or LineBlockState.InboundRequestPending =>
            new SolidColorBrush(Color.FromRgb(255, 202, 74)),
        LineBlockState.OutboundGranted or LineBlockState.InboundGranted =>
            new SolidColorBrush(Color.FromRgb(38, 206, 151)),
        LineBlockState.OutboundOccupied or LineBlockState.InboundOccupied =>
            new SolidColorBrush(Color.FromRgb(240, 84, 74)),
        _ => new SolidColorBrush(Color.FromRgb(115, 115, 115))
    };

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (!Set(ref _isSelected, value)) return;
            Raise(nameof(SelectionBorderBrush));
            Raise(nameof(SelectionBorderThickness));
        }
    }

    public Brush SelectionBorderBrush => IsSelected ? Brushes.DeepSkyBlue : Brushes.SlateGray;
    public Thickness SelectionBorderThickness => IsSelected ? new Thickness(2) : new Thickness(1);
    public string ToolTipText => State is LineBlockState.OutboundRequestPending or LineBlockState.OutboundGranted
        ? $"{Description} · {StateText}. Kattints a fel nem használt menetirány visszavonásához."
        : $"{Description} · {StateText}";

    public LineBlock(string code, string description, string trackSectionCode, int outboundDirection,
        double canvasLeft, double canvasTop)
    {
        Code = code;
        Description = description;
        TrackSectionCode = trackSectionCode;
        OutboundDirection = outboundDirection;
        CanvasLeft = canvasLeft;
        CanvasTop = canvasTop;
    }

    public bool RequestOutbound()
    {
        if (State != LineBlockState.Neutral) return false;
        SetState(LineBlockState.OutboundRequestPending, OutboundDirection);
        return true;
    }

    public bool RequestInbound()
    {
        if (State != LineBlockState.Neutral) return false;
        SetState(LineBlockState.InboundRequestPending, -OutboundDirection);
        return true;
    }

    public bool GrantPendingRequest()
    {
        LineBlockState granted = State switch
        {
            LineBlockState.OutboundRequestPending => LineBlockState.OutboundGranted,
            LineBlockState.InboundRequestPending => LineBlockState.InboundGranted,
            _ => State
        };
        if (granted == State) return false;
        SetState(granted, FlowDirection);
        return true;
    }

    public bool IsGrantedFor(int direction) => FlowDirection == direction &&
        State is LineBlockState.OutboundGranted or LineBlockState.InboundGranted;

    public void MarkOccupied(int direction)
    {
        SetState(direction == OutboundDirection
            ? LineBlockState.OutboundOccupied
            : LineBlockState.InboundOccupied, direction);
    }

    public void Clear()
    {
        if (State != LineBlockState.Neutral) SetState(LineBlockState.Neutral, 0);
    }

    private void SetState(LineBlockState state, int flowDirection)
    {
        bool directionChanged = Set(ref _flowDirection, flowDirection);
        if (!Set(ref _state, state) && !directionChanged) return;
        Raise(nameof(State));
        Raise(nameof(FlowDirection));
        Raise(nameof(IsRequestPending));
        Raise(nameof(IsIncomingRequest));
        Raise(nameof(IsOccupied));
        Raise(nameof(IsGranted));
        Raise(nameof(ArrowText));
        Raise(nameof(StateText));
        Raise(nameof(StateBrush));
        Raise(nameof(ToolTipText));
    }
}

