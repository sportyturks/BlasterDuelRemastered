using BlasterDuelRemastered.Core;
using static BlasterDuelRemastered.Tests.EnemyAiTests;

namespace BlasterDuelRemastered.Tests;

public class RoundScoringTests
{
    [Fact]
    public void SettingsMatchLegacyDefaultsAndRanges()
    {
        var defaults = new ScoringRules();
        Assert.Equal((2, 1, 8, 6), (defaults.KillReward, defaults.DeathPenalty, defaults.RoundTarget, defaults.LeagueTarget));
        Assert.Equal(0, new ScoringRules(1, 0, 5, 1).DeathPenalty);
        Assert.Equal(99, new ScoringRules(5, 5, 99, 99).LeagueTarget);
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(killReward: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(killReward: 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(deathPenalty: -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(deathPenalty: 6));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(roundTarget: 4));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(roundTarget: 100));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(leagueTarget: 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new ScoringRules(leagueTarget: 100));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void TwoHitsKillAndLethalShotFromInactiveOwnerScoresInOrder(bool compact)
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype,
            geometry: compact ? ShipGeometry.Remastered : ShipGeometry.Legacy);
        var round = match.Round;
        var victim = Place(round, 1, 450, 300);
        ShootAt(round, 0, 0, victim);
        var hit = match.Step(default);
        Assert.Empty(hit.Events);
        Assert.Equal(50, hit.Round.Ships[1].Energy);
        ShootAt(round, 0, 0, victim);
        var killed = match.Step(default);
        Assert.Equal(new MatchEvent[] { new(MatchEventKind.DeathPenalty, 1, 0),
            new(MatchEventKind.KillReward, 0, 2) }, killed.Events);
        Assert.Equal(0, hit.Pilots[0].RoundScore);
        Assert.Equal(2, killed.Pilots[0].RoundScore);
        Assert.Contains(killed.Round.CombatEvents, e => e is { Kind: CombatEventKind.ShipDestroyed, ShipSlot: 1 });
    }

    [Fact]
    public void ContactPenalisesBothOnceAndCannotAwardKillPoints()
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype);
        var round = match.Round;
        Kill(match, 0, 4);
        Kill(match, 1, 5);
        Place(round, 0, 300, 300);
        Place(round, 1, 300, 300);
        var contact = match.Step(default);
        Assert.Equal(new MatchEvent[] { new(MatchEventKind.DeathPenalty, 1, 1),
            new(MatchEventKind.DeathPenalty, 0, 1) }, contact.Events);
    }

    [Fact]
    public void BusyExplosionOwnedByShooterSuppressesItsCrashPenaltyButNotTheReset()
    {
        var match = new MatchSession(RoundRoster.LegacyPrototype);
        Kill(match, 0, 4);
        Place(match.Round, 0, 300, 661);
        var busy = match.Step(default);
        Assert.Equal(2, busy.Pilots[0].RoundScore);
        Assert.Empty(busy.Events);
        Assert.Contains(busy.Round.CombatEvents, item => item.Kind == CombatEventKind.BoundaryCrash);
        Assert.Equal(ShipFlightPhase.WaitingToLaunch, busy.Round.Ships[0].Phase);
        for (var i = 0; i < 60; i++)
            match.Step(default);
        Place(match.Round, 0, 300, 661);
        var clear = match.Step(default);
        Assert.Equal(new MatchEvent(MatchEventKind.DeathPenalty, 0, 1), Assert.Single(clear.Events));
    }

    internal static void ShootAt(RoundSimulation round, int owner, int weapon, ShipState victim) =>
        round.ShipAt(owner).Projectiles[weapon].Fire(victim.X + 20, victim.Y + 20, 0, round.Snapshot.Geometry);

    internal static MatchSnapshot Kill(MatchSession match, int owner, int target)
    {
        var victim = Place(match.Round, target, 350 + 50 * target, 300);
        victim.Energy = 25;
        ShootAt(match.Round, owner, 0, victim);
        return match.Step(default);
    }
}
