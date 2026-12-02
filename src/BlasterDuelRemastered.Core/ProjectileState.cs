namespace BlasterDuelRemastered.Core;

public readonly record struct ProjectileId(int ShipSlot, int WeaponSlot);

public readonly record struct CollisionBounds(int Left, int Top, int Right, int Bottom)
{
    internal bool Overlaps(CollisionBounds other) =>
        Left <= other.Right && Right >= other.Left && Top <= other.Bottom && Bottom >= other.Top;
}

public readonly record struct ProjectileSnapshot(
    ProjectileId Id, bool IsActive, float X, float Y, float HeadingDegrees, int SuccessfulMoves, CollisionBounds Bounds);

internal sealed class ProjectileState(ProjectileId id)
{
    private const float StepDistance = (float)(1000 * SimulationTiming.StepSeconds);

    internal ProjectileSnapshot Snapshot { get; private set; } = new(id, false, 0, 0, 0, 0, default);
    internal bool IsActive => Snapshot.IsActive;

    internal void Fire(float x, float y, float heading, ShipGeometry geometry)
    {
        Snapshot = new(id, true, x, y, heading, 0, geometry.ProjectileBoundsAt(x, y));
    }

    internal void Retire()
    {
        if (IsActive)
            Snapshot = new(id, false, 0, 0, 0, 0, default);
    }

    internal void Advance(ArenaRules arena, ShipGeometry geometry)
    {
        var shot = Snapshot;
        if (!shot.IsActive)
            return;

        if (shot.Y > ArenaRules.ProjectileGroundY || !arena.IsProjectileInPlay(shot.X, shot.Y))
        {
            Retire();
            return;
        }

        var radians = shot.HeadingDegrees * 3.14159 / 180.0;
        var x = shot.X + StepDistance * (float)Math.Cos(radians);
        var y = shot.Y + StepDistance * (float)Math.Sin(radians);
        Snapshot = shot with { X = x, Y = y, SuccessfulMoves = shot.SuccessfulMoves + 1,
            Bounds = geometry.ProjectileBoundsAt(x, y) };
    }
}
