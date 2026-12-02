namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation
{
    private readonly ShipState[] _ships = new ShipState[ArenaRules.ShipSlotCount];

    public RoundSimulation(long roundId)
    {
        for (var slot = 0; slot < _ships.Length; slot++)
        {
            _ships[slot] = new ShipState(slot);
        }

        Snapshot = Capture(roundId, 0, default);
    }

    public RoundSnapshot Snapshot { get; private set; }

    public RoundSnapshot Step(TickInput input)
    {
        var tick = checked(Snapshot.Tick + 1);
        for (var slot = 0; slot < TickInput.PlayerSlotCount; slot++)
        {
            ShipFlight.ApplySteering(_ships[slot], input[slot]);
        }

        foreach (var ship in _ships)
        {
            ShipFlight.Advance(ship, ArenaRules.Legacy);
        }

        Snapshot = Capture(Snapshot.RoundId, tick, input);
        return Snapshot;
    }

    private RoundSnapshot Capture(long roundId, long tick, TickInput input)
    {
        var ships = new ShipSnapshot[_ships.Length];
        for (var slot = 0; slot < ships.Length; slot++)
        {
            ships[slot] = _ships[slot].Capture();
        }

        return new RoundSnapshot(roundId, tick, input, Array.AsReadOnly(ships));
    }
}
