using System;
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class LocalInput
{
    private const float StickDeadzone = 0.35f;
    private static readonly (Key Left, Key Right, Key Fire)[] Keys =
    [
        (Key.Left, Key.Right, Key.Up),
        (Key.A, Key.D, Key.W),
        (Key.G, Key.J, Key.Y),
        (Key.P, Key.L, Key.M)
    ];

    private readonly HashSet<Key> _heldKeys = [];
    private readonly int?[] _devices = new int?[TickInput.PlayerSlotCount];
    private readonly PadState[] _pads = new PadState[TickInput.PlayerSlotCount];

    internal void ConnectionChanged(long device, bool connected)
    {
        var existingSlot = Array.IndexOf(_devices, (int?)device);
        if (!connected && existingSlot >= 0)
        {
            _devices[existingSlot] = null;
            _pads[existingSlot] = default;
        }
        else if (connected && existingSlot < 0)
        {
            var freeSlot = Array.IndexOf(_devices, null);
            if (freeSlot >= 0)
                _devices[freeSlot] = (int)device;
        }
    }

    internal void ClearHeld()
    {
        _heldKeys.Clear();
        Array.Clear(_pads);
    }

    internal void ReadEvent(InputEvent input)
    {
        switch (input)
        {
            case InputEventKey { Echo: false } key:
                if (key.Pressed)
                    _heldKeys.Add(key.PhysicalKeycode);
                else
                    _heldKeys.Remove(key.PhysicalKeycode);
                break;
            case InputEventJoypadButton button:
                var buttonSlot = Array.IndexOf(_devices, (int?)button.Device);
                if (buttonSlot < 0)
                    break;
                ref var pad = ref _pads[buttonSlot];
                switch (button.ButtonIndex)
                {
                    case JoyButton.DpadLeft: pad.Left = button.Pressed; break;
                    case JoyButton.DpadRight: pad.Right = button.Pressed; break;
                    case JoyButton.A: pad.Fire = button.Pressed; break;
                }
                break;
            case InputEventJoypadMotion { Axis: JoyAxis.LeftX } motion:
                var axisSlot = Array.IndexOf(_devices, (int?)motion.Device);
                if (axisSlot >= 0)
                    _pads[axisSlot].Axis = motion.AxisValue;
                break;
        }
    }

    internal TickInput Sample() => new(Command(0), Command(1), Command(2), Command(3));

    private PlayerCommand Command(int slot)
    {
        var keys = Keys[slot];
        var pad = _pads[slot];
        return new(
            _heldKeys.Contains(keys.Left) || pad.Left || pad.Axis < -StickDeadzone,
            _heldKeys.Contains(keys.Right) || pad.Right || pad.Axis > StickDeadzone,
            _heldKeys.Contains(keys.Fire) || pad.Fire);
    }

    private struct PadState
    {
        internal bool Left, Right, Fire;
        internal float Axis;
    }
}
