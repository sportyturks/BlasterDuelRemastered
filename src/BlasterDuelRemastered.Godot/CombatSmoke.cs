using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class CombatSmoke(Main host, bool expectHd, bool expectHdSet, bool expectExhaust)
{
    private const int RunLength = 180;
    private readonly RoundSnapshot[] _baseline = new RoundSnapshot[RunLength];
    private int _step;
    private int _events;
    private int _fired;
    private int _impacts;
    private int _destroyed;
    private int _explosions;
    private ulong _previousFrame;
    private ulong _previousProcessFrame;
    private bool _batchedCallbacks;
    private bool _finished;
    private bool _sawBank;
    private bool _sawLaunchBoost;
    private bool _sawCruise;
    private int RunsPerPreset => expectHdSet ? host.Arena.HdPreview.CycleLength : 2;

    internal bool TryPrepare(out TickInput commands)
    {
        commands = default;
        if (_finished)
            return false;
        var frame = Engine.GetPhysicsFrames();
        if (_step > 0 && !Require(frame == _previousFrame + 1, "Nonconsecutive physics callbacks."))
            return false;
        _previousFrame = frame;
        var processFrame = Engine.GetProcessFrames();
        _batchedCallbacks |= _step > 0 && processFrame == _previousProcessFrame;
        _previousProcessFrame = processFrame;
        var run = _step / RunLength;
        var index = _step % RunLength;
        if (index == 0)
        {
            var preview = host.Arena.HdPreview;
            // Each run starts with the next art; wrap to procedural for the other geometry.
            if (run > 0)
            {
                var cycles = run == RunsPerPreset ? preview.CycleLength + 1 - RunsPerPreset : 1;
                for (var i = 0; i < cycles; i++)
                    preview.Cycle();
            }
            if (!Require(preview.CycleIndex == run % RunsPerPreset &&
                AtlasMatchesSelection() && CheckAtlasRegions() &&
                (!preview.IsReferenceFleet || !expectHdSet ||
                    preview.ScaleFor(0) == (preview.CycleIndex == 0 ? 1f : preview.ReferenceScale) &&
                    Enumerable.Range(1, 5).Select(preview.AtlasFor).Distinct().Count() == 5 &&
                    Enumerable.Range(1, 5).All(slot => preview.AtlasFor(slot) is not null &&
                        preview.ScaleFor(slot) == preview.ReferenceScale)) &&
                (!expectExhaust || preview.IsReferenceFleet &&
                    (preview.ExhaustFor(0) is not null) == (preview.CycleIndex != 0) &&
                    Enumerable.Range(1, 5).All(slot => preview.ExhaustFor(slot) is not null)),
                "HD art cycle, slot assignment, scale, availability or regions failed."))
                return false;
            host.SetClassic(false);
            if (run == RunsPerPreset)
                host.QueueGeometryToggle();
            else if (run > 0)
                host.QueueRestart();
        }
        if (index == 110)
        {
            var before = host.Snapshot;
            var preview = host.Arena.HdPreview;
            var selected = preview.Selected;
            preview.Cycle();
            if (!Require(host.Snapshot == before && AtlasMatchesSelection(),
                    "Live HD cycling changed simulation state or fallback."))
                return false;
            for (var i = 1; i < preview.CycleLength; i++)
                preview.Cycle();
            if (!Require(preview.Selected == selected && host.Snapshot == before,
                    "HD cycle did not restore the selected art without changing the round."))
                return false;
        }

        if (run % RunsPerPreset != 0 && index % 20 == 0)
        {
            host.SetClassic(index % 40 == 0);
            host.Layout(index % 40 == 0 ? new(1280, 800) : new(3440, 1440));
        }

        var fire = index == 2 || index >= 87;
        var turn = index is >= 74 and < 87;
        commands = new(new(false, turn, fire), default, new(turn, false, fire), default);
        return true;
    }

    internal void AfterPhysics()
    {
        var snapshot = host.Snapshot;
        var run = _step / RunLength;
        var index = _step % RunLength;
        var geometry = run < RunsPerPreset ? ShipGeometry.Remastered : ShipGeometry.Legacy;
        if (!Require(snapshot.Tick == index + 1 && snapshot.RoundId == run + 1 && snapshot.Geometry == geometry,
                "Unexpected tick, round, or geometry."))
            return;
        var ship = snapshot.Ships[0];
        _sawBank |= ship.BankFrame != 8;
        if (expectExhaust)
        {
            foreach (var state in snapshot.Ships)
            {
                var thrust = HdEngineExhaust.Thrust(state, snapshot);
                var destroyed = snapshot.CombatEvents.Any(item => item.ShipSlot == state.Slot &&
                    item.Kind is CombatEventKind.ShipDestroyed or CombatEventKind.BoundaryCrash);
                if (!Require(!(destroyed || state.SpeedUnitsPerSecond <= 0 ||
                        state.Phase == ShipFlightPhase.WaitingToLaunch) || thrust == 0,
                    "Exhaust visible while stationary, waiting, or destroyed."))
                    return;
                _sawLaunchBoost |= state.Phase == ShipFlightPhase.Launching && thrust > 1;
                _sawCruise |= state.IsActive && thrust == 1;
            }
        }
        var artScale = host.Arena.HdPreview.ScaleFor(0);
        var hd = HdShipPreview.Transform(ship, geometry, artScale);
        var expectedPivot = new Vector2(ship.X + 30, ship.Y + 26);
        var expectedTopLeft = expectedPivot + (new Vector2(-geometry.PivotX, -geometry.PivotY) * artScale)
            .Rotated(Mathf.DegToRad(ship.HeadingDegrees + 90));
        if (!Require(hd.Origin.IsEqualApprox(expectedPivot) &&
            (hd * HdShipPreview.LocalRect.Position).IsEqualApprox(expectedTopLeft),
                "HD transform did not preserve the world pivot and scaled draw offset."))
            return;

        if (run % RunsPerPreset == 0)
            _baseline[index] = snapshot;
        else
        {
            var expected = _baseline[index];
            if (!Require(expected.Input == snapshot.Input && expected.Ships.SequenceEqual(snapshot.Ships)
                && expected.Projectiles.SequenceEqual(snapshot.Projectiles)
                && expected.CombatEvents.SequenceEqual(snapshot.CombatEvents)
                && expected.Explosions.SequenceEqual(snapshot.Explosions), $"Replay diverged at {run + 1}:{index + 1}."))
                return;
        }

        foreach (var item in snapshot.CombatEvents)
        {
            _events++;
            if (item.Kind == CombatEventKind.ProjectileFired) _fired++;
            if (item.Kind == CombatEventKind.ProjectileImpact) _impacts++;
            if (item.Kind == CombatEventKind.ShipDestroyed) _destroyed++;
            if (item.Kind == CombatEventKind.ExplosionActivated) _explosions++;
        }
        var effects = host.Arena.Effects;
        var localPivot = new Vector2(30, 26);
        var fitPivot = host.GetGlobalTransform() * (host.ArenaFit.Position + localPivot * host.Arena.Scale);
        if (!Require(host.Arena.ConsumedEventCount == _events &&
                effects.Count(CombatEventKind.ProjectileFired) == _fired &&
                effects.Count(CombatEventKind.ProjectileImpact) == _impacts &&
                effects.Count(CombatEventKind.ExplosionActivated) == _explosions &&
                effects.ShakeOffset.Length() <= effects.Settings.ShakeDistance + .001f &&
                (effects.Settings.Shake || effects.ShakeOffset == Vector2.Zero) &&
                (effects.Settings.Enhanced || effects.ParticleCount == 0 && effects.BurstCount == 0) &&
                fitPivot.IsEqualApprox(host.Arena.ToGlobal(localPivot)),
                "Combat event delivery, effect switches, or unshaken coordinate mapping failed."))
            return;

        _step++;
        if (index != RunLength - 1)
            return;
        if (!Require(_fired > 0 && _impacts > 0 && _destroyed > 0 && _sawBank &&
                     (!expectExhaust || _sawLaunchBoost && _sawCruise),
                $"Scenario lacked coverage: fired {_fired}, impacts {_impacts}, destroyed {_destroyed}."))
            return;
        GD.Print($"Combat {snapshot.Geometry.Width}x{snapshot.Geometry.Height} {host.Arena.HdPreview.Label}: " +
            $"{_fired} fires, {_impacts} impacts, {_destroyed} destructions, {_events} ordered events.");
        if (run % RunsPerPreset == 0)
            GD.Print($"Combat trace SHA-256: {Convert.ToHexString(SHA256.HashData(
                JsonSerializer.SerializeToUtf8Bytes(_baseline.Select(step => step with { RoundId = 0 }).ToArray(),
                    CombatSmokeJsonContext.Default.RoundSnapshotArray)))}");
        _events = _fired = _impacts = _destroyed = _explosions = 0;
        _sawBank = false;
        _sawLaunchBoost = _sawCruise = false;
        if (_step != 2 * RunsPerPreset * RunLength)
            return;
        if (!Require(Engine.MaxFps != 30 || _batchedCallbacks, "30 FPS run did not exercise batched physics callbacks."))
            return;
        _finished = true;
        GD.Print($"Combat smoke passed: {_step} physics callbacks; matching per-preset combat traces across layouts. " +
            $"Batched callbacks: {_batchedCallbacks}. HD {(expectHdSet ? "full art set" :
                expectHd ? "single atlas" : "missing-asset fallback")}.");
        host.RequestExit();
    }

    private bool AtlasMatchesSelection()
    {
        var preview = host.Arena.HdPreview;
        return (preview.Atlas is not null) == (preview.Selected != ShipArt.Procedural &&
            (expectHdSet || expectHd && preview.Selected == ShipArt.LightInterceptor));
    }

    private static bool CheckAtlasRegions() => Enumerable.Range(0, 17).All(index =>
        HdShipPreview.Region(index) == new Rect2(
            4 + 248 * (index % 5), 4 + 188 * (index / 5), 240, 180));

    private bool Require(bool condition, string message)
    {
        if (!condition)
        {
            _finished = true;
            GD.PushError($"Combat smoke: {message}");
            host.RequestExit(1);
        }
        return condition;
    }
}

[JsonSerializable(typeof(RoundSnapshot[]))]
[JsonSerializable(typeof(RoundSnapshot))]
internal sealed partial class CombatSmokeJsonContext : JsonSerializerContext;
