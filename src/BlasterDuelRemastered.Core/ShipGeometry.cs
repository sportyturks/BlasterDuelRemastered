namespace BlasterDuelRemastered.Core;

public sealed class ShipGeometry
{
    public const int OriginalWidth = 60;
    public const int OriginalHeight = 45;
    public const int AnchorToPivotX = 30;
    public const int AnchorToPivotY = 26;

    public static ShipGeometry Remastered { get; } = new(0.60);
    public static ShipGeometry Legacy { get; } = new(1.0);

    private readonly double _scale;

    private ShipGeometry(double scale) => _scale = scale;

    public float Scale => (float)_scale;
    public float Width => (float)(OriginalWidth * _scale);
    public float Height => (float)(OriginalHeight * _scale);
    public float PivotX => (float)(AnchorToPivotX * _scale);
    public float PivotY => (float)(AnchorToPivotY * _scale);

    public int ProjectileWidth => this == Legacy ? 32 : 20;
    public int ProjectileHeight => this == Legacy ? 16 : 10;
    public float LaunchShieldSize => 64 * Scale;
    public float LaunchShieldOffsetX => ScaleOffset(0, -8).X;
    public float LaunchShieldOffsetY => ScaleOffset(0, -8).Y;
    public float ExplosionSize => 128 * Scale;
    public float HitSparkSize => 8 * Scale;

    internal (float X, float Y) ScaleOffset(float x, float y) =>
        ((float)(AnchorToPivotX + _scale * (x - AnchorToPivotX)),
         (float)(AnchorToPivotY + _scale * (y - AnchorToPivotY)));

    internal (float X, float Y) ProjectileOriginOffset =>
        this == Legacy ? (20, 10) :
        ((float)(AnchorToPivotX + _scale * (36 - AnchorToPivotX) - ProjectileWidth / 2),
         (float)(AnchorToPivotY + _scale * (18 - AnchorToPivotY) - ProjectileHeight / 2));

    internal CollisionBounds ProjectileBoundsAt(float x, float y)
    {
        var bx = (int)x;
        var by = (int)y;
        if (this == Legacy)
            return new(bx, by, bx + ProjectileWidth, by + ProjectileHeight);

        const int halfCore = 4;
        var cx = bx + ProjectileWidth / 2;
        var cy = by + ProjectileHeight / 2;
        return new(cx - halfCore, cy - halfCore, cx + halfCore, cy + halfCore);
    }

    internal CollisionBounds BoundsAt(float x, float y)
    {
        // The source uses its 45-unit dimension for both minimum offsets.
        var left = x + (AnchorToPivotX - PivotX);
        var top = y + (AnchorToPivotY - PivotY);
        return new((int)(left + Height / 4), (int)(top + Height / 4),
            (int)(left + Height), (int)(top + Width - Width / 4));
    }
}
