using BlasterDuelRemastered.Core;
using Xunit.Abstractions;

namespace BlasterDuelRemastered.Tests;

public class CombatTests(ITestOutputHelper output)
{
    private static readonly TickInput Fire = new(new(false, false, true), default, default, default);

    [Theory]
    [InlineData(true, 20, 10, 123.6f, 216.2f, 129, 217, 137, 225)]
    [InlineData(false, 32, 16, 120, 210, 120, 210, 152, 226)]
    public void FiringUsesPresetGeometryAndInitializesBounds(bool compact, int width, int height,
        float x, float y, int left, int top, int right, int bottom)
    {
        var geometry = compact ? ShipGeometry.Remastered : ShipGeometry.Legacy;
        var round = new RoundSimulation(1, geometry: geometry);
        var shooter = Place(round, 0, 100, 200);
        var combat = new RoundCombat(geometry);
        combat.TryFire(shooter);
        var shot = shooter.Projectiles[0];
        Assert.Equal((width, height), (geometry.ProjectileWidth, geometry.ProjectileHeight));
        Assert.Equal((x, y, 0f, 0), (shot.Snapshot.X, shot.Snapshot.Y, shot.Snapshot.HeadingDegrees, shot.Snapshot.SuccessfulMoves));
        Assert.Equal(new CollisionBounds(left, top, right, bottom), shot.Snapshot.Bounds);
        shot.Retire();
        shooter.X += 100;
        combat.TryFire(shooter);
        Assert.Equal(new ProjectileId(0, 0), shot.Snapshot.Id);
        Assert.Equal(new CollisionBounds(left + 100, top, right + 100, bottom), shot.Snapshot.Bounds);
    }

    [Fact]
    public void FireCapturesPreTurnHeadingAndMovesAtExpectedSpeedWithoutInheritedVelocity()
    {
        var round = new RoundSimulation(1);
        Place(round, 0, 100, 200).LegacySpeed = 6;
        var step = round.Step(Fire with { Slot0 = new(false, true, true) });
        var shot = step.Projectiles[0];
        Assert.Equal(0f, shot.HeadingDegrees);
        Assert.InRange(step.Ships[0].HeadingDegrees, 6.66f, 6.67f);
        Assert.Equal(1, shot.SuccessfulMoves);
        Assert.InRange(shot.X - Assert.Single(step.CombatEvents).X, 16.666f, 16.667f);
        Assert.Equal(216.2f, shot.Y);
        Assert.Equal(Enumerable.Range(0, 12).Select(i => new ProjectileId(i / 2, i % 2)),
            step.Projectiles.Select(p => p.Id));
    }

    [Fact]
    public void SecondaryGateUsesSuccessfulMovesAndPrimaryCanRefireImmediately()
    {
        var round = new RoundSimulation(1);
        var ship = Place(round, 0, 100, 200);
        for (var tick = 1; tick <= 18; tick++)
            Assert.False(round.Step(Fire).Projectiles[1].IsActive);
        Assert.Equal(18, round.Snapshot.Projectiles[0].SuccessfulMoves);
        var secondary = Assert.Single(round.Step(Fire).CombatEvents);
        Assert.Equal(new ProjectileId(0, 1), secondary.Projectile);
        Assert.Empty(round.Step(Fire).CombatEvents);
        ship.Projectiles[0].Retire();
        var primary = Assert.Single(round.Step(Fire).CombatEvents);
        Assert.Equal(new ProjectileId(0, 0), primary.Projectile);
        Assert.Equal(2, round.Snapshot.Projectiles.Count(p => p.IsActive));
    }

    [Theory]
    [InlineData(0, 300, false)]
    [InlineData(1024, 300, false)]
    [InlineData(512, 0, false)]
    [InlineData(512, 700, false)]
    [InlineData(512, 690.25f, false)]
    [InlineData(512, 690, true)]
    public void RetirementIsStrictAndIdempotent(float x, float y, bool active)
    {
        var geometry = ShipGeometry.Remastered;
        var shot = new ProjectileState(new(0, 0));
        shot.Fire(x, y, 90, geometry);
        shot.Advance(ArenaRules.Legacy, geometry);
        Assert.Equal(active, shot.IsActive);
        Assert.Equal(active ? 1 : 0, shot.Snapshot.SuccessfulMoves);
        if (active)
            Assert.True(shot.Snapshot.Y > 700);
        shot.Advance(ArenaRules.Legacy, geometry);
        Assert.False(shot.IsActive);
        var retired = shot.Snapshot;
        shot.Retire();
        shot.Advance(ArenaRules.Legacy, geometry);
        Assert.Equal(retired, shot.Snapshot);
    }

