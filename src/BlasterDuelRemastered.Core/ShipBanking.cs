namespace BlasterDuelRemastered.Core;

internal static class ShipBanking
{
    internal const int Neutral = 8;

    internal static void Advance(ShipState[] ships, long tick)
    {
        var (previous, current) = SimulationTiming.LegacyUpdatesDue(tick);
        for (var update = previous + 1; update <= current; update++)
        {
            if (update % SimulationTiming.LegacyCounterLength % 4 != 0)
                continue;

            foreach (var ship in ships)
            {
                var target = ship.TurnLeft ? 0 : ship.TurnRight ? 16 : Neutral;
                ship.BankFrame += Math.Sign(target - ship.BankFrame);
            }
        }
    }
}
