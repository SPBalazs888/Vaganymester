using System.Collections.ObjectModel;
using System.Windows.Media;
using Vaganymester.Models;

namespace Vaganymester.Simulation;

/// <summary>
/// Egyszerűsített állomási biztosítóberendezés és folyamatos, időlépéses vonatszimuláció.
/// A valós vasúti biztosítóberendezést NEM helyettesíti.
/// </summary>
public sealed class DispatchEngine : BindableBase
{
    private const double WestPoint = 325;
    private const double EastPoint = 830;
    private const double TurnoutTravelSeconds = 1.5;

    private sealed record PendingRoute(Signal Start, string DestinationCode, Turnout? Turnout,
        int TargetTrack, string Section, int Track, bool RequiresClearTrack, string[] RouteSections)
    {
        public string WaitingReason { get; set; } = "";
    }

    public ObservableCollection<Train> Trains { get; } = new();
    public ObservableCollection<Signal> Signals { get; } = new();
    public ObservableCollection<TrackSection> TrackSections { get; } = new();
    public ObservableCollection<Geometry> ActiveRoutePaths { get; } = new();
    public ObservableCollection<LineExit> LineExits { get; } = new();
    public ObservableCollection<LineBlock> LineBlocks { get; } = new();
    public ObservableCollection<Turnout> Turnouts { get; } = new();
    public ObservableCollection<Driver> Drivers { get; } = new();
    public ObservableCollection<ScheduleItem> Timetable { get; } = new();
    public ObservableCollection<JournalEntry> Journal { get; } = new();

    public Turnout WestTurnout => Turnouts[0];
    public Turnout EastTurnout => Turnouts[1];

    private Train? _selectedTrain;
    public Train? SelectedTrain { get => _selectedTrain; set => Set(ref _selectedTrain, value); }

    private Signal? _selectedSignal;
    public Signal? SelectedSignal
    {
        get => _selectedSignal;
        set
        {
            if (ReferenceEquals(_selectedSignal, value)) return;
            if (_selectedSignal != null) _selectedSignal.IsSelectedOnMap = false;
            if (!Set(ref _selectedSignal, value)) return;
            if (value != null) value.IsSelectedOnMap = true;
        }
    }

    private Turnout? _selectedTurnout;
    public Turnout? SelectedTurnout
    {
        get => _selectedTurnout;
        set
        {
            if (ReferenceEquals(_selectedTurnout, value)) return;
            if (_selectedTurnout != null) _selectedTurnout.IsSelectedOnMap = false;
            if (!Set(ref _selectedTurnout, value)) return;
            if (value != null) value.IsSelectedOnMap = true;
        }
    }

    private LineBlock? _selectedLineBlock;
    public LineBlock? SelectedLineBlock
    {
        get => _selectedLineBlock;
        private set
        {
            if (ReferenceEquals(_selectedLineBlock, value)) return;
            if (_selectedLineBlock != null) _selectedLineBlock.IsSelected = false;
            if (!Set(ref _selectedLineBlock, value)) return;
            if (value != null) value.IsSelected = true;
            Raise(nameof(CanApproveSelectedBlockRequest));
            Raise(nameof(SelectedBlockRequestSummary));
        }
    }

    public bool CanApproveSelectedBlockRequest => !SafetyEnabled && SelectedLineBlock?.IsIncomingRequest == true;
    public bool HasPendingIncomingBlockRequest => !SafetyEnabled && LineBlocks.Any(block => block.IsIncomingRequest);
    public string SelectedBlockRequestSummary => SelectedLineBlock == null
        ? ""
        : $"{SelectedLineBlock.Code} BLOKK · {SelectedLineBlock.StateText}";

    private Signal? _routeStartSignal;
    public Signal? RouteStartSignal
    {
        get => _routeStartSignal;
        private set
        {
            if (!Set(ref _routeStartSignal, value)) return;
            UpdateRouteRoles();
            RefreshRouteSelectionVisuals();
            RefreshRouteSummary();
            Raise(nameof(HasSelectedRoute));
            Raise(nameof(SelectedRouteSummary));
            Raise(nameof(RouteInteractionHint));
            Raise(nameof(IsSelectedRouteWithdrawal));
        }
    }

    private string? _selectedRouteDestinationCode;
    public string? SelectedRouteDestinationCode
    {
        get => _selectedRouteDestinationCode;
        private set
        {
            if (!Set(ref _selectedRouteDestinationCode, value)) return;
            RefreshRouteSelectionVisuals();
            RefreshRouteSummary();
            Raise(nameof(HasSelectedRoute));
            Raise(nameof(SelectedRouteSummary));
            Raise(nameof(RouteInteractionHint));
            Raise(nameof(IsSelectedRouteWithdrawal));
        }
    }

    private bool _isRouteCommandArmed;
    public bool IsRouteCommandArmed
    {
        get => _isRouteCommandArmed;
        private set
        {
            if (!Set(ref _isRouteCommandArmed, value)) return;
            Raise(nameof(RouteInteractionHint));
        }
    }

    public bool HasSelectedRoute => RouteStartSignal != null && SelectedRouteDestinationCode != null;
    private bool IsRouteWithdrawalStartSelected => RouteStartSignal != null &&
        _routeReservations.ContainsKey(RouteStartSignal.Code);
    public bool IsSelectedRouteWithdrawal => HasSelectedRoute && IsRouteWithdrawalStartSelected &&
        _routeDestinations.TryGetValue(RouteStartSignal!.Code, out string? destination) &&
        destination == SelectedRouteDestinationCode;
    public string SelectedRouteSummary => HasSelectedRoute
        ? IsSelectedRouteWithdrawal
            ? $"VISSZAVONÁS · {RouteStartSignal!.Code}  →  {SelectedRouteDestinationCode}"
            : $"{RouteStartSignal!.Code}  →  {SelectedRouteDestinationCode}" +
              (ExitBlockWaitReason(RouteStartSignal) is string wait ? $"\n{wait}" : "")
        : RouteStartSignal != null ? $"{RouteStartSignal.Code}  →  cél kiválasztása" : "";
    public string RouteInteractionHint => HasSelectedRoute
        ? IsSelectedRouteWithdrawal ? "A kijelölt útvonal visszavonásra kész" :
            IsRouteCommandArmed ? "Vágányút-parancs előkészítve · küldésre vár" : "Válassz műveletet a kijelölt útvonalhoz"
        : RouteStartSignal != null ? IsRouteWithdrawalStartSelected
            ? "Kattints az aktív vágányút célpontjára a visszavonáshoz"
            : "Válassz egy kékkel kiemelt célpontot a vágányrajzon"
        : "Kattints egy jelzőre a vágányút kezdőpontjának kiválasztásához";

    private void RefreshRouteSelectionVisuals()
    {
        foreach (Signal signal in Signals)
        {
            signal.IsRouteStartSelected = signal == RouteStartSignal;
            signal.IsSelectedRouteDestination = signal.Code == SelectedRouteDestinationCode;
            signal.IsSelectableRouteDestination = RouteStartSignal != null &&
                SelectedRouteDestinationCode == null && CanUseAsRouteDestination(signal);
        }

        foreach (LineExit lineExit in LineExits)
        {
            lineExit.IsSelectedDestination = lineExit.Code == SelectedRouteDestinationCode;
            lineExit.IsSelectableDestination = RouteStartSignal != null &&
                SelectedRouteDestinationCode == null && CanUseAsLineExit(lineExit);
        }
    }

    private string _routeSummary = "NINCS KIJELÖLT VÁGÁNYÚT";
    public string RouteSummary { get => _routeSummary; private set => Set(ref _routeSummary, value); }

    private bool _isRunning = true;
    public bool IsRunning
    {
        get => _isRunning;
        set { if (Set(ref _isRunning, value)) Raise(nameof(RunButtonText)); }
    }
    public string RunButtonText => SafetyEnabled
        ? IsRunning ? "⏸  Szünet" : "▶  Indítás"
        : IsRunning ? "SZOLGÁLAT SZÜNETELTETÉSE" : "SZOLGÁLAT FOLYTATÁSA";

    private bool _safetyEnabled = true;
    public bool SafetyEnabled
    {
        get => _safetyEnabled;
        set
        {
            if (Set(ref _safetyEnabled, value))
            {
                if (value)
                {
                    _outboundBlockRequestRemaining.Clear();
                    foreach (LineBlock block in LineBlocks) block.Clear();
                    SelectedLineBlock = null;
                    RefreshPendingRouteStatus();
                }
                Log(value
                    ? "Biztonságos üzem: vágányút-ellenőrzés BE."
                    : "FIGYELEM! A biztonsági vágányút-ellenőrzés KIKAPCSOLVA.", value ? "success" : "danger");
                Raise(nameof(GameModeText));
                Raise(nameof(RunButtonText));
                Raise(nameof(CanApproveSelectedBlockRequest));
                Raise(nameof(HasPendingIncomingBlockRequest));
            }
        }
    }
    public string GameModeText => SafetyEnabled ? "ARCADE" : "HARDCORE";

    private double _timeFactor = 1;
    public double TimeFactor
    {
        get => _timeFactor;
        set
        {
            if (Set(ref _timeFactor, value)) Raise(nameof(TimeFactorText));
        }
    }
    public string TimeFactorText => $"{TimeFactor:0}×";

    private double _elapsed;
    public string ClockText => TimeSpan.FromHours(8).Add(TimeSpan.FromSeconds(_elapsed)).ToString(@"hh\:mm\:ss");

    private int _arrivedCount;
    public int ArrivedCount { get => _arrivedCount; private set => Set(ref _arrivedCount, value); }

    private int _collisionCount;
    public int CollisionCount { get => _collisionCount; private set => Set(ref _collisionCount, value); }

    public int ActiveCount => Trains.Count;

    // A vonat foglaltsága és az egyes vágányúti szakaszok lezárása külön állapot.
    private bool IsBusy(string section) => Trains.Any(t => Occupies(t, section));
    private bool IsRouteSet(string section) =>
        Trains.Any(t => t.PendingSection == section) ||
        _routeReservations.Values.Contains(section) ||
        Signals.Any(signal => signal.IsGreen && DestinationFor(signal) == section);
    private string SectionLabel(string section, string name) => IsBusy(section)
        ? $"{name}: FOGLALT"
        : IsRouteSet(section) ? $"{name}: ÚTVONAL BEÁLLÍTVA" : $"{name}: SZABAD";
    private Brush SectionBrush(string section) => IsBusy(section)
        ? Brushes.Salmon
        : IsRouteSet(section) ? Brushes.Goldenrod : Brushes.MediumSpringGreen;

