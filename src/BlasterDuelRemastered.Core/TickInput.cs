namespace BlasterDuelRemastered.Core;

public readonly record struct TickInput(
    PlayerCommand Slot0,
    PlayerCommand Slot1,
    PlayerCommand Slot2,
    PlayerCommand Slot3)
{
    public const int PlayerSlotCount = 4;

    public PlayerCommand this[int playerSlot] => playerSlot switch
    {
        0 => Slot0,
        1 => Slot1,
        2 => Slot2,
        3 => Slot3,
        _ => throw new ArgumentOutOfRangeException(nameof(playerSlot))
    };
}
