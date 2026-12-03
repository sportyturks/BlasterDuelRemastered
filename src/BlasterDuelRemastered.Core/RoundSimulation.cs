namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation
{
    private readonly ShipState[] _ships = new ShipState[ArenaRules.ShipSlotCount];
    private readonly EnemyAi?[]? _ai;
    private readonly ShipGeometry _geometry;
    private readonly ArenaRules _arena;
    private readonly RoundCombat _combat;
    private readonly RoundScoring? _scoring;
    private readonly Action<ShipState> _onCrash;
    private TickInput _heldInput;
    private int _endUpdates;

    public RoundSimulation(long roundId, LaunchMode launchMode = LaunchMode.Automatic,
        TickInput heldInput = default, ShipGeometry? geometry = null, RoundRoster? roster = null, uint aiSeed = 1,
        ArenaRules? arena = null)
        : this(roundId, launchMode, heldInput, geometry, roster ?? RoundRoster.LegacyPrototype,
            new RandomSource(aiSeed).Next, arena: arena)
    {
    }

    internal RoundSimulation(long roundId, LaunchMode launchMode, TickInput heldInput, ShipGeometry? geometry,
        RoundRoster roster, Func<uint> draw, RoundScoring? scoring = null, ArenaRules? arena = null)
    {
        if (launchMode is not (LaunchMode.Automatic or LaunchMode.ManualForHumanSlots))
        {
            throw new ArgumentOutOfRangeException(nameof(launchMode));
        }
        _heldInput = heldInput;
        _geometry = geometry ?? ShipGeometry.Remastered;
        _arena = arena ?? ArenaRules.Legacy;
        _combat = new RoundCombat(_geometry, scoring is null ? 25 : 50, _arena);
        _scoring = scoring;
        _onCrash = ship => _combat.OnCrash(ship, _scoring);
        Roster = roster;
        if (roster.AiCount != 0)
            _ai = new EnemyAi?[_ships.Length];
        for (var slot = 0; slot < _ships.Length; slot++)
        {
            _ships[slot] = new ShipState(slot,
                launchMode == LaunchMode.ManualForHumanSlots && roster.IsHuman(slot), _geometry, _arena);
            if (roster.IsAi(slot))
                _ai![slot] = new EnemyAi(slot, draw, _arena);
        }

        Snapshot = Capture(roundId, 0, default);
    }

    public RoundSnapshot Snapshot { get; private set; }
    public RoundRoster Roster { get; }
    public AiDecisionState? GetAiDecision(int slot) => Roster.IsAi(slot) ? _ai![slot]!.State : null;
    internal ShipState ShipAt(int slot) => _ships[slot];

    public RoundSnapshot Step(TickInput input)
    {
        if (_scoring?.Phase == RoundPhase.Results)
            return Snapshot;
        var tick = checked(Snapshot.Tick + 1);
        _combat.BeginStep();
        _scoring?.BeginStep();
        if (_scoring is { Phase: not RoundPhase.Active } ending)
        {
            AdvanceEnding(ending);
            return Snapshot = Capture(Snapshot.RoundId, tick, input);
        }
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
        _combat.ResolveCollisions(_ships, _scoring);
        if (_scoring?.Phase == RoundPhase.Slowdown)
        {
            Drift();
            return Snapshot = Capture(Snapshot.RoundId, tick, input);
        }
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
            ShipFlight.Advance(ship, _arena, _onCrash);
            MoveProjectiles(ship);
        }

        Snapshot = Capture(Snapshot.RoundId, tick, input);
        return Snapshot;
    }

    private void AdvanceEnding(RoundScoring scoring)
    {
        if (scoring.Phase == RoundPhase.Slowdown)
        {
            Drift();
            if (_endUpdates++ < SimulationTiming.RoundEndWaitSteps)
                return;
            scoring.Transition(RoundPhase.Flyout, MatchEventKind.Flyout);
            foreach (var ship in _ships)
            {
                ship.AuthorizeLaunch();
                ship.IsActive = true;
                ship.X = ArenaRules.FlyoutStartX;
                ship.Y = ArenaRules.FirstFlyoutY + ArenaRules.FlyoutSpacingY * ship.Slot;
                ship.Heading = 0;
                ship.LegacySpeed = scoring.FlyoutSpeed(ship.Slot);
                MoveUncontrolled(ship);
            }
            return;
        }

        var finished = false;
        foreach (var ship in _ships)
        {
            finished |= _ships.All(pilot => _arena.HasReachedFlyoutEdge(pilot.X));
            MoveUncontrolled(ship);
        }
        if (finished)
            scoring.Transition(RoundPhase.Results, MatchEventKind.Completed);
    }

    private void Drift()
    {
        foreach (var ship in _ships)
            MoveUncontrolled(ship);
    }

    private void MoveUncontrolled(ShipState ship)
    {
        ShipFlight.AdvancePosition(ship);
        MoveProjectiles(ship);
    }

    private void MoveProjectiles(ShipState ship)
    {
        foreach (var projectile in ship.Projectiles)
            projectile.Advance(_arena, _geometry);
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
