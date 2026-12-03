#nullable enable

using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text.Json;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class AiSmoke(Main host, uint seed) : IDisposable
{
    private const int RunLength = 1200;
    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private RoundSimulation _reference = new(1, roster: new RoundRoster(0), aiSeed: seed);
    private int _fired, _impacts, _destroyed, _events, _totalSteps;
    private ulong _previousFrame;
    private bool _batchedCallbacks;

    internal void AfterPhysics()
    {
        var actual = host.Snapshot;
        var expected = _reference.Step(default);
        var frame = Engine.GetProcessFrames();
        _batchedCallbacks |= _totalSteps++ > 0 && frame == _previousFrame;
        _previousFrame = frame;
        if (actual.RoundId != expected.RoundId || actual.Tick != expected.Tick || actual.Geometry != expected.Geometry ||
            actual.Input != expected.Input || !actual.Ships.SequenceEqual(expected.Ships) ||
            !actual.Projectiles.SequenceEqual(expected.Projectiles) || !actual.CombatEvents.SequenceEqual(expected.CombatEvents) ||
            !actual.Explosions.SequenceEqual(expected.Explosions) ||
            Enumerable.Range(0, RoundRoster.ShipCount).Any(slot => host.AiDecision(slot) != _reference.GetAiDecision(slot)))
        {
            Fail($"Godot/Core replay mismatch at round {actual.RoundId}, tick {actual.Tick}.");
            return;
        }

        _events += actual.CombatEvents.Count;
        _fired += actual.CombatEvents.Count(item => item.Kind == CombatEventKind.ProjectileFired);
        _impacts += actual.CombatEvents.Count(item => item.Kind == CombatEventKind.ProjectileImpact);
        _destroyed += actual.CombatEvents.Count(item => item.Kind == CombatEventKind.ShipDestroyed);
        if (host.Arena.ConsumedEventCount != _events ||
            host.Arena.Effects.Count(CombatEventKind.ProjectileFired) != _fired)
        {
            Fail("Combat events did not reach presentation exactly once.");
            return;
        }

        _hash.AppendData(JsonSerializer.SerializeToUtf8Bytes(actual,
            CombatSmokeJsonContext.Default.RoundSnapshot));
        if (actual.Tick % 300 == 0)
        {
            host.SetClassic(!host.IsClassic);
            host.Layout(host.IsClassic ? new(1280, 800) : new(2560, 1080));
        }
        if (actual.Tick != RunLength)
            return;
        if (_fired == 0 || _impacts == 0 || _destroyed == 0)
        {
            Fail($"Seed {seed} did not exercise fire, impact and destruction in {RunLength} ticks.");
            return;
        }

        GD.Print($"AI {actual.Geometry.Width}x{actual.Geometry.Height}, seed {seed}: {_fired} fires, " +
            $"{_impacts} impacts, {_destroyed} destructions; SHA-256 {Convert.ToHexString(_hash.GetHashAndReset())}");
        if (actual.RoundId == 1)
        {
            _reference = new(2, geometry: ShipGeometry.Legacy, roster: new RoundRoster(0), aiSeed: seed);
            _events = _fired = _impacts = _destroyed = 0;
            host.QueueGeometryToggle();
            return;
        }
        if (Engine.MaxFps == 30 && !_batchedCallbacks)
        {
            Fail("30 FPS run did not exercise batched physics callbacks.");
            return;
        }
        GD.Print($"AI smoke passed: {_totalSteps} callbacks; batched callbacks: {_batchedCallbacks}.");
        host.RequestExit();
    }

    private void Fail(string message)
    {
        GD.PushError($"AI smoke: {message}");
        host.RequestExit(1);
    }

    public void Dispose() => _hash.Dispose();
}
