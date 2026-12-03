namespace BlasterDuelRemastered.Core;

public static class SimulationTiming
{
    public const int TicksPerSecond = 60;
    public const double StepSeconds = 1.0 / TicksPerSecond;
    internal const int RoundEndWaitSteps = 90;

    internal const int LegacyCounterLength = 31;
    // Ten legacy cycles (310 updates) map to exactly 279 fixed steps.
    private const int LegacyPhaseLength = 279;

    internal static (int Previous, int Current) LegacyUpdatesDue(long tick)
    {
        var phase = (int)((tick - 1) % LegacyPhaseLength);
        return (phase * 10 / 9, (phase + 1) * 10 / 9);
    }

    internal static int LegacyCounterAt(long tick) =>
        (int)(tick % LegacyPhaseLength * 10 / 9 % LegacyCounterLength);

    internal static (int DurationChecks, int FireTrials) AiDeadlines(long tick)
    {
        var (previous, current) = LegacyUpdatesDue(tick);
        var checks = 0;
        for (var update = previous + 1; update <= current; update++)
        {
            if (update % LegacyCounterLength % 15 == 0)
                checks++;
        }
        return (checks, current - previous);
    }
}
