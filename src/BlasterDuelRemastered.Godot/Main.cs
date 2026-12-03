#nullable enable

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

public partial class Main : Control
{
    private LocalInput _input = null!;
    internal const LaunchMode DefaultLaunchMode = LaunchMode.ManualForHumanSlots;
    private RoundSimulation _round = null!;
    private MatchSession? _match;
    private MatchHud? _matchHud;
    private LeagueSmoke? _leagueSmoke;
    private bool _continueQueued;
    private RoundRoster _roster;
    private uint _aiSeed;
    private LaunchMode _launchMode = DefaultLaunchMode;
    private ShipGeometry _geometry = ShipGeometry.Remastered;
    private FlightSmoke? _smoke;
    private CombatSmoke? _combatSmoke;
    private AiSmoke? _aiSmoke;
    private CombatAudio? _audio;
    private readonly List<CombatAudio> _retiredAudio = [];
    private CombatAudio? _audioSmokeFixture;
    private CombatFeedback? _feedback;
    private Window _window = null!;
    private Control _clip = null!;
    private ArenaView _arena = null!;
    private PanelContainer _hud = null!;
    private Label _diagnostics = null!;
    private bool _acceptInput = true;
    private bool _restartQueued;
    private bool _classic;
    private bool _exiting;
    private bool _showAi;
    internal LeagueSetup? MenuSetup { get; set; }
    internal UserSettings? MenuSettings { get; set; }
    internal LocalInput? MenuInput { get; set; }
    internal ShipArt[]? MenuArt { get; set; }
    internal bool MenuOwnsInput => MenuSetup is not null;
    internal Rect2 ArenaFit { get; private set; }
    internal ArenaRules Stage { get; private set; } = ArenaRules.Legacy;

    internal RoundSnapshot Snapshot => _match?.Snapshot.Round ?? _round.Snapshot;
    internal MatchSnapshot? Match => _match?.Snapshot;
    internal AiDecisionState? AiDecision(int slot) =>
        _match is null ? _round.GetAiDecision(slot) : _match.GetAiDecision(slot);
    internal bool IsClassic => _classic;
    internal Control ArenaClip => _clip;
    internal ArenaView Arena => _arena;

