#nullable enable
using System;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal static class CombatEffectsSmoke
{
    internal static void Verify(ArenaEnvironment? environment)
    {
        var palette = Enumerable.Range(0, 6).Select(CombatEffects.LaserColour).ToArray();
        Check(palette.Distinct().Count() == 6 &&
            palette[0].B > palette[0].G && palette[1].G > palette[1].R &&
            palette[2].R > palette[2].B && palette[3].B > palette[3].R && palette[3].R > palette[3].G &&
            palette[4].G > .8f && palette[4].B < .3f && palette[5].R > palette[5].G && palette[5].G < .7f,
            "distinct blue, green, red, purple, yellow and orange laser slots");
        foreach (var geometry in new[] { ShipGeometry.Remastered, ShipGeometry.Legacy })
        {
            Verify(geometry);
            if (environment is not null)
                VerifyRockImpacts(environment, geometry);
        }
        GD.Print("Combat effects smoke passed: both geometries, event order/deduplication, recovery, wrap, bounds and limits.");
    }

    private static void VerifyRockImpacts(ArenaEnvironment environment, ShipGeometry geometry)
    {
        var effects = new CombatEffects();
        effects.Consume(1, 0, geometry, [], [], [], [], SimulationTiming.StepSeconds);
        var ceiling = environment.SurfaceAt(512, ceiling: true);
        var floor = environment.SurfaceAt(512, ceiling: false);
        Check(ceiling.Y is > 0 and <= ArenaEnvironment.CeilingDepth &&
            floor.Y > ArenaEnvironment.LowerSurfaceY && floor.Y < ArenaView.LogicalSize.Y,
            "impact origins follow the visible rock contours");
        var top = new ProjectileSnapshot(new(0, 0), true, 512, -4, 270, 8, default);
        var bottom = top with { Id = new(0, 1), HeadingDegrees = 90, Y = 696 };
        var side = top with { X = 1028, Y = 300 };
        var impact = new CombatEvent(CombatEventKind.ProjectileImpact, 0, bottom.X, bottom.Y, 1, bottom.Id);
        void Emit(ProjectileSnapshot shot, bool remainsActive = false, CombatEvent[]? events = null) =>
            environment.EmitLaserImpacts([shot], [shot with { IsActive = remainsActive }], events ?? [],
                geometry, effects);
        Emit(top, remainsActive: true);
        Emit(side);
        Emit(bottom, events: [impact]);
        Check(effects.ParticleCount == 0, "active bolts, side exits and ship impacts do not emit terrain particles");
        Emit(top);
        Check(effects.ParticleCount == 18, "ceiling burst emits smoke, sparks and rock chips");
        Emit(bottom);
        Check(effects.ParticleCount == 36 && effects.ShakeOffset == Vector2.Zero, "lower burst does not trigger shake");
        for (var i = 1; i <= 80; i++)
            effects.Consume(1, i, geometry, [], [], [], [], SimulationTiming.StepSeconds);
        Check(effects.ParticleCount == 0, "terrain impact particles expire");
    }

    private static void Verify(ShipGeometry geometry)
    {
        const double step = SimulationTiming.StepSeconds;
        var effects = new CombatEffects();
        const int fleetSize = 6;
        var ships = Enumerable.Range(0, fleetSize).Select(slot =>
            new ShipSnapshot(slot, 100 + 50 * slot, 300, 0, 400, 100, ShipFlightPhase.Active, false)).ToArray();
        var damage = (ShipSnapshot[])ships.Clone();
        damage[1] = damage[1] with { Energy = 75 };
        var projectile = new ProjectileId(0, 0);
        var bounds = new CollisionBounds(100, 200, 108, 208);
        var previousShots = new[] { new ProjectileSnapshot(projectile, true, 100, 200, 90, 4, bounds) };
        var hit = new CombatEvent(CombatEventKind.ProjectileImpact, 0, 162, 325, 1, projectile);
        var fired = new CombatEvent(CombatEventKind.ProjectileFired, 0, 120, 310, Projectile: new(0, 1));
        var explosion = new CombatEvent(CombatEventKind.ExplosionActivated, 0, 160, 310);
        var death = new CombatEvent(CombatEventKind.ShipDestroyed, 1, 150, 300);
        var crash = new CombatEvent(CombatEventKind.BoundaryCrash, 2, 200, 300);
        var contact = new CombatEvent(CombatEventKind.ShipContact, 2, 200, 300, 3);
        var tick = 0;
        void Push(ShipSnapshot[] before, ShipSnapshot[] after, params CombatEvent[] events) =>
            effects.Consume(1, ++tick, geometry, before, previousShots, after, events, step);

        var singleBlast = new CombatEffects();
        var collisionBlast = new CombatEffects();
        singleBlast.Consume(1, 1, geometry, ships, previousShots, ships, new[] { explosion }, step);
        collisionBlast.Consume(1, 1, geometry, ships, previousShots, ships,
            new[] { contact, explosion with { ShipSlot = contact.ShipSlot } }, step);
        Check(collisionBlast.BurstCount == 1 &&
            collisionBlast.LargestExplosionSize == singleBlast.LargestExplosionSize * 2 &&
            collisionBlast.ParticleCount == singleBlast.ParticleCount * 2,
            "ship contact doubles the blast size and particles without adding a second explosion");

        Check(effects.LaserSize(geometry).IsEqualApprox(
            new(geometry.ProjectileWidth * 1.25f, geometry.ProjectileHeight * .48f)), "laser dimensions");
        Push(ships, ships);
        Check(effects.BurstCount == 0 && effects.SmokeEmitted == 0, "no flash without a fire event");
        Check(effects.DamageTier(ships[1]) == 0 && effects.DamageTier(damage[1]) == 0,
            "no fire on healthy ships or without a confirmed hit");
        Push(ships, ships, fired);
        Check(effects.ActiveBursts(CombatEventKind.ProjectileFired) == 1, "confirmed muzzle flash");
        var launched = new ProjectileSnapshot(new(0, 1), true, fired.X, fired.Y, 0, 0, bounds);
        var shipCentre = new Vector2(ships[0].X + ShipGeometry.AnchorToPivotX, ships[0].Y + ShipGeometry.AnchorToPivotY);
        var moved = launched with { SuccessfulMoves = 1, X = launched.X + 16 };
        var steady = launched with { SuccessfulMoves = 3, X = launched.X + 48 };
        Check(effects.LaserCentre(launched, geometry).IsEqualApprox(shipCentre) &&
            effects.LaserCentre(moved, geometry).IsEqualApprox(shipCentre + new Vector2(16, 0)) &&
            effects.LaserCentre(steady, geometry).IsEqualApprox(new Vector2(
                steady.X + geometry.ProjectileWidth / 2, steady.Y + geometry.ProjectileHeight / 2)),
            "visual launch from the ship centre and convergence to the Core path");
        Push(ships, damage, hit, hit);
        effects.Consume(1, tick, geometry, ships, previousShots, damage, new[] { hit }, step);
        Check(effects.Count(CombatEventKind.ProjectileImpact) == 2 &&
            effects.ActiveBursts(CombatEventKind.ProjectileImpact) == 2, "same-tick impact order and no replay");
        Check(effects.Recoil(1).IsEqualApprox(new(0, 5)), "incoming direction and clamped jolt");
        Check(effects.DamageTier(damage[1]) == 1 &&
            effects.DamageTier(damage[1] with { Energy = 50 }) == 2 &&
            effects.DamageTier(damage[1] with { Energy = 25 }) == 3 &&
            effects.DamageTier(damage[1] with { Energy = 0 }) == 0,
            "small, medium, and large fires on surviving hits only");
        var rates = new[] { 75, 50, 25 }.Select(energy =>
        {
            var trial = new CombatEffects();
            var target = (ShipSnapshot[])ships.Clone();
            target[1] = target[1] with { Energy = energy };
            trial.Consume(1, 1, geometry, ships, previousShots, target, new[] { hit }, step);
            for (var frame = 2; frame <= 60; frame++)
                trial.Consume(1, frame, geometry, target, previousShots, target, Array.Empty<CombatEvent>(), step);
            return trial.SmokeEmitted;
        }).ToArray();
        Check(rates.SequenceEqual(new[] { 7, 18, 28 }), "thin, medium, and thick smoke emission over one second");
        var leagueEffects = new CombatEffects { Settings = new() { MaximumDamageEffectsOnHit = true } };
        var firstHit = (ShipSnapshot[])ships.Clone();
        firstHit[1] = firstHit[1] with { Energy = 50 };
        leagueEffects.Consume(1, 1, geometry, ships, previousShots, firstHit, new[] { hit }, step);
        Check(leagueEffects.DamageTier(firstHit[1]) == 3, "first league hit starts maximum flames");
        for (var frame = 2; frame <= 60; frame++)
            leagueEffects.Consume(1, frame, geometry, firstHit, previousShots, firstHit, Array.Empty<CombatEvent>(), step);
        Check(leagueEffects.SmokeEmitted == rates[^1], "first league hit emits maximum smoke");
        leagueEffects.Consume(1, 61, geometry, firstHit, previousShots, ships, new[] { hit, death }, step);
        Check(leagueEffects.DamageTier(firstHit[1]) == 0, "lethal hit clears attached damage effects");
        Check(previousShots[0].Bounds == bounds, "unchanged projectile bounds");
        Push(damage, damage);
        Check(effects.Recoil(1).Length() is > 0 and < 5, "smooth recoil recovery");
        for (var i = 0; i < 10; i++)
            Push(damage, damage);
        Check(effects.Recoil(1) == Vector2.Zero && effects.SmokeEmitted > 0, "recovery and damaged smoke emission");
        Push(damage, damage, hit);
        var left = (ShipSnapshot[])damage.Clone();
        left[1] = left[1] with { X = -38 };
        var right = (ShipSnapshot[])damage.Clone();
        right[1] = right[1] with { X = 1055 };
        var smoke = effects.SmokeEmitted;
        Push(right, left);
        Check(effects.WrapResets == 1 && effects.Recoil(1) == Vector2.Zero && effects.SmokeEmitted == smoke,
            "wrap clears attached feedback without bridging the smoke trail");
        for (var i = 0; i < 10; i++)
            Push(left, left);
        Check(effects.SmokeEmitted > smoke, "smoke resumes on destination side");
        var waiting = (ShipSnapshot[])ships.Clone();
        waiting[1] = waiting[1] with { Phase = ShipFlightPhase.WaitingToLaunch };
        Push(left, waiting, hit, explosion, death, crash, contact, explosion with { ShipSlot = 2 });
        Check(effects.ActiveBursts(CombatEventKind.ExplosionActivated) == 2 && effects.Recoil(1) == Vector2.Zero,
            "only explosion activations spawn destruction effects; death clears recoil");
        Check(effects.DamageTier(damage[1]) == 0 && effects.DamageTier(waiting[1]) == 0,
            "destruction clears attached flames and waiting ships do not burn");
        Check(Mathf.IsEqualApprox(effects.ShakeOffset.Length(), 4), "simultaneous shake clamp");
        smoke = effects.SmokeEmitted;
        Push(waiting, ships);
        Check(effects.ShakeOffset.Length() is > 0 and < 4, "decaying rumble");
        for (var i = 0; i < 19; i++)
            Push(ships, ships);
        Check(effects.ShakeOffset == Vector2.Zero && effects.SmokeEmitted == smoke, "shake recovery and smoke reset on respawn");

        for (var i = 0; i < 82; i++)
            Push(ships, ships);
        Check(effects.BurstCount == 0 && effects.ParticleCount is >= 24 and <= 39,
            "only drifting debris remains after both blasts and their smoke expire");
        var debris = effects.ParticleCount;
        for (var i = 0; i < 120; i++)
            Push(ships, ships);
        Check(effects.ParticleCount > 0 && effects.ParticleCount < debris,
            "debris persists beyond three seconds and fragments expire at different times");

        var salvo = Enumerable.Range(0, fleetSize).Select(slot => explosion with { ShipSlot = slot }).ToArray();
        for (var i = 0; i < 24; i++)
            Push(ships, ships, salvo);
        Check(effects.ParticleCount == CombatEffects.ParticleLimit && effects.BurstCount == CombatEffects.BurstLimit,
            "six-ship sustained stress hits both caps");
        for (var i = 0; i <= CombatEffects.DebrisMaxSeconds / step; i++)
            Push(ships, ships);
        Check(effects.BurstCount == 0 && effects.ParticleCount == 0 && effects.ShakeOffset == Vector2.Zero,
            "expired effects are reclaimed");
        Push(ships, ships, salvo);
        effects.Consume(2, 1, geometry, ships, previousShots, ships, Array.Empty<CombatEvent>(), step);
        Check(effects.BurstCount == 0 && effects.ParticleCount == 0 && effects.ConsumedEventCount == 0 &&
            effects.ShakeOffset == Vector2.Zero, "round restart cleanup");

        effects.Settings = new() { Enhanced = false };
        Push(ships, ships, fired, explosion, hit);
        Check(effects.BurstCount == 0 && effects.ParticleCount == 0 && effects.ShakeOffset != Vector2.Zero,
            "shake independent of enhanced effects");
        effects.Reset();
        effects.Settings = new() { Shake = false };
        Push(ships, damage, fired, explosion, hit);
        Check(effects.BurstCount == 3 && effects.Recoil(1) != Vector2.Zero && effects.ShakeOffset == Vector2.Zero,
            "enhanced effects independent of shake");
    }

    private static void Check(bool success, string scenario)
    {
        if (!success)
            throw new InvalidOperationException($"Combat effects smoke: {scenario}.");
    }
}
