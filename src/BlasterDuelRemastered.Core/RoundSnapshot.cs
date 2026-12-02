namespace BlasterDuelRemastered.Core;

public readonly record struct RoundSnapshot(long RoundId, long Tick, TickInput Input)
{
    // Keep ship storage behind a read-only wrapper, including in the default snapshot.
    private readonly IReadOnlyList<ShipSnapshot>? _ships;
    private readonly ShipGeometry? _geometry;
    private readonly IReadOnlyList<ProjectileSnapshot>? _projectiles;
    private readonly IReadOnlyList<CombatEvent>? _events;
    private readonly IReadOnlyList<ExplosionSnapshot>? _explosions;

    public IReadOnlyList<ShipSnapshot> Ships => _ships ?? Array.Empty<ShipSnapshot>();
    public ShipGeometry Geometry => _geometry ?? ShipGeometry.Remastered;
    public IReadOnlyList<ProjectileSnapshot> Projectiles => _projectiles ?? Array.Empty<ProjectileSnapshot>();
    public IReadOnlyList<CombatEvent> CombatEvents => _events ?? Array.Empty<CombatEvent>();
    public IReadOnlyList<ExplosionSnapshot> Explosions => _explosions ?? Array.Empty<ExplosionSnapshot>();
    public bool LaunchShieldVisible => RoundCombat.IsShieldGate(Tick);

    internal RoundSnapshot(long roundId, long tick, TickInput input, IReadOnlyList<ShipSnapshot> ships, ShipGeometry geometry,
        IReadOnlyList<ProjectileSnapshot> projectiles, IReadOnlyList<CombatEvent> events, IReadOnlyList<ExplosionSnapshot> explosions)
        : this(roundId, tick, input)
    {
        _ships = ships;
        _geometry = geometry;
        _projectiles = projectiles;
        _events = events;
        _explosions = explosions;
    }
}
