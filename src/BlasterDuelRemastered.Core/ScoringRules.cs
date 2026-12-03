namespace BlasterDuelRemastered.Core;

public sealed record ScoringRules
{
    public ScoringRules(int killReward = 2, int deathPenalty = 1, int roundTarget = 8, int leagueTarget = 6)
    {
        KillReward = Validate(killReward, 1, 5, nameof(killReward));
        DeathPenalty = Validate(deathPenalty, 0, 5, nameof(deathPenalty));
        RoundTarget = Validate(roundTarget, 5, 99, nameof(roundTarget));
        LeagueTarget = Validate(leagueTarget, 1, 99, nameof(leagueTarget));
    }

    public int KillReward { get; }
    public int DeathPenalty { get; }
    public int RoundTarget { get; }
    public int LeagueTarget { get; }

    private static int Validate(int value, int min, int max, string parameter) =>
        value >= min && value <= max ? value : throw new ArgumentOutOfRangeException(parameter, value,
            $"Expected a value from {min} to {max}.");
}
