namespace BlasterDuelRemastered.Core;

internal sealed class RoundScoring(ScoringRules rules, int[] startingPoints)
{
    private readonly int[] _scores = new int[RoundRoster.ShipCount];
    private readonly List<MatchEvent> _events = [];
    internal RoundPhase Phase { get; private set; }
    internal int Winner { get; private set; } = -1;
    internal bool LeagueEnded { get; private set; }
    internal int Score(int slot) => _scores[slot];
    internal int FlyoutSpeed(int slot) => 3 + 9 * Score(slot) / rules.RoundTarget;
    internal IReadOnlyList<MatchEvent> Events() => Array.AsReadOnly(_events.ToArray());
    internal void BeginStep() => _events.Clear();

    internal void Penalise(int slot)
    {
        _scores[slot] = Math.Max(0, _scores[slot] - rules.DeathPenalty);
        _events.Add(new(MatchEventKind.DeathPenalty, slot, _scores[slot]));
    }

    internal bool CreditKill(int slot)
    {
        var score = _scores[slot] += rules.KillReward;
        _events.Add(new(MatchEventKind.KillReward, slot, score));
        if (score < rules.RoundTarget)
            return false;
        Winner = slot;
        LeagueEnded |= startingPoints[slot] >= rules.LeagueTarget - 1;
        _events.Add(new(MatchEventKind.Qualified, slot, score));
        if (Phase == RoundPhase.Active)
            Transition(RoundPhase.Slowdown, MatchEventKind.Slowdown);
        return true;
    }

    internal void Transition(RoundPhase phase, MatchEventKind kind)
    {
        Phase = phase;
        _events.Add(new(kind, Winner));
    }
}
