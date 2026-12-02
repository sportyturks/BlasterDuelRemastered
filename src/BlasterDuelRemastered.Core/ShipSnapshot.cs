namespace BlasterDuelRemastered.Core;

public readonly record struct ShipSnapshot(
    int Slot, float X, float Y, float HeadingDegrees, float SpeedUnitsPerSecond, int Energy,
    ShipFlightPhase Phase, bool FireRequested)
{
    public bool IsActive => Phase == ShipFlightPhase.Active;
    public CollisionBounds Bounds { get; internal init; }
    public int BankFrame { get; internal init; } = ShipBanking.Neutral;
}
