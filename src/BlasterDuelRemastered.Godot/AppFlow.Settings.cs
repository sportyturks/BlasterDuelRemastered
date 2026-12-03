#nullable enable
using System;
using System.Linq;
using Godot;

public partial class AppFlow
{
    private UserSettings _draft = new();
    private UserSettings? _pendingDisplay;
    private (Window.ModeEnum Mode, Vector2I Size, Vector2I Position) _previousWindow;
    private Label? _countdownLabel;
    private ulong _displayDeadline;
    private CombatAudio? _previewAudio;
    private int? _previewRumbleDevice;
    private FileDialog? _folderDialog;

    private void OpenSettings(Page from)
    {
        _settingsReturn = from;
        _draft = _saved;
        Settings();
    }

    private HBoxContainer SettingRow(string caption)
    {
        var row = new HBoxContainer();
        _body.AddChild(row);
        var label = Text(caption, row);
        label.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        label.CustomMinimumSize = new(190, 0);
        return row;
    }

    private OptionButton Choice(string caption, string[] choices, int index)
    {
        var row = SettingRow(caption);
        var field = new OptionButton { CustomMinimumSize = new(185, 35) };
        foreach (var choice in choices)
            field.AddItem(choice);
        field.Select(index);
        row.AddChild(field);
        return field;
    }

    private HSlider ValueControl(string caption, double value, double min, double max, double step)
    {
        var row = SettingRow(caption);
        var slider = new HSlider { MinValue = min, MaxValue = max, Step = step, Value = value,
            CustomMinimumSize = new(125, 35), FocusMode = FocusModeEnum.All };
        row.AddChild(slider);
        var label = Text($"{value:0.##}", row, 15);
        label.CustomMinimumSize = new(48, 0);
        slider.ValueChanged += n => label.Text = $"{n:0.##}";
        return slider;
    }

