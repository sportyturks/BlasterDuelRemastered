using System;
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class LocalInput(int humanCount = TickInput.PlayerSlotCount)
{
    private const float StickDeadzone = 0.35f;
    internal static readonly (Key Left, Key Right, Key Fire)[] Keys =
    [
        (Key.Left, Key.Right, Key.Up),
        (Key.A, Key.D, Key.W),
        (Key.G, Key.J, Key.Y),
        (Key.P, Key.L, Key.M)
    ];

    private readonly HashSet<Key> _heldKeys = [];
    private readonly HashSet<int> _heldConfirmPads = [];
    private readonly int?[] _devices = new int?[humanCount];
    private readonly PadState[] _pads = new PadState[TickInput.PlayerSlotCount];
    private readonly bool[] _usingKeyboard = new bool[TickInput.PlayerSlotCount];
    internal int? DeviceFor(int slot) => slot < _devices.Length ? _devices[slot] : null;
    internal int SlotFor(int device) => Array.IndexOf(_devices, (int?)device);

    internal int? FeedbackDevice(int slot) =>
        slot >= 0 && slot < _devices.Length && !_usingKeyboard[slot] ? _devices[slot] : null;

    internal void ConnectionChanged(long device, bool connected)
    {
        if (!connected)
            _heldConfirmPads.Remove((int)device);
        var existingSlot = Array.IndexOf(_devices, (int?)device);
        if (!connected && existingSlot >= 0)
        {
            _devices[existingSlot] = null;
            _pads[existingSlot] = default;
            _usingKeyboard[existingSlot] = false;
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

    internal bool IsFreshConfirm(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
            return (key.PhysicalKeycode is Key.N or Key.Enter or Key.KpEnter) && !_heldKeys.Contains(key.PhysicalKeycode);
        if (input is not InputEventJoypadButton { ButtonIndex: JoyButton.A } pad)
            return false;
        if (!pad.Pressed)
        {
            ObserveConfirmRelease(pad);
            return false;
        }
        return _heldConfirmPads.Add(pad.Device) && (humanCount == 0 || Array.IndexOf(_devices, (int?)pad.Device) >= 0);
    }

    internal void ObserveConfirmRelease(InputEvent input)
    {
        if (input is InputEventJoypadButton { ButtonIndex: JoyButton.A, Pressed: false } pad)
            _heldConfirmPads.Remove(pad.Device);
    }

    internal void ReadEvent(InputEvent input)
    {
        switch (input)
        {
            case InputEventKey { Echo: false } key:
                if (key.Pressed)
                {
                    _heldKeys.Add(key.PhysicalKeycode);
                    for (var slot = 0; slot < _devices.Length; slot++)
                    {
                        var keys = Keys[slot];
                        if (key.PhysicalKeycode == keys.Left || key.PhysicalKeycode == keys.Right ||
                            key.PhysicalKeycode == keys.Fire)
                            _usingKeyboard[slot] = true;
                    }
                }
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
                if (button.Pressed && button.ButtonIndex is JoyButton.DpadLeft or JoyButton.DpadRight or JoyButton.A)
                    _usingKeyboard[buttonSlot] = false;
                break;
            case InputEventJoypadMotion { Axis: JoyAxis.LeftX } motion:
                var axisSlot = Array.IndexOf(_devices, (int?)motion.Device);
                if (axisSlot >= 0)
                {
                    _pads[axisSlot].Axis = motion.AxisValue;
                    if (Mathf.Abs(motion.AxisValue) > StickDeadzone)
                        _usingKeyboard[axisSlot] = false;
                }
                break;
        }
    }

    internal TickInput Sample() => new(Command(0), Command(1), Command(2), Command(3));

    private PlayerCommand Command(int slot)
    {
        if (slot >= _devices.Length)
            return default;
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
