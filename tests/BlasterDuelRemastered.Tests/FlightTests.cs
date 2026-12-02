using BlasterDuelRemastered.Core;
using Xunit.Abstractions;

namespace BlasterDuelRemastered.Tests;

public class FlightTests(ITestOutputHelper output)
{
    private static readonly TickInput Left = new(new(true, false, false), default, default, default);
    private static readonly TickInput Both = new(new(true, true, false), default, default, default);

    [Fact]
    public void RoundSpawnsSixStableShipsAndCapturesIsolatedViews()
    {
        var round = new RoundSimulation(17);
        var initial = round.Snapshot.Ships;
        int[] spawnX = [70, 232, 394, 556, 718, 880];
        Assert.Equal(spawnX.Length, initial.Count);
        for (var slot = 0; slot < initial.Count; slot++)
        {
            Assert.Equal(new ShipSnapshot(slot, spawnX[slot], 750, 270, 0, 100, ShipFlightPhase.Launching, false),
                initial[slot] with { Bounds = default });
        }

        for (var tick = 0; tick < 72; tick++)
        {
            round.Step(Left);
        }

        Assert.Equal(750f, initial[0].Y);
        Assert.False(initial[0].IsActive);
        Assert.NotEqual(initial[0], round.Snapshot.Ships[0]);
        Assert.Equal(Enumerable.Range(0, 6), round.Snapshot.Ships.Select(s => s.Slot));
        Assert.Throws<NotSupportedException>(() => ((IList<ShipSnapshot>)initial)[0] = default);
    }

    [Theory]
    [InlineData(true, 79, 72)]
    [InlineData(false, 78, 71)]
    public void LaunchCandidateTracksNominalReferenceAndClampsAfterOvershoot(
        bool fresh, int legacyActivation, int candidateActivation)
    {
        var legacy = LegacyLaunchReference.Run(fresh);
        var candidate = CaptureCandidateLaunch(fresh, candidateActivation);
        var legacyEnd = legacy[^1];
        var candidateEnd = candidate[^1];
        Assert.Equal(legacyActivation, legacyEnd.Tick);
        Assert.Equal(candidateActivation, candidateEnd.Tick);
        Assert.All(candidate.Take(candidateActivation), sample => Assert.False(sample.IsActive));
        Assert.True(candidateEnd.IsActive);
        Assert.Equal(6f, candidateEnd.LegacySpeed);
        Assert.InRange(candidate[^2].LegacySpeed, 6.1555f, 6.1556f);
        Assert.InRange(legacy[^2].LegacySpeed, 6.00003f, 6.00005f);
        Assert.Equal(6f, legacyEnd.LegacySpeed);

        var startup = fresh ? 1 : 0;
        if (fresh)
        {
            Assert.Equal(new LaunchSample(1, 0, 70, 750, false), candidate[1]);
        }
        Assert.InRange(candidate[startup + 1].LegacySpeed, 0.0229266f, 0.0229268f);
        Assert.InRange(legacy[startup + 1].LegacySpeed, 0.0205999f, 0.0206001f);

        // Nine 60 Hz growth steps and ten 15 ms growth steps cover the same nominal time.
        for (var block = 1; block <= 7; block++)
        {
            Near(legacy[startup + block * 10].LegacySpeed,
                candidate[startup + block * 9].LegacySpeed);
        }

        Report("activation time (s)", legacyEnd.Tick * LegacyLaunchReference.StepSeconds,
            candidateEnd.Tick * SimulationTiming.StepSeconds);
        Report("peak speed (legacy units)", legacy[^2].LegacySpeed, candidate[^2].LegacySpeed);
        Report("launch distance (units)", 750 - legacyEnd.Y, 750 - candidateEnd.Y);
        // Sum the closed-form growth velocities, then add the clamped activation step.
        const int growthSteps = 70;
        var growth = Math.Pow(1.03, 10.0 / 9);
        var growthDistance = (0.0206 / 0.03) *
            (growth * (Math.Pow(growth, growthSteps) - 1) / (growth - 1) - growthSteps);
        var expectedDistance = (growthDistance + 6) * (10.0 / 9);
        Near(70, candidateEnd.X);
        Near((float)(750 - expectedDistance), candidateEnd.Y);
        output.WriteLine($"Activation anchor legacy ({legacyEnd.X:F6}, {legacyEnd.Y:F6}), " +
            $"candidate ({candidateEnd.X:F6}, {candidateEnd.Y:F6})");
    }