    public string WestSectionLabel => SectionLabel("NYUGAT", "NYUGATI BLOKK");
    public string EastSectionLabel => SectionLabel("KELET", "KELETI BLOKK");
    public string Track1SectionLabel => SectionLabel("VÁGÁNY 1", "1. VÁGÁNY");
    public string Track2SectionLabel => SectionLabel("VÁGÁNY 2", "2. VÁGÁNY");
    public Brush WestSectionBrush => SectionBrush("NYUGAT");
    public Brush EastSectionBrush => SectionBrush("KELET");
    public Brush Track1SectionBrush => SectionBrush("VÁGÁNY 1");
    public Brush Track2SectionBrush => SectionBrush("VÁGÁNY 2");

    private void RefreshSectionIndicators()
    {
        Raise(nameof(WestSectionLabel)); Raise(nameof(WestSectionBrush));
        Raise(nameof(EastSectionLabel)); Raise(nameof(EastSectionBrush));
        Raise(nameof(Track1SectionLabel)); Raise(nameof(Track1SectionBrush));
        Raise(nameof(Track2SectionLabel)); Raise(nameof(Track2SectionBrush));
        foreach (TrackSection section in TrackSections)
        {
            Train? occupyingTrain = Trains.FirstOrDefault(train => Occupies(train, section));
            bool routeReserved = _routeLockedSections.Values.Any(locked => locked.Contains(section.Code));
            section.UpdateState(occupyingTrain != null, occupyingTrain?.Number, routeReserved);
        }
        RefreshActiveRoutePaths();
    }

    private void RefreshActiveRoutePaths()
    {
        // A zöld útvonal a lefoglalt menetet mutatja; a jelző állása ettől független.
        var pathData = _routeDestinations
            .OrderBy(route => route.Key, StringComparer.Ordinal)
            .Select(route => RoutePathData(route.Key, route.Value))
            .OfType<string>()
            .ToList();
        string signature = string.Join("|", pathData);
        if (signature == _activeRoutePathSignature) return;

        _activeRoutePathSignature = signature;
        ActiveRoutePaths.Clear();
        foreach (string data in pathData)
            ActiveRoutePaths.Add(Geometry.Parse(data));
    }

    private static string? RoutePathData(string start, string destination) => (start, destination) switch
    {
        ("N-BE", "V1-K") => "M 260,195 L 745,195",
        ("N-BE", "V2-K") => "M 260,195 L 325,195 L 415,318 L 745,318",
        ("K-BE", "V1-N") => "M 960,195 L 430,195",
        ("K-BE", "V2-N") => "M 960,195 L 830,195 L 740,318 L 430,318",
        ("V1-K", "KE-KI") => "M 745,195 L 1170,195",
        ("V2-K", "KE-KI") => "M 745,318 L 740,318 L 830,195 L 1170,195",
        ("V1-N", "NY-KI") => "M 430,195 L 28,195",
        ("V2-N", "NY-KI") => "M 430,318 L 415,318 L 325,195 L 28,195",
        _ => null
    };

    private string _systemMessage = "Szolgálat átvéve. A jelzők megállj állásban; a menetrend rögzítve.";
    public string SystemMessage { get => _systemMessage; private set => Set(ref _systemMessage, value); }

    private string _pendingRouteStatusText = "";
    public string PendingRouteStatusText
    {
        get => _pendingRouteStatusText;
        private set => Set(ref _pendingRouteStatusText, value);
    }

    private int _manualCounter = 9000;
    // A várólistában lévő vonatok még nincsenek a pályarajzon.
    private sealed record RequestedTrain(string Number, int Direction, TrainType Type,
        string Destination, double RequestedAt);
    private readonly List<RequestedTrain> _manualQueue = new();
    private readonly Dictionary<string, string> _routeReservations = new();
    private readonly Dictionary<string, string> _routeDestinations = new();
    private readonly Dictionary<string, int> _routeTracks = new();
    private readonly Dictionary<string, PendingRoute> _pendingRoutes = new();
    private readonly Dictionary<string, string> _routeWithdrawalReasons = new();
    private readonly Dictionary<string, double> _outboundBlockRequestRemaining = new();
    private string? _activeRoutePathSignature;
    private readonly Dictionary<string, HashSet<string>> _routeLockedSections = new();
    private readonly Dictionary<string, Train> _routeTrains = new();
    private readonly Dictionary<Turnout, double> _turnoutMoveRemaining = new();

    public int WaitingCount => Timetable.Count(p => !p.Spawned && p.DueSecond <= _elapsed) + _manualQueue.Count;
    public string WaitingSummary
    {
        get
        {
            int west = Timetable.Count(p => !p.Spawned && p.DueSecond <= _elapsed && p.Direction > 0)
                + _manualQueue.Count(p => p.Direction > 0);
            int east = WaitingCount - west;
            return WaitingCount == 0
                ? "Nincs menetrend szerinti vonat várakozásban."
                : $"Menetrend szerint várakozik: {west} járat nyugatról, {east} járat keletről.";
        }
    }
    private void RefreshWaitingIndicators()
    {
        Raise(nameof(WaitingCount));
        Raise(nameof(WaitingSummary));
    }

    public DispatchEngine() => Reset();

    public void Reset()
    {
        Trains.Clear();
        Signals.Clear();
        TrackSections.Clear();
        LineExits.Clear();
        LineBlocks.Clear();
        Turnouts.Clear();
        Drivers.Clear();
        Timetable.Clear();
        Journal.Clear();
        _elapsed = 0;
        _manualCounter = 9000;
        _manualQueue.Clear();
        _routeReservations.Clear();
        _routeDestinations.Clear();
        _routeTracks.Clear();
        _pendingRoutes.Clear();
        _routeWithdrawalReasons.Clear();
        _outboundBlockRequestRemaining.Clear();
        PendingRouteStatusText = "";
        _routeLockedSections.Clear();
        _routeTrains.Clear();
        ActiveRoutePaths.Clear();
        _activeRoutePathSignature = null;
        _turnoutMoveRemaining.Clear();
        RouteStartSignal = null;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        RefreshRouteSummary();
        SelectedTrain = null;
        SelectedSignal = null;
        SelectedTurnout = null;
        SelectedLineBlock = null;
        ArrivedCount = 0;
        CollisionCount = 0;
        IsRunning = true;
        SystemMessage = "Szolgálat átvéve. A jelzők megállj állásban; a menetrend rögzítve.";

        TrackSections.Add(new TrackSection("S0", "Nyugati vonal", 35, 260, null, 48, 96));
        TrackSections.Add(new TrackSection("S1", "Nyugati váltókörzet", 260, 415, null, 294, 96));
        TrackSections.Add(new TrackSection("S2", "1. vágány – nyugati szakasz", 415, 570, 0, 485, 164));
        TrackSections.Add(new TrackSection("S3", "1. vágány – keleti szakasz", 570, 745, 0, 604, 164));
        TrackSections.Add(new TrackSection("S4", "2. vágány – nyugati szakasz", 415, 570, 1, 485, 289));
        TrackSections.Add(new TrackSection("S5", "2. vágány – keleti szakasz", 570, 745, 1, 604, 289));
        TrackSections.Add(new TrackSection("S6", "Keleti váltókörzet", 745, 960, null, 796, 96));
        TrackSections.Add(new TrackSection("S7", "Keleti vonal", 960, 1180, null, 1018, 96));

        Drivers.Add(new Driver("Kovács András", "22 év gyakorlat", 1.15, "MV-101"));
        Drivers.Add(new Driver("Szabó Anna", "13 év gyakorlat", 1.10, "MV-204"));
        Drivers.Add(new Driver("Nagy Péter", "8 év gyakorlat", 0.95, "MV-116"));
        Drivers.Add(new Driver("Tóth Eszter", "18 év gyakorlat", 1.12, "MV-310"));
        Drivers.Add(new Driver("Farkas Gábor", "5 év gyakorlat", 0.90, "MV-228"));
        Drivers.Add(new Driver("Molnár Dóra", "11 év gyakorlat", 1.05, "MV-177"));
        Drivers.Add(new Driver("Varga Balázs", "16 év gyakorlat", 1.08, "MV-502"));
        Drivers.Add(new Driver("Kiss Réka", "7 év gyakorlat", 0.97, "MV-148"));

        // X értékek: megközelítési pontok -150 / 1340, bejárati jelzők 260 / 960,
        // 1./2. vágány keleti kijárat 745, nyugati kijárat 430.
        Signals.Add(new Signal("N-BE", "Nyugati bejárati jelző", 260, +1, -1, 248, 137));
        Signals.Add(new Signal("K-BE", "Keleti bejárati jelző", 960, -1, -1, 948, 137));
        Signals.Add(new Signal("V1-K", "1. vágány keleti kijárati jelző", 745, +1, 0, 733, 137));
        Signals.Add(new Signal("V2-K", "2. vágány keleti kijárati jelző", 745, +1, 1, 733, 260));
        Signals.Add(new Signal("V1-N", "1. vágány nyugati kijárati jelző", 430, -1, 0, 418, 137));
        Signals.Add(new Signal("V2-N", "2. vágány nyugati kijárati jelző", 430, -1, 1, 418, 260));

        LineExits.Add(new LineExit("NY-KI", "Nyugati vonali kijárat", "← VONAL", 14, 167));
        LineExits.Add(new LineExit("KE-KI", "Keleti vonali kijárat", "VONAL →", 1090, 167));
        LineBlocks.Add(new LineBlock("NYUGAT", "Nyugati egyvágányú blokk", "S0", -1, 120, 168));
        LineBlocks.Add(new LineBlock("KELET", "Keleti egyvágányú blokk", "S7", +1, 1022, 168));
        foreach (LineBlock block in LineBlocks)
            block.PropertyChanged += (_, change) =>
            {
                if (change.PropertyName == nameof(LineBlock.State) && HasSelectedRoute)
                    Raise(nameof(SelectedRouteSummary));
            };

        Turnouts.Add(new Turnout("W1", "Nyugati váltó", 305, 48, hardcoreDisplay: !SafetyEnabled));
        Turnouts.Add(new Turnout("W2", "Keleti váltó", 800, 48, hardcoreDisplay: !SafetyEnabled));
        SelectedSignal = Signals[0];
        SelectedTurnout = WestTurnout;

        AddPlan("S 2412", 2 * 60, +1, TrainType.Szemely, "Tiszaváros", 0);
        AddPlan("IC 502", 11 * 60, -1, TrainType.InterCity, "Hegyeshalom", 1);
        AddPlan("G 921", 27 * 60, +1, TrainType.Teher, "Rendezőpályaudvar", 2);
        AddPlan("S 2420", 38 * 60, -1, TrainType.Szemely, "Berekfalva", 3);
        AddPlan("IC 506", 52 * 60, +1, TrainType.InterCity, "Tiszaváros", 4);
        AddPlan("S 2431", 68 * 60, -1, TrainType.Szemely, "Hegyeshalom", 5);
        AddPlan("G 935", 81 * 60, -1, TrainType.Teher, "Berekfalva", 6);
        AddPlan("IC 511", 98 * 60, +1, TrainType.InterCity, "Tiszaváros", 7);
        AddPlan("S 2440", 116 * 60, +1, TrainType.Szemely, "Tiszaváros", 0);
        AddPlan("S 2445", 136 * 60, -1, TrainType.Szemely, "Hegyeshalom", 1);
        Raise(nameof(ActiveCount));
        RefreshWaitingIndicators();
        Raise(nameof(ClockText));
        Log("Forgalmi szolgálat átvéve. A jelzők alapállásban vörösek.");
        UpdateTurnoutLocks();
        RefreshSectionIndicators();
    }

