#nullable enable
using System;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

public partial class AppFlow : Control
{
    private enum Page { Home, Setup, Selection, Settings, Help, Credits, Play, Pause, Results, Confirm, Display }
    private static readonly Color[] PilotColours =
        [new("#ff7777"), new("#67e6ab"), new("#ffd66b"), new("#75baff"), new("#c59bff"), new("#ffac73")];
    private readonly MenuInputGate _gate = new();
    private readonly ShipArt[] _picks = Enumerable.Range(0, 6).Select(i => ShipArt.Heavy + i).ToArray();
    private readonly bool[] _ready = new bool[4];
    private readonly HdShipPreview _fleet = new();
    private readonly Label?[] _pilotLabels = new Label?[6];
    private readonly Button?[] _pilotButtons = new Button?[6];
    private readonly string _settingsPath = "user://settings.cfg";
    private Page _page, _settingsReturn, _confirmReturn;
    private string[] _args = [];
    private UserSettings _saved = new();
    private string? _sessionFleet, _sessionAudio, _loadedFleet;
    private LeagueSetup _setup = null!;
    private LocalInput? _pilots;
    private Main? _game;
    private Control? _screen;
    private VBoxContainer _body = null!;
    private Label _notice = null!;
    private MenuPreview? _largePreview;
    private Button? _firstButton;
    private Theme _theme = null!;
    private int _previewSlot;
    private bool _leaving, _direct;
    private long _presentedRound;
    private MenuFlowSmoke? _smoke;
    private UserSettings Effective => _saved.WithOverrides(_args, _sessionFleet, _sessionAudio);
    private static PackedScene Gameplay => GD.Load<PackedScene>("res://main.tscn");

    public override void _Ready()
    {
        _args = OS.GetCmdlineUserArgs();
        _direct = _args.Any(a => a == "--continuous" || a.EndsWith("-smoke", StringComparison.Ordinal) && a != "--menu-flow-smoke");
        if (_direct)
        {
            SetProcessInput(false);
            SetProcess(false);
            AddChild(Gameplay.Instantiate<Main>());
            return;
        }
        GetTree().AutoAcceptQuit = false;
        GetWindow().CloseRequested += CloseWindow;
        GetWindow().FocusExited += BlockInput;
        GetWindow().FocusEntered += _gate.OnFocusEntered;
        Input.JoyConnectionChanged += ConnectionChanged;
        var smoke = OS.IsDebugBuild() && _args.Contains("--menu-flow-smoke");
        if (!smoke) _saved = UserSettings.Load(_settingsPath);
        _theme = CreateTheme();
        if (!smoke) ApplyWindow(_saved);
        ResetSetup();
        if (_args.Contains("--direct-game"))
            StartLeague();
        else
            Home();
        if (smoke)
            _smoke = new(this);
    }

    public override void _ExitTree()
    {
        StopPreviews();
        if (_direct) return;
        GetWindow().CloseRequested -= CloseWindow;
        GetWindow().FocusEntered -= _gate.OnFocusEntered;
        GetWindow().FocusExited -= BlockInput;
        Input.JoyConnectionChanged -= ConnectionChanged;
    }

    private void ResetSetup()
    {
        _setup = new((int)LaunchOptions.Unsigned(_args, "--humans=", 1, 4),
            new ScoringRules((int)LaunchOptions.Unsigned(_args, "--kill-reward=", 2, 5, 1),
                (int)LaunchOptions.Unsigned(_args, "--death-penalty=", 1, 5),
                (int)LaunchOptions.Unsigned(_args, "--round-target=", 8, 99, 5),
                (int)LaunchOptions.Unsigned(_args, "--league-target=", 6, 99, 1)),
            LaunchOptions.Unsigned(_args, "--ai-seed=", 1, uint.MaxValue),
            _saved.AutomaticLaunch ? LaunchMode.Automatic : Main.DefaultLaunchMode,
            _saved.LegacyGeometry ? ShipGeometry.Legacy : ShipGeometry.Remastered);
        for (var i = 0; i < _picks.Length; i++) _picks[i] = ShipArt.Heavy + i;
        Array.Clear(_ready);
        _pilots = null;
    }

    private void RefreshFleet()
    {
        var path = Effective.Fleet;
        if (path == _loadedFleet) return;
        _loadedFleet = path;
        _fleet.ClearReferenceFleet();
        if (UserSettings.IsExternalDirectory(path))
            _fleet.LoadReferenceFleet(path!, false, standalone: true);
        else if (path is not null)
            GD.PushWarning("External fleet folder unavailable; using procedural hulls.");
    }

