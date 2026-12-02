using System.Collections.Generic;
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
    internal HdShipPreview HdPreview { get; } = new();
    private readonly List<CombatFlash> _flashes = [];
    internal int ConsumedEventCount { get; private set; }

    internal void ResetCombatEffects()
    {
        _flashes.Clear();
        ConsumedEventCount = 0;
    }

    internal void ConsumeCombatEvents(RoundSnapshot snapshot)
    {
        _flashes.RemoveAll(flash => flash.UntilTick <= snapshot.Tick);
        foreach (var item in snapshot.CombatEvents)
        {
            ConsumedEventCount++;
            var size = item.Kind switch
            {
                CombatEventKind.ProjectileImpact => snapshot.Geometry.HitSparkSize,
                CombatEventKind.ExplosionActivated => snapshot.Geometry.ExplosionSize,
                _ => 0
            };
            if (size > 0)
                _flashes.Add(new(new(item.X, item.Y), size, snapshot.Tick + 10, item.Kind));
        }
    }

    private readonly record struct CombatFlash(Vector2 Position, float Size, long UntilTick, CombatEventKind Kind);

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

        var geometry = _snapshot.Geometry;
        foreach (var explosion in _snapshot.Explosions)
        {
            var radius = geometry.ExplosionSize / 2 * (explosion.Frame + 1) / 24;
            DrawArc(new(explosion.X, explosion.Y), radius, 0, Mathf.Tau, 24, new Color("#ffba58"), 2, true);
        }

        foreach (var shot in _snapshot.Projectiles)
        {
            if (!shot.IsActive)
                continue;
            var size = new Vector2(geometry.ProjectileWidth, geometry.ProjectileHeight);
            var centre = new Vector2(shot.X, shot.Y) + size / 2;
            var colour = Colours[shot.Id.ShipSlot];
            DrawSetTransform(centre, Mathf.DegToRad(shot.HeadingDegrees));
            DrawRect(new Rect2(-size / 2, size), new Color(colour, geometry == ShipGeometry.Legacy ? 1f : 0.35f));
            DrawSetTransform(Vector2.Zero);
            if (geometry == ShipGeometry.Remastered)
            {
                var b = shot.Bounds;
                DrawRect(new Rect2(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top), colour.Lightened(0.65f));
            }
        }

        foreach (var flash in _flashes)
        {
            if (flash.Kind == CombatEventKind.ExplosionActivated)
                DrawArc(flash.Position, flash.Size / 2, 0, Mathf.Tau, 24, new Color("#ff9d544d"), 2, true);
            else
                DrawRect(new Rect2(flash.Position - Vector2.One * flash.Size / 2,
                    Vector2.One * flash.Size), Colors.White);
        }

        foreach (var ship in _snapshot.Ships)
        {
            var anchor = new Vector2(ship.X, ship.Y);
            var rotation = Mathf.DegToRad(ship.HeadingDegrees + 90);
            var colour = Colours[ship.Slot];
            if (HdPreview.AtlasFor(ship.Slot) is { } atlas)
            {
                DrawSetTransformMatrix(HdShipPreview.Transform(ship, geometry, HdPreview.ScaleFor(ship.Slot)));
                DrawTextureRectRegion(atlas, HdShipPreview.LocalRect, HdShipPreview.Region(ship.BankFrame),
                    ship.IsActive ? Colors.White : new Color(1, 1, 1, 0.6f), false, true);
            }
            else
            {
                var scaledPivot = new Vector2(geometry.PivotX, geometry.PivotY);
                DrawSetTransform(anchor + Pivot - scaledPivot.Rotated(rotation),
                    rotation, Vector2.One * geometry.Scale);
                if (ship.IsActive)
                    DrawColoredPolygon(Hull, colour);
                DrawPolyline(Outline, colour, 2, true);
                DrawLine(Pivot, new Vector2(30, 9), ship.IsActive ? new Color("#17212a") : colour, 2, true);
            }

            DrawSetTransform(Vector2.Zero);
            var bounds = ship.Bounds;
            var health = new Vector2(bounds.Left, bounds.Top);
            var end = new Vector2(bounds.Right, bounds.Top);
            DrawLine(health, end, ship.Energy > 50 ? new Color("#98ee65") : new Color("#ff805b"), 2);
            foreach (var offset in new[] { -4 * geometry.Scale, 4 * geometry.Scale })
                DrawLine(health + new Vector2(0, offset), end + new Vector2(0, offset), colour);
            if (ship.Phase == ShipFlightPhase.Launching && _snapshot.LaunchShieldVisible)
            {
                var size = geometry.LaunchShieldSize;
                var centre = anchor + new Vector2(geometry.LaunchShieldOffsetX, geometry.LaunchShieldOffsetY) +
                    Vector2.One * size / 2;
                DrawArc(centre, size / 2, 0, Mathf.Tau, 24, colour, 1, true);
            }
            var font = ThemeDB.FallbackFont;
            var waiting = ship.Phase == ShipFlightPhase.WaitingToLaunch;
            var label = waiting ? $"P{ship.Slot + 1}  FIRE TO LAUNCH" : $"{ship.Slot + 1}";
            var labelPosition = waiting ? anchor + new Vector2(-24, -10) : anchor + Pivot + new Vector2(-4, 25);
            DrawString(font, labelPosition, label,
                fontSize: 15, modulate: Ink);
        }
    }
}
