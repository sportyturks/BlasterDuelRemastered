namespace BlasterDuelRemastered.Core;

public readonly record struct RoundSnapshot(long RoundId, long Tick, TickInput Input)
{
    // Keep ship storage behind a read-only wrapper, including in the default snapshot.
    private readonly IReadOnlyList<ShipSnapshot>? _ships;
    private readonly ShipGeometry? _geometry;

    public IReadOnlyList<ShipSnapshot> Ships => _ships ?? Array.Empty<ShipSnapshot>();
    public ShipGeometry Geometry => _geometry ?? ShipGeometry.Remastered;

    internal RoundSnapshot(long roundId, long tick, TickInput input, IReadOnlyList<ShipSnapshot> ships, ShipGeometry geometry)
        : this(roundId, tick, input)
    {
        _ships = ships;
        _geometry = geometry;
    }
}
