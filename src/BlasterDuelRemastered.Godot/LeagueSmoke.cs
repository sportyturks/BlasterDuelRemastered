#nullable enable

using System;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class LeagueSmoke(Main host, uint seed)
{
    internal static readonly ScoringRules Rules = new(killReward: 5, roundTarget: 5, leagueTarget: 2);
    private readonly MatchSession _reference = new(new RoundRoster(0), Rules, seed);
    private int _callbacks, _runs, _completed, _ticksAtResults;
    private ulong _previousFrame;
    private bool _batched;
    private RoundPhase? _presentedPhase;

    internal void BeforePhysics()
    {
        var current = host.Match!;
        if (_callbacks == 0 && !CheckConfirmEdges())
        {
            Fail("results confirm did not require a fresh eligible press");
            return;
        }
        if (_callbacks == 1)
        {
            host.QueueRestart();
            _reference.RestartRound(Main.DefaultLaunchMode, current.Round.Geometry);
        }
        else if (current.Outcome is { } outcome && ++_ticksAtResults == 3)
        {
            var geometry = current.Round.Geometry;
            if (outcome.LeagueEnded)
            {
                _runs++;
                if (_runs == 1)
                {
                    host.QueueGeometryToggle();
                    geometry = ShipGeometry.Legacy;
                }
            }
            host.QueueContinue();
            host.QueueContinue();
            _reference.Continue(Main.DefaultLaunchMode, geometry);
            _ticksAtResults = 0;
        }
        else if (current.Phase != RoundPhase.Active)
            host.QueueRestart();
    }

    internal void AfterPhysics()
    {
        var frame = Engine.GetProcessFrames();
        _batched |= _callbacks++ > 0 && frame == _previousFrame;
        _previousFrame = frame;
        var actual = host.Match!;
        var expected = _reference.Step(default);
        var a = actual.Round;
        var e = expected.Round;
        if (a.RoundId != e.RoundId || a.Tick != e.Tick || a.Geometry != e.Geometry ||
            actual.RoundNumber != expected.RoundNumber || actual.AiSeed != expected.AiSeed ||
            actual.Phase != expected.Phase || actual.FlyoutWinner != expected.FlyoutWinner ||
            !actual.Pilots.SequenceEqual(expected.Pilots) || !actual.Events.SequenceEqual(expected.Events) ||
            !a.Ships.SequenceEqual(e.Ships) || !a.Projectiles.SequenceEqual(e.Projectiles) ||
            !a.CombatEvents.SequenceEqual(e.CombatEvents) || !a.Explosions.SequenceEqual(e.Explosions) ||
            !Enumerable.Range(0, RoundRoster.ShipCount).All(slot => host.AiDecision(slot) == _reference.GetAiDecision(slot)) ||
            !ResultsMatch(actual.Outcome, expected.Outcome))
        {
            Fail($"trace diverged at {a.RoundId}:{a.Tick}");
            return;
        }
        if (actual.Outcome is { } outcome && _ticksAtResults == 0)
        {
            _completed++;
            GD.Print($"League smoke {a.Geometry.Width}x{a.Geometry.Height}, round {actual.RoundNumber}, tick {a.Tick}: " +
                $"winner P{outcome.FlyoutWinner + 1}; points {string.Join(",", actual.Pilots.Select(p => p.LeaguePoints))}; " +
                $"league ended {outcome.LeagueEnded}.");
        }
        if (_presentedPhase != actual.Phase)
        {
            host.Present();
            _presentedPhase = actual.Phase;
            var screen = host.GetNode<Control>("ResultsScreen");
            var text = screen.GetNode<RichTextLabel>("Center/Card/Text").Text;
            var showingResults = actual.Outcome is not null;
            if (screen.Visible != showingResults || host.GetNode<Control>("Scoreboard").Visible == showingResults ||
                showingResults && (!text.Contains("[table=3]", StringComparison.Ordinal) ||
                    !text.Contains(actual.Outcome!.LeagueEnded ? "New league" : "Next round", StringComparison.Ordinal)))
            {
                Fail($"incorrect scoreboard or results screen in {actual.Phase}");
                return;
            }
        }
        if (_callbacks % 90 == 0)
        {
            host.SetClassic(!host.IsClassic);
            host.Layout(host.IsClassic ? new(1280, 800) : new(2560, 1080));
        }
        if (_callbacks == 15_000)
            Fail("did not finish both leagues within the step budget");
        else if (_runs == 2)
        {
            if (_completed < 4 || Engine.MaxFps == 30 && !_batched)
                Fail("missing completed rounds or batched callbacks");
            else
            {
                GD.Print($"League smoke passed: {_callbacks} callbacks, {_completed} completed rounds; batched: {_batched}.");
                host.RequestExit();
            }
        }
    }

    private static bool ResultsMatch(RoundOutcome? left, RoundOutcome? right) => left is null ? right is null :
        right is not null && left.FlyoutWinner == right.FlyoutWinner && left.LeagueEnded == right.LeagueEnded &&
        left.Champion == right.Champion && left.Standings.SequenceEqual(right.Standings);

    private static bool CheckConfirmEdges()
    {
        var input = new LocalInput(humanCount: 1);
        input.ConnectionChanged(3, true);
        using var keyboard = new InputEventKey { PhysicalKeycode = Key.Enter, Pressed = true };
        using var pad = new InputEventJoypadButton { Device = 3, ButtonIndex = JoyButton.A, Pressed = true };
        using var extraPad = new InputEventJoypadButton { Device = 4, ButtonIndex = JoyButton.A, Pressed = true };
        if (!input.IsFreshConfirm(keyboard) || !input.IsFreshConfirm(pad) || input.IsFreshConfirm(extraPad))
            return false;
        input.ReadEvent(keyboard);
        input.ReadEvent(pad);
        if (input.IsFreshConfirm(keyboard) || input.IsFreshConfirm(pad) || !input.Sample().Slot0.Fire)
            return false;
        pad.Pressed = false;
        input.IsFreshConfirm(pad);
        input.ReadEvent(pad);
        pad.Pressed = true;
        return input.IsFreshConfirm(pad);
    }

    private void Fail(string message)
    {
        GD.PushError($"League smoke: {message}.");
        host.RequestExit(1);
    }
}
