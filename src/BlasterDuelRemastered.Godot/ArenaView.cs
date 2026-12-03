#nullable enable
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

public partial class ArenaView : Node2D
{
    internal static readonly Vector2 LogicalSize = new(ArenaRules.Legacy.Width, ArenaRules.Legacy.Height);
    internal Vector2 StageSize { get; set; } = LogicalSize;
    private static readonly Vector2 Pivot = new(ShipGeometry.AnchorToPivotX, ShipGeometry.AnchorToPivotY);
    private static readonly Vector2[] Hull =
    [
        new(Pivot.X, 0), new(ShipGeometry.OriginalWidth, ShipGeometry.OriginalHeight),
        new(Pivot.X, 35), new(0, ShipGeometry.OriginalHeight)
    ];
    private static readonly Vector2[] Outline = [.. Hull, Hull[0]];
    private static readonly Color Ink = new("#c5d6e8");
    internal static readonly Color SpaceColour = new("#0d1722");
    private static readonly Color Grid = new("#192b3a");
    private static readonly Color[] Colours =
    [
        new("#ff7777"), new("#67e6ab"), new("#ffd66b"), new("#75baff"), new("#c59bff"), new("#ffac73")
    ];

    private RoundSnapshot _snapshot;
    private float _backgroundMargin;
    internal ArenaEnvironment? Environment { get; set; }
    internal HdShipPreview HdPreview { get; } = new();
    internal CombatEffects Effects { get; } = new();
    private readonly List<CombatFlash> _flashes = [];
    internal int ConsumedEventCount => Effects.ConsumedEventCount;
    internal static int PaletteSize => Colours.Length;

    internal void ResetCombatEffects()
    {
        _flashes.Clear();
        Effects.Reset();
    }

    internal void ConsumeCombatEvents(RoundSnapshot before, RoundSnapshot snapshot, double seconds)
    {
        if (!Effects.Consume(before, snapshot, seconds, StageSize.X))
            return;
        if (Effects.Settings.Enhanced)
        {
            Environment?.EmitLaserImpacts(before.Projectiles, snapshot.Projectiles, snapshot.CombatEvents,
                snapshot.Geometry, Effects);
            return;
        }
        _flashes.RemoveAll(flash => flash.UntilTick <= snapshot.Tick);
        foreach (var item in snapshot.CombatEvents)
        {
            var size = item.Kind switch
            {
                CombatEventKind.ProjectileImpact => snapshot.Geometry.HitSparkSize,
                CombatEventKind.ExplosionActivated => snapshot.Geometry.ExplosionSize,
                _ => 0
            };
            if (size <= 0)
                continue;
            if (_flashes.Count == CombatEffects.BurstLimit)
                _flashes.RemoveAt(0);
            _flashes.Add(new(new(item.X, item.Y), size, snapshot.Tick + 10, item.Kind));
        }
    }

    private readonly record struct CombatFlash(Vector2 Position, float Size, long UntilTick, CombatEventKind Kind);

    internal void Present(RoundSnapshot snapshot)
    {
        _snapshot = snapshot;
        QueueRedraw();
    }

    internal void SetBackgroundMargin(float margin)
    {
        _backgroundMargin = margin;
        Environment?.SetMargin(margin);
        QueueRedraw();
    }