    private void Settings()
    {
        RefreshFleet();
        ChangePage(Page.Settings, "Settings");
        var preview = AddPreview(ShipArt.Heavy, 150);
        preview.ShowEffects = true;
        void Set(UserSettings settings)
        {
            _draft = settings;
            preview.Settings = settings.WithOverrides(_args, _sessionFleet, _sessionAudio);
        }
        void Toggle(string name, bool enabled, Action<bool> update)
        {
            var control = Choice(name, ["Off", "On"], enabled ? 1 : 0);
            control.ItemSelected += value => update(value == 1);
        }
        void Slider(string name, float value, float min, float max, float step, Action<float> update) =>
            ValueControl(name, value, min, max, step).ValueChanged += n => update((float)n);

        Text("DISPLAY", _body, 20);
        var fullscreen = Choice("Window mode", ["Windowed", "Fullscreen"], _draft.Fullscreen ? 1 : 0);
        fullscreen.ItemSelected += index => Set(_draft with { Fullscreen = index == 1 });
        var screenSize = DisplayServer.ScreenGetUsableRect(GetWindow().CurrentScreen).Size;
        var sizes = new Vector2I[] { new(800, 600), new(1024, 768), new(1280, 720), new(1280, 800),
            new(1600, 900), new(1920, 1080), new(2560, 1440), new(3440, 1440), new(3840, 2160) }
            .Where(s => s.X <= screenSize.X && s.Y <= screenSize.Y).Append(_draft.WindowSize).Distinct().ToArray();
        var resolution = Choice("Window resolution", sizes.Select(s => $"{s.X} x {s.Y}").ToArray(), Array.IndexOf(sizes, _draft.WindowSize));
        resolution.ItemSelected += index => Set(_draft with { WindowSize = sizes[index] });
        var layout = Choice("Arena presentation", ["Modern", "Classic"], _draft.Classic ? 1 : 0);
        layout.ItemSelected += index => Set(_draft with { Classic = index == 1 });
        Text("New leagues use 1366 x 768 in Modern or 1024 x 768 in Classic. The current league keeps its size.", _body, 14);
        Slider("HD visual scale (art only)", _draft.ArtScale, .5f, 2, .01f, v => Set(_draft with { ArtScale = v }));
        var geometry = Choice("Gameplay collision geometry", ["Remastered", "Legacy"], _draft.LegacyGeometry ? 1 : 0);
        geometry.ItemSelected += index => Set(_draft with { LegacyGeometry = index == 1 });
        if (_settingsReturn == Page.Pause)
            Text("Geometry changes apply at the next round boundary or on a confirmed restart.", _body, 14);
        Text("COMBAT EFFECTS", _body, 20);
        void Effects(CombatVisualSettings effects) => Set(_draft with { Effects = effects });
        Toggle("Enhanced effects", _draft.Effects.Enhanced, v => Effects(_draft.Effects with { Enhanced = v }));
        Slider("Laser length", _draft.Effects.LaserLength, .5f, 3f, .01f, v => Effects(_draft.Effects with { LaserLength = v }));
        Slider("Laser width", _draft.Effects.LaserWidth, .15f, 1.5f, .01f, v => Effects(_draft.Effects with { LaserWidth = v }));
        Slider("Laser glow", _draft.Effects.LaserGlow, 0, 1, .01f, v => Effects(_draft.Effects with { LaserGlow = v }));
        Slider("Smoke density", _draft.Effects.SmokeDensity, 0, 1, .01f, v => Effects(_draft.Effects with { SmokeDensity = v }));
        Slider("Visual recoil", _draft.Effects.RecoilDistance, 0, 12, .1f, v => Effects(_draft.Effects with { RecoilDistance = v }));
        Toggle("Screen shake", _draft.Effects.Shake, v => Effects(_draft.Effects with { Shake = v }));
        Slider("Explosion shake intensity", _draft.Effects.ShakeDistance, 0, 12, .1f, v => Effects(_draft.Effects with { ShakeDistance = v }));
        Text("AUDIO AND CONTROLLERS", _body, 20);
        Toggle("Sound effects", _draft.Sound, v => Set(_draft with { Sound = v }));
        Slider("SFX volume (%)", _draft.Volume * 100, 0, 100, 1, v => Set(_draft with { Volume = v / 100 }));
        ActionButton("Preview sound", PreviewSound);
        Toggle("Controller vibration", _draft.Vibration, v => Set(_draft with { Vibration = v }));
        Slider("Vibration strength (%)", _draft.Rumble * 100, 0, 100, 1, v => Set(_draft with { Rumble = v / 100 }));
        var pads = _pilots ?? new LocalInput();
        if (_pilots is null)
            foreach (var pad in Input.GetConnectedJoypads()) pads.ConnectionChanged(pad, true);
        var padOptions = Enumerable.Range(0, LocalInput.Keys.Length).Where(slot => pads.DeviceFor(slot) is not null).ToArray();
        var assignedPad = Choice("Vibration test controller", padOptions.Length == 0 ? ["No assigned controller"] :
            padOptions.Select(slot => $"P{slot + 1}").ToArray(), 0);
        ActionButton("Test controller vibration", () => PreviewRumble(padOptions.Length == 0 ? null : pads.DeviceFor(padOptions[assignedPad.Selected])));
        ShowControls(pads);
        Text("OPTIONAL LOCAL ASSETS", _body, 20);
        Text("Choose only folders you are authorised to use. No assets are copied. The folder picker is optional.", _body, 14);
        var remember = Choice("Folder preference", ["This session only", "Remember folder"], 0);
        ActionButton("Choose fleet folder", () => PickFolder(true, remember.Selected == 1));
        ActionButton("Choose audio folder", () => PickFolder(false, remember.Selected == 1));
        ActionButton("Clear local asset choices", () =>
        {
            _sessionFleet = _sessionAudio = null;
            _draft = _draft with { Fleet = null, Audio = null };
            RefreshDraftPreview();
            Notice("Local folder choices cleared. Apply to remove remembered folders.");
        });
        if (_args.Any(arg => arg.StartsWith("--no-", StringComparison.Ordinal) ||
            arg.StartsWith("--hd-scale=", StringComparison.Ordinal) || arg.StartsWith("--reference-fleet=", StringComparison.Ordinal) ||
            arg.StartsWith("--legacy-audio=", StringComparison.Ordinal) || arg.StartsWith("--rumble-strength=", StringComparison.Ordinal) ||
            arg.StartsWith("--sfx-volume=", StringComparison.Ordinal)))
            Text("Command-line settings override the saved preferences for this run.", _body, 14);
        ActionButton("Apply settings", ApplySettings);
        ActionButton("Restore Defaults", () => { _draft = new(); _sessionFleet = _sessionAudio = null; Settings(); Notice("Defaults loaded. Apply to save."); });
        ActionButton("Back", CloseSettings);
        Finish();
        fullscreen.GrabFocus();
        _largePreview = preview;
        RefreshDraftPreview();
    }

    private void RefreshDraftPreview()
    {
        var settings = _draft.WithOverrides(_args, _sessionFleet, _sessionAudio);
        if (_loadedFleet != settings.Fleet)
        {
            _loadedFleet = settings.Fleet;
            _fleet.ClearReferenceFleet();
            if (UserSettings.IsExternalDirectory(settings.Fleet))
                _fleet.LoadReferenceFleet(settings.Fleet!, false, standalone: true);
        }
        if (_largePreview is { } preview) preview.Settings = settings;
    }

    private void PickFolder(bool fleet, bool remember)
    {
        StopPreviews();
        var dialog = new FileDialog { FileMode = FileDialog.FileModeEnum.OpenDir, Access = FileDialog.AccessEnum.Filesystem,
            Title = fleet ? "Select external fleet directory" : "Select authorised WAV directory" };
        _folderDialog = dialog;
        _screen!.AddChild(dialog);
        void Close()
        {
            _folderDialog = null;
            dialog.QueueFree();
            BlockInput();
        }
        dialog.Canceled += Close;
        dialog.DirSelected += path =>
        {
            Close();
            if (!UserSettings.IsExternalDirectory(path))
            {
                Notice("Select an existing absolute folder outside the game repository.");
                return;
            }
            var save = remember && UserSettings.CanRemember(path);
            if (fleet)
            {
                _sessionFleet = save ? null : path;
                _draft = _draft with { Fleet = save ? path : _draft.Fleet };
                RefreshDraftPreview();
            }
            else
            {
                _sessionAudio = save ? null : path;
                _draft = _draft with { Audio = save ? path : _draft.Audio };
            }
            Notice(save ? "Folder selected. Apply to remember it." : "Folder selected for this session only.");
        };
        dialog.PopupCentered(new Vector2I(720, 500));
    }

