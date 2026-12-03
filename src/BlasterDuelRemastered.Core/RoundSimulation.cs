namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation
{
    private readonly ShipState[] _ships = new ShipState[ArenaRules.ShipSlotCount];
    private readonly EnemyAi?[]? _ai;
    private readonly ShipGeometry _geometry;
    private readonly RoundCombat _combat;
    private TickInput _heldInput;

    public RoundSimulation(long roundId, LaunchMode launchMode = LaunchMode.Automatic,
        TickInput heldInput = default, ShipGeometry? geometry = null, RoundRoster? roster = null, uint aiSeed = 1)
        : this(roundId, launchMode, heldInput, geometry, roster ?? RoundRoster.LegacyPrototype,
            new RandomSource(aiSeed).Next)
    {
    }

    internal RoundSimulation(long roundId, LaunchMode launchMode, TickInput heldInput, ShipGeometry? geometry,
        RoundRoster roster, Func<uint> draw)
    {
        if (launchMode is not (LaunchMode.Automatic or LaunchMode.ManualForHumanSlots))
        {
            throw new ArgumentOutOfRangeException(nameof(launchMode));
        }
        _heldInput = heldInput;
        _geometry = geometry ?? ShipGeometry.Remastered;
        _combat = new RoundCombat(_geometry);
        Roster = roster;
        if (roster.AiCount != 0)
            _ai = new EnemyAi?[_ships.Length];
        for (var slot = 0; slot < _ships.Length; slot++)
        {
            _ships[slot] = new ShipState(slot,
                launchMode == LaunchMode.ManualForHumanSlots && roster.IsHuman(slot), _geometry);
            if (roster.IsAi(slot))
                _ai![slot] = new EnemyAi(slot, draw);
        }

        Snapshot = Capture(roundId, 0, default);
    }

    public RoundSnapshot Snapshot { get; private set; }
    public RoundRoster Roster { get; }
    public AiDecisionState? GetAiDecision(int slot) => Roster.IsAi(slot) ? _ai![slot]!.State : null;
    internal ShipState ShipAt(int slot) => _ships[slot];

    public RoundSnapshot Step(TickInput input)
    {
        var tick = checked(Snapshot.Tick + 1);
        _combat.BeginStep();
        for (var slot = 0; slot < Roster.HumanCount; slot++)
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

        for (var slot = 0; slot < Roster.HumanCount; slot++)
            ShipFlight.ApplySteering(ShipAt(slot), input[slot]);
        if (_ai is not null)
        {
            for (var slot = Roster.HumanCount; slot < _ships.Length; slot++)
            {
                var ship = ShipAt(slot);
                ShipFlight.ApplySteering(ship, new(ship.TurnLeft, ship.TurnRight, false));
            }
        }

        ShipBanking.Advance(_ships, tick);
        _combat.AdvanceEffects(tick);
        _combat.ResolveCollisions(_ships);
        var (durationChecks, fallbackTrials) = _ai is null ? default : SimulationTiming.AiDeadlines(tick);
        foreach (var ship in _ships)
        {
            if (_ai?[ship.Slot] is { } pilot)
            {
                var decision = pilot.Decide(_ships, durationChecks, fallbackTrials);
                ship.TurnLeft = decision.TurnLeft;
                ship.TurnRight = decision.TurnRight;
                if (decision.Fire)
                    _combat.TryFire(ship);
            }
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