    [Fact]
    public void SteeringWaitsForActivationAndLeftHasPriorityWithoutNormalizing()
    {
        var round = new RoundSimulation(1);
        for (var tick = 1; tick <= 72; tick++)
        {
            var ship = round.Step(Both).Ships[0];
            Assert.Equal(270f, ship.HeadingDegrees);
        }

        for (var tick = 1; tick <= 60; tick++)
        {
            round.Step(Both);
        }

        Near(-130, round.Snapshot.Ships[0].HeadingDegrees);
        Assert.Equal(270f, round.Snapshot.Ships[1].HeadingDegrees);
    }

    [Fact]
    public void CruiseAndRightTurnUseApprovedSixtyHertzRates()
    {
        var ship = ActiveShip(500, 300, 0);
        for (var tick = 0; tick < 60; tick++)
        {
            ShipFlight.Advance(ship, ArenaRules.Legacy);
        }

        Near(900f, ship.X, 0.01f);
        Assert.Equal(300f, ship.Y);
        Assert.Equal(400f, ship.Capture().SpeedUnitsPerSecond);
        ShipFlight.ApplySteering(ship, new(false, true, false));
        Near(400f / 60, ship.Heading);
        ShipFlight.Advance(ship, ArenaRules.Legacy);
        Near(300.774f, ship.Y);
    }

    [Theory]
    [InlineData(1049f, 1049f)]
    [InlineData(1049.25f, -40f)]
    [InlineData(-50f, -50f)]
    [InlineData(-50.25f, 1024f)]
    public void WrapIsStrictAndHappensBeforeMovement(float x, float startAfterWrap)
    {
        var ship = ActiveShip(x, 200, 0);
        ShipFlight.Advance(ship, ArenaRules.Legacy);
        Near(startAfterWrap + 400f / 60, ship.X);
        Assert.Equal((int)(ship.X + 11.25f), ship.Bounds.Left);
    }

    [Theory]
    [InlineData(0f, true, false)]
    [InlineData(-0.25f, true, true)]
    [InlineData(-0.25f, false, true)]
    [InlineData(660f, true, false)]
    [InlineData(660.25f, true, true)]
    [InlineData(660.25f, false, false)]
    public void BoundaryCrashResetsBeforeLaunchAndBoundsRefresh(float y, bool active, bool crashes)
    {
        var ship = ActiveShip(100, y, 90);
        ship.IsActive = active;
        if (!active)
        {
            ship.LegacySpeed = 1;
        }
        ship.Energy = 32;
        ship.TurnLeft = ship.TurnRight = true;

        ShipFlight.Advance(ship, ArenaRules.Legacy);

        Assert.Equal(0, ship.Slot);
        Assert.Equal(crashes ? 100 : 32, ship.Energy);
        if (crashes)
        {
            Assert.False(ship.IsActive);
            Assert.False(ship.TurnLeft);
            Assert.False(ship.TurnRight);
            Assert.Equal(270f, ship.Heading);
            Near(749.9745f, ship.Y);
            Assert.Equal(new(81, 761, 115, 794), ship.Bounds);
        }
        else
        {
            Assert.Equal(active, ship.IsActive);
            Assert.True(ship.Y > y);
        }
    }

