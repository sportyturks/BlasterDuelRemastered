using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class FixedStepTests
{
    private static readonly TickInput MixedInput = new(
        new PlayerCommand(true, false, false),
        new PlayerCommand(false, true, false),
        new PlayerCommand(false, false, true),
        new PlayerCommand(true, true, true));

    [Fact]
    public void TimingIsFixedAtSixtyHertz()
    {
        Assert.Equal(60, SimulationTiming.TicksPerSecond);
        Assert.Equal(1.0 / 60, SimulationTiming.StepSeconds);
    }

    [Fact]
    public void RoundStartsAtTickZeroWithNeutralCommands()
    {
        var round = new RoundSimulation(17);

        Assert.Equal((17L, 0L, default(TickInput)),
            (round.Snapshot.RoundId, round.Snapshot.Tick, round.Snapshot.Input));
    }

    [Fact]
    public void EachSubmittedStepAdvancesExactlyOneTick()
    {
        var round = new RoundSimulation(17);

        for (long tick = 1; tick <= 120; tick++)
        {
            var snapshot = round.Step(default);
            Assert.Equal(tick, snapshot.Tick);
            Assert.Equal(17L, snapshot.RoundId);
            Assert.Equal(snapshot, round.Snapshot);
        }
    }

    [Fact]
    public void StepPreservesSlotOrderAndIndependentFlags()
    {
        var snapshot = new RoundSimulation(17).Step(MixedInput);

        Assert.Equal(4, TickInput.PlayerSlotCount);
        Assert.Equal(new PlayerCommand(true, false, false), snapshot.Input[0]);
        Assert.Equal(new PlayerCommand(false, true, false), snapshot.Input[1]);
        Assert.Equal(new PlayerCommand(false, false, true), snapshot.Input[2]);
        Assert.Equal(new PlayerCommand(true, true, true), snapshot.Input[3]);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(4)]
    public void InputRejectsSlotsOutsideTheHumanCommandBatch(int slot) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => _ = MixedInput[slot]);

    [Fact]
    public void SnapshotsAreIsolatedFromLaterStepsAndConsumerCopies()
    {
        var round = new RoundSimulation(17);
        var first = round.Step(MixedInput);
        var edited = first with { Input = first.Input with { Slot0 = default } };

        Assert.NotEqual(first, edited);
        Assert.Equal(first, round.Snapshot);

        round.Step(default);

        Assert.Equal((17L, 1L, MixedInput), (first.RoundId, first.Tick, first.Input));
        Assert.Equal((17L, 2L, default(TickInput)),
            (round.Snapshot.RoundId, round.Snapshot.Tick, round.Snapshot.Input));
    }

    [Fact]
    public void RepeatedSnapshotReadsDoNotMutateState()
    {
        var round = new RoundSimulation(17);
        var first = round.Step(MixedInput);

        for (var read = 0; read < 10; read++)
        {
            Assert.Equal(first, round.Snapshot);
        }

        Assert.Equal(2L, round.Step(default).Tick);
    }

    [Fact]
    public void SameInputSequenceReplaysTheSameOrderedTrace()
    {
        TickInput[] inputs = [MixedInput, default, MixedInput with { Slot0 = default }];
        RoundSnapshot[] expected = [
            new(17, 0, default),
            new(17, 1, inputs[0]),
            new(17, 2, inputs[1]),
            new(17, 3, inputs[2])
        ];

        var trace = ReplayFixture.Run(17, inputs);

        Assert.Equal(expected.Select(s => (s.RoundId, s.Tick, s.Input)),
            trace.Select(s => (s.RoundId, s.Tick, s.Input)));
        var replay = ReplayFixture.Run(17, inputs);
        for (var i = 0; i < trace.Length; i++)
        {
            Assert.Equal((trace[i].RoundId, trace[i].Tick, trace[i].Input),
                (replay[i].RoundId, replay[i].Tick, replay[i].Input));
            Assert.Equal<ShipSnapshot>(trace[i].Ships, replay[i].Ships);
        }
    }
}