    private void PreviewSound()
    {
        StopAudioPreview();
        var settings = _draft.WithOverrides(_args, _sessionFleet, _sessionAudio);
        if (!settings.Sound || !UserSettings.IsExternalDirectory(settings.Audio))
        {
            Notice("Enable sound and select a folder with authorised recordings to preview.");
            return;
        }
        _previewAudio = new(this, settings.Audio, settings.Volume);
        if (!_previewAudio.Preview()) Notice("No supported recordings are available.");
    }

    private void PreviewRumble(int? device)
    {
        StopVibrationPreview();
        var settings = _draft.WithOverrides(_args, _sessionFleet, _sessionAudio);
        if (device is not int id || !Input.GetConnectedJoypads().Contains(id) || !settings.Vibration || settings.Rumble <= 0)
        {
            Notice("Connect an assigned controller and enable vibration at a nonzero strength.");
            return;
        }
        _previewRumbleDevice = id;
        Input.StartJoyVibration(id, settings.Rumble * .5f, settings.Rumble, .3f);
    }

    private void StopVibrationPreview()
    {
        if (_previewRumbleDevice is int id) Input.StopJoyVibration(id);
        _previewRumbleDevice = null;
    }

    private void StopAudioPreview()
    {
        if (_previewAudio is not { } audio) return;
        _previewAudio = null;
        audio.Dispose();
    }

    private void StopPreviews()
    {
        StopAudioPreview();
        StopVibrationPreview();
    }

    private void ApplySettings()
    {
        StopPreviews();
        if ((_draft.Fullscreen, _draft.WindowSize) == (_saved.Fullscreen, _saved.WindowSize))
        {
            SaveSettings(_draft);
            return;
        }
        var window = GetWindow();
        _previousWindow = (window.Mode, window.Size, window.Position);
        _pendingDisplay = _draft;
        ApplyWindow(_draft);
        _displayDeadline = Time.GetTicksMsec() + 15_000;
        ChangePage(Page.Display, "Keep these display settings?", cockpit: true);
        _countdownLabel = Text("Reverting in 15 seconds.", _body);
        ActionButton("Revert", RollbackDisplay);
        ActionButton("Keep changes", KeepDisplay);
        Finish();
    }

    private void KeepDisplay()
    {
        if (_pendingDisplay is not { } pending) return;
        _pendingDisplay = null;
        Settings();
        SaveSettings(pending);
    }

    private void RollbackDisplay()
    {
        if (_pendingDisplay is null) return;
        _pendingDisplay = null;
        var window = GetWindow();
        window.Mode = _previousWindow.Mode;
        if (_previousWindow.Mode == Window.ModeEnum.Windowed)
        {
            window.Size = _previousWindow.Size;
            window.Position = _previousWindow.Position;
        }
        _draft = _draft with { Fullscreen = _saved.Fullscreen, WindowSize = _saved.WindowSize };
        Settings();
        Notice("Previous display settings restored.");
    }

    private void UpdateDisplayTimer()
    {
        if (_pendingDisplay is null) return;
        var now = Time.GetTicksMsec();
        if (now >= _displayDeadline)
            RollbackDisplay();
        else
            _countdownLabel!.Text = $"Reverting in {(_displayDeadline - now + 999) / 1000} seconds.";
    }

    private void ApplyWindow(UserSettings settings)
    {
        var window = GetWindow();
        if (settings.Fullscreen)
        {
            window.Mode = Window.ModeEnum.Fullscreen;
            return;
        }
        window.Mode = Window.ModeEnum.Windowed;
        var bounds = DisplayServer.ScreenGetUsableRect(window.CurrentScreen);
        if (bounds.Size.X > 0 && bounds.Size.Y > 0)
        {
            window.Size = new(Math.Min(bounds.Size.X, settings.WindowSize.X), Math.Min(bounds.Size.Y, settings.WindowSize.Y));
            window.Position = bounds.Position + (bounds.Size - window.Size) / 2;
        }
    }

    private void SaveSettings(UserSettings settings)
    {
        var geometryChanged = _saved.LegacyGeometry != settings.LegacyGeometry;
        _saved = settings;
        var error = _smoke is null ? settings.Save(_settingsPath) : Error.Ok;
        _game?.ApplyMenuSettings(Effective, geometryChanged);
        Notice(error == Error.Ok ? "Settings applied." : $"Settings applied for this session; could not save ({error}).");
    }

    private void CloseSettings()
    {
        StopPreviews();
        if (_settingsReturn == Page.Pause)
        {
            _game?.ApplyMenuSettings(Effective, false);
            Pause();
        }
        else
            Home();
    }
}