    [Fact]
    public void WrapAndCrashCheckTheAnchorBeforeMovementNotTheNewAnchor()
    {
        var wrap = ActiveShip(1049, 200, 0);
        ShipFlight.Advance(wrap, ArenaRules.Legacy);
        Near(1055.6666f, wrap.X);
        ShipFlight.Advance(wrap, ArenaRules.Legacy);
        Near(-33.3333f, wrap.X);

        var crash = ActiveShip(100, 660, 90);
        ShipFlight.Advance(crash, ArenaRules.Legacy);
        Assert.True(crash.IsActive);
        Near(666.6667f, crash.Y);
        ShipFlight.Advance(crash, ArenaRules.Legacy);
        Assert.False(crash.IsActive);
        Near(749.9745f, crash.Y);
    }

    [Fact]
    public void FlightReplayIsRepeatableRegardlessOfObservationFrequency()
    {
        var commands = Enumerable.Range(0, 360).Select(i => i % 17 < 8 ? Both : default).ToArray();
        var expected = ReplayFixture.Run(17, commands);
        var round = new RoundSimulation(17);
        for (var i = 0; i < commands.Length; i++)
        {
            var actual = round.Step(commands[i]);
            Assert.Equal(expected[i + 1].Tick, actual.Tick);
            Assert.Equal<ShipSnapshot>(expected[i + 1].Ships, actual.Ships);
            for (var read = 0; read < i % 5; read++)
            {
                Assert.Equal(actual, round.Snapshot);
            }
        }
    }

    [Fact]
    public void FlightTraceCapturesLaunchSteeringCruiseWrapAndReset()
    {
        var round = new RoundSimulation(17);
        for (var tick = 1; tick <= 74; tick++)
        {
            var ship = round.Step(tick >= 73 ? Left : default).Ships[0];
            if (tick is 1 or 2 or 71 or 72 or 73 or 74)
            {
                WriteShip($"Round tick {tick}", ship);
            }
        }

        var wrap = ActiveShip(1049, 200, 0);
        ShipFlight.Advance(wrap, ArenaRules.Legacy);
        WriteShip("Wrap fixture 1", wrap.Capture());
        ShipFlight.Advance(wrap, ArenaRules.Legacy);
        WriteShip("Wrap fixture 2", wrap.Capture());
        var crash = ActiveShip(100, 660, 90);
        ShipFlight.Advance(crash, ArenaRules.Legacy);
        WriteShip("Crash fixture 1", crash.Capture());
        ShipFlight.Advance(crash, ArenaRules.Legacy);
        WriteShip("Crash fixture 2", crash.Capture());
        Near(-33.3333f, wrap.X);
        Near(749.9745f, crash.Y);
    }

    private static LaunchSample[] CaptureCandidateLaunch(bool fresh, int ticks)
    {
        var ship = fresh ? new ShipState(0) : ActiveShip(100, 660.25f, 90);
        var samples = new LaunchSample[ticks + 1];
        samples[0] = new(0, 0, 70, 750, false);
        for (var tick = 1; tick <= ticks; tick++)
        {
            ShipFlight.Advance(ship, ArenaRules.Legacy);
            samples[tick] = new(tick, ship.LegacySpeed, ship.X, ship.Y, ship.IsActive);
        }

        return samples;
    }

    private static ShipState ActiveShip(float x, float y, float heading) => new(0, geometry: ShipGeometry.Legacy)
    {
        X = x, Y = y, Heading = heading, IsActive = true, LaunchInitialized = true, LegacySpeed = 6
    };

    private static void Near(float expected, float actual, float tolerance = 0.001f) =>
        Assert.InRange(actual, expected - tolerance, expected + tolerance);

    private void Report(string metric, double legacy, double candidate) =>
        output.WriteLine($"{metric}: legacy {legacy:F6}, candidate {candidate:F6}, " +
            $"delta {candidate - legacy:+0.000000;-0.000000} ({(candidate / legacy - 1) * 100:+0.000;-0.000}%)");

    private void WriteShip(string title, ShipSnapshot ship) =>
        output.WriteLine($"{title}: ({ship.X:F5}, {ship.Y:F5}), heading {ship.HeadingDegrees:F5}, " +
            $"speed {ship.SpeedUnitsPerSecond:F5}, active {ship.IsActive}");
}