    public override void _Draw()
    {
        var left = -_backgroundMargin;
        var right = StageSize.X + _backgroundMargin;
        if (Environment is null)
        {
            DrawRect(new Rect2(left, 0, right - left, LogicalSize.Y), SpaceColour);
            for (var x = Mathf.Floor(left / 64) * 64 + 64; x < right; x += 64)
                DrawLine(new Vector2(x, 0), new Vector2(x, LogicalSize.Y), Grid, 1);
            for (var y = 64; y < LogicalSize.Y; y += 64)
                DrawLine(new Vector2(left, y), new Vector2(right, y), Grid, 1);
        }

        var geometry = _snapshot.Geometry;
        var enhanced = Effects.Settings.Enhanced;
        var shake = Effects.ShakeOffset;
        // Only draw coordinates are shifted. Layout, the clip, background, and pointer transforms stay fixed.
        DrawSetTransform(shake);
        if (enhanced)
            Effects.DrawWorld(this);
        else
        {
            foreach (var explosion in _snapshot.Explosions)
            {
                var radius = geometry.ExplosionSize / 2 * (explosion.Frame + 1) / 24;
                DrawArc(new(explosion.X, explosion.Y), radius, 0, Mathf.Tau, 24, new Color("#ffba58"), 2, true);
            }
            DrawShots(geometry, shake, enhanced);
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
            var recoil = Effects.Recoil(ship.Slot);
            var rotation = Mathf.DegToRad(ship.HeadingDegrees + 90);
            var colour = Colours[ship.Slot];
            if (HdPreview.AtlasFor(ship.Slot) is { } atlas)
            {
                var transform = HdShipPreview.Transform(ship, geometry, HdPreview.ScaleFor(ship.Slot));
                transform.Origin += shake + recoil;
                if (HdPreview.ExhaustFor(ship.Slot) is { } exhaust && HdEngineExhaust.Thrust(ship, _snapshot) is > 0 and var thrust)
                    exhaust.Draw(this, ship, transform, _snapshot.Tick, thrust, enhanced);
                DrawSetTransformMatrix(transform);
                DrawTextureRectRegion(atlas, HdShipPreview.LocalRect, HdShipPreview.Region(ship.BankFrame),
                    ship.IsActive ? Colors.White : new Color(1, 1, 1, 0.6f), false, true);
            }
            else
            {
                var scaledPivot = new Vector2(geometry.PivotX, geometry.PivotY);
                DrawSetTransform(anchor + Pivot - scaledPivot.Rotated(rotation) + shake + recoil,
                    rotation, Vector2.One * geometry.Scale);
                if (ship.IsActive)
                    DrawColoredPolygon(Hull, colour);
                DrawPolyline(Outline, colour, 2, true);
                DrawLine(Pivot, new Vector2(30, 9), ship.IsActive ? new Color("#17212a") : colour, 2, true);
            }

            DrawSetTransform(shake);
            if (enhanced)
            {
                Effects.DrawDamageFlames(this, ship, geometry, anchor + Pivot + recoil);
                Effects.DrawMuzzleLight(this, ship, geometry);
                Effects.DrawHullFeedback(this, ship, geometry, anchor + Pivot + recoil);
            }
            else
            {
                var bounds = ship.Bounds;
                var health = new Vector2(bounds.Left, bounds.Top);
                var end = new Vector2(bounds.Right, bounds.Top);
                DrawLine(health, end, ship.Energy > 50 ? new Color("#98ee65") : new Color("#ff805b"), 2);
                var teamOffset = new Vector2(0, 4 * geometry.Scale);
                DrawLine(health - teamOffset, end - teamOffset, colour);
                DrawLine(health + teamOffset, end + teamOffset, colour);
            }
            if (ship.Phase == ShipFlightPhase.Launching && _snapshot.LaunchShieldVisible)
            {
                var size = geometry.LaunchShieldSize;
                var centre = anchor + new Vector2(geometry.LaunchShieldOffsetX, geometry.LaunchShieldOffsetY) +
                    Vector2.One * size / 2 + recoil;
                if (enhanced)
                    DrawArc(centre, size / 2, 0, Mathf.Tau, 24, new Color(colour, .18f), 5, true);
                DrawArc(centre, size / 2, 0, Mathf.Tau, 24, colour, 1, true);
            }
            DrawSetTransform(Vector2.Zero);
            var font = ThemeDB.FallbackFont;
            var waiting = ship.Phase == ShipFlightPhase.WaitingToLaunch;
            var label = waiting ? $"P{ship.Slot + 1}  FIRE TO LAUNCH" : $"{ship.Slot + 1}";
            var labelPosition = waiting ? anchor + new Vector2(-24, -10) : anchor + Pivot + new Vector2(-4, 25);
            DrawString(font, labelPosition, label,
                fontSize: 15, modulate: Ink);
        }

        if (enhanced)
            DrawShots(geometry, shake, enhanced);
        DrawSetTransform(Vector2.Zero);
    }

    private void DrawShots(ShipGeometry geometry, Vector2 shake, bool enhanced)
    {
        foreach (var shot in _snapshot.Projectiles)
        {
            if (!shot.IsActive)
                continue;
            if (enhanced)
            {
                Effects.DrawLaser(this, shot, geometry, shake);
                continue;
            }
            var colour = Colours[shot.Id.ShipSlot];
            var size = new Vector2(geometry.ProjectileWidth, geometry.ProjectileHeight);
            var centre = new Vector2(shot.X, shot.Y) + size / 2;
            DrawSetTransform(centre + shake, Mathf.DegToRad(shot.HeadingDegrees));
            DrawRect(new Rect2(-size / 2, size), new Color(colour, geometry == ShipGeometry.Legacy ? 1f : 0.35f));
            DrawSetTransform(shake);
            if (geometry == ShipGeometry.Remastered)
            {
                var b = shot.Bounds;
                DrawRect(new Rect2(b.Left, b.Top, b.Right - b.Left, b.Bottom - b.Top), colour.Lightened(0.65f));
            }
        }
    }
}