    public override void _Ready()
    {
        if (Engine.PhysicsTicksPerSecond != SimulationTiming.TicksPerSecond)
        {
            GD.PushError($"Flight requires {SimulationTiming.TicksPerSecond} physics ticks/s; " +
                $"Godot is configured for {Engine.PhysicsTicksPerSecond}.");
            SetPhysicsProcess(false);
            GetTree().Quit(1);
            return;
        }

        _clip = GetNode<Control>("ArenaClip");
        _arena = GetNode<ArenaView>("ArenaClip/Arena");
        var userArgs = OS.GetCmdlineUserArgs();
        Stage = userArgs.Contains("--legacy-arena") || userArgs.Contains("--continuous") ||
            userArgs.Any(arg => arg.EndsWith("-smoke", StringComparison.Ordinal) && arg != "--menu-flow-smoke") ||
            MenuSettings?.Classic == true ? ArenaRules.Legacy : ArenaRules.Widescreen;
        _arena.StageSize = new(Stage.Width, Stage.Height);
        _classic = userArgs.Contains("--legacy-arena");
        if (!userArgs.Contains("--no-arena-environment"))
            _arena.Environment = new(_arena, userArgs);
        var flightSmoke = userArgs.Contains("--flight-smoke");
        var combatSmoke = userArgs.Contains("--combat-smoke");
        var aiSmoke = OS.IsDebugBuild() && userArgs.Contains("--ai-smoke") && !flightSmoke && !combatSmoke;
        var continuous = flightSmoke || combatSmoke || aiSmoke || userArgs.Contains("--continuous");
        var leagueSmoke = !continuous && OS.IsDebugBuild() && userArgs.Contains("--league-smoke");
        var humans = ReadUnsigned(userArgs, "--humans=", 1, TickInput.PlayerSlotCount);
        _roster = MenuSetup is { } menu ? new RoundRoster(menu.Humans) :
            flightSmoke || combatSmoke ? RoundRoster.LegacyPrototype :
            new RoundRoster(aiSmoke || leagueSmoke ? 0 : (int)humans);
        _aiSeed = MenuSetup?.Seed ?? ReadUnsigned(userArgs, "--ai-seed=", 1, uint.MaxValue);
        _launchMode = MenuSetup?.Launch ?? DefaultLaunchMode;
        _geometry = MenuSetup?.Geometry ?? ShipGeometry.Remastered;
        _showAi = OS.IsDebugBuild() && userArgs.Contains("--ai-hud");
        if (continuous)
            _round = CreateRound(1);
        else
        {
            var rules = MenuSetup?.Rules ?? (leagueSmoke ? LeagueSmoke.Rules : new ScoringRules(
                (int)ReadUnsigned(userArgs, "--kill-reward=", 2, 5, 1),
                (int)ReadUnsigned(userArgs, "--death-penalty=", 1, 5),
                (int)ReadUnsigned(userArgs, "--round-target=", 8, 99, 5),
                (int)ReadUnsigned(userArgs, "--league-target=", 6, 99, 1)));
            _match = new(_roster, rules, _aiSeed, _launchMode, _geometry, Stage);
            _matchHud = new MatchHud(GetNode<PanelContainer>("Scoreboard"), GetNode<Control>("ResultsScreen"));
            if (leagueSmoke)
                _leagueSmoke = new(this, _aiSeed);
        }
        _input = MenuInput ?? new(_roster.HumanCount);
        const string audioArg = "--legacy-audio=";
        var audioPath = userArgs.FirstOrDefault(arg => arg.StartsWith(audioArg, StringComparison.Ordinal));
        var settings = MenuSettings;
        CreateFeedback(settings is null ? userArgs.Contains("--no-audio") ? null : audioPath?[audioArg.Length..] :
            settings.Sound ? settings.Audio : null, settings?.Volume ?? ReadPercent(userArgs, "--sfx-volume=", .8f),
            settings is null ? userArgs.Contains("--no-vibration") ? 0f : ReadPercent(userArgs, "--rumble-strength=", 1f) :
            settings.Vibration ? settings.Rumble : 0f);
        _arena.Effects.Settings = new()
        {
            Enhanced = !userArgs.Contains("--no-enhanced-effects"),
            MaximumDamageEffectsOnHit = !continuous,
            Shake = !userArgs.Contains("--no-screen-shake")
        };
        if (_arena.Effects.Settings.Enhanced)
            _arena.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        const string atlasArg = "--hd-atlas=";
        const string designsArg = "--hd-designs=";
        const string heavyArg = "--heavy-fighter-atlas=";
        const string fleetArg = "--reference-fleet=";
        const string scaleArg = "--hd-scale=";
        if (settings is not null)
        {
            _classic |= settings.Classic;
            _arena.Effects.Settings = settings.Effects with { MaximumDamageEffectsOnHit = true };
            _arena.HdPreview.ReferenceScale = settings.ArtScale;
            _arena.HdPreview.LeagueArt = MenuArt;
            if (UserSettings.IsExternalDirectory(settings.Fleet))
                _arena.HdPreview.LoadReferenceFleet(settings.Fleet!, false, standalone: true);
            _arena.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        }
        else if (OS.IsDebugBuild())
        {
            if (userArgs.FirstOrDefault(arg => arg.StartsWith(scaleArg, System.StringComparison.Ordinal)) is { } scale)
            {
                if (float.TryParse(scale[scaleArg.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
                    value is >= .5f and <= 2f)
                    _arena.HdPreview.ReferenceScale = value;
                else
                    GD.PushWarning("Ignoring --hd-scale: expected a number between 0.5 and 2.0.");
            }
            if (userArgs.FirstOrDefault(arg => arg.StartsWith(fleetArg, System.StringComparison.Ordinal)) is { } fleet)
                _arena.HdPreview.LoadReferenceFleet(fleet[fleetArg.Length..], !userArgs.Contains("--combat-smoke"));
            else if (userArgs.FirstOrDefault(arg => arg.StartsWith(heavyArg, System.StringComparison.Ordinal)) is { } heavy)
            {
                _arena.HdPreview.LoadSingle(heavy[heavyArg.Length..], "Heavy Fighter", selectOnLoad: true);
                GD.Print($"P1 art: {_arena.HdPreview.Label}");
            }
            else if (userArgs.FirstOrDefault(arg => arg.StartsWith(designsArg, System.StringComparison.Ordinal)) is { } designs)
                _arena.HdPreview.LoadDesigns(designs[designsArg.Length..]);
            else if (userArgs.FirstOrDefault(arg => arg.StartsWith(atlasArg, System.StringComparison.Ordinal)) is { } atlas)
                _arena.HdPreview.LoadSingle(atlas[atlasArg.Length..]);
            if (_arena.HdPreview.HasAtlas)
                _arena.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        }
        _hud = GetNode<PanelContainer>("Diagnostics");
        if (MenuOwnsInput)
        {
            _hud.Hide();
            var scoreboard = GetNode<PanelContainer>("Scoreboard");
            if (scoreboard.GetThemeStylebox("panel").Duplicate() is StyleBoxFlat style)
            {
                style.BgColor = new Color(style.BgColor, .52f);
                scoreboard.AddThemeStyleboxOverride("panel", style);
            }
        }
        _diagnostics = GetNode<Label>("Diagnostics/Text");
        _window = GetWindow();
        GetTree().AutoAcceptQuit = false;
        if (!MenuOwnsInput) _window.CloseRequested += RequestWindowClose;
        _acceptInput = _window.HasFocus();
        _window.FocusEntered += OnFocusEntered;
        _window.FocusExited += OnFocusExited;
        foreach (var device in Input.GetConnectedJoypads())
            _input.ConnectionChanged(device, true);
        Input.JoyConnectionChanged += OnJoyConnectionChanged;
        Resized += Relayout;
        _hud.MinimumSizeChanged += PlaceHud;
        Relayout();
        Present();

        if (MenuOwnsInput)
            SetProcessInput(false);
        if (flightSmoke)
            _smoke = new FlightSmoke(this);
        else if (combatSmoke)
            _combatSmoke = new CombatSmoke(this, userArgs.Contains("--expect-hd"), userArgs.Contains("--expect-hd-set"),
                userArgs.Contains("--expect-hd-exhaust"));
        else if (aiSmoke)
            _aiSmoke = new AiSmoke(this, _aiSeed);
        var effectsSmoke = userArgs.Contains("--combat-fx-smoke");
        var audioSmoke = userArgs.Contains("--combat-audio-smoke");
        if (OS.IsDebugBuild() && (effectsSmoke || audioSmoke))
        {
            try
            {
                if (effectsSmoke)
                    CombatEffectsSmoke.Verify(_arena.Environment);
                if (audioSmoke)
                    _audioSmokeFixture = CombatAudioSmoke.Verify(this);
            }

            catch (System.InvalidOperationException error)
            {
                GD.PushError(error.Message);
                SetPhysicsProcess(false);
                RequestExit(1);
                return;
            }
            if (_combatSmoke is null && _aiSmoke is null && _leagueSmoke is null)
                RequestExit();
        }
        GD.Print($"Flight prototype ready: {Engine.PhysicsTicksPerSecond} physics ticks/s.");
    }

    private void CreateFeedback(string? audio, float volume, float rumble)
    {
        _audio = new(this, audio, volume, Stage.Width);
        _feedback = new(_audio, _input, rumble, Input.StartJoyVibration, Input.StopJoyVibration);
    }

    internal void ApplyMenuSettings(UserSettings settings, bool useGeometry = true)
    {
        if (useGeometry)
            _geometry = settings.LegacyGeometry ? ShipGeometry.Legacy : ShipGeometry.Remastered;
        SetClassic(settings.Classic);
        _arena.Effects.Settings = settings.Effects with { MaximumDamageEffectsOnHit = true };
        _arena.HdPreview.ReferenceScale = settings.ArtScale;
        if (MenuSettings?.Fleet != settings.Fleet)
        {
            _arena.HdPreview.ClearReferenceFleet();
            if (UserSettings.IsExternalDirectory(settings.Fleet))
                _arena.HdPreview.LoadReferenceFleet(settings.Fleet!, false, standalone: true);
        }
        if (MenuSettings is not { } previous || (previous.Audio, previous.Sound, previous.Volume, previous.Vibration, previous.Rumble) !=
            (settings.Audio, settings.Sound, settings.Volume, settings.Vibration, settings.Rumble))
        {
            _feedback?.Silence();
            if (_audio is { } retired)
            {
                _retiredAudio.Add(retired);
                GetTree().CreateTimer(.15).Timeout += () =>
                {
                    if (_retiredAudio.Remove(retired)) retired.Dispose();
                };
            }
            _audio = new(this, settings.Sound ? settings.Audio : null, settings.Volume, Stage.Width);
            _feedback?.Configure(_audio, settings.Vibration ? settings.Rumble : 0);
        }
        MenuSettings = settings;
    }

    internal void SetMenuPaused(bool paused)
    {
        SetPhysicsProcess(!paused);
        _input.ClearHeld();
        if (paused)
        {
            _restartQueued = _continueQueued = false;
            _feedback?.Silence();
        }
    }

    public override void _ExitTree()
    {
        _aiSmoke?.Dispose();
        _feedback?.Reset();
        _audioSmokeFixture?.Dispose();
        _audio?.Dispose();
        foreach (var audio in _retiredAudio) audio.Dispose();
        _retiredAudio.Clear();
        if (_window is null)
            return;
        _window.FocusEntered -= OnFocusEntered;
        _window.FocusExited -= OnFocusExited;
        if (!MenuOwnsInput) _window.CloseRequested -= RequestWindowClose;
        Input.JoyConnectionChanged -= OnJoyConnectionChanged;
    }

    public override void _Input(InputEvent input)
    {
        if (!_acceptInput || _exiting)
        {
            _input.ObserveConfirmRelease(input);
            return;
        }
        var confirm = !MenuOwnsInput && _input.IsFreshConfirm(input);
        _input.ReadEvent(input);
        if (!MenuOwnsInput && confirm && Match?.Phase == RoundPhase.Results)
        {
            QueueContinue();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (input is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.PhysicalKeycode)
        {
            case Key.F2: SetClassic(!_classic); break;
            case Key.F3: _hud.Visible = !_hud.Visible; break;
            case Key.F4 when !MenuOwnsInput: QueueGeometryToggle(); break;
            case Key.F5 when !MenuOwnsInput: QueueRestart(); break;
            case Key.F6 when !MenuOwnsInput:
                _launchMode = _launchMode == LaunchMode.Automatic ? DefaultLaunchMode : LaunchMode.Automatic;
                QueueRestart();
                break;
            case Key.F7 when OS.IsDebugBuild():
                _arena.HdPreview.Cycle();
                break;
            case Key.F8 when OS.IsDebugBuild():
                _showAi = !_showAi;
                break;
            case Key.F11 when !MenuOwnsInput:
                _window.Mode = _window.Mode == Window.ModeEnum.Fullscreen
                    ? Window.ModeEnum.Windowed : Window.ModeEnum.Fullscreen;
                break;
            default: return;
        }
        GetViewport().SetInputAsHandled();
    }

    public override void _PhysicsProcess(double delta)
    {
        var commands = _input.Sample();
        if (_smoke is not null && !_smoke.TryPrepare(out commands))
            return;
        if (_combatSmoke is not null && !_combatSmoke.TryPrepare(out commands))
            return;

        _leagueSmoke?.BeforePhysics();
        if (_continueQueued)
        {
            if (_match?.Continue(_launchMode, _geometry, commands) == true)
            {
                _arena.ResetCombatEffects();
                if (MenuOwnsInput) _feedback?.Reset();
            }
            _continueQueued = false;
        }
        if (_restartQueued)
        {
            if (_match is null)
            {
                _round = CreateRound(checked(Snapshot.RoundId + 1), commands);
                _arena.ResetCombatEffects();
            }
            else if (_match.RestartRound(_launchMode, _geometry, commands))
            {
                _arena.ResetCombatEffects();
                if (MenuOwnsInput) _feedback?.Reset();
            }
            _restartQueued = false;
        }
        var previous = Snapshot;
        var snapshot = _match is null ? _round.Step(commands) : _match.Step(commands).Round;
        if (previous.Tick != snapshot.Tick)
        {
            _arena.ConsumeCombatEvents(previous, snapshot, delta);
            _feedback?.Consume(snapshot, delta);
        }
        _smoke?.AfterPhysics();
        _combatSmoke?.AfterPhysics();
        _aiSmoke?.AfterPhysics();
        _leagueSmoke?.AfterPhysics();
    }

    private RoundSimulation CreateRound(long id, TickInput held = default) =>
        new(id, _launchMode, held, _geometry, _roster, _aiSeed, Stage);

    public override void _Process(double delta)
    {
        if (_arena is not null)
        {
            if (IsPhysicsProcessing() && _match?.Snapshot.Outcome is null)
                _arena.Environment?.Advance(delta);
            Present();
        }
    }

    internal void QueueRestart()
    {
        if (Match is null or { Phase: RoundPhase.Active })
            _restartQueued = true;
    }

    internal void QueueContinue()
    {
        if (Match?.Phase == RoundPhase.Results)
            _continueQueued = true;
    }

    internal void QueueGeometryToggle()
    {
        _geometry = _geometry == ShipGeometry.Remastered ? ShipGeometry.Legacy : ShipGeometry.Remastered;
        QueueRestart();
    }

    internal void SetClassic(bool classic)
    {
        _classic = classic;
        Relayout();
    }

    private void OnFocusEntered() => _acceptInput = true;

    private void RequestWindowClose() => RequestExit();

    internal void RequestExit(int code = 0)
    {
        if (_exiting)
            return;
        _exiting = true;
        SetPhysicsProcess(false);
        _feedback?.Reset();
        var tree = GetTree();
        // Let the audio mixer release stopped playbacks before freeing their buses and streams.
        if (_audio?.HasVoices == true || _audioSmokeFixture?.HasVoices == true)
            tree.CreateTimer(.15).Timeout += () => tree.Quit(code);
        else
            tree.Quit(code);
    }

    private void OnJoyConnectionChanged(long device, bool connected)
    {
        if (!connected)
            _feedback?.StopDevice((int)device);
        _input.ConnectionChanged(device, connected);
    }

    private static float ReadPercent(string[] args, string prefix, float fallback)
    {
        if (args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal)) is not { } option)
            return fallback;
        if (float.TryParse(option[prefix.Length..], NumberStyles.Float, CultureInfo.InvariantCulture, out var value) &&
            value is >= 0 and <= 100)
            return value / 100;
        GD.PushWarning($"Ignoring {prefix}: expected a percentage between 0 and 100.");
        return fallback;
    }

    private static uint ReadUnsigned(string[] args, string prefix, uint fallback, uint maximum, uint minimum = 0)
    {
        if (args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal)) is not { } option)
            return fallback;
        if (uint.TryParse(option[prefix.Length..], NumberStyles.None, CultureInfo.InvariantCulture, out var value) &&
            value >= minimum && value <= maximum)
            return value;
        GD.PushWarning($"Ignoring {prefix}: expected an integer from {minimum} to {maximum}.");
        return fallback;
    }

    private void OnFocusExited()
    {
        _acceptInput = false;
        _input.ClearHeld();
    }

    private void Relayout() => Layout(Size);

    internal void Layout(Vector2 available)
    {
        var logical = _arena.StageSize;
        var scale = Mathf.Min(available.X / logical.X, available.Y / logical.Y);
        var fitted = logical * scale;
        ArenaFit = new((available - fitted) / 2, fitted);
        var sideMargin = _classic || Stage == ArenaRules.Widescreen ? 0f : Mathf.Max(0, ArenaFit.Position.X);
        _arena.Position = new Vector2(sideMargin, 0);
        _clip.Position = ArenaFit.Position - _arena.Position;
        _clip.Size = fitted + 2 * _arena.Position;
        _arena.Scale = new Vector2(scale, scale);
        _arena.SetBackgroundMargin(scale > 0 ? sideMargin / scale : 0);

        PlaceHud();
        QueueRedraw();
    }

    private void PlaceHud()
    {
        var sideWidth = ArenaFit.Position.X;
        var hudWidth = _hud.GetCombinedMinimumSize().X;
        const float sideHudClearance = 110; // Leave room for edge-wrap sprites before the HUD.
        _hud.ResetSize();
        _hud.Position = !_classic && sideWidth >= hudWidth + 18 + sideHudClearance * _arena.Scale.X
            ? new Vector2(ArenaFit.End.X + sideWidth - hudWidth - 9, ArenaFit.Position.Y + 9)
            : ArenaFit.Position + new Vector2(9, 9);
    }

    internal void Present()
    {
        var snapshot = Snapshot;
        _arena.Present(snapshot);
        if (_match is not null)
            _matchHud!.Present(_match.Snapshot, _match.Rules, ArenaFit, _classic);
        if (!_hud.Visible)
            return;
        var ship = snapshot.Ships[0];
        var phase = ship.Phase switch
        {
            ShipFlightPhase.WaitingToLaunch => "Waiting to launch (fire)",
            ShipFlightPhase.Launching => "Launching",
            _ => "Active flight"
        };
        _diagnostics.Text =
            $"DUEL  /  {(_classic ? "Classic" : "Modern")}\n" +
            $"Tick {snapshot.Tick}  |  {Engine.PhysicsTicksPerSecond} Hz\n" +
            $"{Engine.GetFramesPerSecond():F0} FPS  |  {_window.Size.X} x {_window.Size.Y}\n" +
            $"Arena {Stage.Width} x {Stage.Height}\n" +
            $"Ships {snapshot.Geometry.Width:0} x {snapshot.Geometry.Height:0} ({snapshot.Geometry.Scale:P0})\n" +
            $"{(_launchMode == LaunchMode.Automatic || _roster.HumanCount == 0 ? "Auto launch: all" : "Manual launch: human pilots")}\n\n" +
            $"P1  {ship.X:F1}, {ship.Y:F1}\n" +
            $"{ship.HeadingDegrees:F1} deg  |  {ship.SpeedUnitsPerSecond:F1} u/s\n" +
            phase + (_arena.Effects.Settings.Enhanced ? "" : $"  |  Energy {ship.Energy}") + "\n\n" +
            "F2 view   F3 HUD\nF4 size + restart   F5 restart\nF6 launch mode   F11 fullscreen" +
            (OS.IsDebugBuild() ? $"\nF7 P1 art: {_arena.HdPreview.Label}\nF8 AI details" : "") +
            (_showAi ? AiDiagnostics() : "");
    }

    private string AiDiagnostics() =>
        $"\n\n{_roster.HumanCount} human / {_roster.AiCount} AI  |  Seed {Match?.AiSeed ?? _aiSeed}\n" +
        string.Join("\n", Enumerable.Range(0, RoundRoster.ShipCount).Select(slot =>
        {
            var label = AiDecision(slot) switch
            {
                { IsRallying: true } rally => $"AI rally ({rally.TargetX:0}, {rally.TargetY:0})",
                { TargetSlot: int target } => $"AI tracking P{target + 1}",
                not null => "AI no target",
                _ => _roster.IsHuman(slot) ? "Human" : "Passive"
            };
            return $"P{slot + 1}  {label}";
        }));

    public override void _Draw() =>
        DrawRect(new Rect2(Vector2.Zero, Size), _classic || _arena?.Environment is not null ? Colors.Black : ArenaView.SpaceColour);
}
