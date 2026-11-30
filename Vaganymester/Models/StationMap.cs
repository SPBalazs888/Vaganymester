namespace Vaganymester.Models;

public sealed class StationMap
{
    public static StationMap Korospatak { get; } = new("Kőröspatak",
    [
        new("S 2412", 2, +1, TrainType.Szemely, "Tiszaváros", 0),
        new("IC 502", 11, -1, TrainType.InterCity, "Hegyeshalom", 1),
        new("G 921", 27, +1, TrainType.Teher, "Rendezőpályaudvar", 2, "Marshalling yard"),
        new("S 2420", 38, -1, TrainType.Szemely, "Berekfalva", 3),
        new("IC 506", 52, +1, TrainType.InterCity, "Tiszaváros", 4),
        new("S 2431", 68, -1, TrainType.Szemely, "Hegyeshalom", 5),
        new("G 935", 81, -1, TrainType.Teher, "Berekfalva", 6),
        new("IC 511", 98, +1, TrainType.InterCity, "Tiszaváros", 7),
        new("S 2440", 116, +1, TrainType.Szemely, "Tiszaváros", 0),
        new("S 2445", 136, -1, TrainType.Szemely, "Hegyeshalom", 1)
    ]);

    public static IReadOnlyList<StationMap> Available { get; } = [Korospatak];

    public string Name { get; }
    internal IReadOnlyList<ScheduledArrival> Timetable { get; }

    private StationMap(string name, IReadOnlyList<ScheduledArrival> timetable)
    {
        Name = name;
        Timetable = timetable;
    }

    internal sealed record ScheduledArrival(
        string Number, int DueSecond, int Direction, TrainType Type,
        string Destination, int DriverIndex, string? EnglishDestination = null);
}
