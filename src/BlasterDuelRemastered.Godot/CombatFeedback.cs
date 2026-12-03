#nullable enable

using System;
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class CombatFeedback(CombatAudio audio, LocalInput input, float rumbleStrength,
    Action<int, float, float, float> startVibration, Action<int> stopVibration)
{
    private enum Pulse { Hit = 1, Destroyed }
    private readonly Dictionary<int, (Pulse Priority, double Ends)> _pulses = new();
    private int _launching;
    private long _round = -1;
    private long _tick = -1;
    private double _time;

    internal void Configure(CombatAudio replacement, float strength)
    {
        audio = replacement;
        rumbleStrength = strength;
    }

    internal void Consume(RoundSnapshot snapshot, double seconds) =>
        Consume(snapshot.RoundId, snapshot.Tick, snapshot.Ships, snapshot.CombatEvents, seconds);

    internal void Consume(long round, long tick, IReadOnlyList<ShipSnapshot> ships,
        IReadOnlyList<CombatEvent> events, double seconds)
    {
        if (round < _round || round == _round && tick <= _tick)
            return;
        if (round != _round)
        {
            Reset();
            _round = round;
        }
        _tick = tick;
        _time += seconds;
        var destroyed = 0;
        foreach (var item in events)
            if (item.Kind == CombatEventKind.ShipDestroyed)
                destroyed |= 1 << item.ShipSlot;
        foreach (var item in events)
        {
            switch (item.Kind)
            {
                case CombatEventKind.ProjectileFired:
                    audio.Laser(item.ShipSlot, item.X);
                    break;
                case CombatEventKind.ProjectileImpact when item.TargetSlot is int target &&
                    (destroyed & (1 << target)) == 0:
                    Vibrate(target, Pulse.Hit);
                    break;
                case CombatEventKind.ExplosionActivated:
                    audio.Explosion(item.X);
                    break;
                case CombatEventKind.ShipDestroyed:
                    Vibrate(item.ShipSlot, Pulse.Destroyed);
                    _launching &= ~(1 << item.ShipSlot);
                    break;
                case CombatEventKind.BoundaryCrash:
                    Vibrate(item.ShipSlot, Pulse.Destroyed);
                    _launching &= ~(1 << item.ShipSlot);
                    break;
            }
        }

        foreach (var ship in ships)
        {
            var bit = 1 << ship.Slot;
            if (ship.Phase != ShipFlightPhase.Launching)
                _launching &= ~bit;
            else if ((_launching & bit) == 0)
            {
                _launching |= bit;
                audio.Launch(ship.Slot, ship.X + ShipGeometry.AnchorToPivotX);
            }
        }
    }

    private void Vibrate(int slot, Pulse kind)
    {
        if (rumbleStrength <= 0 || input.FeedbackDevice(slot) is not int device)
            return;
        if (_pulses.TryGetValue(device, out var previous) && _time < previous.Ends && kind <= previous.Priority)
            return;
        var (weak, strong, duration) = kind switch
        {
            Pulse.Hit => (.38f, .26f, .12f),
            _ => (.64f, .62f, .30f)
        };
        _pulses[device] = (kind, _time + duration);
        startVibration(device, weak * rumbleStrength, strong * rumbleStrength, duration);
    }

    internal void StopDevice(int device)
    {
        if (_pulses.Remove(device))
            stopVibration(device);
    }

    internal void Silence()
    {
        foreach (var device in _pulses.Keys)
            stopVibration(device);
        _pulses.Clear();
        audio.Stop();
    }

    internal void Reset()
    {
        Silence();
        _launching = 0;
        _time = 0;
    }
}
