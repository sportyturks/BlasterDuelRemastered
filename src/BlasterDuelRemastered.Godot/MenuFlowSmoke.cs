#nullable enable
using System;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

public partial class AppFlow
{
    private sealed class MenuFlowSmoke(AppFlow host)
    {
        private int _stage, _frames, _rounds;
        private RoundSnapshot _paused;
        private Main? _oldGame;
        private MatchSession? _reference;
        private int[] _priorPoints = new int[6];

        internal void Step()
        {
            try
            {
                Check(++_frames < 25_000, $"timed out at stage {_stage}");
                switch (_stage)
                {
                    case 0:
                        Check(host._page == Page.Home, "did not open main menu");
                        SettingsContract();
                        Click("Settings");
                        host._draft = host._draft with { Fullscreen = true };
                        host.ApplySettings();
                        Check(host._page == Page.Display && host._pendingDisplay is not null, "display changes skipped confirmation");
                        host._displayDeadline = Time.GetTicksMsec();
                        break;
                    case 1:
                        Check(host._page == Page.Settings && !host._saved.Fullscreen && host._pendingDisplay is null,
                            "unconfirmed display change was not reverted");
                        host._draft = host._draft with { WindowSize = new(1024, 768) };
                        host.ApplySettings();
                        Click("Keepchanges");
                        Check(host._saved.WindowSize == new Vector2I(1024, 768), "display confirmation did not apply");
                        Click("RestoreDefaults");
                        Check(host._draft.WindowSize == new Vector2I(1280, 800), "restore defaults did not reset the draft");
                        Click("Back");
                        KeyEvent(Key.Enter);
                        Check(host._page == Page.Setup, "keyboard did not open Play");
                        KeyEvent(Key.Enter, echo: true);
                        Check(host._page == Page.Setup, "held confirm escaped its screen");
                        KeyEvent(Key.Enter, false);
                        host._setup = host._setup with { Humans = 2 };
                        host.Setup();
                        Click("Selectships");
                        Check(host._setup.Humans == 2, $"setup lost roster selection: {host._setup.Humans}");
                        host._pilots = new LocalInput(2);
                        host.ConnectionChanged(1, true);
                        host.ConnectionChanged(2, true);
                        host._pilotButtons[1]!.GrabFocus();
                        KeyPair(Key.Right);
                        Check(host._picks[0] == ShipArt.Strike && host._picks[1] == ShipArt.Strike, "keyboard edited another slot");
                        PadPair(2, JoyButton.DpadRight);
                        Check(host._picks[1] == ShipArt.Stealth && host._picks[0] == ShipArt.Strike,
                            $"pad selection expected Strike/Stealth, got {host._picks[0]}/{host._picks[1]} (device slot {host._pilots!.SlotFor(2)})");
                        PadPair(1, JoyButton.A);
                        Check(host._ready[0] && !host._ready[1], "ready action followed focus instead of assignment");
                        host.ConnectionChanged(1, false);
                        Check(host._pilots!.DeviceFor(0) is null && host._pilots.DeviceFor(1) == 2, "disconnect shifted an occupied slot");
                        Click("Startleague");
                        Check(host._page == Page.Confirm, "advisory readiness skipped confirmation");
                        KeyEvent(Key.Up);
                        Click("Startanyway");
                        Check(host._game!.Match!.Pilots.Count(p => p.IsHuman) == 2, "mixed roster not committed");
                        Check(host._game.Arena.HdPreview.AtlasFor(0) is null && host._game.Arena.HdPreview.LeagueArt![0] == ShipArt.Strike,
                            "menu selection did not preserve the missing-fleet fallback");
                        KeyEvent(Key.Up, echo: true);
                        Check(!host._pilots!.Sample().Slot0.Fire, "held setup fire leaked into gameplay");
                        KeyEvent(Key.Up, false);
                        host.Pause();
                        Click("Mainmenu");
                        Click("Leaveleague");
                        break;
                    case 2:
                        if (host._leaving) return;
                        Check(host._game is null && host._page == Page.Home, "leftover game after returning home");
                        Click("Play");
                        host._setup = host._setup with { Humans = 0, Rules = LeagueSmoke.Rules };
                        host.Setup();
                        Click("Selectships");
                        Click("Startleague");
                        Check(host._game!.Match!.Pilots.All(p => !p.IsHuman), "spectator roster is not all AI");
                        var expectedStage = OS.GetCmdlineUserArgs().Contains("--legacy-arena")
                            ? ArenaRules.Legacy : ArenaRules.Widescreen;
                        Check(host._game.Stage == expectedStage, "incorrect arena selected for new league");
                        if (expectedStage == ArenaRules.Widescreen)
                        {
                            foreach (var size in new Vector2[] { new(1366, 768), new(1440, 900), new(1920, 800) })
                            {
                                host._game.Layout(size);
                                var clip = host._game.ArenaClip.GetRect();
                                var fit = host._game.ArenaFit;
                                Check(clip.Position.DistanceTo(fit.Position) < 1f &&
                                    clip.Size.DistanceTo(fit.Size) < 1f && host._game.Stage == expectedStage,
                                    $"resize to {size} changed or extended the widescreen stage: clip {clip}, fit {fit}");
                            }
                            host._game.Layout(host._game.Size);
                        }
                        PadPair(0, JoyButton.Start);
                        Check(host._page == Page.Pause, "pad Start did not pause");
                        _paused = host._game.Snapshot;
                        break;
                    case 3:
                        if (_frames % 17 != 0) return;
                        Check(host._game!.Snapshot.Equals(_paused), "simulation advanced while paused");
                        Click("Restartround");
                        Check(host._page == Page.Confirm, "restart skipped confirmation");
                        Click("Cancel");
                        Check(host._game.Snapshot.Equals(_paused), "cancelled restart mutated simulation");
                        Click("Restartround");
                        Click("Restartround");
                        _reference = new(new RoundRoster(0), host._setup.Rules, host._setup.Seed,
                            host._setup.Launch, host._setup.Geometry, host._game.Stage);
                        _reference.RestartRound(host._setup.Launch, host._setup.Geometry);
                        break;
                    case 4:
                        var current = host._game!.Match!;
                        if (_reference!.Snapshot.Round.RoundId != current.Round.RoundId)
                            return;
                        while (_reference.Snapshot.Round.Tick < current.Round.Tick)
                            _reference.Step(default);
                        var reference = _reference.Snapshot;
                        Check(current.Round.Tick == reference.Round.Tick && current.AiSeed == reference.AiSeed &&
                            current.Phase == reference.Phase && current.Round.Ships.SequenceEqual(reference.Round.Ships) &&
                            current.Round.Projectiles.SequenceEqual(reference.Round.Projectiles) &&
                            current.Round.CombatEvents.SequenceEqual(reference.Round.CombatEvents) &&
                            current.Pilots.SequenceEqual(reference.Pilots), "spectator trace diverged after pause/restart");
                        if (host._page != Page.Results) return;
                        var match = host._game!.Match!;
                        _rounds++;
                        Check(match.Outcome!.Standings.All(p => p.Awarded == (p.RoundScore >= host._setup.Rules.RoundTarget)),
                            "results did not present Core award eligibility");
                        foreach (var pilot in match.Outcome.Standings)
                        {
                            Check(pilot.LeaguePoints == _priorPoints[pilot.Slot] + (pilot.Awarded ? 1 : 0),
                                "result award did not occur exactly once");
                            _priorPoints[pilot.Slot] = pilot.LeaguePoints;
                        }
                        _reference.Continue(host._setup.Launch, host._setup.Geometry);
                        KeyEvent(Key.Enter);
                        Check(host._page == Page.Play, "Enter did not advance results");
                        KeyEvent(Key.Enter, echo: true);
                        KeyEvent(Key.Enter, false);
                        if (!match.Outcome.LeagueEnded)
                        {
                            Check(_rounds < 20, "league did not finish");
                            return;
                        }
                        _oldGame = host._game;
                        break;
                    case 5:
                        var rematch = host._game!.Match!;
                        if (rematch.Outcome is not null) return;
                        Check(rematch.RoundNumber == 1 && rematch.Pilots.All(p => p.LeaguePoints == 0),
                            "rematch did not reset league standings");
                        KeyPair(Key.Escape);
                        Click("Mainmenu");
                        Click("Leaveleague");
                        break;
                    case 6:
                        if (host._leaving) return;
                        Check(host._page == Page.Home && host._game is null && !IsInstanceValid(_oldGame), "game was not freed");
                        GD.Print($"Menu flow smoke passed: {_rounds} results, display rollback, settings and input checks.");
                        host._smoke = null;
                        host.Quit();
                        return;
                }
                _stage++;
            }
            catch (InvalidOperationException failure)
            {
                GD.PushError($"Menu flow smoke: {failure.Message}");
                host._smoke = null;
                host.GetTree().Quit(1);
            }
        }

