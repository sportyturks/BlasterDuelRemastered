#nullable enable

using System;
using System.Globalization;
using System.IO;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class HdEngineExhaust
{
    private readonly record struct Outlet(Vector2 Position, float Angle);
    private readonly Outlet[] _outlets;
    private readonly Color _colour;
    private readonly float _size;
    private static ImageTexture? _plume;

    private HdEngineExhaust(Outlet[] outlets, Color colour, float size)
    {
        _outlets = outlets;
        _colour = colour;
        _size = size;
    }

    internal static HdEngineExhaust? Load(string atlasPath, ShipArt art)
    {
        var path = Path.ChangeExtension(atlasPath, ".exhaust.csv");
        if (!File.Exists(path))
            return null; // Earlier atlases already contain baked exhaust.

        try
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length != 17)
                throw new FormatException("Expected 17 banked outlet pairs.");
            var outlets = new Outlet[34];
            for (var frame = 0; frame < lines.Length; frame++)
            {
                var values = lines[frame].Split(',');
                if (values.Length != 6)
                    throw new FormatException($"Bank {frame}: expected two (x, y, angle) triples.");
                for (var engine = 0; engine < 2; engine++)
                {
                    var i = engine * 3;
                    var x = Parse(values[i], 0, 240);
                    var y = Parse(values[i + 1], 0, 180);
                    var angle = Parse(values[i + 2], -Mathf.Pi, Mathf.Pi);
                    outlets[frame * 2 + engine] = new(new Vector2(x, y) + HdShipPreview.LocalRect.Position, angle);
                }
            }

            var (colour, size) = art switch
            {
                ShipArt.Stealth => ("#bb61ff", .66f),
                ShipArt.Experimental => ("#35eaff", 1f),
                ShipArt.ReferenceAdvanced => ("#ff912a", 1f),
                _ => ("#43aaff", 1f)
            };
            return new(outlets, new Color(colour), size);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or FormatException or OverflowException)
        {
            GD.PushWarning($"HD exhaust disabled for '{atlasPath}': {error.Message}");
            return null;
        }
    }

    private static float Parse(string value, float min, float max)
    {
        var number = float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        if (!float.IsFinite(number) || number < min || number > max)
            throw new FormatException($"Out-of-range outlet value: {value}");
        return number;
    }

    internal static float Thrust(ShipSnapshot ship, RoundSnapshot snapshot)
    {
        if (ship.Phase == ShipFlightPhase.WaitingToLaunch || ship.SpeedUnitsPerSecond <= 0)
            return 0;
        foreach (var item in snapshot.CombatEvents)
        {
            if (item.ShipSlot == ship.Slot && item.Kind is CombatEventKind.ShipDestroyed or CombatEventKind.BoundaryCrash)
                return 0;
        }
        return ship.Phase == ShipFlightPhase.Launching
            ? Mathf.Lerp(.55f, 1.45f, Mathf.Clamp(ship.SpeedUnitsPerSecond / 400f, 0, 1)) : 1f;
    }

    internal void Draw(CanvasItem view, ShipSnapshot ship, Transform2D hull, long tick, float thrust, bool glow) =>
        Draw(view, ship.Slot, ship.BankFrame, hull, tick, thrust, glow);

    internal void Draw(CanvasItem view, int slot, int bankFrame, Transform2D hull, long tick, float thrust, bool glow)
    {
        var plume = _plume ??= CreatePlume();
        for (var engine = 0; engine < 2; engine++)
        {
            var outlet = _outlets[bankFrame * 2 + engine];
            var phase = (tick % 120) * (Mathf.Tau / 120) + slot * 1.29f + engine * .62f;
            var length = (13 + 19 * thrust) * _size * (1 + .11f * Mathf.Sin(phase * 9));
            var width = (9 + 4 * thrust) * _size;
            var opacity = Mathf.Clamp(.58f * thrust + .06f * Mathf.Sin(phase * 7), 0, .9f);
            view.DrawSetTransformMatrix(hull * new Transform2D(outlet.Angle + .04f * Mathf.Sin(phase * 5), outlet.Position));
            if (glow)
                view.DrawTextureRect(plume, new Rect2(-width, -5, width * 2, length * .82f), false,
                    new Color(_colour, opacity * .24f));
            view.DrawTextureRect(plume, new Rect2(-width * .67f, -2, width * 1.34f, length), false,
                new Color(_colour, opacity));
            view.DrawTextureRect(plume, new Rect2(-width * .30f, -2, width * .60f, length * .64f), false,
                new Color(_colour.Lightened(.76f), opacity * .85f));
        }
    }

    private static ImageTexture CreatePlume()
    {
        const int width = 32, height = 64;
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (var y = 0; y < height; y++)
        {
            var t = (float)y / (height - 1);
            for (var x = 0; x < width; x++)
            {
                var radial = Mathf.Abs(2f * x / (width - 1) - 1);
                var alpha = Mathf.Pow(Mathf.Max(0, 1 - radial / (1 - .90f * t)), 1.4f) * (1 - t) *
                    Mathf.Min(1, t * 9);
                image.SetPixel(x, y, new Color(1, 1, 1, alpha));
            }
        }
        return ImageTexture.CreateFromImage(image);
    }
}
