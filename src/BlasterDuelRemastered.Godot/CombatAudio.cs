#nullable enable

using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.IO;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class CombatAudio : IDisposable
{
    internal const int ExplosionVoiceLimit = 4;
    internal static readonly (string Launch, string Laser)[] Profiles =
    [
        ("x-wing.wav", "xlaser.wav"), ("x-wing.wav", "xlaser.wav"),
        ("tlaunch2.wav", "lazer2.wav"), ("tlaunch2.wav", "lazer2.wav"),
        ("tlaunch.wav", "lazer3.wav"), ("x-wing.wav", "lazer1.wav")
    ];
    private static readonly string[] Recordings =
    [
        "x-wing.wav", "tlaunch.wav", "tlaunch2.wav", "lazer1.wav", "lazer2.wav",
        "lazer3.wav", "tlaser.wav", "xlaser.wav", "explosion2.wav"
    ];
    private readonly Dictionary<string, AudioStreamWav> _streams = new(StringComparer.Ordinal);
    private readonly Voice?[] _lasers = new Voice?[Profiles.Length];
    private readonly Voice?[] _launches = new Voice?[Profiles.Length];
    private readonly Voice?[] _explosions = new Voice?[ExplosionVoiceLimit];
    private int _nextExplosion;
    private readonly float _stageWidth;
    internal bool HasVoices => _streams.Count > 0;

    internal CombatAudio(Node parent, string? directory, float volume, float? stageWidth = null)
    {
        _stageWidth = stageWidth ?? ArenaRules.Legacy.Width;
        if (directory is null || volume <= 0)
            return;
        if (!Path.IsPathFullyQualified(directory) || !Directory.Exists(directory) || !IsExternal(directory))
        {
            GD.PushWarning("--legacy-audio requires an existing absolute directory outside the project and repository.");
            return;
        }

        foreach (var name in Recordings)
        {
            if (LoadPcm(Path.Combine(directory, name)) is { } stream)
                _streams.Add(name, stream);
            else
                GD.PushWarning($"Combat audio unavailable: {name} (missing, unreadable, or unsupported PCM WAV).");
        }
        for (var slot = 0; slot < Profiles.Length; slot++)
        {
            _launches[slot] = BuildVoice(parent, $"Launch{slot}", Profiles[slot].Launch, volume);
            _lasers[slot] = BuildVoice(parent, $"Laser{slot}", Profiles[slot].Laser, volume);
        }
        for (var i = 0; i < _explosions.Length; i++)
            _explosions[i] = BuildVoice(parent, $"Explosion{i}", "explosion2.wav", volume);
    }

    internal static bool IsExternal(string directory)
    {
        var project = System.IO.Path.GetFullPath(ProjectSettings.GlobalizePath("res://"));
        var candidate = Path.GetFullPath(directory);
        if (Contains(project, candidate))
            return false;
        for (var parent = new DirectoryInfo(project); parent is not null; parent = parent.Parent)
            if (File.Exists(Path.Combine(parent.FullName, "AGENTS.md")) &&
                (Directory.Exists(Path.Combine(parent.FullName, ".git")) || File.Exists(Path.Combine(parent.FullName, ".git"))))
                return !Contains(parent.FullName, candidate);
        return true;
    }

    private static bool Contains(string root, string path)
    {
        var relative = Path.GetRelativePath(root, path);
        return !Path.IsPathRooted(relative) && relative != ".." &&
            !relative.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal);
    }

    private static AudioStreamWav? LoadPcm(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            if (file.Length is < 44 or > 4 * 1024 * 1024)
                return null;
            var bytes = new byte[(int)file.Length];
            file.ReadExactly(bytes);
            if (!IsPcm(bytes, out var needsFinalPad))
                return null;
            if (needsFinalPad)
            {
                Array.Resize(ref bytes, bytes.Length + 1);
              
                
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4, 4), (uint)(bytes.Length - 8));
            }
            using var options = new Godot.Collections.Dictionary
            {
                ["force/8_bit"] = false, ["force/mono"] = false, ["force/max_rate"] = false,
                ["edit/trim"] = false, ["edit/normalize"] = false, ["edit/loop_mode"] = 1,
                ["compress/mode"] = 0
            };
            if (AudioStreamWav.LoadFromBuffer(bytes, options) is not { } stream)
                return null;
            stream.LoopMode = AudioStreamWav.LoopModeEnum.Disabled;
            return stream;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static bool IsPcm(ReadOnlySpan<byte> wav, out bool needsFinalPad)
    {
        needsFinalPad = false;
        if (wav.Length < 12 || !wav[..4].SequenceEqual("RIFF"u8) || !wav[8..12].SequenceEqual("WAVE"u8))
            return false;
        var stride = 0;
        var dataSize = 0;
        for (var offset = 12; offset <= wav.Length - 8;)
        {
            var id = wav.Slice(offset, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(wav[(offset + 4)..]);
            offset += 8;
            if (size > wav.Length - offset)
                return false;
            if (id.SequenceEqual("fmt "u8))
            {
                if (size < 16 || BinaryPrimitives.ReadUInt16LittleEndian(wav[offset..]) != 1)
                    return false;
                var channels = BinaryPrimitives.ReadUInt16LittleEndian(wav[(offset + 2)..]);
                var rate = BinaryPrimitives.ReadUInt32LittleEndian(wav[(offset + 4)..]);
                var bits = BinaryPrimitives.ReadUInt16LittleEndian(wav[(offset + 14)..]);
                if (channels is < 1 or > 2 || rate is < 1000 or > 192000 || bits is not (8 or 16))
                    return false;
                stride = channels * (bits / 8);
            }
            else if (id.SequenceEqual("data"u8))
            {
                dataSize = (int)size;
                // Some legacy WAVs omit the alignment byte after an odd final PCM chunk.
                needsFinalPad = (size & 1) != 0 && size == wav.Length - offset &&
                    BinaryPrimitives.ReadUInt32LittleEndian(wav[4..]) == wav.Length - 8;
            }
            offset += (int)size + ((int)size & 1);
        }
        return stride > 0 && dataSize >= stride && dataSize % stride == 0;
    }

    private Voice? BuildVoice(Node parent, string label, string recording, float volume) =>
        _streams.TryGetValue(recording, out var stream) ? new Voice(parent, label, stream, volume, _stageWidth) : null;

    internal void Laser(int slot, float x) => _lasers[slot]?.Play(x);
    internal void Launch(int slot, float x) => _launches[slot]?.Play(x);

    internal bool Preview()
    {
        var voice = System.Linq.Enumerable.FirstOrDefault(_lasers, voice => voice is not null) ??
            System.Linq.Enumerable.FirstOrDefault(_launches, voice => voice is not null) ?? _explosions[0];
        voice?.Play(_stageWidth / 2);
        return voice is not null;
    }

    internal void Explosion(float x)
    {
        if (_explosions[0] is null)
            return;
        for (var i = 0; i < _explosions.Length; i++)
        {
            var index = (_nextExplosion + i) % _explosions.Length;
            if (_explosions[index]!.Player.Playing)
                continue;
            _explosions[index]!.Play(x);
            _nextExplosion = (index + 1) % _explosions.Length;
            return;
        }
        _explosions[_nextExplosion]!.Play(x);
        _nextExplosion = (_nextExplosion + 1) % _explosions.Length;
    }

    internal void Stop()
    {
        foreach (var voice in _lasers) voice?.Player.Stop();
        foreach (var voice in _launches) voice?.Player.Stop();
        foreach (var voice in _explosions) voice?.Player.Stop();
        _nextExplosion = 0;
    }

    public void Dispose()
    {
        Stop();
        foreach (var voice in _lasers) voice?.Dispose();
        foreach (var voice in _launches) voice?.Dispose();
        foreach (var voice in _explosions) voice?.Dispose();
        foreach (var stream in _streams.Values) stream.Dispose();
        _streams.Clear();
    }

    internal Voice? LaserVoice(int slot) => _lasers[slot];
    internal Voice? LaunchVoice(int slot) => _launches[slot];
    internal Voice? ExplosionVoice(int index) => _explosions[index];
    internal AudioStreamWav? Recording(string name) => _streams.GetValueOrDefault(name);

    internal sealed class Voice : IDisposable
    {
        private static int _nextBus;
        private readonly float _stageWidth;
        private readonly StringName _bus;
        private readonly AudioEffectPanner _panner = new();
        internal AudioStreamPlayer Player { get; }
        internal int Starts { get; private set; }
        internal float Pan => _panner.Pan;

        internal Voice(Node parent, string label, AudioStreamWav stream, float volume, float stageWidth)
        {
            _stageWidth = stageWidth;
            _bus = new($"Combat_{parent.GetInstanceId()}_{++_nextBus}_{label}");
            var index = AudioServer.BusCount;
            AudioServer.AddBus();
            AudioServer.SetBusName(index, _bus);
            AudioServer.AddBusEffect(index, _panner);
            Player = new AudioStreamPlayer
            {
                Bus = _bus, Stream = stream, MaxPolyphony = 1,
                // Six launch + six laser + four blast voices retain headroom even at maximum volume.
                VolumeDb = -26 + Mathf.LinearToDb(volume)
            };
            parent.AddChild(Player);
        }

        internal void Play(float x)
        {
            Player.Stop();
            _panner.Pan = (Mathf.Clamp(x / _stageWidth, 0, 1) * 2 - 1) * .28f;
            Player.Play();
            Starts++;
        }

        public void Dispose()
        {
            Player.Stream = null;
            Player.QueueFree();
            var index = AudioServer.GetBusIndex(_bus);
            if (index >= 0)
                AudioServer.RemoveBus(index);
            _panner.Dispose();
            _bus.Dispose();
        }
    }
}
