namespace BlasterDuelRemastered.Core;

internal static class ShipFlight
{
    internal const double LegacyStepSeconds = 0.015;
    private const float LegacyCruiseSpeed = 6;
    private const float TurnPerStep = (float)(400 * SimulationTiming.StepSeconds);
    private const double StepRatio = SimulationTiming.StepSeconds / LegacyStepSeconds;
    private const double LegacyGrowth = 1.03;
    private const double LegacyOffset = 0.02 * LegacyGrowth;

    private static readonly double LaunchGrowth = Math.Pow(LegacyGrowth, StepRatio);
    private static readonly double LaunchOffset = LegacyOffset * (LaunchGrowth - 1) / (LegacyGrowth - 1);

    internal static float ToUnitsPerSecond(float speed) => (float)(speed / LegacyStepSeconds);

    internal static void ApplySteering(ShipState ship, PlayerCommand command)
    {
        if (!ship.IsActive)
        {
            return;
        }

        ship.TurnLeft = command.TurnLeft;
        ship.TurnRight = command.TurnRight;
        if (ship.TurnLeft)
        {
            ship.Heading -= TurnPerStep;
        }
        else if (ship.TurnRight)
        {
            ship.Heading += TurnPerStep;
        }
    }

    internal static void Advance(ShipState ship, ArenaRules arena, Action<ShipState>? onCrash = null)
    {
        ship.X = arena.WrapShipX(ship.X);
        if (ArenaRules.IsBoundaryCrash(ship.Y, ship.IsActive))
        {
            onCrash?.Invoke(ship);
            ship.ResetForLaunch();
            if (ship.WaitingToLaunch)
            {
                ship.RefreshBounds();
            }
        }

        if (ship.WaitingToLaunch)
        {
            return;
        }

        if (!ship.IsActive)
        {
            AdvanceLaunch(ship);
        }

        AdvancePosition(ship);
    }

    internal static void AdvancePosition(ShipState ship)
    {
        var distance = (float)(ship.LegacySpeed * StepRatio);
        var radians = ship.Heading * 3.14159 / 180.0;
        ship.X += distance * (float)Math.Cos(radians);
        ship.Y += distance * (float)Math.Sin(radians);
        ship.RefreshBounds();
    }

    private static void AdvanceLaunch(ShipState ship)
    {
        if (!ship.LaunchInitialized)
        {
            ship.LegacySpeed = 0;
            ship.LaunchInitialized = true;
        }
        else if (ship.LegacySpeed < LegacyCruiseSpeed)
        {
            ship.LegacySpeed = (float)(LaunchGrowth * ship.LegacySpeed + LaunchOffset);
        }
        else
        {
            ship.LegacySpeed = LegacyCruiseSpeed;
            ship.IsActive = true;
        }
    }
}