    private void ChangePage(Page page, string? heading = null, bool cockpit = false)
    {
        BlockInput();
        _page = page;
        _largePreview = null;
        _firstButton = null;
        if (_screen is not null)
        {
            RemoveChild(_screen);
            _screen.QueueFree();
            _screen = null;
        }
        if (page == Page.Play) return;

        var overlay = new Control { Name = $"Screen{page}", Theme = _theme };
        AddChild(overlay);
        _screen = overlay;
        Fill(overlay);
        overlay.Modulate = new Color(1, 1, 1, .6f);
        overlay.CreateTween().TweenProperty(overlay, "modulate:a", 1f, .14);
        var background = new ColorRect { Color = new("#0a1424"), MouseFilter = MouseFilterEnum.Ignore };
        overlay.AddChild(background);
        Fill(background);
        if (cockpit)
        {
            var texture = new TextureRect { Texture = GD.Load<Texture2D>("res://results-cockpit.svg"),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCovered,
                MouseFilter = MouseFilterEnum.Ignore };
            overlay.AddChild(texture);
            Fill(texture);
        }

        var scroll = new ScrollContainer { HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            FollowFocus = true };
        overlay.AddChild(scroll);
        Fill(scroll, 28);
        var center = new CenterContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill, SizeFlagsVertical = SizeFlags.ExpandFill };
        scroll.AddChild(center);
        var panel = new PanelContainer { CustomMinimumSize = new(450, 0) };
        center.AddChild(panel);
        _body = new VBoxContainer();
        _body.AddThemeConstantOverride("separation", 10);
        panel.AddChild(_body);
        var title = Text(heading ?? page.ToString(), _body, 30);
        title.AddThemeColorOverride("font_color", new("#b7edff"));
        _notice = new Label { AutowrapMode = TextServer.AutowrapMode.WordSmart, Visible = false };
    }

    private static void Fill(Control control, int inset = 0)
    {
        control.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        control.OffsetLeft = control.OffsetTop = inset;
        control.OffsetRight = control.OffsetBottom = -inset;
    }

    private static Label Text(string text, Container parent, int size = 17)
    {
        var label = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        label.AddThemeFontSizeOverride("font_size", size);
        parent.AddChild(label);
        return label;
    }

    private Button ActionButton(string caption, Action action, Container? parent = null)
    {
        var button = new Button { Text = caption, CustomMinimumSize = new(128, 40) };
        if (caption.Length > 0) button.Name = caption.Replace(" ", "");
        button.Pressed += action;
        (parent ?? _body).AddChild(button);
        _firstButton ??= button;
        return button;
    }

    private void Finish()
    {
        _body.AddChild(_notice);
        _firstButton?.GrabFocus();
    }

    private void Notice(string text)
    {
        _notice.Text = text;
        _notice.Show();
    }

    private static Theme CreateTheme()
    {
        var theme = new Theme { DefaultFontSize = 17 };
        static StyleBoxFlat Style(string fill, string edge, int padding)
        {
            var style = new StyleBoxFlat { BgColor = new(fill), BorderColor = new(edge),
                ContentMarginLeft = padding, ContentMarginRight = padding,
                ContentMarginTop = padding / 2f, ContentMarginBottom = padding / 2f };
            style.SetBorderWidthAll(1);
            style.SetCornerRadiusAll(6);
            return style;
        }
        theme.SetStylebox("panel", "PanelContainer", Style("#101d30", "#365874", 22));
        theme.SetStylebox("normal", "Button", Style("#172841", "#365874", 12));
        theme.SetStylebox("hover", "Button", Style("#203957", "#68aed0", 12));
        theme.SetStylebox("pressed", "Button", Style("#264b67", "#98dff5", 12));
        theme.SetStylebox("focus", "Button", Style("#00000000", "#9ae8ff", 12));
        return theme;
    }

    private void Home()
    {
        RefreshFleet();
        ChangePage(Page.Home, "Blaster Duel Remastered", cockpit: true);
        Text("LOCAL SPACE COMBAT   /   SIX PILOTS", _body);
        AddPreview(ShipArt.Heavy, 155);
        ActionButton("Play", () => { ResetSetup(); Setup(); });
        ActionButton("Settings", () => OpenSettings(Page.Home));
        ActionButton("How to Play", Help);
        ActionButton("Credits", Credits);
        ActionButton("Quit", Quit);
        Finish();
    }

    private void Setup()
    {
        ChangePage(Page.Setup, "League setup");
        var roster = Choice("Human pilots", ["Spectator (six AI)", "1 human + 5 AI", "2 humans + 4 AI",
            "3 humans + 3 AI", "4 humans + 2 AI"], _setup.Humans);
        var kill = ValueControl("Kill reward", _setup.Rules.KillReward, 1, 5, 1);
        var death = ValueControl("Death penalty", _setup.Rules.DeathPenalty, 0, 5, 1);
        var round = ValueControl("Round victory score", _setup.Rules.RoundTarget, 5, 99, 1);
        var league = ValueControl("League victory points", _setup.Rules.LeagueTarget, 1, 99, 1);
        var launch = Choice("Human launch", ["Manual (fire)", "Automatic"], _setup.Launch == LaunchMode.Automatic ? 1 : 0);
        var geometry = Choice("Collision geometry", ["Remastered (36 x 27)", "Legacy (60 x 45)"],
            _setup.Geometry == ShipGeometry.Legacy ? 1 : 0);
        ActionButton("Select ships", () =>
        {
            if (roster.Selected != _setup.Humans || _pilots is null) ConfigurePilots(roster.Selected);
            _setup = _setup with { Humans = roster.Selected, Rules = new((int)kill.Value, (int)death.Value,
                (int)round.Value, (int)league.Value), Launch = launch.Selected == 1 ? LaunchMode.Automatic : Main.DefaultLaunchMode,
                Geometry = geometry.Selected == 1 ? ShipGeometry.Legacy : ShipGeometry.Remastered };
            Selection();
        });
        ActionButton("Back", Home);
        Finish();
        roster.GrabFocus();
    }

    private void ConfigurePilots(int humans)
    {
        _pilots = new(humans);
        foreach (var device in Input.GetConnectedJoypads())
            _pilots.ConnectionChanged(device, true);
        Array.Clear(_ready);
    }

    private void Selection()
    {
        ChangePage(Page.Selection, "Choose your ships", cockpit: true);
        Text("Pilots: steer to choose, fire to toggle Ready.  AI artwork is set from its card.", _body, 15);
        Text("D-pad left/right chooses your ship; A on a human card readies your slot. Start begins the league. Keyboard: Tab moves focus.", _body, 15);
        _largePreview = AddPreview(_picks[_previewSlot], 175);
        var cards = new GridContainer { Columns = 2 };
        _body.AddChild(cards);
        for (var i = 0; i < _picks.Length; i++)
        {
            var slot = i;
            var card = new VBoxContainer { SizeFlagsHorizontal = SizeFlags.ExpandFill };
            cards.AddChild(card);
            _pilotLabels[slot] = Text("", card, 15);
            _pilotLabels[slot]!.AddThemeColorOverride("font_color", PilotColours[slot]);
            var button = ActionButton("", () =>
            {
                if (slot >= _setup.Humans) EditPick(slot, 1);
                else ShowPilot(slot);
            }, card);
            button.Name = $"Pilot{slot}";
            _pilotButtons[slot] = button;
            button.FocusEntered += () => ShowPilot(slot);
            UpdatePilot(slot);
        }
        ActionButton("Start league", TryStart);
        ActionButton("Back", Setup);
        Finish();
        ShowPilot(_previewSlot);
    }

    private MenuPreview AddPreview(ShipArt art, float height, Container? parent = null)
    {
        var preview = new MenuPreview { Fleet = _fleet, Art = art, Settings = Effective,
            CustomMinimumSize = new(0, height), MouseFilter = MouseFilterEnum.Ignore, ClipContents = true,
            TextureFilter = TextureFilterEnum.Linear };
        (parent ?? _body).AddChild(preview);
        return preview;
    }

    private void ShowPilot(int slot)
    {
        _previewSlot = slot;
        if (_largePreview is not { } preview) return;
        preview.Art = _picks[slot];
        preview.Tint = PilotColours[slot];
        preview.QueueRedraw();
    }

    private void UpdatePilot(int slot)
    {
        var human = slot < _setup.Humans;
        var device = _pilots?.DeviceFor(slot);
        _pilotLabels[slot]!.Text = $"P{slot + 1}  {(human ? device is int id ? $"Human / pad {id}" : "Human / keyboard" : "AI")}" +
            (human ? _ready[slot] ? "  |  READY" : "  |  Not ready" : "");
        var art = _picks[slot];
        _pilotButtons[slot]!.Text = HdShipPreview.NameOf(art) + (_fleet.AtlasFor(art) is null ? " (fallback)" : "");
    }

    private void EditPick(int slot, int direction)
    {
        _picks[slot] = ShipArt.Heavy + (((int)(_picks[slot] - ShipArt.Heavy) + direction + 6) % 6);
        if (slot < _setup.Humans) _ready[slot] = false;
        UpdatePilot(slot);
        ShowPilot(slot);
    }

    private void TryStart()
    {
        if (_ready.Take(_setup.Humans).All(ready => ready))
            StartLeague();
        else
            Confirm(Page.Selection, "Some pilots are not ready", "Start with the ships currently shown?", "Start anyway", StartLeague);
    }

    private void StartLeague()
    {
        if (_game is not null) return;
        if (_pilots is null) ConfigurePilots(_setup.Humans);
        StopPreviews();
        ChangePage(Page.Play);
        _game = Gameplay.Instantiate<Main>();
        _game.MenuSetup = _setup;
        _game.MenuSettings = Effective;
        _game.MenuInput = _pilots;
        _game.MenuArt = (ShipArt[])_picks.Clone();
        AddChild(_game);
        Fill(_game);
        _presentedRound = 0;
    }

    private void Pause()
    {
        _game!.SetMenuPaused(true);
        ChangePage(Page.Pause, "League paused", cockpit: true);
        ActionButton("Resume", Resume);
        ActionButton("Settings", () => OpenSettings(Page.Pause));
        var restart = ActionButton("Restart round", AskRestart);
        restart.Disabled = _game.Match?.Phase != RoundPhase.Active;
        ActionButton("Main menu", AskLeave);
        ActionButton("Quit", CloseWindow);
        Finish();
    }

    private void Resume()
    {
        ChangePage(Page.Play);
        _game?.SetMenuPaused(false);
    }

    private void AskRestart()
    {
        if (_game?.Match?.Phase != RoundPhase.Active) return;
        Confirm(Page.Pause, "Restart the round?", "Current round scores will reset. Completed league points are kept.",
            "Restart round", () => { Resume(); _game!.QueueRestart(); });
    }

    private void Results(MatchSnapshot match)
    {
        var outcome = match.Outcome!;
        _presentedRound = match.Round.RoundId;
        _game!.SetMenuPaused(true);
        ChangePage(Page.Results, outcome.LeagueEnded ? "League results" : $"Round {match.RoundNumber} results", cockpit: true);
        Text($"Round flyout winner: P{outcome.FlyoutWinner + 1}", _body, 21);
        if (outcome.LeagueEnded)
            Text(outcome.Champion is int champion ? $"League champion: P{champion + 1}" :
                "League ended without a champion", _body, 21);
        var table = new GridContainer { Columns = 5 };
        table.AddThemeConstantOverride("h_separation", 10);
        _body.AddChild(table);
        Text("", table);
        Text("PILOT / SHIP", table, 14);
        Text("SCORE", table, 14);
        Text("EARNED", table, 14);
        Text("TOTAL", table, 14);
        foreach (var pilot in outcome.Standings)
        {
            var preview = AddPreview(_picks[pilot.Slot], 37, table);
            preview.CustomMinimumSize = new(62, 37);
            preview.Animated = false;
            preview.Tint = PilotColours[pilot.Slot];
            var label = Text($"P{pilot.Slot + 1} / {(pilot.IsHuman ? "Human" : "AI")}\n{HdShipPreview.NameOf(_picks[pilot.Slot])}", table, 15);
            label.CustomMinimumSize = new(160, 0);
            label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
            label.AddThemeColorOverride("font_color", PilotColours[pilot.Slot]);
            Text($"{pilot.RoundScore}", table).HorizontalAlignment = HorizontalAlignment.Center;
            Text(pilot.Awarded ? "+1" : "-", table).HorizontalAlignment = HorizontalAlignment.Center;
            Text($"{pilot.LeaguePoints}", table).HorizontalAlignment = HorizontalAlignment.Center;
        }
        ActionButton(outcome.LeagueEnded ? "Start another league" : "Next round", ContinueLeague);
        ActionButton("Main menu", AskLeave);
        if (outcome.LeagueEnded) ActionButton("Quit", Quit);
        Finish();
    }

    private void ContinueLeague()
    {
        Resume();
        _game!.QueueContinue();
    }

    private void AskLeave()
    {
        if (_game?.Match?.Outcome?.LeagueEnded == true)
            Leave();
        else
            Confirm(_page, "Leave this league?", "Current league progress will be lost.", "Leave league", Leave);
    }

    private void Leave()
    {
        if (_game is not { } host || _leaving) return;
        _leaving = true;
        host.SetMenuPaused(true);
        host.Hide();
        ChangePage(Page.Confirm, "Returning to main menu");
        Finish();
        GetTree().CreateTimer(.15).Timeout += () =>
        {
            RemoveChild(host);
            host.QueueFree();
            _game = null;
            _leaving = false;
            ResetSetup();
            Home();
        };
    }

    private void Confirm(Page back, string title, string description, string action, Action invoke)
    {
        _confirmReturn = back;
        ChangePage(Page.Confirm, title, cockpit: true);
        Text(description, _body);
        ActionButton("Cancel", Back);
        ActionButton(action, invoke);
        Finish();
    }

    private void CloseWindow()
    {
        if (_leaving || _page == Page.Display || _page == Page.Confirm) return;
        if (_game is null || _game.Match?.Outcome?.LeagueEnded == true)
            Quit();
        else
        {
            if (_page == Page.Play) Pause();
            Confirm(_page, "Quit Blaster Duel Remastered?", "The current league will be abandoned.", "Quit", Quit);
        }
    }

    private void Quit()
    {
        StopPreviews();
        if (_game is { } host)
            host.RequestExit();
        else
            GetTree().Quit();
    }

    private void Help()
    {
        ChangePage(Page.Help, "How to play");
        Text("Your ship flies forward automatically. Steer left or right and fire to launch from the pad in manual mode. " +
            "Ships and shots wrap across the horizontal boundary; crashing at the arena's vertical bounds destroys your ship. " +
            "In league play, the first projectile hit damages a healthy ship; the second destroys it.", _body);
        Text("A projectile kill earns points; a death costs points down to zero. A qualifying kill begins the flyout. " +
            "Every pilot who ends the round at or above the target earns one league point.", _body);
        ShowControls();
        ActionButton("Back", Home);
        Finish();
    }

    private void Credits()
    {
        ChangePage(Page.Credits, "Credits");
        Text("Original game: Blaster Duel (2003), preserved from the original C++ reference.", _body);
        Text("Remaster: BlasterDuelRemastered contributors. Original procedural presentation includes the cockpit, starfield and combat effects.", _body);
        Text("External fleet artwork and original recordings are optional local references, not bundled assets. No redistribution rights are implied.", _body);
        ActionButton("Back", Home);
        Finish();
    }

    private void ShowControls(LocalInput? assignments = null)
    {
        for (var slot = 0; slot < LocalInput.Keys.Length; slot++)
        {
            var keys = LocalInput.Keys[slot];
            var pad = (assignments ?? _pilots)?.DeviceFor(slot);
            Text($"P{slot + 1}   {keys.Left} / {keys.Right} steer   {keys.Fire} fire" + (pad is int id ? $"   |   Pad {id}" : ""), _body, 15);
        }
        Text("Gamepad: left stick or D-pad to steer, south button to fire. Escape / Start pauses. N or Enter advances results.", _body, 15);
    }

    private void Back()
    {
        switch (_page)
        {
            case Page.Home: Quit(); break;
            case Page.Selection: Setup(); break;
            case Page.Pause: Resume(); break;
            case Page.Settings: CloseSettings(); break;
            case Page.Display: RollbackDisplay(); break;
            case Page.Confirm when !_leaving:
                switch (_confirmReturn)
                {
                    case Page.Selection: Selection(); break;
                    case Page.Pause: Pause(); break;
                    case Page.Results: Results(_game!.Match!); break;
                    case Page.Settings: Settings(); break;
                    default: Home(); break;
                }
                break;
            case Page.Results: AskLeave(); break;
            case Page.Setup or Page.Help or Page.Credits: Home(); break;
        }
    }

    public override void _Process(double delta)
    {
        UpdateDisplayTimer();
        if (_page == Page.Play && _game?.Match is { Outcome: not null } match && match.Round.RoundId != _presentedRound)
            Results(match);
        _smoke?.Step();
    }

    private void BlockInput() => _gate.BlockPhysicalState();

    private void ConnectionChanged(long device, bool connected)
    {
        if (_game is null) _pilots?.ConnectionChanged(device, connected);
        if (!connected)
        {
            _gate.Disconnect((int)device);
            if (_previewRumbleDevice == device) StopVibrationPreview();
        }
        if (_page == Page.Selection)
            for (var slot = 0; slot < _picks.Length; slot++) UpdatePilot(slot);
    }

    public override void _Input(InputEvent input)
    {
        if (_direct || _folderDialog is not null) return;
        if (!_gate.Accept(input, out var fresh) || _leaving)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        var key = input is InputEventKey k ? k.PhysicalKeycode : Key.None;
        var button = input as InputEventJoypadButton;
        if (_page is Page.Play or Page.Results && _setup.Humans > 0 && button is not null &&
            _pilots?.SlotFor(button.Device) < 0 && button.ButtonIndex is JoyButton.A or JoyButton.Start)
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        var back = key == Key.Escape || button?.ButtonIndex == JoyButton.B;
        var pause = key == Key.Escape || button?.ButtonIndex == JoyButton.Start;
        if (_page == Page.Play)
        {
            if (fresh && (pause || key is Key.F5 or Key.F11))
            {
                Pause();
                if (key == Key.F5) AskRestart();
                if (key == Key.F11)
                {
                    OpenSettings(Page.Pause);
                    _draft = _draft with { Fullscreen = GetWindow().Mode != Window.ModeEnum.Fullscreen };
                    ApplySettings();
                }
                GetViewport().SetInputAsHandled();
            }
            else
                _game?._Input(input);
            return;
        }
        if (back || (_page == Page.Pause && pause))
        {
            if (fresh) Back();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_page == Page.Selection && SelectionInput(key, button, input, fresh))
        {
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_page == Page.Results && key == Key.N)
        {
            if (fresh) ContinueLeague();
            GetViewport().SetInputAsHandled();
            return;
        }
        if (key is Key.Enter or Key.KpEnter or Key.Space || button?.ButtonIndex == JoyButton.A)
        {
            if (fresh && GetViewport().GuiGetFocusOwner() is Button { Disabled: false } focused && focused is not OptionButton)
            {
                GetViewport().SetInputAsHandled();
                focused.EmitSignal(BaseButton.SignalName.Pressed);
            }
            else if (!fresh && (input is InputEventKey { Pressed: true } || button is { Pressed: true }))
                GetViewport().SetInputAsHandled();
        }
    }

    private bool SelectionInput(Key key, InputEventJoypadButton? pad, InputEvent input, bool fresh)
    {
        if (pad?.ButtonIndex == JoyButton.Start)
        {
            if (fresh) TryStart();
            return true;
        }
        var deviceSlot = pad is not null ? _pilots!.SlotFor(pad.Device) :
            input is InputEventJoypadMotion axis ? _pilots!.SlotFor(axis.Device) : -1;
        if (deviceSlot >= 0)
        {
            var direction = pad?.ButtonIndex switch { JoyButton.DpadLeft => -1, JoyButton.DpadRight => 1, _ => 0 };
            if (input is InputEventJoypadMotion { Axis: JoyAxis.LeftX } motion)
                direction = Mathf.Abs(motion.AxisValue) <= .35f ? 0 : Math.Sign(motion.AxisValue);
            if (direction != 0)
            {
                if (fresh) EditPick(deviceSlot, direction);
                return true;
            }
            var focus = Array.IndexOf(_pilotButtons, GetViewport().GuiGetFocusOwner() as Button);
            if (pad?.ButtonIndex == JoyButton.A && focus >= 0 && focus < _setup.Humans)
            {
                if (fresh) ToggleReady(deviceSlot);
                return true;
            }
        }
        for (var slot = 0; slot < _setup.Humans; slot++)
        {
            var bindings = LocalInput.Keys[slot];
            if (key != bindings.Left && key != bindings.Right && key != bindings.Fire) continue;
            if (fresh)
            {
                if (key == bindings.Fire) ToggleReady(slot);
                else EditPick(slot, key == bindings.Left ? -1 : 1);
            }
            return true;
        }
        return false;
    }

    private void ToggleReady(int slot)
    {
        _ready[slot] = !_ready[slot];
        UpdatePilot(slot);
        ShowPilot(slot);
    }
}
