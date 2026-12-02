namespace BlasterDuelRemastered.Core;

public readonly record struct ShipSnapshot(
    int Slot, float X, float Y, float HeadingDegrees, float SpeedUnitsPerSecond, int Energy, bool IsActive);
