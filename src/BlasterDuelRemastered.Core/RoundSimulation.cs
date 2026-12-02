namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation
{
    private readonly ShipState[] _ships = new ShipState[ArenaRules.ShipSlotCount];
    private readonly ShipGeometry _geometry;
    private TickInput _heldInput;

    public RoundSimulation(long roundId, LaunchMode launchMode = LaunchMode.Automatic,
        TickInput heldInput = default, ShipGeometry? geometry = null)
    {
        if (launchMode is not (LaunchMode.Automatic or LaunchMode.ManualForHumanSlots))
        {
            throw new ArgumentOutOfRangeException(nameof(launchMode));
        }
        _heldInput = heldInput;
        _geometry = geometry ?? ShipGeometry.Remastered;
        for (var slot = 0; slot < _ships.Length; slot++)
        {
            _ships[slot] = new ShipState(slot,
                launchMode == LaunchMode.ManualForHumanSlots && slot < TickInput.PlayerSlotCount, _geometry);
        }

        Snapshot = Capture(roundId, 0, default);
    }

    public RoundSnapshot Snapshot { get; private set; }

    public RoundSnapshot Step(TickInput input)
    {
        var tick = checked(Snapshot.Tick + 1);
        for (var slot = 0; slot < TickInput.PlayerSlotCount; slot++)
        {
            var ship = _ships[slot];
            var command = input[slot];
            var firePressed = command.Fire && !_heldInput[slot].Fire;
            ship.FireRequested = ship.IsActive && firePressed;
            if (ship.WaitingToLaunch && firePressed)
            {
                ship.AuthorizeLaunch();
            }
            ShipFlight.ApplySteering(ship, command);
        }
        _heldInput = input;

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

        return new RoundSnapshot(roundId, tick, input, Array.AsReadOnly(ships), _geometry);
    }
}
