using BlasterDuelRemastered.Core;
using Godot;

public partial class ArenaView : Node2D
{
    internal static readonly Vector2 LogicalSize = new(ArenaRules.Legacy.Width, ArenaRules.Legacy.Height);
    private static readonly Vector2 Pivot = new(ShipGeometry.AnchorToPivotX, ShipGeometry.AnchorToPivotY);
    private static readonly Vector2[] Hull =
    [
        new(Pivot.X, 0), new(ShipGeometry.OriginalWidth, ShipGeometry.OriginalHeight),
        new(Pivot.X, 35), new(0, ShipGeometry.OriginalHeight)
    ];
    private static readonly Vector2[] Outline = [.. Hull, Hull[0]];
    private static readonly Color Ink = new("#c5d6e8");
    private static readonly Color Grid = new("#192b3a");
    private static readonly Color[] Colours =
    [
        new("#ff7777"), new("#67e6ab"), new("#ffd66b"), new("#75baff"), new("#c59bff"), new("#ffac73")
    ];

    private RoundSnapshot _snapshot;
    internal void Present(RoundSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    public override void _Draw()
    {
        DrawRect(new Rect2(Vector2.Zero, LogicalSize), new Color("#0d1722"));
        for (var x = 64; x < LogicalSize.X; x += 64)
            DrawLine(new Vector2(x, 0), new Vector2(x, LogicalSize.Y), Grid, 1);
        for (var y = 64; y < LogicalSize.Y; y += 64)
            DrawLine(new Vector2(0, y), new Vector2(LogicalSize.X, y), Grid, 1);

        foreach (var ship in _snapshot.Ships)
        {
            var anchor = new Vector2(ship.X, ship.Y);
            var rotation = Mathf.DegToRad(ship.HeadingDegrees + 90);
            var colour = Colours[ship.Slot];
            var geometry = _snapshot.Geometry;
            var scaledPivot = new Vector2(geometry.PivotX, geometry.PivotY);
            DrawSetTransform(anchor + Pivot - scaledPivot.Rotated(rotation),
                rotation, Vector2.One * geometry.Scale);
            if (ship.IsActive)
                DrawColoredPolygon(Hull, colour);
            DrawPolyline(Outline, colour, 2, true);
            DrawLine(Pivot, new Vector2(30, 9), ship.IsActive ? new Color("#17212a") : colour, 2, true);

            DrawSetTransform(Vector2.Zero);
            var font = ThemeDB.FallbackFont;
            var waiting = ship.Phase == ShipFlightPhase.WaitingToLaunch;
            var label = waiting ? $"P{ship.Slot + 1}  FIRE TO LAUNCH" : $"{ship.Slot + 1}";
            var labelPosition = waiting ? anchor + new Vector2(-24, -10) : anchor + Pivot + new Vector2(-4, 25);
            DrawString(font, labelPosition, label,
                fontSize: 15, modulate: Ink);
        }
    }
}
