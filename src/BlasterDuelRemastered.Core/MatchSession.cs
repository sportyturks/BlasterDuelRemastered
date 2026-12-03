namespace BlasterDuelRemastered.Core;

public sealed class MatchSession
{
    private readonly int[] _points = new int[RoundRoster.ShipCount];
    private readonly uint _baseSeed;
    private readonly RoundRoster _roster;
    private readonly ArenaRules _arena;
    private RoundSimulation _round = null!;
    private RoundScoring _scoring = null!;
    private RoundOutcome? _outcome;
    private long _roundId;
    private int _roundNumber = 1;
    private uint Seed => unchecked(_baseSeed + (uint)(_roundNumber - 1));

    public MatchSession(RoundRoster roster, ScoringRules? rules = null, uint aiSeed = 1,
        LaunchMode launchMode = LaunchMode.ManualForHumanSlots, ShipGeometry? geometry = null, ArenaRules? arena = null)
    {
        _roster = roster;
        _baseSeed = aiSeed;
        _arena = arena ?? ArenaRules.Legacy;
        Rules = rules ?? new();
        StartRound(launchMode, geometry, default);
    }

    public ScoringRules Rules { get; }
    public MatchSnapshot Snapshot { get; private set; } = null!;
    public AiDecisionState? GetAiDecision(int slot) => _round.GetAiDecision(slot);
    internal RoundSimulation Round => _round;

    public MatchSnapshot Step(TickInput input)
    {
        if (_outcome is not null)
            return Snapshot;

        _round.Step(input);
        if (_scoring.Phase == RoundPhase.Results)
        {
            for (var slot = 0; slot < _points.Length; slot++)
                if (_scoring.Score(slot) >= Rules.RoundTarget)
                    _points[slot]++;

            var standings = Rows(completed: true).OrderByDescending(pilot => pilot.LeaguePoints).ToArray();
            int? champion = _scoring.LeagueEnded && standings[0].LeaguePoints >= Rules.LeagueTarget
                ? standings[0].Slot : null;
            _outcome = new(_scoring.Winner, _scoring.LeagueEnded, champion, Array.AsReadOnly(standings));
        }
        return Snapshot = Capture();
    }

    public bool RestartRound(LaunchMode mode, ShipGeometry geometry, TickInput held = default)
    {
        if (_scoring.Phase != RoundPhase.Active)
            return false;
        StartRound(mode, geometry, held);
        return true;
    }

    public bool Continue(LaunchMode mode, ShipGeometry geometry, TickInput held = default)
    {
        if (_outcome is null)
            return false;
        if (_outcome.LeagueEnded)
        {
            Array.Clear(_points);
            _roundNumber = 1;
        }
        else
            _roundNumber = checked(_roundNumber + 1);
        StartRound(mode, geometry, held);
        return true;
    }

    private void StartRound(LaunchMode mode, ShipGeometry? geometry, TickInput held)
    {
        _scoring = new(Rules, (int[])_points.Clone());
        _round = new(checked(++_roundId), mode, held, geometry, _roster, new RandomSource(Seed).Next, _scoring, _arena);
        _outcome = null;
        Snapshot = Capture();
    }

    private IEnumerable<PilotStanding> Rows(bool completed) =>
        Enumerable.Range(0, _points.Length).Select(slot => new PilotStanding(slot, _roster.IsHuman(slot),
            _scoring.Score(slot), _points[slot], completed && _scoring.Score(slot) >= Rules.RoundTarget));

    private MatchSnapshot Capture() => new(_round.Snapshot, _roundNumber, Seed, _scoring.Phase,
        _scoring.Winner < 0 ? null : _scoring.Winner, Array.AsReadOnly(Rows(_outcome is not null).ToArray()),
        _scoring.Events(), _outcome);
}
