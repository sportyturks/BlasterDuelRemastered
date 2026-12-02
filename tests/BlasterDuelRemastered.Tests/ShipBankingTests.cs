using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class ShipBankingTests
{
    [Theory]
    [InlineData(true, false, 0)]
    [InlineData(false, true, 16)]
    [InlineData(true, true, 0)]
    public void AppliedTurnsClampAtBothEndsAndLeftWins(bool left, bool right, int limit)
    {
        var ship = new ShipState(4) { IsActive = true };
        ShipFlight.ApplySteering(ship, new(left, right, false));
        for (var tick = 1; tick <= 64; tick++)
            ShipBanking.Advance([ship], tick);
        Assert.Equal(limit, ship.Capture().BankFrame);

        ShipFlight.ApplySteering(ship, default);
        for (var tick = 65; tick <= 67; tick++)
            ShipBanking.Advance([ship], tick);
        Assert.Equal(limit == 0 ? 1 : 15, ship.Capture().BankFrame);
        for (var tick = 68; tick <= 120; tick++)
            ShipBanking.Advance([ship], tick);
        Assert.Equal(8, ship.Capture().BankFrame);
    }

    [Fact]
    public void BankingUsesAbsoluteDeadlinesIncludingRolloverAndPhaseRepeat()
    {
        int[] first = [4, 8, 11, 15, 18, 22, 26, 28, 32, 36];
        foreach (var phase in new[] { 0, 279 })
        {
            var actual = new List<int>();
            for (var tick = 1; tick <= 36; tick++)
            {
                var ship = new ShipState(4) { TurnRight = true };
                ShipBanking.Advance([ship], phase + tick);
                if (ship.BankFrame != 8)
                {
                    Assert.Equal(9, ship.BankFrame);
                    actual.Add(tick);
                }
            }
            Assert.Equal(first, actual);
        }
    }

    [Fact]
    public void RoundConsumesAppliedSteeringAndCrashResetsBankWithoutChangingOldSnapshot()
    {
        var round = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        var right = new TickInput(new(false, true, false), default, default, default);
        for (var tick = 1; tick <= 4; tick++)
            Assert.Equal(8, round.Step(right).Ships[0].BankFrame);

        var ship = round.ShipAt(0);
        ship.AuthorizeLaunch();
        ship.IsActive = true;
        ship.Y = 200;
        for (var tick = 5; tick < 8; tick++)
            Assert.Equal(8, round.Step(right).Ships[0].BankFrame);
        var banked = round.Step(right);
        Assert.Equal(9, banked.Ships[0].BankFrame);
        ship.Y = -1;
        var crash = round.Step(right);
        Assert.Equal(ShipFlightPhase.WaitingToLaunch, crash.Ships[0].Phase);
        Assert.Equal(8, crash.Ships[0].BankFrame);
        Assert.Equal(9, banked.Ships[0].BankFrame);
    }
}
