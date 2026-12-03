using BlasterDuelRemastered.Core;
using static BlasterDuelRemastered.Tests.EnemyAiTests;
using static BlasterDuelRemastered.Tests.RoundScoringTests;

namespace BlasterDuelRemastered.Tests;

public class RoundOutcomeTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void DecidingCollisionPassPreservesLaterKillContactAndCrashOrdering(bool compact)
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype, new ScoringRules(5),
            geometry: compact ? ShipGeometry.Remastered : ShipGeometry.Legacy);
        Kill(match, 0, 4);
        Kill(match, 1, 5);
        var round = match.Round;
        var victim0 = Place(round, 4, 540, 300);
        var victim1 = Place(round, 5, 710, 300);
        var laterContact = Place(round, 2, 200, 300);
        Place(round, 0, 200, 300);
        Place(round, 3, 500, 661);
        victim0.Energy = victim1.Energy = 25;
        ShootAt(round, 0, 0, victim0);
        ShootAt(round, 1, 0, victim1);
        var decided = match.Step(default);
        Assert.Equal(RoundPhase.Slowdown, decided.Phase);
        Assert.Equal(1, decided.FlyoutWinner);
        Assert.Equal(new[] { 9, 10, 0, 0, 0, 0 }, decided.Pilots.Select(p => p.RoundScore));
        Assert.Equal(new int?[] { 0, 1 }, decided.Events.Where(e => e.Kind == MatchEventKind.Qualified).Select(e => e.Slot));
        Assert.Equal(0.5f, laterContact.LegacySpeed); // Later qualifying kill slows even a ship reset by contact.
        Assert.Equal(0.5f, round.ShipAt(5).LegacySpeed);
        Assert.DoesNotContain(decided.Round.CombatEvents, e => e.Kind == CombatEventKind.BoundaryCrash);
        Assert.Equal(new[] { 0, 1 }, Finish(match).Outcome!.Standings.Where(p => p.Awarded).Select(p => p.Slot));
    }

    [Fact]
    public void SlowdownWaitFlyoutAndCompletionKeepLegacyPhaseAndPollingOrder()
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype, new ScoringRules(5, roundTarget: 5));
        Place(match.Round, 0, 200, 300);
        var deciding = Kill(match, 0, 1);
        var firstX = deciding.Round.Ships[0].X;
        var steerAndFire = new TickInput(new(true, false, true), default, default, default);
        var drift = match.Step(steerAndFire);
        Assert.Empty(drift.Round.CombatEvents);
        Assert.Equal(0, drift.Round.Ships[0].HeadingDegrees);
        Assert.InRange(drift.Round.Ships[0].X - firstX, 0.555f, 0.556f);

        for (var i = 1; i < 90; i++)
            Assert.Equal(RoundPhase.Slowdown, match.Step(steerAndFire).Phase);
        var liveShot = match.Round.ShipAt(0).Projectiles[1];
        liveShot.Fire(400, 300, 0, match.Round.Snapshot.Geometry);
        var flyout = match.Step(steerAndFire);
        Assert.Equal(deciding.Round.Tick + 91, flyout.Round.Tick);
        Assert.Equal(RoundPhase.Flyout, flyout.Phase);
        Assert.Equal(2, liveShot.Snapshot.SuccessfulMoves);
        Assert.InRange(flyout.Round.Ships[0].X, -86.667f, -86.666f);
        Assert.Equal(350, flyout.Round.Ships[5].Y);
        Assert.All(flyout.Round.Ships, ship => Assert.True(ship.IsActive));
        var result = Finish(match);
        Assert.Equal(flyout.Round.Tick + 338, result.Round.Tick);
        Assert.True(result.Round.Ships[5].X > 1024);
        Assert.Equal(MatchEventKind.Completed, Assert.Single(result.Events).Kind);
        Assert.Same(result, match.Step(steerAndFire));
    }

    internal static MatchSnapshot Finish(MatchSession match)
    {
        Assert.NotEqual(RoundPhase.Active, match.Snapshot.Phase);
        for (var i = 0; i < 500 && match.Snapshot.Outcome is null; i++)
            match.Step(default);
        Assert.NotNull(match.Snapshot.Outcome);
        return match.Snapshot;
    }
}
