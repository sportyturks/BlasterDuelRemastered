using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

internal static class ReplayFixture
{
    internal static RoundSnapshot[] Run(long roundId, IReadOnlyList<TickInput> inputs)
    {
        var round = new RoundSimulation(roundId);
        var trace = new RoundSnapshot[inputs.Count + 1];
        trace[0] = round.Snapshot;

        for (var i = 0; i < inputs.Count; i++)
        {
            trace[i + 1] = round.Step(inputs[i]);
        }

        return trace;
    }
}