    [Fact]
    public void GroundShotGetsOrderedCollisionFirstAndRetiresWithoutActiveOwnerOrTargets()
    {
        var round = new RoundSimulation(1, geometry: ShipGeometry.Legacy);
        // A stored target box can overlap a ground shot before the target's crash is handled.
        Place(round, 1, 200, 658);
        var owner = round.ShipAt(0);
        owner.Projectiles[0].Fire(210, 691, 0, ShipGeometry.Legacy);
        owner.Projectiles[1].Fire(500, 691, 0, ShipGeometry.Legacy);
        var step = round.Step(default);
        Assert.Equal(75, step.Ships[1].Energy);
        Assert.Equal(new ProjectileId(0, 0), Assert.Single(step.CombatEvents).Projectile);
        Assert.All(step.Projectiles, shot => Assert.False(shot.IsActive));
    }

    [Theory]
    [InlineData(8, 8, true)]
    [InlineData(8, 2, true)]
    [InlineData(9, 8, false)]
    [InlineData(8, 9, false)]
    public void AabbCountsEdgesAndCornersButNotSeparatedBoxes(int left, int top, bool overlaps) =>
        Assert.Equal(overlaps, new CollisionBounds(0, 0, 8, 8).Overlaps(new(left, top, 20, 20)));

