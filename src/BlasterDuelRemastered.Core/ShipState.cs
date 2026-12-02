namespace BlasterDuelRemastered.Core;

internal sealed class ShipState
{
    internal ShipState(int slot)
    {
        Slot = slot;
        ResetForLaunch();
        RefreshBounds();
    }

    internal int Slot { get; }
    internal float X { get; set; }
    internal float Y { get; set; }
    internal float Heading { get; set; }
    internal float LegacySpeed { get; set; }
    internal int Energy { get; set; }
    internal bool IsActive { get; set; }
    internal bool LaunchInitialized { get; set; }
    internal bool TurnLeft { get; set; }
    internal bool TurnRight { get; set; }
    internal ShipBounds Bounds { get; private set; }

    internal void ResetForLaunch()
    {
        X = ArenaRules.SpawnX(Slot);
        Y = ArenaRules.SpawnY;
        Heading = ArenaRules.SpawnHeading;
        LegacySpeed = 0;
        Energy = 100;
        IsActive = false;
        TurnLeft = TurnRight = false;
        // A reset preserves launch initialization, unlike a newly constructed ship.
    }

    internal void RefreshBounds()
    {
        const float width = 45;
        const float height = 60;
        Bounds = new((int)(X + width / 4), (int)(Y + width / 4),
            (int)(X + width), (int)(Y + height - height / 4));
    }

    internal ShipSnapshot Capture() => new(
        Slot, X, Y, Heading, ShipFlight.ToUnitsPerSecond(LegacySpeed), Energy, IsActive);
}

internal readonly record struct ShipBounds(int Left, int Top, int Right, int Bottom);
