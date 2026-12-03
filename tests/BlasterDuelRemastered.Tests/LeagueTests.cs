using BlasterDuelRemastered.Core;
using static BlasterDuelRemastered.Tests.EnemyAiTests;
using static BlasterDuelRemastered.Tests.RoundOutcomeTests;
using static BlasterDuelRemastered.Tests.RoundScoringTests;

namespace BlasterDuelRemastered.Tests;

public class LeagueTests
{
    [Fact]
    public void RestartKeepsStandingsAndSeedThenNewLeagueResetsThem()
    {
        var match = new MatchSession(new RoundRoster(2), new ScoringRules(5, roundTarget: 5, leagueTarget: 2), uint.MaxValue);
        Kill(match, 0, 4);
        Assert.False(match.RestartRound(LaunchMode.Automatic, ShipGeometry.Legacy));
        var first = Finish(match);
        Assert.False(first.Outcome!.LeagueEnded);
        Assert.Same(first, match.Step(default));
        Assert.Equal(1, first.Pilots[0].LeaguePoints);
        Assert.True(match.Continue(LaunchMode.ManualForHumanSlots, ShipGeometry.Legacy));
        Assert.False(match.Continue(LaunchMode.Automatic, ShipGeometry.Legacy));
        Assert.Equal(0u, match.Snapshot.AiSeed);
        Assert.Equal(2, match.Snapshot.RoundNumber);
        Assert.True(match.RestartRound(LaunchMode.ManualForHumanSlots, ShipGeometry.Legacy));
        Assert.Equal(2, match.Snapshot.RoundNumber);
        Assert.Equal(0u, match.Snapshot.AiSeed);
        Assert.Equal(1, match.Snapshot.Pilots[0].LeaguePoints);
        Assert.All(match.Snapshot.Pilots, pilot => Assert.Equal(pilot.Slot < 2, pilot.IsHuman));
        Assert.All(match.Snapshot.Pilots, pilot => Assert.Equal(0, pilot.RoundScore));
        Kill(match, 0, 4);
        var final = Finish(match);
        Assert.True(final.Outcome!.LeagueEnded);
        Assert.Equal(0, final.Outcome.Champion);
        Assert.Equal(2, final.Pilots[0].LeaguePoints);
        Assert.True(match.Continue(LaunchMode.ManualForHumanSlots, ShipGeometry.Remastered));
        Assert.Equal(1, match.Snapshot.RoundNumber);
        Assert.Equal(uint.MaxValue, match.Snapshot.AiSeed);
        Assert.True(match.Snapshot.Round.RoundId > final.Round.RoundId);
        Assert.All(match.Snapshot.Pilots, pilot => Assert.Equal(0, pilot.LeaguePoints));
    }

    [Fact]
    public void LeagueRouteSticksEvenIfLaterPenaltyRemovesQualificationAndChangesBanner()
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype, new ScoringRules(5, roundTarget: 5, leagueTarget: 2));
        Kill(match, 0, 5);
        Finish(match);
        match.Continue(LaunchMode.ManualForHumanSlots, ShipGeometry.Remastered);
        var round = match.Round;
        var firstVictim = Place(round, 5, 600, 300);
        var laterVictim = Place(round, 0, 400, 300);
        firstVictim.Energy = laterVictim.Energy = 25;
        ShootAt(round, 0, 0, firstVictim);
        ShootAt(round, 1, 0, laterVictim);
        match.Step(default);
        var result = Finish(match);
        Assert.True(result.Outcome!.LeagueEnded);
        Assert.Null(result.Outcome.Champion);
        Assert.Equal(1, result.Outcome.FlyoutWinner);
        Assert.Equal(new[] { 0, 1, 2, 3, 4, 5 }, result.Outcome.Standings.Select(p => p.Slot));
        Assert.Equal((4, 1, false), (result.Pilots[0].RoundScore, result.Pilots[0].LeaguePoints, result.Pilots[0].Awarded));
        Assert.Equal((5, 1, true), (result.Pilots[1].RoundScore, result.Pilots[1].LeaguePoints, result.Pilots[1].Awarded));
    }

    [Fact]
    public void RestartDiscardsUnawardedScoreAndSeedsHeldLaunchInput()
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype);
        Kill(match, 0, 5);
        var confirmHeld = new TickInput(new(false, false, true), default, default, default);
        Assert.True(match.RestartRound(LaunchMode.ManualForHumanSlots, ShipGeometry.Remastered, confirmHeld));
        Assert.Equal(0, match.Step(confirmHeld).Pilots[0].RoundScore);
        Assert.Equal(ShipFlightPhase.WaitingToLaunch, match.Snapshot.Round.Ships[0].Phase);
        match.Step(default);
        Assert.Equal(ShipFlightPhase.Launching, match.Step(confirmHeld).Round.Ships[0].Phase);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SeededSixAiLeaguesReplayThroughResultsAndRestarts(bool compact)
    {
        var geometry = compact ? ShipGeometry.Remastered : ShipGeometry.Legacy;
        MatchSession Create() => new(new RoundRoster(0), new ScoringRules(5, roundTarget: 5, leagueTarget: 2), geometry: geometry);
        var first = Create();
        var replay = Create();
        for (var tick = 0; tick < 15_000; tick++)
        {
            var a = first.Step(default);
            var b = replay.Step(default);
            Assert.Equal((a.Round.RoundId, a.Round.Tick, a.Phase, a.AiSeed), (b.Round.RoundId, b.Round.Tick, b.Phase, b.AiSeed));
            Assert.True(a.Pilots.SequenceEqual(b.Pilots) && a.Events.SequenceEqual(b.Events) &&
                a.Round.Ships.SequenceEqual(b.Round.Ships) && a.Round.Projectiles.SequenceEqual(b.Round.Projectiles) &&
                a.Round.CombatEvents.SequenceEqual(b.Round.CombatEvents) && a.Round.Explosions.SequenceEqual(b.Round.Explosions));
            if (a.Outcome is not { } outcome)
                continue;
            Assert.Equal((outcome.FlyoutWinner, outcome.LeagueEnded, outcome.Champion),
                (b.Outcome!.FlyoutWinner, b.Outcome.LeagueEnded, b.Outcome.Champion));
            Assert.Equal(outcome.Standings, b.Outcome.Standings);
            first.Continue(LaunchMode.ManualForHumanSlots, geometry);
            replay.Continue(LaunchMode.ManualForHumanSlots, geometry);
            if (outcome.LeagueEnded)
            {
                Assert.Equal(1, first.Snapshot.RoundNumber);
                return;
            }
        }
        Assert.Fail("League did not complete within the replay budget.");
    }
}