    [Fact]
    public void HitsAreOrderedAndConsumedWithImmediateDeathAndContinuedFireFromDeadOwner()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        Place(round, 0, 100, 200);
        var victim = Place(round, 1, 143, 200);
        victim.Energy = 50;
        victim.Projectiles[0].Fire(500, 300, 0, ShipGeometry.Remastered);
        var damage = new List<int>();
        var destroyedTick = 0L;
        for (var tick = 1; tick <= 12; tick++)
        {
            var step = round.Step(tick <= 7 ? Fire : default);
            foreach (var item in step.CombatEvents)
            {
                var target = step.Ships[1];
                var survivor = step.Projectiles[2];
                output.WriteLine($"t={tick} {item.Kind}, owner={item.ShipSlot}, target={item.TargetSlot}, " +
                    $"bolt0.x={step.Projectiles[0].X:F3}, P2={target.Energy}/{target.Phase}, P2 bolt.x={survivor.X:F3}");
                if (item.Kind == CombatEventKind.ProjectileImpact) damage.Add(target.Energy);
                if (item.Kind == CombatEventKind.ShipDestroyed)
                {
                    destroyedTick = step.Tick;
                    Assert.Equal(new[] { CombatEventKind.ProjectileImpact, CombatEventKind.ExplosionActivated,
                        CombatEventKind.ShipDestroyed }, step.CombatEvents.Select(e => e.Kind));
                    Assert.Equal(ShipFlightPhase.WaitingToLaunch, target.Phase);
                    Assert.Equal((232f, 750f), (target.X, target.Y));
                    Assert.True(survivor.IsActive);
                }
            }
        }
        Assert.Equal(new[] { 25, 100 }, damage);
        Assert.Equal(6, destroyedTick);
        Assert.InRange(round.Snapshot.Projectiles[2].X, 699.99f, 700.01f);
        var relaunch = round.Step(default(TickInput) with { Slot1 = Fire.Slot0 });
        Assert.Equal(ShipFlightPhase.Launching, relaunch.Ships[1].Phase);
        Assert.True(relaunch.Projectiles[2].IsActive);
        output.WriteLine($"t=13 P2={relaunch.Ships[1].Phase} at ({relaunch.Ships[1].X:F3}," +
            $"{relaunch.Ships[1].Y:F3}); P2 bolt.x={relaunch.Projectiles[2].X:F3}");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void FullHealthShipSurvivesThreeHitsAndIsDestroyedByTheFourth(bool legacy)
    {
        var geometry = legacy ? ShipGeometry.Legacy : ShipGeometry.Remastered;
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots, geometry: geometry);
        var target = Place(round, 1, 200, 200);
        var shot = round.ShipAt(0).Projectiles[0];
        for (var hit = 1; hit <= 4; hit++)
        {
            shot.Fire(target.X + geometry.ProjectileOriginOffset.X,
                target.Y + geometry.ProjectileOriginOffset.Y, 0, geometry);
            var step = round.Step(default);
            Assert.False(shot.IsActive);
            if (hit < 4)
            {
                Assert.Equal(CombatEventKind.ProjectileImpact, Assert.Single(step.CombatEvents).Kind);
                Assert.Equal(100 - hit * 25, step.Ships[1].Energy);
                Assert.True(step.Ships[1].IsActive);
                Assert.Empty(step.Explosions);
            }
            else
            {
                Assert.Equal(new[] { CombatEventKind.ProjectileImpact, CombatEventKind.ExplosionActivated,
                    CombatEventKind.ShipDestroyed }, step.CombatEvents.Select(item => item.Kind));
                Assert.Equal(100, step.Ships[1].Energy);
                Assert.Equal(ShipFlightPhase.WaitingToLaunch, step.Ships[1].Phase);
                Assert.Single(step.Explosions);
            }
        }
    }

    [Fact]
    public void TargetOrderAndImmediateMutationExcludeWaitingLaunchingAndAlreadyDestroyedShips()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        Place(round, 1, 200, 200).Energy = 25;
        Place(round, 2, 200, 200);
        var launching = round.ShipAt(4);
        launching.X = launching.Y = 200;
        launching.RefreshBounds();
        var waiting = round.ShipAt(3);
        waiting.X = waiting.Y = 200;
        waiting.RefreshBounds();
        foreach (var shot in round.ShipAt(0).Projectiles)
            shot.Fire(216, 217, 0, ShipGeometry.Remastered);
        var snapshot = round.Step(default);
        Assert.Equal(new int?[] { 1, 2 }, snapshot.CombatEvents
            .Where(item => item.Kind == CombatEventKind.ProjectileImpact).Select(item => item.TargetSlot));
        Assert.Equal(ShipFlightPhase.WaitingToLaunch, snapshot.Ships[1].Phase);
        Assert.Equal(75, snapshot.Ships[2].Energy);
        Assert.Equal(100, snapshot.Ships[3].Energy);
        Assert.Equal(100, snapshot.Ships[4].Energy);
        Assert.All(snapshot.Projectiles, shot => Assert.False(shot.IsActive));
    }

    [Fact]
    public void ShipContactMutatesPairOnceAndPreservesBothOwnersProjectiles()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        for (var slot = 0; slot < 2; slot++)
            Place(round, slot, 200, 200).Projectiles[0].Fire(500, 300, 0, ShipGeometry.Remastered);
        var step = round.Step(default);
        Assert.Equal(new[] { CombatEventKind.ShipContact, CombatEventKind.ExplosionActivated,
            CombatEventKind.ShipDestroyed, CombatEventKind.ShipDestroyed }, step.CombatEvents.Select(e => e.Kind));
        Assert.All(step.Ships.Take(2), ship => Assert.Equal(ShipFlightPhase.WaitingToLaunch, ship.Phase));
        Assert.Equal(2, step.Projectiles.Count(shot => shot.IsActive));
    }

    [Fact]
    public void BusyExplosionSuppressesCrashActivationUntilItsTwentyFourthGate()
    {
        var round = new RoundSimulation(1);
        Place(round, 0, 100, -1);
        Assert.Equal(0, Assert.Single(round.Step(default).Explosions).Frame);
        Place(round, 0, 100, -1);
        var busy = round.Step(default);
        Assert.Equal(CombatEventKind.BoundaryCrash, Assert.Single(busy.CombatEvents).Kind);
        Assert.Equal(1, Assert.Single(busy.Explosions).Frame);
        while (round.Snapshot.Tick < 42)
            round.Step(default);
        Assert.Equal(23, Assert.Single(round.Snapshot.Explosions).Frame);
        // Legacy counter rolls over at update 31; update 47 is the final gate, mapped to Core tick 43.
        Place(round, 0, 100, -1);
        var cleared = round.Step(default);
        Assert.Equal(new[] { CombatEventKind.BoundaryCrash, CombatEventKind.ExplosionActivated },
            cleared.CombatEvents.Select(e => e.Kind));
        Assert.Equal(0, Assert.Single(cleared.Explosions).Frame);
    }

    [Theory]
    [InlineData(10, false)]
    [InlineData(10.25f, true)]
    [InlineData(1013.75f, true)]
    [InlineData(1014, false)]
    public void FiringUsesStrictPreMovementShipBounds(float x, bool fires)
    {
        var round = new RoundSimulation(1);
        Place(round, 0, x, 200);
        Assert.Equal(fires, round.Step(Fire).CombatEvents.Any(item => item.Kind == CombatEventKind.ProjectileFired));
    }

    [Fact]
    public void LaterShooterCanHitAfterDyingAndAnOccupiedExplosionIsOverwrittenOnLethalImpact()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        var geometry = ShipGeometry.Remastered;
        var one = Place(round, 1, 200, -1);
        round.Step(default); // Makes slot 1's explosion busy before the later kill.
        Place(round, 1, 200, 200).Energy = 25;
        Place(round, 2, 400, 200).Energy = 25;
        round.ShipAt(0).Projectiles[0].Fire(216, 217, 0, geometry);
        one.Projectiles[0].Fire(416, 217, 0, geometry);
        var step = round.Step(default);
        var impacts = step.CombatEvents.Where(item => item.Kind == CombatEventKind.ProjectileImpact);
        Assert.Equal(new[] { (0, (int?)1), (1, (int?)2) }, impacts.Select(item => (item.ShipSlot, item.TargetSlot)));
        Assert.Equal(new[] { CombatEventKind.ProjectileImpact, CombatEventKind.ExplosionActivated,
            CombatEventKind.ShipDestroyed, CombatEventKind.ProjectileImpact, CombatEventKind.ExplosionActivated,
            CombatEventKind.ShipDestroyed }, step.CombatEvents.Select(item => item.Kind));
        Assert.Equal(new ExplosionSnapshot(1, 412, 210.4f, 0, true), step.Explosions[1]);
        Assert.All(step.Projectiles, shot => Assert.False(shot.IsActive));
    }

    [Fact]
    public void ManualFireRequiresFreshActivePressThenRepeatsWhileHeld()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        for (var tick = 1; tick <= 75; tick++)
            Assert.Empty(round.Step(Fire).CombatEvents);
        round.Step(default);
        Assert.Equal(CombatEventKind.ProjectileFired, Assert.Single(round.Step(Fire).CombatEvents).Kind);
        for (var tick = 0; tick < 17; tick++)
            Assert.Empty(round.Step(Fire).CombatEvents);
        Assert.Equal(new ProjectileId(0, 1), Assert.Single(round.Step(Fire).CombatEvents).Projectile);
    }

    [Fact]
    public void AutomaticModeAllowsHeldFireAsSoonAsAlreadyActive()
    {
        var round = new RoundSimulation(1);
        for (var tick = 1; tick <= 72; tick++)
            Assert.Empty(round.Step(Fire).CombatEvents);
        Assert.Equal(CombatEventKind.ProjectileFired, Assert.Single(round.Step(Fire).CombatEvents).Kind);
    }

    [Fact]
    public void ReplayedCombatSnapshotsDoNotAliasMutableStateOrDrainEvents()
    {
        var one = new RoundSimulation(1);
        var two = new RoundSimulation(1);
        Place(one, 0, 100, 200);
        Place(two, 0, 100, 200);
        var first = one.Step(Fire);
        two.Step(Fire);
        for (var tick = 0; tick < 120; tick++)
        {
            var left = one.Step(Fire);
            var right = two.Step(Fire);
            Assert.Equal<ShipSnapshot>(left.Ships, right.Ships);
            Assert.Equal<ProjectileSnapshot>(left.Projectiles, right.Projectiles);
            Assert.Equal<CombatEvent>(left.CombatEvents, right.CombatEvents);
            Assert.Equal<ExplosionSnapshot>(left.Explosions, right.Explosions);
        }
        Assert.Equal(1, first.Projectiles[0].SuccessfulMoves);
        Assert.Single(first.CombatEvents);
        Assert.Throws<NotSupportedException>(() => ((IList<CombatEvent>)first.CombatEvents)[0] = default);
        Assert.Throws<NotSupportedException>(() => ((IList<ProjectileSnapshot>)first.Projectiles)[0] = default);
    }

    private static ShipState Place(RoundSimulation round, int slot, float x, float y)
    {
        var ship = round.ShipAt(slot);
        ship.AuthorizeLaunch();
        ship.X = x;
        ship.Y = y;
        ship.Heading = 0;
        ship.LegacySpeed = 0;
        ship.IsActive = true;
        ship.LaunchInitialized = true;
        ship.RefreshBounds();
        return ship;
    }
}
