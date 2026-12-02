namespace BlasterDuelRemastered.Core;

public readonly record struct RoundSnapshot(long RoundId, long Tick, TickInput Input);
