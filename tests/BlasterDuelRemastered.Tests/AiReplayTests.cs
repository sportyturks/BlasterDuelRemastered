using BlasterDuelRemastered.Core;
using Xunit.Abstractions;

namespace BlasterDuelRemastered.Tests;

public class AiReplayTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void RosterUsesStableSlotsAndOnlyHumansCanLaunchManually(int humans)
    {
        var roster = new RoundRoster(humans);
        Assert.Equal(6 - humans, roster.AiCount);
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots, roster: roster);
        var ignored = new PlayerCommand(true, true, true);
        var masked = new TickInput(humans > 0 ? default : ignored, humans > 1 ? default : ignored,
            humans > 2 ? default : ignored, humans > 3 ? default : ignored);
        var control = new RoundSimulation(1, LaunchMode.ManualForHumanSlots, roster: roster);
        RoundSnapshot step = default;
        for (var tick = 1; tick <= 73; tick++)
        {
            step = round.Step(masked);
            Assert.Equal(round.Snapshot.Ships, control.Step(default).Ships);
            Assert.Equal(round.Snapshot.CombatEvents, control.Snapshot.CombatEvents);
            Assert.Equal(Enumerable.Range(0, 6), step.Ships.Select(ship => ship.Slot));
            for (var slot = 0; slot < 6; slot++)
                Assert.Equal(slot >= humans, round.GetAiDecision(slot).HasValue);
            Assert.All(step.Ships.Take(humans), ship => Assert.Equal(ShipFlightPhase.WaitingToLaunch, ship.Phase));
            Assert.All(step.Ships.Skip(humans), ship =>
                Assert.Equal(tick < 72 ? ShipFlightPhase.Launching : ShipFlightPhase.Active, ship.Phase));
        }

        if (humans > 0)
        {
            step = round.Step(new(ignored, ignored, ignored, ignored));
            Assert.All(step.Ships.Take(humans), ship => Assert.Equal(ShipFlightPhase.Launching, ship.Phase));
            Assert.DoesNotContain(step.CombatEvents, item => item.Kind == CombatEventKind.ProjectileFired && item.ShipSlot < humans);
        }
    }

    [Fact]
    public void LegacyPrototypeStaysNoAiAndHumanAutomaticOverrideStillWorks()
    {
        var legacy = new RoundSimulation(1, roster: RoundRoster.LegacyPrototype);
        Assert.Equal(0, legacy.Roster.AiCount);
        Assert.All(legacy.Step(default).Ships, ship => Assert.Null(legacy.GetAiDecision(ship.Slot)));
        var automatic = new RoundSimulation(1, LaunchMode.Automatic, roster: new RoundRoster(1));
        Assert.All(automatic.Step(default).Ships, ship => Assert.Equal(ShipFlightPhase.Launching, ship.Phase));
    }

    [Fact]
    public void VersionOneRandomSourceHasStableVector()
    {
        var random = new RandomSource(0);
        Assert.Equal(new uint[] { 0xE220A839, 0x6E789E6A, 0x06C45D18, 0xF88BB8A8 },
            Enumerable.Range(0, 4).Select(_ => random.Next()));
    }

    [Theory]
    [InlineData(0, true, 36_000)]
    [InlineData(0, false, 36_000)]
    [InlineData(1, true, 2_400)]
    [InlineData(4, false, 2_400)]
    public void SeededBattlesReplayExactlyAndGenerateCombat(int humans, bool compact, int ticks)
    {
        var geometry = compact ? ShipGeometry.Remastered : ShipGeometry.Legacy;
        var roster = new RoundRoster(humans);
        RoundSimulation Create(uint seed) => new(5, LaunchMode.ManualForHumanSlots, geometry: geometry, roster: roster, aiSeed: seed);
        var first = Create(1);
        var replay = Create(1);
        var different = Create(2);
        var seedDiverged = false;
        var fired = 0;
        var impacts = 0;
        var destroyed = 0;
        var activeSlots = 0;
        for (var tick = 1; tick <= ticks; tick++)
        {
            var input = Commands(tick, humans);
            var expected = first.Step(input);
            // Additional observer reads must not mutate AI state or consume any gameplay randomness.
            if (tick % 3 == 0)
            {
                for (var slot = 0; slot < 6; slot++)
                    Assert.Equal(first.GetAiDecision(slot), first.GetAiDecision(slot));
            }
            var actual = replay.Step(input);
            Assert.Equal(expected.Tick, actual.Tick);
            Assert.Equal(expected.Input, actual.Input);
            Assert.True(expected.Ships.SequenceEqual(actual.Ships) &&
                expected.Projectiles.SequenceEqual(actual.Projectiles) &&
                expected.CombatEvents.SequenceEqual(actual.CombatEvents) &&
                expected.Explosions.SequenceEqual(actual.Explosions),
                $"Gameplay divergence at tick {tick}.");
            for (var slot = 0; slot < 6; slot++)
                Assert.Equal(first.GetAiDecision(slot), replay.GetAiDecision(slot));
            if (!seedDiverged)
                seedDiverged = !expected.Ships.SequenceEqual(different.Step(input).Ships);
            foreach (var ship in actual.Ships)
            {
                Assert.True(float.IsFinite(ship.X) && float.IsFinite(ship.Y) && float.IsFinite(ship.HeadingDegrees));
                if (ship.IsActive)
                    activeSlots |= 1 << ship.Slot;
            }
            foreach (var item in actual.CombatEvents)
            {
                if (item.Kind == CombatEventKind.ProjectileFired) fired++;
                if (item.Kind == CombatEventKind.ProjectileImpact) impacts++;
                if (item.Kind == CombatEventKind.ShipDestroyed) destroyed++;
            }
        }
        Assert.True(seedDiverged);
        Assert.Equal(0b11_1111, activeSlots);
        Assert.True(fired > 0 && impacts > 0 && destroyed > 0,
            $"Expected meaningful combat: {fired} fires, {impacts} impacts, {destroyed} destructions.");
        output.WriteLine($"{humans} human, {geometry.Width}x{geometry.Height}, {ticks} ticks: " +
            $"{fired} fires, {impacts} impacts, {destroyed} destructions.");
    }

    private static TickInput Commands(int tick, int humans)
    {
        PlayerCommand Command(int slot)
        {
            if (slot >= humans)
                return default;
            var phase = (tick + slot * 12) % 98;
            return new(phase < 20, phase is > 45 and < 65, phase < 8);
        }
        return new(Command(0), Command(1), Command(2), Command(3));
    }
}
