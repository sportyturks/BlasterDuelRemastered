using BlasterDuelRemastered.Core;
using static BlasterDuelRemastered.Tests.EnemyAiTests;

namespace BlasterDuelRemastered.Tests;

public class AiOrderTests
{
    [Fact]
    public void MappedDurationGatesAndFallbackTrialsCarryPhaseAcrossRollover()
    {
        var deadlines = Enumerable.Range(1, 308).Select(t => SimulationTiming.AiDeadlines(t)).ToArray();
        Assert.Equal(new[] { 14, 27, 28, 42, 55, 56 }, Enumerable.Range(1, 56)
            .Where(t => deadlines[t - 1].DurationChecks != 0));
        Assert.Equal((1, 2), deadlines[27 - 1]);
        Assert.Equal((1, 1), deadlines[28 - 1]);
        Assert.Equal(310, deadlines.Take(279).Sum(pair => pair.FireTrials));
        Assert.Equal(30, deadlines.Take(279).Sum(pair => pair.DurationChecks));
        Assert.Equal(deadlines.Take(29), deadlines.Skip(279));
    }

    [Fact]
    public void LaterObservationSeesEarlierMovementWhileEarlierObservationUsesUnmovedTarget()
    {
        var draw = new Script(0, 1, 0, 1);
        var round = new RoundSimulation(1, LaunchMode.Automatic, default, null, new(1), draw.Next);
        Place(round, 0, 300, 400);
        Place(round, 4, 800, 300, 180);
        Place(round, 5, 500, 300);
        var first = round.Step(default);
        Assert.Equal(5, round.GetAiDecision(4)!.Value.TargetSlot);
        Assert.Equal(500, round.GetAiDecision(4)!.Value.TargetX);
        Assert.Equal(0, round.GetAiDecision(5)!.Value.TargetSlot);
        Assert.Equal(first.Ships[0].X, round.GetAiDecision(5)!.Value.TargetX);
        Assert.Equal(0, first.Ships[5].HeadingDegrees);
        Assert.True(round.ShipAt(5).TurnRight);
        Assert.Equal(4, draw.Count);
    }

    [Fact]
    public void NewTurnIsAppliedBeforeNextShotAndNotBeforeTheCurrentMove()
    {
        var draw = new Script(0, 1, 0);
        var round = new RoundSimulation(1, LaunchMode.Automatic, default, null, new(1), draw.Next);
        Place(round, 0, 500, 310, 90);
        Place(round, 5, 500, 100);
        var first = round.Step(default);
        Assert.Equal(0, first.Ships[5].HeadingDegrees);
        Assert.True(round.ShipAt(5).TurnRight);
        Assert.Empty(first.CombatEvents);
        var second = round.Step(default);
        Assert.InRange(second.Ships[5].HeadingDegrees, 6.66f, 6.67f);
        var shot = second.Projectiles[10];
        Assert.Equal(second.Ships[5].HeadingDegrees, shot.HeadingDegrees);
        Assert.Equal(1, shot.SuccessfulMoves);
        Assert.Equal(CombatEventKind.ProjectileFired, Assert.Single(second.CombatEvents).Kind);
    }

    [Fact]
    public void AiShotCannotHitUntilNextCollisionPassButHumanShotCanHitImmediately()
    {
        var draw = new Script(0);
        var round = new RoundSimulation(1, LaunchMode.Automatic, default, ShipGeometry.Legacy, new(1), draw.Next);
        Place(round, 0, 350, 300);
        Place(round, 5, 311, 300);
        var first = round.Step(default);
        Assert.Equal(CombatEventKind.ProjectileFired, Assert.Single(first.CombatEvents).Kind);
        Assert.Equal(100, first.Ships[0].Energy);
        Assert.Equal(1, first.Projectiles[10].SuccessfulMoves);
        var second = round.Step(default);
        var impact = second.CombatEvents.First();
        Assert.Equal((CombatEventKind.ProjectileImpact, 5, (int?)0), (impact.Kind, impact.ShipSlot, impact.TargetSlot));
        Assert.Equal(75, second.Ships[0].Energy);

        var reversed = new RoundSimulation(1, geometry: ShipGeometry.Legacy);
        Place(reversed, 0, 311, 300);
        Place(reversed, 5, 350, 300);
        var humanFire = reversed.Step(new(new(false, false, true), default, default, default));
        Assert.Equal(new[] { CombatEventKind.ProjectileFired, CombatEventKind.ProjectileImpact },
            humanFire.CombatEvents.Select(item => item.Kind));
    }

    [Fact]
    public void CoalescedFallbackDrawsRunInSlotOrderBeforeXAndWeaponRejection()
    {
        var draw = new Script(1, 500, 100, 0, 15, 1, 510, 100, 0, 15, 1, 520, 100, 0, 15);
        var round = new RoundSimulation(1, LaunchMode.Automatic, default, null, new(3), draw.Next);
        for (var tick = 1; tick < 9; tick++)
            round.Step(default);
        Place(round, 3, 10, 300);
        Place(round, 4, 300, 300).Projectiles[0].Fire(400, 400, 0, ShipGeometry.Remastered);
        Place(round, 5, 700, 300);
        var result = round.Step(default);
        var shot = Assert.Single(result.CombatEvents);
        Assert.Equal(new ProjectileId(5, 0), shot.Projectile);
        Assert.Equal(500, round.GetAiDecision(3)!.Value.TargetX);
        Assert.Equal(510, round.GetAiDecision(4)!.Value.TargetX);
        Assert.Equal(520, round.GetAiDecision(5)!.Value.TargetX);
        Assert.Equal(15, draw.Count);
    }

    [Fact]
    public void DestroyedAiCannotDecideOrFireThatTickAndKeepsItsBrainForAutoRespawn()
    {
        var draw = new Script(0);
        var round = new RoundSimulation(1, LaunchMode.Automatic, default, ShipGeometry.Legacy, new(1), draw.Next);
        Place(round, 0, 600, 300);
        var ai = Place(round, 5, 400, 300);
        Assert.Contains(round.Step(default).CombatEvents, item => item.Kind == CombatEventKind.ProjectileFired);
        var originalDecision = round.GetAiDecision(5);
        ai.Energy = 25;
        round.ShipAt(0).Projectiles[0].Fire(411, 320, 0, ShipGeometry.Legacy);
        var step = round.Step(default);
        Assert.Contains(step.CombatEvents, item => item is { Kind: CombatEventKind.ShipDestroyed, ShipSlot: 5 });
        Assert.DoesNotContain(step.CombatEvents, item => item is { Kind: CombatEventKind.ProjectileFired, ShipSlot: 5 });
        Assert.Equal(originalDecision, round.GetAiDecision(5));
        Assert.Equal(ShipFlightPhase.Launching, step.Ships[5].Phase);
        Assert.True(step.Projectiles[10].IsActive);
        for (var i = 1; i < 71; i++)
            step = round.Step(default);
        Assert.True(step.Ships[5].IsActive);
        Assert.Equal(1, draw.Count);
    }
}
