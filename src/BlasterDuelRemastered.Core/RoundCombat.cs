namespace BlasterDuelRemastered.Core;

public enum CombatEventKind
{
    ProjectileFired, ProjectileImpact, ShipDestroyed, ShipContact, BoundaryCrash, ExplosionActivated
}

public readonly record struct CombatEvent(
    CombatEventKind Kind, int ShipSlot, float X, float Y, int? TargetSlot = null, ProjectileId? Projectile = null);

public readonly record struct ExplosionSnapshot(int OwnerSlot, float X, float Y, int Frame, bool IsBusy);

internal sealed class RoundCombat(ShipGeometry geometry, int projectileDamage = 25, ArenaRules? arena = null)
{
    internal const int SecondaryGate = 18;
    private readonly ExplosionSnapshot[] _explosions = new ExplosionSnapshot[ArenaRules.ShipSlotCount];
    private readonly List<CombatEvent> _events = [];

    internal void BeginStep() => _events.Clear();
    internal IReadOnlyList<CombatEvent> CaptureEvents() =>
        _events.Count == 0 ? Array.Empty<CombatEvent>() : Array.AsReadOnly(_events.ToArray());
    internal IReadOnlyList<ExplosionSnapshot> CaptureExplosions() =>
        Array.AsReadOnly(_explosions.Where(explosion => explosion.IsBusy).ToArray());

    internal void TryFire(ShipState ship)
    {
        if (!ship.IsActive || !(arena ?? ArenaRules.Legacy).CanFireAt(ship.X))
            return;

        var primary = ship.Projectiles[0];
        var secondary = ship.Projectiles[1];
        var shot = !primary.IsActive ? primary :
            !secondary.IsActive && primary.Snapshot.SuccessfulMoves >= SecondaryGate ? secondary : null;
        if (shot is null)
            return;

        var (dx, dy) = geometry.ProjectileOriginOffset;
        shot.Fire(ship.X + dx, ship.Y + dy, ship.Heading, geometry);
        var fired = shot.Snapshot;
        _events.Add(new(CombatEventKind.ProjectileFired, ship.Slot, fired.X, fired.Y, Projectile: fired.Id));
    }

    internal void ResolveCollisions(ShipState[] ships, RoundScoring? scoring = null)
    {
        foreach (var owner in ships)
        {
            foreach (var projectile in owner.Projectiles)
            {
                if (!projectile.IsActive)
                    continue;

                foreach (var target in ships)
                {
                    if (target == owner || !target.IsActive || !projectile.Snapshot.Bounds.Overlaps(target.Bounds))
                        continue;

                    var shot = projectile.Snapshot;
                    var (dx, dy) = geometry.ScaleOffset(22.5f, 45);
                    _events.Add(new(CombatEventKind.ProjectileImpact, owner.Slot,
                        target.X + dx, target.Y + dy, target.Slot, shot.Id));
                    projectile.Retire();
                    target.Energy -= projectileDamage;
                    if (target.Energy <= 0)
                    {
                        ActivateExplosion(owner.Slot, target);
                        Destroy(target);
                        scoring?.Penalise(target.Slot);
                        if (scoring?.CreditKill(owner.Slot) == true)
                            foreach (var ship in ships)
                                ship.LegacySpeed = 0.5f;
                    }
                    break;
                }
            }

            foreach (var target in ships)
            {
                if (target == owner || !owner.IsActive || !target.IsActive || !owner.Bounds.Overlaps(target.Bounds))
                    continue;

                _events.Add(new(CombatEventKind.ShipContact, owner.Slot, owner.X, owner.Y, target.Slot));
                ActivateExplosion(owner.Slot, owner);
                scoring?.Penalise(target.Slot);
                scoring?.Penalise(owner.Slot);
                Destroy(owner);
                Destroy(target);
            }
        }
    }

    internal void OnCrash(ShipState ship, RoundScoring? scoring = null)
    {
        _events.Add(new(CombatEventKind.BoundaryCrash, ship.Slot, ship.X, ship.Y));
        if (!_explosions[ship.Slot].IsBusy)
        {
            scoring?.Penalise(ship.Slot);
            ActivateExplosion(ship.Slot, ship);
        }
    }

    internal void AdvanceEffects(long tick)
    {
        var (previous, current) = SimulationTiming.LegacyUpdatesDue(tick);
        for (var legacyTick = previous + 1; legacyTick <= current; legacyTick++)
        {
            if ((legacyTick % SimulationTiming.LegacyCounterLength) % 2 != 0)
                continue;

            for (var slot = 0; slot < _explosions.Length; slot++)
            {
                var effect = _explosions[slot];
                if (effect.IsBusy)
                    _explosions[slot] = effect.Frame == 23 ? default : effect with { Frame = effect.Frame + 1 };
            }
        }
    }

    internal static bool IsShieldGate(long tick) => SimulationTiming.LegacyCounterAt(tick) % 2 == 0;

    private void ActivateExplosion(int ownerSlot, ShipState location)
    {
        var (dx, dy) = geometry.ScaleOffset(0, 0);
        var x = location.X + dx;
        var y = location.Y + dy;
        _explosions[ownerSlot] = new(ownerSlot, x, y, 0, true);
        _events.Add(new(CombatEventKind.ExplosionActivated, ownerSlot, x, y));
    }

    private void Destroy(ShipState ship)
    {
        _events.Add(new(CombatEventKind.ShipDestroyed, ship.Slot, ship.X, ship.Y));
        ship.ResetForLaunch();
        ship.RefreshBounds();
    }
}
