namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation
{
    private readonly ShipState[] _ships = new ShipState[ArenaRules.ShipSlotCount];
    private readonly ShipGeometry _geometry;
    private readonly RoundCombat _combat;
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
        _combat = new RoundCombat(_geometry);
        for (var slot = 0; slot < _ships.Length; slot++)
        {
            _ships[slot] = new ShipState(slot,
                launchMode == LaunchMode.ManualForHumanSlots && slot < TickInput.PlayerSlotCount, _geometry);
        }

        Snapshot = Capture(roundId, 0, default);
    }

    public RoundSnapshot Snapshot { get; private set; }
    internal ShipState ShipAt(int slot) => _ships[slot];

    public RoundSnapshot Step(TickInput input)
    {
        var tick = checked(Snapshot.Tick + 1);
        _combat.BeginStep();
        for (var slot = 0; slot < TickInput.PlayerSlotCount; slot++)
        {
            var ship = ShipAt(slot);
            var command = input[slot];
            var firePressed = command.Fire && !_heldInput[slot].Fire;
            ship.FireRequested = ship.IsActive && firePressed;
            if (ship.WaitingToLaunch && firePressed)
            {
                ship.AuthorizeLaunch();
            }
            if (ship.FireRequested)
                ship.FireArmed = true;
            if (command.Fire && (!ship.ManualLaunch || ship.FireArmed))
                _combat.TryFire(ship);
        }
        _heldInput = input;

        for (var slot = 0; slot < TickInput.PlayerSlotCount; slot++)
            ShipFlight.ApplySteering(ShipAt(slot), input[slot]);

        ShipBanking.Advance(_ships, tick);
        _combat.AdvanceEffects(tick);
        _combat.ResolveCollisions(_ships);
        foreach (var ship in _ships)
        {
            ShipFlight.Advance(ship, ArenaRules.Legacy, _combat.OnCrash);
            foreach (var projectile in ship.Projectiles)
                projectile.Advance(ArenaRules.Legacy, _geometry);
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

        var projectiles = Array.AsReadOnly(_ships.SelectMany(ship => ship.Projectiles)
            .Select(projectile => projectile.Snapshot).ToArray());
        return new RoundSnapshot(roundId, tick, input, Array.AsReadOnly(ships), _geometry,
            projectiles, _combat.CaptureEvents(), _combat.CaptureExplosions());
    }
}
