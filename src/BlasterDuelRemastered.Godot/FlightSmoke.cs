using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class FlightSmoke(Main host)
{
    private const int StepsPerRun = 180;
    private static readonly Vector2[] Sizes =
    [
        new(1024, 768), new(1280, 720), new(1280, 800), new(1920, 1080),
        new(2560, 1440), new(3840, 2160), new(3440, 1440), new(800, 900)
    ];

    private readonly RoundSnapshot[] _baseline = new RoundSnapshot[StepsPerRun];
    private readonly RoundSimulation _reference = new(0, Main.DefaultLaunchMode);
    private ulong _previousFrame;
    private int _callbacks;
    private bool _finished;
    private TickInput _input;

    internal bool TryPrepare(out TickInput input)
    {
        input = default;
        if (_finished)
            return false;

        var frame = Engine.GetPhysicsFrames();
        if (_callbacks == 0)
        {
            if (!VerifyInput() || !VerifyLayouts())
                return false;
        }
        else if (!Require(frame == _previousFrame + 1, "Missing or duplicate physics callback."))
        {
            return false;
        }
        _previousFrame = frame;

        if (_callbacks == StepsPerRun)
            host.QueueRestart();

        if (_callbacks == StepsPerRun * 2)
            host.QueueGeometryToggle();

        var runStep = _callbacks % StepsPerRun;
        if (_callbacks >= StepsPerRun && runStep % 15 == 0)
        {
            var before = host.Snapshot;
            host.SetClassic((runStep / 15) % 2 == 0);
            host.Layout(Sizes[(runStep / 15) % Sizes.Length]);
            if (!Require(host.Snapshot == before, "Presentation change mutated the round."))
                return false;
        }

        input = _input = Commands(runStep);
        return true;
    }

    internal void AfterPhysics()
    {
        if (_callbacks == StepsPerRun * 2)
        {
            var legacy = host.Snapshot;
            if (!Require(legacy.RoundId == 3 && legacy.Tick == 1 && legacy.Geometry == ShipGeometry.Legacy
                && legacy.Ships.Select(WithoutBounds).SequenceEqual(_baseline[0].Ships.Select(WithoutBounds)),
                "The size switch did not start a legacy-geometry round with unchanged spawn flight."))
                return;

            _finished = true;
            GD.Print($"Flight smoke passed: {_callbacks + 1} consecutive 60 Hz callbacks, two matching " +
                $"{StepsPerRun}-tick remastered traces, and a legacy-geometry restart.");
            host.GetTree().Quit();
            return;
        }

        var index = _callbacks % StepsPerRun;
        var expectedRound = _callbacks < StepsPerRun ? 1 : 2;
        var snapshot = host.Snapshot;
        if (!Require(snapshot.Tick == index + 1 && snapshot.RoundId == expectedRound,
            $"Expected round {expectedRound} tick {index + 1}; got {snapshot.RoundId}:{snapshot.Tick}.") ||
            !Require(snapshot.Geometry == ShipGeometry.Remastered, "Presentation changed ship geometry.") ||
            !Require(snapshot.Ships.Count == 6 &&
                snapshot.Ships.Select((ship, slot) => ship.Slot == slot).All(match => match),
                "Ship slots not in stable order."))
            return;

        var expected = expectedRound == 1 ? _reference.Step(_input) : _baseline[index];
        if (!Require(snapshot.Input == expected.Input && snapshot.Ships.SequenceEqual(expected.Ships),
            $"Flight trace diverged at {snapshot.RoundId}:{snapshot.Tick}."))
            return;
        if (expectedRound == 1)
            _baseline[index] = snapshot;

        host.Present();
        host.Present();
        if (!Require(host.Snapshot == snapshot, "Snapshot observation or presentation advanced the round."))
            return;

        ++_callbacks;
    }

    private bool VerifyLayouts()
    {
        var before = host.Snapshot;
        foreach (var classic in new[] { false, true })
        {
            host.SetClassic(classic);
            foreach (var size in Sizes)
            {
                host.Layout(size);
                var clip = host.ArenaClip;
                var arena = host.Arena;
                var fit = host.ArenaFit;
                var clipRect = clip.GetRect();
                var leftEdge = new Vector2(fit.Position.X - 1, fit.GetCenter().Y);
                var rightEdge = new Vector2(fit.End.X + 1, fit.GetCenter().Y);
                var expectSideVisibility = !classic && fit.Position.X > 1;
                var localPoint = new Vector2(412, 277);
                var expectedPoint = fit.Position + localPoint * arena.Scale;
                if (!Require(host.IsClassic == classic && clip.ClipContents && arena.GetParent() == clip
                    && clipRect.Position.IsEqualApprox(classic ? fit.Position : new Vector2(0, fit.Position.Y))
                    && clipRect.Size.IsEqualApprox(classic ? fit.Size : new Vector2(size.X, fit.Size.Y))
                    && clipRect.HasPoint(leftEdge) == expectSideVisibility
                    && clipRect.HasPoint(rightEdge) == expectSideVisibility
                    && fit.GetCenter().IsEqualApprox(size / 2)
                    && Mathf.IsEqualApprox(fit.Size.Aspect(), 4f / 3)
                    && fit.Size.X <= size.X + 0.001f && fit.Size.Y <= size.Y + 0.001f
                    && (Mathf.IsEqualApprox(fit.Size.X, size.X) || Mathf.IsEqualApprox(fit.Size.Y, size.Y))
                    && Mathf.IsEqualApprox(arena.Scale.X, arena.Scale.Y)
                    && (ArenaView.LogicalSize * arena.Scale).IsEqualApprox(fit.Size)
                    && (host.GetGlobalTransform() * expectedPoint).IsEqualApprox(arena.ToGlobal(localPoint))
                    && arena.ToLocal(arena.ToGlobal(localPoint)).IsEqualApprox(localPoint),
                    $"Incorrect arena fit, transform or clipping setup for {size}, Classic={classic}."))
                    return false;
            }
        }
        host.SetClassic(false);
        return Require(host.Snapshot == before, "Layout checks advanced the initial round.");
    }

    private bool VerifyInput()
    {
        var router = new LocalInput();
        (Key Left, Key Right, Key Fire)[] keys =
        [
            (Key.Left, Key.Right, Key.Up), (Key.A, Key.D, Key.W),
            (Key.G, Key.J, Key.Y), (Key.P, Key.L, Key.M)
        ];
        for (var slot = 0; slot < keys.Length; slot++)
        {
            var (leftKey, rightKey, fireKey) = keys[slot];
            var bindings = new (Key Key, PlayerCommand Command)[]
            {
                (leftKey, new(true, false, false)), (rightKey, new(false, true, false)),
                (fireKey, new(false, false, true))
            };
            foreach (var (key, command) in bindings)
            {
                using var input = new InputEventKey { PhysicalKeycode = key, Pressed = true };
                router.ReadEvent(input);
                var sample = router.Sample();
                if (!Require(Enumerable.Range(0, TickInput.PlayerSlotCount)
                    .All(i => sample[i] == (i == slot ? command : default)), $"Misrouted keyboard key {key}."))
                    return false;
                input.Pressed = false;
                router.ReadEvent(input);
            }
        }

        router.ConnectionChanged(11, true);
        router.ConnectionChanged(11, true);
        router.ConnectionChanged(27, true);
        using var keyboard = new InputEventKey { PhysicalKeycode = Key.P, Pressed = true };
        using var keyboard2 = new InputEventKey { PhysicalKeycode = Key.W, Pressed = true };
        using var keyboard3 = new InputEventKey { PhysicalKeycode = Key.J, Pressed = true };
        using var left = new InputEventJoypadButton { Device = 11, ButtonIndex = JoyButton.DpadLeft, Pressed = true };
        using var fire = new InputEventJoypadButton { Device = 27, ButtonIndex = JoyButton.A, Pressed = true };
        using var axis = new InputEventJoypadMotion { Device = 11, Axis = JoyAxis.LeftX, AxisValue = 0.8f };
        foreach (var input in new InputEvent[] { keyboard, keyboard2, keyboard3, left, fire, axis })
            router.ReadEvent(input);
        if (!Require(router.Sample() == new TickInput(new(true, true, false), new(false, false, true),
            new(false, true, false), new(true, false, false)), "Mixed inputs were misrouted."))
            return false;
        router.ConnectionChanged(11, false);
        router.ReadEvent(left);
        keyboard2.Pressed = false;
        router.ReadEvent(keyboard2);
        if (!Require(router.Sample()[0] == default && router.Sample()[1].Fire,
            "Disconnect did not clear only the affected controller."))
            return false;
        router.ClearHeld();
        return Require(router.Sample() == default, "Focus-loss clearing left held inputs.");
    }

    private static TickInput Commands(int step) => new(
        new(step >= 75 && step % 12 < 8, step >= 75 && step % 12 > 6, step >= 3 && step < 90),
        new(false, step >= 75, step >= 8), new(step >= 75, false, step >= 10), default);

    private static ShipSnapshot WithoutBounds(ShipSnapshot ship) =>
        new(ship.Slot, ship.X, ship.Y, ship.HeadingDegrees, ship.SpeedUnitsPerSecond,
            ship.Energy, ship.Phase, ship.FireRequested);

    private bool Require(bool condition, string message)
    {
        if (!condition)
        {
            _finished = true;
            GD.PushError($"Flight smoke: {message}");
            host.GetTree().Quit(1);
        }
        return condition;
    }
}
