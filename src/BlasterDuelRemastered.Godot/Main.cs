#nullable enable

using System.Globalization;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

public partial class Main : Control
{
    private readonly LocalInput _input = new();
    internal const LaunchMode DefaultLaunchMode = LaunchMode.ManualForHumanSlots;
    private RoundSimulation _round = new(1, DefaultLaunchMode);
    private LaunchMode _launchMode = DefaultLaunchMode;
    private ShipGeometry _geometry = ShipGeometry.Remastered;
    private FlightSmoke? _smoke;
    private CombatSmoke? _combatSmoke;
    private Window _window = null!;
    private Control _clip = null!;
    private ArenaView _arena = null!;
    private PanelContainer _hud = null!;
    private Label _diagnostics = null!;
    private bool _acceptInput = true;
    private bool _restartQueued;
    private bool _classic;
    internal Rect2 ArenaFit { get; private set; }

    internal RoundSnapshot Snapshot => _round.Snapshot;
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
        _arena.Effects.Settings = new()
        {
            Enhanced = !userArgs.Contains("--no-enhanced-effects"),
            Shake = !userArgs.Contains("--no-screen-shake")
        };
        if (_arena.Effects.Settings.Enhanced)
            _arena.TextureFilter = CanvasItem.TextureFilterEnum.Linear;
        const string atlasArg = "--hd-atlas=";
        const string designsArg = "--hd-designs=";
        const string heavyArg = "--heavy-fighter-atlas=";
        const string fleetArg = "--reference-fleet=";
        const string scaleArg = "--hd-scale=";
        if (OS.IsDebugBuild())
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
        _diagnostics = GetNode<Label>("Diagnostics/Text");
        _window = GetWindow();
        _acceptInput = _window.HasFocus();
        _window.FocusEntered += OnFocusEntered;
        _window.FocusExited += OnFocusExited;
        foreach (var device in Input.GetConnectedJoypads())
            _input.ConnectionChanged(device, true);
        Input.JoyConnectionChanged += _input.ConnectionChanged;
        Resized += Relayout;
        _hud.MinimumSizeChanged += PlaceHud;
        Relayout();
        Present();

        if (userArgs.Contains("--flight-smoke"))
            _smoke = new FlightSmoke(this);
        else if (userArgs.Contains("--combat-smoke"))
            _combatSmoke = new CombatSmoke(this, userArgs.Contains("--expect-hd"), userArgs.Contains("--expect-hd-set"),
                userArgs.Contains("--expect-hd-exhaust"));
        if (OS.IsDebugBuild() && userArgs.Contains("--combat-fx-smoke"))
        {
            try
            {
                CombatEffectsSmoke.Verify();
            }
            catch (System.InvalidOperationException error)
            {
                GD.PushError(error.Message);
                SetPhysicsProcess(false);
                GetTree().Quit(1);
                return;
            }
            if (_combatSmoke is null)
                GetTree().Quit();
        }
        GD.Print($"Flight prototype ready: {Engine.PhysicsTicksPerSecond} physics ticks/s.");
    }

    public override void _ExitTree()
    {
        if (_window is null)
            return;
        _window.FocusEntered -= OnFocusEntered;
        _window.FocusExited -= OnFocusExited;
        Input.JoyConnectionChanged -= _input.ConnectionChanged;
    }

    public override void _Input(InputEvent input)
    {
        if (!_acceptInput)
            return;
        _input.ReadEvent(input);
        if (input is not InputEventKey { Pressed: true, Echo: false } key)
            return;

        switch (key.PhysicalKeycode)
        {
            case Key.F2: SetClassic(!_classic); break;
            case Key.F3: _hud.Visible = !_hud.Visible; break;
            case Key.F4: QueueGeometryToggle(); break;
            case Key.F5: _restartQueued = true; break;
            case Key.F6:
                _launchMode = _launchMode == LaunchMode.Automatic ? DefaultLaunchMode : LaunchMode.Automatic;
                _restartQueued = true;
                break;
            case Key.F7 when OS.IsDebugBuild():
                _arena.HdPreview.Cycle();
                break;
            case Key.F11:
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

        if (_restartQueued)
        {
            _round = new RoundSimulation(checked(Snapshot.RoundId + 1), _launchMode, commands, _geometry);
            _arena.ResetCombatEffects();
            _restartQueued = false;
        }
        var previous = Snapshot;
        _arena.ConsumeCombatEvents(previous, _round.Step(commands), delta);
        _smoke?.AfterPhysics();
        _combatSmoke?.AfterPhysics();
    }

    public override void _Process(double delta)
    {
        if (_arena is not null)
            Present();
    }

    internal void QueueRestart() => _restartQueued = true;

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

    private void OnFocusExited()
    {
        _acceptInput = false;
        _input.ClearHeld();
    }

    private void Relayout() => Layout(Size);

    internal void Layout(Vector2 available)
    {
        var logical = ArenaView.LogicalSize;
        var scale = Mathf.Min(available.X / logical.X, available.Y / logical.Y);
        var fitted = logical * scale;
        ArenaFit = new((available - fitted) / 2, fitted);
        var sideMargin = _classic ? 0f : Mathf.Max(0, ArenaFit.Position.X);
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
            $"Arena {ArenaRules.Legacy.Width} x {ArenaRules.Legacy.Height}\n" +
            $"Ships {snapshot.Geometry.Width:0} x {snapshot.Geometry.Height:0} ({snapshot.Geometry.Scale:P0})\n" +
            $"{(_launchMode == LaunchMode.Automatic ? "Auto launch: all" : "Manual: P1-P4  |  Auto: P5-P6")}\n\n" +
            $"P1  {ship.X:F1}, {ship.Y:F1}\n" +
            $"{ship.HeadingDegrees:F1} deg  |  {ship.SpeedUnitsPerSecond:F1} u/s\n" +
            phase + (_arena.Effects.Settings.Enhanced ? "" : $"  |  Energy {ship.Energy}") + "\n\n" +
            "F2 view   F3 HUD\nF4 size + restart   F5 restart\nF6 launch mode   F11 fullscreen" +
            (OS.IsDebugBuild() ? $"\nF7 P1 art: {_arena.HdPreview.Label}" : "");
    }

    public override void _Draw() =>
        DrawRect(new Rect2(Vector2.Zero, Size), _classic ? Colors.Black : ArenaView.SpaceColour);
}