    private void AddPlan(string number, int due, int direction, TrainType type, string destination, int driver)
        => Timetable.Add(new ScheduleItem(number, due, direction, type, destination, Drivers[driver]));

    public void Tick(double realSeconds)
    {
        if (!IsRunning) return;
        double dt = Math.Min(realSeconds * TimeFactor, 0.30);
        Advance(dt);
    }

    // A "+1 mp" léptetés a szüneteltetett játékban is működik.
    public void Step()
    {
        for (int i = 0; i < 20; i++) Advance(0.05);
    }

    private void Advance(double dt)
    {
        if (CollisionCount > 0 && !IsRunning) return;
        _elapsed += dt;
        Raise(nameof(ClockText));
        AdvanceTurnoutMovements(dt);
        // A már közlekedő szerelvények és távozások feldolgozása megelőzi az új belépéseket.
        foreach (var train in Trains.ToList())
            MoveTrain(train, dt);
        UpdateLineBlockOccupancy();
        UpdateActiveRouteProgress();
        ProgressRouteWithdrawals();
        DetectCollisions();
        CompleteDepartures();
        ProcessWaitingTrains();
        UpdateTurnoutLocks();
        ProgressOutboundBlockRequests(dt);
        ProgressPendingRoutes();
        RefreshSectionIndicators();
    }

    private void ProcessWaitingTrains()
    {
        if (CollisionCount > 0) return; // Baleset után ne érkezzen új vonat.

        // Menetrendi és rendkívüli vonatok közös, időrend szerinti feldolgozása.
        var due = Timetable.Where(p => !p.Spawned && p.DueSecond <= _elapsed)
            .Select(p => (Time: (double)p.DueSecond, Plan: (ScheduleItem?)p, Manual: (RequestedTrain?)null));
        var manual = _manualQueue.Select(p => (Time: p.RequestedAt,
            Plan: (ScheduleItem?)null, Manual: (RequestedTrain?)p));

        foreach (var request in due.Concat(manual).OrderBy(p => p.Time).ToList())
        {
            var plan = request.Plan;
            var custom = request.Manual;
            int direction = plan?.Direction ?? custom!.Direction;
            if (!CanSpawn(direction, out string reason))
            {
                if (plan != null && plan.Status != reason)
                {
                    plan.Status = reason;
                    Log($"{plan.Number}: {reason.ToLowerInvariant()} A nyílt vonalon várakozik.", "warning");
                }
                continue;
            }

            Driver? driver = plan?.Driver ?? Drivers.FirstOrDefault(d => d.AssignedTrain == "Szabad");
            if (driver == null || driver.AssignedTrain != "Szabad")
            {
                if (plan != null) plan.Status = "Mozdonyvezetőre vár";
                continue;
            }

            string number = plan?.Number ?? custom!.Number;
            string destination = plan?.Destination ?? custom!.Destination;
            TrainType type = plan?.Type ?? custom!.Type;
            if (plan != null)
            {
                plan.Spawned = true;
                plan.Status = "Forgalomban";
            }
            else if (custom != null) _manualQueue.Remove(custom);
            CreateTrain(number, destination, type, driver, direction);
        }
        RefreshWaitingIndicators();
    }