        private void Click(string name)
        {
            var button = host._screen!.FindChild(name, true, false) as Button;
            Check(button is { Disabled: false }, $"missing enabled button {name} on {host._page}");
            button!.EmitSignal(BaseButton.SignalName.Pressed);
        }

        private void KeyEvent(Key key, bool pressed = true, bool echo = false)
        {
            using var input = new InputEventKey { PhysicalKeycode = key, Keycode = key, Pressed = pressed, Echo = echo };
            Input.ParseInputEvent(input);
            Input.FlushBufferedEvents();
        }

        private void KeyPair(Key key) { KeyEvent(key); KeyEvent(key, false); }

        private void PadPair(int device, JoyButton button)
        {
            using var press = new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = true };
            using var release = new InputEventJoypadButton { Device = device, ButtonIndex = button, Pressed = false };
            host._Input(press);
            host._Input(release);
        }

        private static void SettingsContract()
        {
            var path = $"user://m7-smoke-{System.Environment.ProcessId}.cfg";
            try
            {
                var defaults = new UserSettings();
                Check(UserSettings.Load(path) == defaults, "missing settings did not use defaults");
                var changed = defaults with { Classic = true, Volume = .42f, Effects = defaults.Effects with { LaserGlow = .3f } };
                Check(changed.Save(path) == Error.Ok && UserSettings.Load(path) == changed, "settings did not round-trip");
                var applied = changed.WithOverrides(["--sfx-volume=12", "--no-audio", "--hd-scale=invalid"], null, null);
                Check(!applied.Sound && applied.Volume == .12f && applied.ArtScale == defaults.ArtScale &&
                    UserSettings.Load(path).Volume == .42f, "CLI precedence or persistence isolation failed");
                var scratch = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"blaster-m7-{Guid.NewGuid():N}", "session-state");
                System.IO.Directory.CreateDirectory(scratch);
                try
                {
                    Check(UserSettings.IsExternalDirectory(scratch) && !UserSettings.CanRemember(scratch),
                        "temporary session path was eligible for persistence");
                    Check((changed with { Fleet = scratch, Audio = scratch }).Save(path) == Error.Ok &&
                        UserSettings.Load(path) == changed, "temporary local folders were saved");
                }
                finally
                {
                    System.IO.Directory.Delete(scratch);
                    System.IO.Directory.Delete(System.IO.Path.GetDirectoryName(scratch)!);
                }
                using var config = new ConfigFile();
                config.SetValue("schema", "version", 1);
                config.SetValue("preferences", "classic", true);
                config.SetValue("preferences", "volume", 42);
                config.Save(path);
                Check(UserSettings.Load(path) == defaults with { Classic = true }, "invalid value did not fall back independently");
                config.SetValue("schema", "version", 999);
                config.Save(path);
                Check(UserSettings.Load(path) == defaults, "unsupported schema did not fall back");
                using (var file = FileAccess.Open(path, FileAccess.ModeFlags.Write))
                    file.StoreString("[unclosed");
                Check(UserSettings.Load(path) == defaults, "corrupt file did not fall back");
            }
            finally { DirAccess.RemoveAbsolute(path); }
        }

        private static void Check(bool success, string reason)
        {
            if (!success) throw new InvalidOperationException(reason);
        }
    }
}
