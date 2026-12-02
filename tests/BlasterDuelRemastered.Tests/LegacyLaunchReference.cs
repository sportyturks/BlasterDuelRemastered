namespace BlasterDuelRemastered.Tests;

// Nominal 15 ms model, not an observed Win32 timer trace.
internal static class LegacyLaunchReference
{
    internal const double StepSeconds = 0.015;

    internal static IReadOnlyList<LaunchSample> Run(bool fresh)
    {
        var trace = new List<LaunchSample> { new(0, 0, 70, 750, false) };
        var ship = trace[0];
        var radians = 270 * 3.14159 / 180;
        while (!ship.IsActive)
        {
            var tick = ship.Tick + 1;
            var active = ship.LegacySpeed >= 6;
            var speed = active ? 6f : fresh && tick == 1 ? 0f : (float)((ship.LegacySpeed + 0.02) * 1.03);
            ship = new(tick, speed, ship.X + speed * (float)Math.Cos(radians),
                ship.Y + speed * (float)Math.Sin(radians), active);
            trace.Add(ship);
        }

        return trace;
    }
}

internal readonly record struct LaunchSample(int Tick, float LegacySpeed, float X, float Y, bool IsActive);
