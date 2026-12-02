using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class ManualLaunchTests
{
    private static readonly TickInput Fire = new(new(false, false, true), default, default, default);
    private static RoundSimulation Manual() => new(1, LaunchMode.ManualForHumanSlots);

    [Fact]
    public void HumanSlotsWaitAtSpawnWhileUncontrolledSlotsLaunchAutomatically()
    {
        var round = Manual();
        var initial = round.Snapshot;
        var turn = new TickInput(new(true, true, false), default, default, default);
        for (var i = 0; i < 80; i++)
            round.Step(turn);

        Assert.All(initial.Ships.Take(4), ship => Assert.Equal(ShipFlightPhase.WaitingToLaunch, ship.Phase));
        Assert.Equal(initial.Ships.Take(4), round.Snapshot.Ships.Take(4));
        Assert.All(round.Snapshot.Ships.Skip(4), ship => Assert.True(ship.IsActive));
    }

    [Fact]
    public void FireStartsUnchangedLaunchAndHoldingThroughActivationDoesNotRequestFire()
    {
        var round = Manual();
        var automatic = new RoundSimulation(1, LaunchMode.Automatic);
        var fireAndTurn = Fire with { Slot0 = new(true, false, true) };
        for (var i = 1; i <= 72; i++)
        {
            var actual = round.Step(fireAndTurn).Ships[0];
            Assert.Equal(automatic.Step(default).Ships[0], actual);
            Assert.Equal(i == 72 ? ShipFlightPhase.Active : ShipFlightPhase.Launching, actual.Phase);
        }

        Assert.False(round.Step(Fire).Ships[0].FireRequested);
        round.Step(default);
        Assert.True(round.Step(Fire).Ships[0].FireRequested);
        Assert.False(round.Step(Fire).Ships[0].FireRequested);
    }

    [Fact]
    public void PressOnActivationTickIsNotAWeaponRequest()
    {
        var round = Manual();
        round.Step(Fire);
        for (var i = 2; i <= 71; i++)
            round.Step(default);

        var activation = round.Step(Fire).Ships[0];
        Assert.True(activation.IsActive);
        Assert.False(activation.FireRequested);
        Assert.False(round.Step(Fire).Ships[0].FireRequested);
    }

    [Fact]
    public void CrashReturnsToSpawnAndRequiresReleaseBeforeRelaunch()
    {
        var round = Manual();
        for (var i = 0; i < 160; i++)
            Assert.NotEqual(ShipFlightPhase.WaitingToLaunch, round.Step(Fire).Ships[0].Phase);

        var waiting = Assert.Single(round.Step(Fire).Ships.Take(1));
        Assert.Equal(new ShipSnapshot(0, 70, 750, 270, 0, 100, ShipFlightPhase.WaitingToLaunch, false),
            waiting with { Bounds = default });
        Assert.Equal(waiting, round.Step(Fire).Ships[0]);
        Assert.Equal(waiting, round.Step(default).Ships[0]);
        var relaunch = round.Step(Fire).Ships[0];
        Assert.Equal(ShipFlightPhase.Launching, relaunch.Phase);
        Assert.InRange(relaunch.SpeedUnitsPerSecond, 1.528f, 1.529f);
        for (var i = 2; i <= 70; i++)
            Assert.Equal(ShipFlightPhase.Launching, round.Step(Fire).Ships[0].Phase);
        Assert.True(round.Step(Fire).Ships[0].IsActive);
    }

    [Fact]
    public void PreviouslyHeldInputDoesNotLaunchAfterRestart()
    {
        var round = new RoundSimulation(2, LaunchMode.ManualForHumanSlots, Fire);
        Assert.Equal(ShipFlightPhase.WaitingToLaunch, round.Step(Fire).Ships[0].Phase);
        round.Step(default);
        Assert.Equal(ShipFlightPhase.Launching, round.Step(Fire).Ships[0].Phase);
    }

    [Fact]
    public void IdenticalManualInputsReplayTheSameFlightAndFireEdges()
    {
        var first = Manual();
        var second = Manual();
        for (var tick = 0; tick < 450; tick++)
        {
            var command = tick % 31 < 5 ? default : Fire;
            var expected = first.Step(command);
            Assert.Equal<ShipSnapshot>(expected.Ships, second.Step(command).Ships);
            Assert.Equal(expected, first.Snapshot);
        }
    }
}
