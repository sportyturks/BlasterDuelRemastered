namespace BlasterDuelRemastered.Core;

public sealed class ArenaRules
{
    private ArenaRules(int width) => Width = width;

    public static ArenaRules Legacy { get; } = new(1024);
    public static ArenaRules Widescreen { get; } = new(1366);
    public int Width { get; }
    public int Height { get; } = 768;

    internal const int ShipSlotCount = 6;
    internal const int FirstSpawnX = 70;
    internal const int SpawnSpacingX = 162;
    internal const int SpawnY = 750;
    internal const int SpawnHeading = 270;

    private const int LeftWrapThreshold = -50;
    private const int RightWrapDestination = -40;
    private const int UpperCrashY = 0;
    private const int ActiveLowerCrashY = 660;
    private const int FireMinX = 10;
    private const int ProjectileMaxY = 700;
    internal const int ProjectileGroundY = 690;

    internal const int RallyMinY = 200;
    internal const int RallyMaxYExclusive = 600;
    internal const int UpperChaseBreakY = 50;
    internal const int LowerChaseBreakY = 550;
    internal const int NearbyRallyXRadius = 300;
    internal const int UpperBreakRallyMinY = 300;
    internal const int UpperBreakRallyMaxYExclusive = 500;
    internal const int LowerBreakRallyMinY = 200;
    internal const int LowerBreakRallyMaxYExclusive = 400;

    internal const int FlyoutStartX = -100;
    internal const int FirstFlyoutY = 100;
    internal const int FlyoutSpacingY = 50;

    internal static int SpawnX(int shipSlot) => FirstSpawnX + SpawnSpacingX * shipSlot;
    internal int SpawnAnchorX(int shipSlot) => SpawnX(shipSlot) * Width / Legacy.Width;

    internal float WrapShipX(float x) =>
        this == Widescreen ? x >= Width ? x - Width : x < 0 ? x + Width : x :
        x > Width + 25 ? RightWrapDestination :
        x < LeftWrapThreshold ? Width : x;

    internal static bool IsBoundaryCrash(float y, bool isActive) =>
        y < UpperCrashY || (isActive && y > ActiveLowerCrashY);

    internal static bool IsWithinFireBounds(float x) => Legacy.CanFireAt(x);
    internal bool CanFireAt(float x) => x > FireMinX && x < Width - 10;

    internal bool IsProjectileInPlay(float x, float y) =>
        x > 0 && x < Width && y > 0 && y < ProjectileMaxY;

    internal bool HasReachedFlyoutEdge(float x) => x >= Width;
}
