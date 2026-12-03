using System.Collections.Generic;
using System.Linq;
using Godot;

internal sealed class MenuInputGate
{
    private readonly HashSet<(int Device, long Code)> _held = [];
    private readonly HashSet<(int Device, long Code)> _blocked = [];

    internal void Transition() => _blocked.UnionWith(_held);

    internal void OnFocusEntered()
    {
        _held.Clear();
        _blocked.Clear();
        BlockPhysicalState();
    }

    internal void Disconnect(int device)
    {
        _held.RemoveWhere(key => key.Device == device);
        _blocked.RemoveWhere(key => key.Device == device);
    }

    internal bool Accept(InputEvent input, out bool fresh)
    {
        fresh = false;
        (int Device, long Code) key;
        bool pressed;
        switch (input)
        {
            case InputEventKey k:
                key = (-1, (long)k.PhysicalKeycode);
                pressed = k.Pressed;
                break;
            case InputEventJoypadButton pad:
                key = (pad.Device, (long)pad.ButtonIndex);
                pressed = pad.Pressed;
                break;
            case InputEventJoypadMotion axis:
                key = (axis.Device, 1000 + (long)axis.Axis);
                pressed = Mathf.Abs(axis.AxisValue) > .35f;
                break;
            default:
                return true;
        }
        if (!pressed)
        {
            _held.Remove(key);
            return !_blocked.Remove(key);
        }
        fresh = _held.Add(key) && input is not InputEventKey { Echo: true };
        return !_blocked.Contains(key);
    }

    internal void BlockPhysicalState()
    {
        Transition();
        foreach (var key in LocalInput.Keys.SelectMany(binding => new[] { binding.Left, binding.Right, binding.Fire })
                     .Concat([Key.Enter, Key.KpEnter, Key.Escape, Key.Space, Key.N, Key.F5, Key.Up, Key.Down]))
            if (Input.IsPhysicalKeyPressed(key)) _blocked.Add((-1, (long)key));
        foreach (var device in Input.GetConnectedJoypads())
        {
            foreach (var button in new[] { JoyButton.A, JoyButton.B, JoyButton.Start, JoyButton.DpadLeft,
                         JoyButton.DpadRight, JoyButton.DpadUp, JoyButton.DpadDown })
                if (Input.IsJoyButtonPressed(device, button)) _blocked.Add((device, (long)button));
            foreach (var axis in new[] { JoyAxis.LeftX, JoyAxis.LeftY })
                if (Mathf.Abs(Input.GetJoyAxis(device, axis)) > .35f) _blocked.Add((device, 1000 + (long)axis));
        }
    }
}
