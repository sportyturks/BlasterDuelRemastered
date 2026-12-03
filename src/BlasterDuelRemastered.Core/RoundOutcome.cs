namespace BlasterDuelRemastered.Core;

public enum RoundPhase { Active, Slowdown, Flyout, Results }
public enum MatchEventKind { DeathPenalty, KillReward, Qualified, Slowdown, Flyout, Completed }

public readonly record struct MatchEvent(MatchEventKind Kind, int? Slot = null, int? Score = null);
public readonly record struct PilotStanding(int Slot, bool IsHuman, int RoundScore, int LeaguePoints, bool Awarded);

public sealed record RoundOutcome(int FlyoutWinner, bool LeagueEnded, int? Champion,
    IReadOnlyList<PilotStanding> Standings);

public sealed record MatchSnapshot(RoundSnapshot Round, int RoundNumber, uint AiSeed, RoundPhase Phase,
    int? FlyoutWinner, IReadOnlyList<PilotStanding> Pilots, IReadOnlyList<MatchEvent> Events, RoundOutcome? Outcome);