    /// <summary>
    /// Érkezés csak szabad bejárati szakaszra. Biztonságos üzemben
    /// a szemből távozó vonat teljes kihaladását is kivárjuk.
    /// Kikapcsolt védelemnél sem engedélyezünk egymásba megjelenést.
    /// </summary>
    private bool CanSpawn(int direction, out string reason)
    {
        string side = direction > 0 ? "nyugati" : "keleti";
        double start = SafetyEnabled
            ? direction > 0 ? 95 : 1090
            : direction > 0 ? -150 : 1340;
        if (Trains.Any(t => !t.Crashed && Math.Abs(t.X - start) < t.Length + 70))
        {
            reason = $"Vár: {side} bejárat";
            return false;
        }

        if (SafetyEnabled && Trains.Any(t => !t.Crashed && t.Direction != direction))
        {
            reason = "Vár: kihaladó vonat";
            return false;
        }

        string nextBlock = direction > 0
            ? (WestTurnout.Track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2")
            : (EastTurnout.Track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2");

        if (Signals.Any(s => s.IsGreen && DestinationFor(s) == nextBlock))
        {
            reason = "Vár: bejárat foglalt";
            return false;
        }

        // Két azonos irányból érkező vonat között maradjon megfelelő térköz.
        if (Trains.Any(t => !t.Crashed && t.Direction == direction &&
            (direction > 0 ? t.X - t.Length <= WestPoint + 18
                           : t.X + t.Length >= EastPoint - 18)))
        {
            reason = "Vár: bejárat foglalt";
            return false;
        }

        if (!SafetyEnabled && !CanEnterFromLineBlock(direction, out reason)) return false;

        reason = "";
        return true;
    }

    private bool CanEnterFromLineBlock(int direction, out string reason)
    {
        LineBlock block = LineBlocks.First(item => item.OutboundDirection == -direction);
        if (block.IsGrantedFor(direction))
        {
            reason = "";
            return true;
        }

        if (block.State == LineBlockState.Neutral && block.RequestInbound())
        {
            Log($"{block.Code}: befelé iránykérés érkezett a szomszéd állomástól.", "info");
            SystemMessage = $"{block.Code}: szomszéd állomási befelé menetkérés érkezett. Kattints a villogó blokknyílra a jóváhagyáshoz.";
            RefreshPendingRouteStatus();
        }

        reason = block.State switch
        {
            LineBlockState.InboundRequestPending => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokk befelé iránykérése jóváhagyásra vár.",
            LineBlockState.OutboundRequestPending => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokkon kifelé iránykérés van folyamatban; az ellenirány védett.",
            LineBlockState.OutboundGranted => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokk kifelé engedélyezett, az ellenirány védett.",
            LineBlockState.InboundGranted => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokk már egy befelé tartó menethez van engedélyezve.",
            LineBlockState.OutboundOccupied => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokk kifelé foglalt; az ellenirány védett.",
            LineBlockState.InboundOccupied => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokk befelé foglalt.",
            _ => $"{block.TrackSectionCode}: a {block.Code.ToLowerInvariant()} blokkirány engedélyezésre vár."
        };
        return false;
    }

    public void SelectLineBlockOnMap(LineBlock? block)
    {
        if (SafetyEnabled || block == null) return;
        if (block.IsIncomingRequest)
        {
            SelectedLineBlock = block;
            SystemMessage = $"{block.Code}: befelé menetkérés kijelölve. A felső parancsterületen hagyható jóvá.";
            return;
        }

        SelectedLineBlock = null;
        if (block.State == LineBlockState.Neutral)
        {
            RequestOutboundBlockDirection(block);
            return;
        }

        if (block.State is LineBlockState.OutboundRequestPending or LineBlockState.OutboundGranted)
        {
            if (IsTrackSectionOccupied(block.TrackSectionCode) || _routeReservations.ContainsValue(block.Code))
            {
                SystemMessage = $"{block.Code}: foglalt blokk vagy lezárt kijárati menet miatt az irány nem vonható vissza.";
                return;
            }

            _outboundBlockRequestRemaining.Remove(block.Code);
            block.Clear();
            SystemMessage = $"{block.Code}: a fel nem használt kifelé menetirány visszavonva.";
            Log(SystemMessage);
            RefreshPendingRouteStatus();
            ProcessWaitingTrains();
            return;
        }

        SystemMessage = $"{block.Code}: {block.StateText}.";
    }

    private void RequestOutboundBlockDirection(LineBlock block)
    {
        if (SafetyEnabled) return;
        if (IsTrackSectionOccupied(block.TrackSectionCode))
        {
            SystemMessage = $"{block.TrackSectionCode}: a vonal foglalt, a {block.Code.ToLowerInvariant()} blokkon nem kérhető kifelé irány.";
            return;
        }
        if (!block.RequestOutbound())
        {
            SystemMessage = $"{block.Code}: a blokk már nem semleges; {block.StateText.ToLowerInvariant()}.";
            return;
        }

        _outboundBlockRequestRemaining[block.Code] = 1.5;
        Log($"{block.Code}: kifelé menetirány-kérés elküldve a szomszéd állomásnak.", "info");
        SystemMessage = $"{block.Code}: kifelé menetirány-kérés elküldve; szomszéd állomási visszaigazolásra vár.";
        RefreshPendingRouteStatus();
    }

    public void ApproveSelectedBlockRequest()
    {
        if (SafetyEnabled || SelectedLineBlock is not { IsIncomingRequest: true } block) return;
        if (!block.GrantPendingRequest()) return;

        SelectedLineBlock = null;
        Log($"{block.Code}: befelé menetirány-kérés jóváhagyva.", "success");
        SystemMessage = $"{block.Code}: befelé menetirány jóváhagyva. A szomszéd felől érkező vonat behaladhat.";
        RefreshPendingRouteStatus();
        ProcessWaitingTrains();
    }

    private void ProgressOutboundBlockRequests(double dt)
    {
        if (SafetyEnabled)
        {
            _outboundBlockRequestRemaining.Clear();
            return;
        }

        bool grantedAny = false;
        foreach (var (code, remaining) in _outboundBlockRequestRemaining.ToList())
        {
            LineBlock? block = LineBlocks.FirstOrDefault(item => item.Code == code);
            if (block == null || block.State != LineBlockState.OutboundRequestPending)
            {
                _outboundBlockRequestRemaining.Remove(code);
                continue;
            }
            if (IsTrackSectionOccupied(block.TrackSectionCode)) continue;

            double next = remaining - dt;
            if (next > 0)
            {
                _outboundBlockRequestRemaining[code] = next;
                continue;
            }

            block.GrantPendingRequest();
            _outboundBlockRequestRemaining.Remove(code);
            Log($"{block.Code}: kifelé menetirány jóváhagyva a szomszéd állomás által.", "success");
            SystemMessage = $"{block.Code}: kifelé menetirány jóváhagyva.";
            grantedAny = true;
        }

        if (grantedAny)
        {
            RefreshPendingRouteStatus();
            ProgressPendingRoutes();
        }
    }

    public void AddManualTrain(int direction, TrainType type)
    {
        if (_manualQueue.Count >= 16)
        {
            Log("A rendkívüli vonatok várólistája megtelt (16 járat).", "warning");
            SystemMessage = "A rendkívüli várólista megtelt.";
            return;
        }
        string number = $"R {++_manualCounter}";
        _manualQueue.Add(new RequestedTrain(number, direction, type,
            direction > 0 ? "Keleti végállomás" : "Nyugati végállomás", _elapsed));
        Log($"{number}: rendkívüli menet rögzítve, a nyílt vonalon vár a belépésre.", "info");
        SystemMessage = $"{number} felvéve a várakozási sorba. Csak szabad bevezető szakaszra lép be.";
        ProcessWaitingTrains();
    }

    private void CreateTrain(string number, string destination, TrainType type, Driver driver, int direction)
    {
        double start = SafetyEnabled
            ? direction > 0 ? 95 : 1090
            : direction > 0 ? -150 : 1340;
        var train = new Train(number, destination, type, driver, direction, start, hardcore: !SafetyEnabled);
        driver.AssignedTrain = number;
        driver.RadioStatus = "Bejelentkezett, közlekedési engedélyre vár";
        Trains.Add(train);
        SelectedTrain ??= train;
        Raise(nameof(ActiveCount));
        RefreshSectionIndicators();
        Log($"{number} ({train.KindText}) belépett {(direction > 0 ? "nyugatról" : "keletről")}. Vezető: {driver.Name}.", "success");
    }

    public void SetSignal(Signal? signal, bool green)
    {
        if (signal == null) return;
        if (signal.IsGreen == green) return;
        if (SafetyEnabled)
        {
            if (green && !CanClearSignal(signal, out string arcadeReason))
            {
                Log($"{signal.Code}: szabad jelzés elutasítva. {arcadeReason}", "warning");
                SystemMessage = $"Vágányút nem állítható: {arcadeReason}";
                return;
            }

            signal.IsGreen = green;
            UpdateTurnoutLocks();
            RefreshSectionIndicators();
            if (green)
            {
                Log($"{signal.Code} szabadra állítva → {DestinationFor(signal)}.", "success");
                SystemMessage = $"{signal.Code}: SZABAD. A vágányút ellenőrzött.";
            }
            else
            {
                Log($"{signal.Code}: MEGÁLLJ jelzés.");
                SystemMessage = $"{signal.Code} vörösre állítva.";
            }
            RefreshRouteSummary();
            return;
        }

        if (green && !_pendingRoutes.ContainsKey(signal.Code))
        {
            SystemMessage = $"{signal.Code}: szabad jelzés csak kijelölt és ellenőrzött vágányút után kérhető.";
            Log($"{signal.Code}: közvetlen szabadra állítás elutasítva; előbb Start–Cél vágányutat kell beállítani.", "warning");
            return;
        }
        if (green && !CanClearSignal(signal, out string reason))
        {
            Log($"{signal.Code}: a vágányút nem állítható be. {reason}", "warning");
            SystemMessage = $"Vágányút-kérés elutasítva: {reason}";
            return;
        }
        signal.IsGreen = green;
        UpdateTurnoutLocks();
        RefreshSectionIndicators();
        if (green)
        {
            Log($"{signal.Code}: szabad jelzés. {DestinationFor(signal)}.", SafetyEnabled ? "success" : "info");
            SystemMessage = SafetyEnabled
                ? $"{signal.Code}: szabad jelzés, ellenőrzött vágányút ({DestinationFor(signal)})."
                : $"{signal.Code}: szabad jelzés kiadva. {DestinationFor(signal)}. Kézi ellenőrzés.";
        }
        else
        {
            Log($"{signal.Code}: Jelző Megállj! parancs végrehajtva. A vágányút lezárása külön marad.");
            SystemMessage = $"{signal.Code}: Megállj! A vágányút lezárása külön művelet.";
        }
        RefreshRouteSummary();
    }

    public bool CanStartRouteAt(Signal? signal) => signal != null &&
        (signal.Code is "N-BE" or "K-BE" or "V1-K" or "V2-K" or "V1-N" or "V2-N") &&
        !signal.IsGreen && !_routeReservations.ContainsKey(signal.Code);

    public bool CanUseAsRouteDestination(Signal? destination)
    {
        if (RouteStartSignal == null || destination == null || SelectedRouteDestinationCode != null) return false;
        if (IsRouteWithdrawalStartSelected)
            return _routeDestinations.TryGetValue(RouteStartSignal.Code, out string? routeDestination) &&
                routeDestination == destination.Code;
        return TryCreateRoutePlan(RouteStartSignal, destination.Code, out _, out _);
    }

    public bool CanUseAsLineExit(LineExit? lineExit)
    {
        if (RouteStartSignal == null || lineExit == null || SelectedRouteDestinationCode != null) return false;
        if (IsRouteWithdrawalStartSelected)
            return _routeDestinations.TryGetValue(RouteStartSignal.Code, out string? routeDestination) &&
                routeDestination == lineExit.Code;
        return TryCreateRoutePlan(RouteStartSignal, lineExit.Code, out _, out _);
    }

    public void SelectSignalOnMap(Signal? signal)
    {
        if (signal == null) return;
        SelectedSignal = signal;

        if (RouteStartSignal == null || SelectedRouteDestinationCode != null)
        {
            if (SelectActiveRouteForWithdrawal(signal)) return;
            if (CanStartRouteAt(signal))
            {
                SetRouteStart(signal);
                return;
            }
            SystemMessage = $"{signal.Code}: ez a jelző most nem választható vágányút-kezdőpontnak.";
            return;
        }

        if (signal == RouteStartSignal)
        {
            CancelRouteStart();
            return;
        }

        if (CanUseAsRouteDestination(signal))
        {
            SelectRouteDestination(signal.Code);
            return;
        }

        if (SelectActiveRouteForWithdrawal(signal)) return;

        if (CanStartRouteAt(signal))
        {
            SetRouteStart(signal);
            return;
        }

        SystemMessage = $"{signal.Code}: nem választható cél ehhez a kezdőponthoz. Kattints egy kékkel kiemelt célra.";
    }

    private bool SelectActiveRouteForWithdrawal(Signal signal)
    {
        if (!_routeReservations.ContainsKey(signal.Code)) return false;
        RouteStartSignal = signal;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        SelectedSignal = signal;
        SystemMessage = $"{signal.Code}: aktív vágányút kijelölve. Kattints a hozzá tartozó célpontra a visszavonáshoz.";
        return true;
    }

    public void SelectLineExitOnMap(LineExit? lineExit)
    {
        if (lineExit == null) return;
        if (!CanUseAsLineExit(lineExit))
        {
            SystemMessage = RouteStartSignal == null
                ? "Előbb kattints egy kijárati jelzőre a vágányrajzon."
                : $"{lineExit.Code}: ez a vonali kijárat nem érhető el a kijelölt kezdőpontból.";
            return;
        }
        SelectRouteDestination(lineExit.Code);
    }

    private void SelectRouteDestination(string destinationCode)
    {
        SelectedRouteDestinationCode = destinationCode;
        IsRouteCommandArmed = false;
        SystemMessage = $"{RouteStartSignal!.Code} → {destinationCode}: cél kiválasztva. Válassz vágányút-parancsot a jobb felső részen.";
    }

    public bool SetRouteStart(Signal? signal)
    {
        if (!CanStartRouteAt(signal))
        {
            SystemMessage = "Startként csak Megállj! állású, másik vágányútban nem érintett jelző választható.";
            return false;
        }

        RouteStartSignal = signal;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        SelectedSignal = signal;
        Log($"{signal!.Code}: a vágányút kezdőpontja kijelölve.", "info");
        SystemMessage = $"{signal.Code}: kezdőpont kijelölve. A választható célok kéken kiemelve.";
        return true;
    }

    public void CancelRouteStart()
    {
        RouteStartSignal = null;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        SystemMessage = "A vágányút kijelölése törölve.";
    }

    public bool HasRouteFor(Signal? signal) => signal != null &&
        (_routeReservations.ContainsKey(signal.Code) || _routeDestinations.ContainsValue(signal.Code));

    public void PrepareTrainRouteCommand()
    {
        if (!HasSelectedRoute)
        {
            SystemMessage = "Előbb jelölj ki kezdőpontot és célpontot a vágányrajzon.";
            return;
        }
        IsRouteCommandArmed = true;
        SystemMessage = $"{SelectedRouteSummary}: vágányút-parancs előkészítve. Küldd el a jobb felső parancsterületről.";
    }

    public bool SendTrainRouteCommand()
    {
        if (!IsRouteCommandArmed || RouteStartSignal == null || SelectedRouteDestinationCode == null)
        {
            SystemMessage = "Nincs elküldésre előkészített vágányút-parancs.";
            return false;
        }
        if (!RequestRoute(RouteStartSignal, SelectedRouteDestinationCode)) return false;

        RouteStartSignal = null;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        UpdateRouteRoles();
        RefreshRouteSummary();
        return true;
    }

    public void WithdrawSelectedRouteCommand()
    {
        if (SafetyEnabled || !IsSelectedRouteWithdrawal || RouteStartSignal == null)
        {
            SystemMessage = "Visszavonáshoz Hardcore módban jelöld ki egy aktív vágányút kezdő- és célpontját.";
            return;
        }

        BeginRouteWithdrawal(RouteStartSignal.Code);
    }

    private void BeginRouteWithdrawal(string startCode)
    {
        if (SafetyEnabled || !_routeReservations.ContainsKey(startCode)) return;
        Signal? start = Signals.FirstOrDefault(signal => signal.Code == startCode);
        if (start == null) return;

        string destinationCode = _routeDestinations.GetValueOrDefault(startCode, "?");
        _routeWithdrawalReasons[startCode] = "A jelző Megállj! állásban; a lezárás biztonságos feloldásra vár.";
        if (start.IsGreen) SetSignal(start, false);
        SystemMessage = $"{startCode} → {destinationCode}: a jelző Megállj! állásban. A vágányút lezárása a biztonságos feloldásig fennmarad.";
        Log($"{startCode} → {destinationCode}: vágányút-visszavonás kérve; a lezárás a biztonságos feloldásig fennmarad.", "warning");

        RouteStartSignal = null;
        SelectedRouteDestinationCode = null;
        IsRouteCommandArmed = false;
        UpdateRouteRoles();
        RefreshRouteSummary();
        RefreshPendingRouteStatus();
        ProgressRouteWithdrawals();
    }

    private bool ProgressRouteWithdrawals()
    {
        bool releasedAny = false;
        foreach (string startCode in _routeWithdrawalReasons.Keys.ToList())
        {
            if (!_routeReservations.ContainsKey(startCode))
            {
                _routeWithdrawalReasons.Remove(startCode);
                continue;
            }

            Signal? start = Signals.FirstOrDefault(signal => signal.Code == startCode);
            if (start == null) continue;

            if (_routeTrains.TryGetValue(startCode, out Train? enteredTrain))
            {
                string[] occupiedRouteSections = [];
                if (_routeLockedSections.TryGetValue(startCode, out HashSet<string>? lockedRouteSections))
                    occupiedRouteSections = lockedRouteSections.Where(IsTrackSectionOccupied).ToArray();

                _routeWithdrawalReasons[startCode] = occupiedRouteSections.Length > 0
                    ? $"{string.Join(", ", occupiedRouteSections)} foglalt; a vonat teljes kiürülésére és az útoldásra vár."
                    : enteredTrain.Crashed
                        ? $"A(z) {enteredTrain.Number} balesetes vonat miatt a lezárás fennmarad."
                        : "A vonat már belépett; a vágányút oldási feltételére vár.";
                continue;
            }

            if (_pendingRoutes.TryGetValue(startCode, out PendingRoute? pendingRoute) &&
                pendingRoute.Turnout is { } turnout && (turnout.IsMoving || turnout.Track != pendingRoute.TargetTrack))
            {
                string section = GetTurnoutSectionCode(turnout);
                _routeWithdrawalReasons[startCode] = turnout.IsMoving
                    ? $"{section}: a {turnout.Code} váltó állításának befejezésére vár."
                    : $"{section}: a {turnout.Code} váltó végállásának visszajelzésére vár.";
                continue;
            }

            Train? approaching = Trains.FirstOrDefault(train => IsApproaching(train, start) &&
                (train.Speed > 0.5 || train.IgnoreNextRed));
            if (approaching != null)
            {
                _routeWithdrawalReasons[startCode] = $"{approaching.Number} vonat közelít a vörös {startCode} jelzőhöz; a megállásáig a lezárás fennmarad.";
                continue;
            }

            string[] occupiedSections = [];
            if (_routeLockedSections.TryGetValue(startCode, out HashSet<string>? lockedSections))
                occupiedSections = lockedSections.Where(IsTrackSectionOccupied).ToArray();
            if (occupiedSections.Length > 0)
            {
                _routeWithdrawalReasons[startCode] = $"{string.Join(", ", occupiedSections)} foglalt; a vonat vége még nem ürítette ki a szakaszt.";
                continue;
            }

            if (start.IsGreen)
            {
                SetSignal(start, false);
                continue;
            }

            RemoveActiveRoute(startCode);
            releasedAny = true;
        }

        if (releasedAny)
        {
            UpdateTurnoutLocks();
            UpdateRouteRoles();
            RefreshRouteSummary();
            RefreshSectionIndicators();
        }
        else
        {
            RefreshPendingRouteStatus();
        }

        return releasedAny;
    }

    public void CancelSelectedRouteCommand()
    {
        CancelRouteStart();
    }

    private bool RequestRoute(Signal start, string destinationCode)
    {
        if (!TryCreateRoutePlan(start, destinationCode, out PendingRoute? plan, out string reason))
        {
            SystemMessage = reason;
            Log($"{start.Code}: vágányút-parancs elutasítva. {reason}", "warning");
            return false;
        }
        PendingRoute routePlan = plan!;

        if (ExitBlockWaitReason(start) is string blockReasonForExit)
        {
            SystemMessage = $"{start.Code} → {destinationCode}: {blockReasonForExit}";
            Log(SystemMessage, "warning");
            return false;
        }

        if (!SafetyEnabled && routePlan.RequiresClearTrack && IsBusy(routePlan.Section))
        {
            SystemMessage = $"{start.Code} → {destinationCode}: a fogadó {routePlan.Section} foglalt; a vágányút nem lett lefoglalva.";
            Log($"{start.Code} → {destinationCode}: vágányút elutasítva, a fogadóvágány ({routePlan.Section}) foglalt.", "warning");
            return false;
        }

        HashSet<string> requestedSections = routePlan.RouteSections.ToHashSet(StringComparer.Ordinal);
        var conflictingRoute = _routeLockedSections.FirstOrDefault(route =>
            route.Value.Overlaps(requestedSections));
        if (!string.IsNullOrEmpty(conflictingRoute.Key))
        {
            string blockedSections = string.Join(", ", conflictingRoute.Value.Intersect(requestedSections));
            SystemMessage = $"A kért vágányút szakaszai már le vannak zárva: {blockedSections}.";
            Log($"{start.Code} → {destinationCode}: vágányút elutasítva, közös lezárt szakasz: {blockedSections}.", "warning");
            return false;
        }

        UpdateTurnoutLocks();
        if (routePlan.Turnout is { } turnout && (turnout.IsLocked || turnout.IsMoving))
        {
            string blockReason = TurnoutBlockReason(turnout);
            SystemMessage = $"{start.Code} → {destinationCode}: vágányút elutasítva. {blockReason}";
            Log($"{start.Code} → {destinationCode}: vágányút elutasítva. {blockReason}", "warning");
            return false;
        }

        if (routePlan.Turnout is { } point && point.Track != routePlan.TargetTrack)
        {
            if (!point.BeginMovement(routePlan.TargetTrack))
            {
                SystemMessage = $"{point.Code}: a kért vágányút váltója nem indítható.";
                return false;
            }
            _turnoutMoveRemaining[point] = TurnoutTravelSeconds;
            Log($"{point.Code}: vágányút miatt állítás indul: {point.RouteText} helyett {(routePlan.TargetTrack == 0 ? "egyenes" : "kitérő")}.", "info");
        }

        _routeReservations[start.Code] = routePlan.Section;
        _routeDestinations[start.Code] = destinationCode;
        _routeTracks[start.Code] = routePlan.Track;
        _pendingRoutes[start.Code] = routePlan;
        _routeLockedSections[start.Code] = requestedSections;
        UpdateTurnoutLocks();
        UpdateRouteRoles();
        RefreshSectionIndicators();
        RefreshRouteSummary();
        Log($"{start.Code} → {destinationCode}: vonatvágányút-parancs elküldve.", "info");
        SystemMessage = $"{start.Code} → {destinationCode}: út felépítése folyamatban. A váltóállás és a szakaszszabadság ellenőrzése következik.";
        ProgressPendingRoutes();
        return true;
    }

    private bool TryCreateRoutePlan(Signal start, string destinationCode, out PendingRoute? plan, out string reason)
    {
        plan = null;
        if (destinationCode == start.Code)
        {
            reason = "A célpont nem választható.";
            return false;
        }

        if (start.Code == "N-BE" && (destinationCode is "V1-K" or "V2-K"))
        {
            int track = Signals.First(signal => signal.Code == destinationCode).Track;
            plan = new PendingRoute(start, destinationCode, WestTurnout, track,
                track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2", track, true,
                track == 0 ? ["S1", "S2", "S3"] : ["S1", "S4", "S5"]);
        }
        else if (start.Code == "K-BE" && (destinationCode is "V1-N" or "V2-N"))
        {
            int track = Signals.First(signal => signal.Code == destinationCode).Track;
            plan = new PendingRoute(start, destinationCode, EastTurnout, track,
                track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2", track, true,
                track == 0 ? ["S6", "S3", "S2"] : ["S6", "S5", "S4"]);
        }
        else if ((start.Code is "V1-K" or "V2-K") && destinationCode == "KE-KI")
            plan = new PendingRoute(start, destinationCode, EastTurnout, start.Track,
                "KELET", start.Track, false, ["S6", "S7"]);
        else if ((start.Code is "V1-N" or "V2-N") && destinationCode == "NY-KI")
            plan = new PendingRoute(start, destinationCode, WestTurnout, start.Track,
                "NYUGAT", start.Track, false, ["S1", "S0"]);

        if (plan == null)
        {
            reason = $"A(z) {start.Code} jelzőtől a(z) {destinationCode} célpontig nincs érvényes vágányút.";
            return false;
        }

        reason = "";
        return true;
    }

    private void ProgressPendingRoutes()
    {
        foreach (var (code, route) in _pendingRoutes.ToList())
        {
            if (_routeWithdrawalReasons.ContainsKey(code))
            {
                route.WaitingReason = "";
                continue;
            }

            string? waitingReason = null;
            if (route.Turnout is { } point)
            {
                string turnoutSection = GetTurnoutSectionCode(point);
                if (point.IsMoving)
                    waitingReason = $"{turnoutSection}: a {point.Code} váltó állítás alatt van.";
                else if (point.Track != route.TargetTrack)
                    waitingReason = $"{turnoutSection}: a {point.Code} váltó még nem igazolta a kért állást.";
            }
            if (waitingReason == null && IsBusy(route.Section))
                waitingReason = $"{route.Section} foglalt.";
            string destinationTrack = route.Track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2";
            if (waitingReason == null && route.RequiresClearTrack && IsBusy(destinationTrack))
                waitingReason = $"{destinationTrack} foglalt.";
            if (waitingReason == null && !CanClearSignal(route.Start, out string routeReason))
                waitingReason = routeReason;
            if (waitingReason != null)
            {
                route.WaitingReason = waitingReason;
                continue;
            }

            route.WaitingReason = "";
            SetSignal(route.Start, true);
            if (route.Start.IsGreen) _pendingRoutes.Remove(code);
        }
        UpdateRouteRoles();
        RefreshRouteSummary();
        RefreshPendingRouteStatus();
    }

    private void RefreshPendingRouteStatus()
    {
        IEnumerable<string> pendingReasons = _pendingRoutes.Values
            .Where(route => !string.IsNullOrWhiteSpace(route.WaitingReason))
            .Select(route => $"{route.Start.Code} → {route.DestinationCode}: {route.WaitingReason}");
        IEnumerable<string> withdrawalReasons = _routeWithdrawalReasons.Select(withdrawal =>
            $"{withdrawal.Key} → {_routeDestinations.GetValueOrDefault(withdrawal.Key, "?")}: {withdrawal.Value}");
        IEnumerable<string> blockRequests = LineBlocks
            .Where(block => block.IsRequestPending)
            .Select(block => block.State == LineBlockState.InboundRequestPending
                ? $"{block.TrackSectionCode}: {block.Code} befelé iránykérés jóváhagyásra vár."
                : $"{block.TrackSectionCode}: {block.Code} kifelé iránykérés a szomszéd visszaigazolására vár.");
        PendingRouteStatusText = string.Join("   •   ", pendingReasons.Concat(withdrawalReasons).Concat(blockRequests));
        Raise(nameof(HasPendingIncomingBlockRequest));
    }

    private void UpdateRouteRoles()
    {
        foreach (var signal in Signals) signal.RouteRole = "";
        if (RouteStartSignal != null) RouteStartSignal.RouteRole = "START";
        foreach (var (startCode, destinationCode) in _routeDestinations)
        {
            Signal? start = Signals.FirstOrDefault(signal => signal.Code == startCode);
            if (start != null) start.RouteRole = "ÚTVONAL";
            Signal? destination = Signals.FirstOrDefault(signal => signal.Code == destinationCode);
            if (destination != null) destination.RouteRole = "CÉL";
        }
        Raise(nameof(IsSelectedRouteWithdrawal));
    }

    private void RefreshRouteSummary()
    {
        if (RouteStartSignal != null)
        {
            RouteSummary = SelectedRouteDestinationCode == null
                ? $"KEZDŐPONT: {RouteStartSignal.Code}  →  válassz kéken jelölt célpontot"
                : $"KIJELÖLT VÁGÁNYÚT: {RouteStartSignal.Code}  →  {SelectedRouteDestinationCode}";
            return;
        }

        if (_routeReservations.Count == 0)
        {
            RouteSummary = "NINCS KIJELÖLT VÁGÁNYÚT";
            return;
        }

        RouteSummary = string.Join("    |    ", _routeReservations.Select(route =>
        {
            string destination = _routeDestinations.GetValueOrDefault(route.Key, "?");
            string state = _routeTrains.ContainsKey(route.Key)
                ? "VONAT A MENETBEN"
                : _pendingRoutes.ContainsKey(route.Key)
                    ? "BEÁLLÍTÁS FOLYAMATBAN"
                    : Signals.FirstOrDefault(signal => signal.Code == route.Key)?.IsGreen == true
                    ? "LEZÁRVA / JELZŐ SZABAD"
                    : "LEZÁRVA / MEGÁLLJ";
            return $"{route.Key} → {destination}   {state}";
        }));
    }

    private void AdvanceTurnoutMovements(double dt)
    {
        foreach (var (turnout, remaining) in _turnoutMoveRemaining.ToList())
        {
            double next = remaining - dt;
            if (next > 0)
            {
                _turnoutMoveRemaining[turnout] = next;
                continue;
            }

            turnout.ConfirmMovement();
            _turnoutMoveRemaining.Remove(turnout);
            Log($"{turnout.Code}: végállás igazolva, {turnout.RouteText}.", "success");
            SystemMessage = $"{turnout.Code}: az új váltóállás visszajelentve: {turnout.RouteText}.";
        }
        UpdateTurnoutLocks();
    }

    private string? ExitBlockWaitReason(Signal signal)
    {
        if (SafetyEnabled || signal.Track < 0) return null;
        LineBlock block = LineBlocks.First(item => item.OutboundDirection == signal.Direction);
        if (block.IsGrantedFor(signal.Direction)) return null;
        return $"{block.TrackSectionCode} ({block.Code}): {block.StateText}. A kijárathoz szabad blokk és jóváhagyott kifelé menetirány szükséges.";
    }

    private bool CanClearSignal(Signal signal, out string reason)
    {
        string destination = DestinationFor(signal);
        if (signal.Track >= 0)
        {
            Turnout point = signal.Direction > 0 ? EastTurnout : WestTurnout;
            if (point.Track != signal.Track)
            {
                reason = SafetyEnabled
                    ? $"{point.Code} váltó nem a {signal.Track + 1}. vágányra áll."
                    : $"{GetTurnoutSectionCode(point)}: {point.Code} váltó nem a {signal.Track + 1}. vágányra áll.";
                return false;
            }
        }

        if (ExitBlockWaitReason(signal) is string blockReason)
        {
            reason = blockReason;
            return false;
        }

        if (Trains.Any(t => Occupies(t, destination) || t.PendingSection == destination))
        {
            reason = $"{destination} szakasz foglalt vagy foglalás alatt áll.";
            return false;
        }

        bool destinationAlreadySet = SafetyEnabled
            ? Signals.Any(other => other != signal && other.IsGreen && DestinationFor(other) == destination)
            : _routeReservations.Any(route => route.Key != signal.Code && route.Value == destination);
        if (destinationAlreadySet)
        {
            reason = SafetyEnabled
                ? "Másik szabad jelző ugyanarra a szakaszra vezet."
                : $"{destination}: másik menet vágányútja már le van zárva erre a szakaszra.";
            return false;
        }
        reason = "";
        return true;
    }

    private static bool IsApproaching(Train train, Signal signal)
    {
        if (train.Crashed || train.Direction != signal.Direction) return false;
        double distance = train.Direction * (signal.Position - train.X);
        return distance >= 0 && distance <= 600;
    }

    public void ReleaseRoute(Signal? signal)
    {
        if (signal == null) return;
        string? startCode = _routeReservations.ContainsKey(signal.Code)
            ? signal.Code
            : _routeDestinations.FirstOrDefault(route => route.Value == signal.Code).Key;
        if (string.IsNullOrEmpty(startCode) || !_routeReservations.TryGetValue(startCode, out string? section)) return;

        Signal? start = Signals.FirstOrDefault(candidate => candidate.Code == startCode);
        bool pending = _pendingRoutes.ContainsKey(startCode);
        if (start == null) return;
        if (!SafetyEnabled)
        {
            BeginRouteWithdrawal(startCode);
            return;
        }
        if (start.IsGreen || Trains.Any(train => IsApproaching(train, start)) ||
            (!pending && IsBusy(section)))
        {
            SystemMessage = $"{start.Code}: a vágányút még nem oldható fel; vonat közelít, a jelző szabad vagy a szakasz foglalt.";
            Log($"{start.Code}: vágányútoldás elutasítva, a menet még veszélyeztetett.", "warning");
            return;
        }

        string destinationCode = _routeDestinations.GetValueOrDefault(startCode, "?");
        _pendingRoutes.Remove(startCode);
        _routeReservations.Remove(startCode);
        _routeDestinations.Remove(startCode);
        _routeTracks.Remove(startCode);
        _routeLockedSections.Remove(startCode);
        _routeTrains.Remove(startCode);
        RefreshPendingRouteStatus();
        UpdateTurnoutLocks();
        UpdateRouteRoles();
        RefreshSectionIndicators();
        RefreshRouteSummary();
        SystemMessage = $"{start.Code} → {destinationCode}: vágányút felszabadult.";
        Log($"{start.Code} → {destinationCode}: vágányút felszabadult.");
    }

    private string DestinationFor(Signal s) => s.Code switch
    {
        "N-BE" => WestTurnout.Track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2",
        "K-BE" => EastTurnout.Track == 0 ? "VÁGÁNY 1" : "VÁGÁNY 2",
        "V1-N" or "V2-N" => "NYUGAT",
        "V1-K" or "V2-K" => "KELET",
        _ => "ISMERETLEN"
    };

    private static bool Occupies(Train t, string section)
    {
        double tail = t.X - t.Direction * t.Length;
        double min = Math.Min(t.X, tail);
        double max = Math.Max(t.X, tail);
        return section switch
        {
            "NYUGAT" => min < WestPoint && max > 35,
            "KELET" => max > EastPoint && min < 1180,
            "VÁGÁNY 1" => t.Track == 0 && max > WestPoint && min < EastPoint,
            "VÁGÁNY 2" => t.Track == 1 && max > WestPoint && min < EastPoint,
            _ => false
        };
    }

    private static bool Occupies(Train train, TrackSection section)
    {
        if (section.Track.HasValue && train.Track != section.Track.Value) return false;
        double tail = train.X - train.Direction * train.Length;
        double min = Math.Min(train.X, tail);
        double max = Math.Max(train.X, tail);
        return min < section.EndPosition && max > section.StartPosition;
    }

    private string GetTurnoutSectionCode(Turnout turnout) =>
        ReferenceEquals(turnout, WestTurnout) ? "S1" : "S6";

    private bool IsTrackSectionOccupied(string sectionCode)
    {
        TrackSection? section = TrackSections.FirstOrDefault(item => item.Code == sectionCode);
        return section != null && Trains.Any(train => Occupies(train, section));
    }

    private void UpdateLineBlockOccupancy()
    {
        if (SafetyEnabled) return;

        bool changed = false;
        foreach (LineBlock block in LineBlocks)
        {
            Train? occupyingTrain = Trains.FirstOrDefault(train =>
                TrackSections.FirstOrDefault(section => section.Code == block.TrackSectionCode) is { } section &&
                Occupies(train, section));
            if (occupyingTrain != null)
            {
                if (!block.IsOccupied || block.FlowDirection != occupyingTrain.Direction)
                {
                    block.MarkOccupied(occupyingTrain.Direction);
                    Log($"{block.Code}: a blokk a vonat teljes hosszával foglalt.", "warning");
                    changed = true;
                }
            }
            else if (block.IsOccupied)
            {
                block.Clear();
                Log($"{block.Code}: a vonat teljesen kiürítette az egyvágányú blokkot.", "success");
                changed = true;
            }
        }

        if (changed) RefreshPendingRouteStatus();
    }

    private string TurnoutBlockReason(Turnout turnout)
    {
        string sectionCode = GetTurnoutSectionCode(turnout);
        if (turnout.IsMoving)
            return $"{sectionCode}: a {turnout.Code} váltó állítás alatt van.";
        if (_routeLockedSections.Values.Any(locked => locked.Contains(sectionCode)))
            return $"{sectionCode} lezárt: egy beállított vágányút tartja lezárva.";
        if (IsTrackSectionOccupied(sectionCode))
            return $"{sectionCode} foglalt: a vonat teljes hossza még érinti a váltókörzetet.";
        return $"{sectionCode}: a {turnout.Code} váltó védelmi retesze aktív.";
    }

    private void UpdateActiveRouteProgress()
    {
        bool changed = false;
        foreach (var (startCode, train) in _routeTrains.ToList())
        {
            if (!_routeLockedSections.TryGetValue(startCode, out HashSet<string>? lockedSections)) continue;

            // Hardcore bejáratnál a menet a váltókörzet kiürítésekor oldjon fel.
            // A fogadóvágány foglaltságát ettől függetlenül a vonat helyzete mutatja.
            bool isHardcoreEntry = !SafetyEnabled &&
                (startCode == "N-BE" || startCode == "K-BE");
            if (isHardcoreEntry)
            {
                string throatCode = startCode == "N-BE" ? "S1" : "S6";
                TrackSection? throat = TrackSections.FirstOrDefault(section => section.Code == throatCode);
                if (throat != null)
                {
                    bool tailClearedThroat = train.Direction > 0
                        ? train.X - train.Length >= throat.EndPosition
                        : train.X + train.Length <= throat.StartPosition;
                    if (!tailClearedThroat) continue;

                    RemoveActiveRoute(startCode);
                    changed = true;
                    Log($"{startCode}: bejárati vágányút feloldva, a vonat vége kiért a váltókörzetből.", "success");
                    continue;
                }
            }

            foreach (string sectionCode in lockedSections.ToList())
            {
                TrackSection? section = TrackSections.FirstOrDefault(item => item.Code == sectionCode);
                if (section == null) continue;

                bool tailCleared = train.Direction > 0
                    ? train.X - train.Length >= section.EndPosition
                    : train.X + train.Length <= section.StartPosition;
                if (tailCleared) changed |= lockedSections.Remove(sectionCode);
            }

            if (lockedSections.Count != 0) continue;
            RemoveActiveRoute(startCode);
            changed = true;
        }

        if (!changed) return;
        UpdateTurnoutLocks();
        UpdateRouteRoles();
        RefreshRouteSummary();
        RefreshSectionIndicators();
    }

    private void RemoveActiveRoute(string startCode)
    {
        string destinationCode = _routeDestinations.GetValueOrDefault(startCode, "?");
        bool wasWithdrawal = _routeWithdrawalReasons.Remove(startCode);
        _routeLockedSections.Remove(startCode);
        _routeReservations.Remove(startCode);
        _routeDestinations.Remove(startCode);
        _routeTracks.Remove(startCode);
        _pendingRoutes.Remove(startCode);
        _routeTrains.Remove(startCode);
        RefreshPendingRouteStatus();
        if (wasWithdrawal)
        {
            SystemMessage = $"{startCode} → {destinationCode}: a visszavont vágányút lezárása felszabadult.";
            Log($"{startCode} → {destinationCode}: a visszavont vágányút lezárása felszabadult.", "success");
        }
    }

    public void ToggleTurnout(Turnout? point)
    {
        if (point == null) return;
        UpdateTurnoutLocks();
        if (SafetyEnabled)
        {
            if (point.IsLocked)
            {
                Log($"{point.Code} váltó állítása tiltva: lezárt vágányút vagy áthaladó vonat!", "warning");
                SystemMessage = $"{point.Code} lezárva, amíg vonat tartózkodik rajta vagy vágányút foglalja.";
                return;
            }
            point.Track = 1 - point.Track;
            Log($"{point.Code} váltó átállítva: {point.RouteText}.", "success");
            SystemMessage = $"{point.Code}: {point.RouteText}.";
            UpdateTurnoutLocks();
            return;
        }

        if (point.IsLocked || point.IsMoving)
        {
            string blockReason = TurnoutBlockReason(point);
            Log($"{point.Code} váltó állítása tiltva: {blockReason}", "warning");
            SystemMessage = $"{point.Code}: állítás elutasítva. {blockReason}";
            return;
        }
        if (!point.BeginMovement(1 - point.Track)) return;
        _turnoutMoveRemaining[point] = TurnoutTravelSeconds;
        Log($"{point.Code}: egyedi Állítás parancs kiadva. {point.StateText}.", "info");
        SystemMessage = $"{point.Code}: az állítási parancs elindult; az új végállás még nincs visszaigazolva.";
        UpdateTurnoutLocks();
    }

    private void UpdateTurnoutLocks()
    {
        if (SafetyEnabled)
        {
            WestTurnout.IsLocked = Signals.Any(signal => signal.IsGreen &&
                    (signal.Code == "N-BE" || signal.Code.EndsWith("-N")))
                || Trains.Any(train => !train.Crashed && train.Track >= 0 &&
                    (train.Direction > 0 ? train.X > 260 && train.X < 510 : train.X > 245 && train.X < 430));
            EastTurnout.IsLocked = Signals.Any(signal => signal.IsGreen &&
                    (signal.Code == "K-BE" || signal.Code.EndsWith("-K")))
                || Trains.Any(train => !train.Crashed && train.Track >= 0 &&
                    (train.Direction < 0 ? train.X > 665 && train.X < 960 : train.X > 745 && train.X < 910));
            return;
        }

        // A kijárati jelző előtt álló vonat még nem zárja le a kitérőt:
        // így a forgalmista ekkor is be tudja állítani a megfelelő kijárati vágányutat.
        WestTurnout.IsLocked = WestTurnout.IsMoving ||
            _routeLockedSections.Values.Any(locked => locked.Contains("S1"))
            || IsTrackSectionOccupied("S1");
        EastTurnout.IsLocked = EastTurnout.IsMoving ||
            _routeLockedSections.Values.Any(locked => locked.Contains("S6"))
            || IsTrackSectionOccupied("S6");
    }

    public void StopSelected()
    {
        if (SelectedTrain is not { Crashed: false } t) return;
        t.ManualHold = true;
        t.Driver.RadioStatus = "Forgalmi utasítás: megállás";
        Log($"{t.Number}: mozdonyvezetőnek MEGÁLLÁS utasítás küldve.", "warning");
    }

    public void ResumeSelected()
    {
        if (SelectedTrain is not { Crashed: false } t) return;
        t.ManualHold = false;
        t.Emergency = false;
        t.Driver.RadioStatus = "Indulás engedélyezve, jelzőket figyeli";
        Log($"{t.Number}: mozdonyvezető részére INDULÁS utasítás kiadva.", "success");
    }

    public void EmergencySelected()
    {
        if (SelectedTrain is not { Crashed: false } t) return;
        if (SafetyEnabled)
        {
            t.Speed = 0;
            t.ManualHold = true;
            t.Emergency = true;
            t.Status = "VÉSZFÉK";
            t.Driver.RadioStatus = "VÉSZFÉKEZÉS VÉGREHAJTVA";
            Log($"{t.Number}: VÉSZFÉK!", "danger");
            return;
        }
        t.ManualHold = true;
        t.Emergency = true;
        t.Status = "Vészfékezés alatt";
        t.Driver.RadioStatus = "Vészfékezés elrendelve";
        Log($"{t.Number}: vészfékezés elrendelve.", "danger");
    }
    public void PassRedSelected()
    {
        if (SelectedTrain is not { Crashed: false } t) return;
        t.IgnoreNextRed = true;
        t.ManualHold = false;
        t.Emergency = false;
        t.Driver.RadioStatus = "VESZÉLYES PARANCS: következő jelző figyelmen kívül";
        Log($"{t.Number}: VESZÉLYES utasítás! Következő vörös jelző meghaladható.", "danger");
        SystemMessage = "Veszélyes utasítás kiadva. Ütközés következhet be!";
    }

    private Signal? NextSignal(Train t)
    {
        if (t.Direction > 0)
        {
            if (t.Track < 0 && t.X < 260) return Signals[0];
            if (t.Track >= 0 && t.X < 745) return Signals[t.Track == 0 ? 2 : 3];
        }
        else
        {
            if (t.Track < 0 && t.X > 960) return Signals[1];
            if (t.Track >= 0 && t.X > 430) return Signals[t.Track == 0 ? 4 : 5];
        }
        return null;
    }

    private void MoveTrain(Train train, double dt)
    {
        if (train.Crashed) return;
        if (SafetyEnabled)
        {
            MoveArcadeTrain(train, dt);
            return;
        }

        Signal? next = NextSignal(train);
        double target = train.MaxSpeed;
        bool waitingAtRed = false;
        // A sebesség km/h-ban, a vágányhálózat koordinátája kb. 1,27 m/pixel.
        const double coordinateScale = 1000.0 / 3600.0 / 1.27;
        double brakingRate = (train.Emergency ? 4.5 : 2.5) * train.Driver.BrakeFactor;
        double brakingDistanceFactor = brakingRate / coordinateScale;
        if (next != null && !next.IsGreen && !train.IgnoreNextRed)
        {
            double remaining = train.Direction * (next.Position - train.X) - 18;
            target = Math.Min(target, Math.Sqrt(2 * brakingDistanceFactor * Math.Max(0, remaining)));
            waitingAtRed = remaining < 22;
        }
        if (train.ManualHold) target = 0;

        // Hátsó ráfutás elleni követési távolság, csak biztonságos üzemben.
        if (SafetyEnabled)
        {
            foreach (var other in Trains)
            {
                if (other == train || other.Crashed || other.Direction != train.Direction) continue;
                double gap = train.Direction * (other.X - train.X) - train.Length - 95;
                if (gap < -train.Length || gap > 600) continue;
                if (Math.Abs(other.CenterY - train.CenterY) > 28 &&
                    train.X > 415 && train.X < 740 && other.X > 415 && other.X < 740) continue;
                target = Math.Min(target, Math.Sqrt(2 * brakingDistanceFactor * Math.Max(0, gap)));
            }
        }

        double acceleration = train.Type == TrainType.Teher ? 0.75 : 1.8;
        double delta = target > train.Speed ? acceleration * dt : brakingRate * dt;
        train.Speed = MoveTowards(train.Speed, target, delta);
        double oldX = train.X;
        double newX = oldX + train.Direction * train.Speed * coordinateScale * dt;

        // Matematikai védőkorlát: vörös jelző előtt ne csússzon át a vonat.
        if (next != null && !next.IsGreen && !train.IgnoreNextRed)
        {
            double stop = next.Position - train.Direction * 18;
            if ((train.Direction > 0 && newX > stop) || (train.Direction < 0 && newX < stop))
            {
                newX = stop;
                train.Speed = 0;
            }
        }

        train.X = newX;
        if (next != null && train.Direction * (oldX - next.Position) < 0 &&
            train.Direction * (newX - next.Position) >= 0)
            PassSignal(train, next);

        if (train.PendingSection != null && Occupies(train, train.PendingSection))
            train.PendingSection = null;

        train.UpdateLayout();
        string state = train.ManualHold ? (train.Emergency ? "Vészfékezve" : "Forgalmi utasításra áll")
            : waitingAtRed && train.Speed < 5 ? "Vörös jelzőnél vár" : "Menetben";
        train.Status = state;
        train.Driver.RadioStatus = state;
    }

    private void MoveArcadeTrain(Train train, double dt)
    {
        Signal? next = NextSignal(train);
        double target = train.MaxSpeed;
        bool waitingAtRed = false;
        double braking = 80 * train.Driver.BrakeFactor;
        if (next != null && !next.IsGreen && !train.IgnoreNextRed)
        {
            double remaining = train.Direction * (next.Position - train.X) - 18;
            target = Math.Min(target, Math.Sqrt(2 * braking * Math.Max(0, remaining)));
            waitingAtRed = remaining < 22;
        }
        if (train.ManualHold) target = 0;

        if (SafetyEnabled)
        {
            foreach (Train other in Trains)
            {
                if (other == train || other.Crashed || other.Direction != train.Direction) continue;
                double gap = train.Direction * (other.X - train.X) - train.Length - 19;
                if (gap < -train.Length || gap > 230) continue;
                if (Math.Abs(other.CenterY - train.CenterY) > 28 &&
                    train.X > 415 && train.X < 740 && other.X > 415 && other.X < 740) continue;
                target = Math.Min(target, Math.Sqrt(2 * braking * Math.Max(0, gap)));
            }
        }

        double acceleration = train.Type == TrainType.Teher ? 24 : 36;
        double delta = target > train.Speed ? acceleration * dt : braking * dt;
        train.Speed = MoveTowards(train.Speed, target, delta);
        double oldX = train.X;
        double newX = oldX + train.Direction * train.Speed * dt;

        if (next != null && !next.IsGreen && !train.IgnoreNextRed)
        {
            double stop = next.Position - train.Direction * 18;
            if ((train.Direction > 0 && newX > stop) || (train.Direction < 0 && newX < stop))
            {
                newX = stop;
                train.Speed = 0;
            }
        }

        train.X = newX;
        if (next != null && train.Direction * (oldX - next.Position) < 0 &&
            train.Direction * (newX - next.Position) >= 0)
            PassSignal(train, next);

        if (train.PendingSection != null && Occupies(train, train.PendingSection))
            train.PendingSection = null;

        train.UpdateLayout();
        train.Status = train.ManualHold ? (train.Emergency ? "Vészfékezve" : "Forgalmi utasításra áll")
            : waitingAtRed && train.Speed < 5 ? "Vörös jelzőnél vár" : "Menetben";
        train.Driver.RadioStatus = train.Status;
    }

    private static double MoveTowards(double current, double target, double maxDelta)
    {
        if (current < target) return Math.Min(current + maxDelta, target);
        return Math.Max(current - maxDelta, target);
    }

    private void PassSignal(Train train, Signal signal)
    {
        bool violated = !signal.IsGreen;
        if (violated)
        {
            Log($"JELZŐMEGHALADÁS: {train.Number} átment a vörös {signal.Code} jelzőn!", "danger");
            train.IgnoreNextRed = false;
        }
        else
        {
            Log($"{train.Number} elhaladt a {signal.Code} jelző mellett.", "success");
            signal.IsGreen = false; // automatikus visszaállás a vonat elhaladása után
        }
        train.PendingSection = DestinationFor(signal);
        bool enteredWithdrawnEntryRoute = !SafetyEnabled && violated &&
            _routeWithdrawalReasons.ContainsKey(signal.Code) &&
            (signal.Code is "N-BE" or "K-BE");
        if ((!violated || enteredWithdrawnEntryRoute) && _routeReservations.ContainsKey(signal.Code))
        {
            _routeTrains[signal.Code] = train;
            _pendingRoutes.Remove(signal.Code);
            RefreshPendingRouteStatus();
        }
        if (signal.Code == "N-BE") train.Track = WestTurnout.Track;
        if (signal.Code == "K-BE") train.Track = EastTurnout.Track;
        UpdateTurnoutLocks();
        UpdateRouteRoles();
        RefreshRouteSummary();
        RefreshSectionIndicators();
    }

    private void DetectCollisions()
    {
        for (int i = 0; i < Trains.Count; i++)
        {
            var first = Trains[i];
            if (first.Crashed) continue;
            for (int j = i + 1; j < Trains.Count; j++)
            {
                var second = Trains[j];
                if (second.Crashed) continue;
                if (Math.Abs(first.CenterY - second.CenterY) > 29) continue;
                double a1 = Math.Min(first.X, first.X - first.Direction * first.Length);
                double a2 = Math.Max(first.X, first.X - first.Direction * first.Length);
                double b1 = Math.Min(second.X, second.X - second.Direction * second.Length);
                double b2 = Math.Max(second.X, second.X - second.Direction * second.Length);
                if (Math.Max(a1, b1) < Math.Min(a2, b2) - 6)
                {
                    first.Crashed = second.Crashed = true;
                    first.Speed = second.Speed = 0;
                    first.Status = second.Status = "ÜTKÖZÖTT";
                    first.Driver.RadioStatus = second.Driver.RadioStatus = "BALESET – segítség szükséges";
                    CollisionCount++;
                    foreach (var signal in Signals) signal.IsGreen = false;
                    foreach (var train in Trains.Where(t => !t.Crashed))
                    {
                        train.ManualHold = true;
                        if (SafetyEnabled) train.Speed = 0; else train.Emergency = true;
                    }
                    var p1 = Timetable.FirstOrDefault(p => p.Number == first.Number);
                    var p2 = Timetable.FirstOrDefault(p => p.Number == second.Number);
                    if (p1 != null) p1.Status = "BALESET";
                    if (p2 != null) p2.Status = "BALESET";
                    Log(SafetyEnabled ? $"ÜTKÖZÉS! {first.Number} és {second.Number} ütközött. A forgalom leállt!" : $"ÜTKÖZÉS! {first.Number} és {second.Number} ütközött. Jelzők megálljra; vészfékezés folyamatban.", "danger");
                    SystemMessage = SafetyEnabled ? $"BALESET: {first.Number} + {second.Number}. Indíts új szolgálatot az ÚJRAINDÍTÁS gombbal." : $"BALESET: {first.Number} + {second.Number}. A jelzők megálljra álltak, a forgalom feltartóztatása folyamatban.";
                    if (SafetyEnabled) IsRunning = false;
                    return;
                }
            }
        }
    }

    private void CompleteDepartures()
    {
        foreach (var train in Trains.Where(t => !t.Crashed &&
                     (t.Direction > 0
                         ? t.X > (SafetyEnabled ? 1270 : 1340)
                         : t.X < (SafetyEnabled ? -130 : -135))).ToList())
        {
            train.Driver.AssignedTrain = "Szabad";
            train.Driver.RadioStatus = "Szolgálatra kész";
            Trains.Remove(train);
            ArrivedCount++;
            if (SelectedTrain == train) SelectedTrain = Trains.FirstOrDefault();
            var plan = Timetable.FirstOrDefault(p => p.Number == train.Number);
            if (plan != null) plan.Status = "Teljesítve";
            Log($"{train.Number} elhagyta az állomás térségét, menet rendben.", "success");
            Raise(nameof(ActiveCount));
        }
    }

    private void Log(string message, string level = "info")
    {
        Journal.Insert(0, new JournalEntry(ClockText, message, level));
        while (Journal.Count > 110) Journal.RemoveAt(Journal.Count - 1);
    }
}


