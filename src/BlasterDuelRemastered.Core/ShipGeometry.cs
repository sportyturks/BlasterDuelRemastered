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

    internal ShipBounds BoundsAt(float x, float y)
    {
        // The source uses its 45-unit dimension for both minimum offsets.
        var left = x + (AnchorToPivotX - PivotX);
        var top = y + (AnchorToPivotY - PivotY);
        return new((int)(left + Height / 4), (int)(top + Height / 4),
            (int)(left + Height), (int)(top + Width - Width / 4));
    }
}
