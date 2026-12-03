namespace BlasterDuelRemastered.Core;

public readonly record struct RoundRoster
{
    public const int ShipCount = ArenaRules.ShipSlotCount;
    public static RoundRoster LegacyPrototype { get; } = new(TickInput.PlayerSlotCount, false);

    public RoundRoster(int humanCount) : this(humanCount, true) { }

    private RoundRoster(int humanCount, bool fillWithAi)
    {
        if (humanCount is < 0 or > TickInput.PlayerSlotCount)
            throw new ArgumentOutOfRangeException(nameof(humanCount));
        HumanCount = humanCount;
        // The default struct is the six-AI roster.
        HasPassiveSlots = !fillWithAi;
    }

    public int HumanCount { get; }
    public int AiCount => HasPassiveSlots ? 0 : ShipCount - HumanCount;
    private bool HasPassiveSlots { get; }

    public bool IsHuman(int slot) => slot >= 0 && slot < HumanCount;
    public bool IsAi(int slot) => !HasPassiveSlots && slot >= HumanCount && slot < ShipCount;
}
