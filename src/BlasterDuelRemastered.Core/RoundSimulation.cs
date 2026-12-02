namespace BlasterDuelRemastered.Core;

public sealed class RoundSimulation(long roundId)
{
    public RoundSnapshot Snapshot { get; private set; } = new(roundId, 0, default);

    public RoundSnapshot Step(TickInput input)
    {
        Snapshot = new RoundSnapshot(Snapshot.RoundId, checked(Snapshot.Tick + 1), input);
        return Snapshot;
    }
}
