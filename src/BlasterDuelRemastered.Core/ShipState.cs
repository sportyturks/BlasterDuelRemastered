namespace BlasterDuelRemastered.Core;

internal sealed class ShipState
{
    internal ShipState(int slot, bool manualLaunch = false, ShipGeometry? geometry = null, ArenaRules? arena = null)
    {
        Slot = slot;
        Projectiles = [new(new(slot, 0)), new(new(slot, 1))];
        ManualLaunch = manualLaunch;
        Geometry = geometry ?? ShipGeometry.Remastered;
        Arena = arena ?? ArenaRules.Legacy;
        ResetForLaunch();
        RefreshBounds();
    }

    internal int Slot { get; }
    internal ProjectileState[] Projectiles { get; }
    internal bool ManualLaunch { get; }
    private ShipGeometry Geometry { get; }
    private ArenaRules Arena { get; }
    internal bool WaitingToLaunch { get; private set; }
    internal bool FireRequested { get; set; }
    internal bool FireArmed { get; set; }
    internal float X { get; set; }
    internal float Y { get; set; }
    internal float Heading { get; set; }
    internal float LegacySpeed { get; set; }
    internal int Energy { get; set; }
    internal bool IsActive { get; set; }
    internal bool LaunchInitialized { get; set; }
    internal bool TurnLeft { get; set; }
    internal bool TurnRight { get; set; }
    internal int BankFrame { get; set; }
    internal CollisionBounds Bounds { get; private set; }

    internal void ResetForLaunch()
    {
        X = Arena.SpawnAnchorX(Slot);
        Y = ArenaRules.SpawnY;
        Heading = ArenaRules.SpawnHeading;
        LegacySpeed = 0;
        Energy = 100;
        IsActive = false;
        WaitingToLaunch = ManualLaunch;
        FireRequested = false;
        FireArmed = false;
        TurnLeft = TurnRight = false;
        BankFrame = ShipBanking.Neutral;
        // A reset preserves launch initialization, unlike a newly constructed ship.
    }

    internal void AuthorizeLaunch() => WaitingToLaunch = false;

    internal void RefreshBounds() => Bounds = Geometry.BoundsAt(X, Y);

    internal ShipSnapshot Capture() => new(
        Slot, X, Y, Heading, ShipFlight.ToUnitsPerSecond(LegacySpeed), Energy,
        WaitingToLaunch ? ShipFlightPhase.WaitingToLaunch :
        IsActive ? ShipFlightPhase.Active : ShipFlightPhase.Launching, FireRequested)
        { Bounds = Bounds, BankFrame = BankFrame };
}
