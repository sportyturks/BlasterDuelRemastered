#nullable enable
using Godot;

public partial class MenuPreview : Control
{
    internal HdShipPreview? Fleet { get; set; }
    internal ShipArt Art { get; set; } = ShipArt.Heavy;
    internal Color Tint { get; set; } = new("#78c9ef");
    internal UserSettings? Settings { get; set; }
    internal bool ShowEffects { get; set; }
    internal bool Animated { get; set; } = true;
    private float _seconds;

    public override void _Process(double delta)
    {
        if (Animated)
        {
            _seconds = (_seconds + (float)delta) % 120;
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, Size), new Color("#0b1727"));
        for (var i = 0; i < 36; i++)
        {
            var x = ((i * 197 % 997) / 997f * Size.X + _seconds * (i % 3 + 1) * 2) % Mathf.Max(1, Size.X);
            DrawCircle(new(x, (i * 293 % 991) / 991f * Size.Y), i % 4 == 0 ? 1.5f : .65f,
                new Color(.55f, .78f, .93f, .25f + i % 5 * .1f));
        }
        var center = Size * .5f;
        var effects = ShowEffects ? Settings?.Effects : null;
        var pulse = Mathf.Pow(1 - _seconds % 2 / 2, 6);
        if (effects is { Enhanced: true })
        {
            center.X -= effects.RecoilDistance * pulse;
            if (effects.Shake)
                center += new Vector2(Mathf.Sin(_seconds * 89), Mathf.Cos(_seconds * 76)) * effects.ShakeDistance * pulse;
            var start = center + new Vector2(32, -32);
            var end = start + Vector2.Right * (24 * effects.LaserLength);
            DrawLine(start, end, new Color(.25f, .68f, 1, effects.LaserGlow * .55f), 12 * effects.LaserWidth, true);
            DrawLine(start, end, Colors.LightCyan, 4 * effects.LaserWidth, true);
            for (var i = 0; i < 12 * effects.SmokeDensity; i++)
            {
                var age = (_seconds + i * .17f) % 1;
                DrawCircle(center + new Vector2(-14 - 38 * age, 23 + i % 3 * 5), 2 + age * 6,
                    new Color(.54f, .58f, .64f, .26f * (1 - age)));
            }
        }
        var frame = Mathf.Clamp(Mathf.RoundToInt(8 + 8 * Mathf.Sin(_seconds * 2)), 0, 16);
        var scale = Mathf.Min(Size.X / 150, Size.Y / 140) * (Settings?.ArtScale ?? 1.29f) * .65f;
        if (Fleet?.AtlasFor(Art) is { } atlas)
        {
            var transform = new Transform2D(0, Vector2.One * scale, 0, center);
            Fleet.ExhaustFor(Art)?.Draw(this, 0, frame, transform, (long)(_seconds * 60), .8f, true);
            DrawSetTransformMatrix(transform);
            DrawTextureRectRegion(atlas, HdShipPreview.LocalRect, HdShipPreview.Region(frame), Colors.White);
            DrawSetTransform(Vector2.Zero);
        }
        else
        {
            DrawSetTransform(center, 0, new Vector2(scale * (.78f + .22f * Mathf.Cos((frame - 8) * .15f)), scale));
            DrawColoredPolygon([new(0, -30), new(26, 19), new(0, 12), new(-26, 19)], Tint);
            DrawLine(new(0, -18), new(0, 6), new Color("#162a42"), 3, true);
            DrawSetTransform(Vector2.Zero);
        }
    }
}
