using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal static class CombatAudioSmoke
{
    private const int UnpaddedMonoSamples = 57213;

    internal static CombatAudio Verify(Node parent)
    {
        var directory = Directory.CreateTempSubdirectory("blaster-audio-smoke-");
        var fixtures = new[] { "x-wing.wav", "xlaser.wav", "tlaunch2.wav", "lazer2.wav", "tlaunch.wav",
            "lazer3.wav", "lazer1.wav", "explosion2.wav", "tlaser.wav" };
        var routingHost = new Node();
        var fallbackHost = new Node();
        parent.AddChild(routingHost);
        parent.AddChild(fallbackHost);
        CombatAudio routing = null;
        try
        {
            foreach (var name in fixtures)
                WriteFixture(Path.Combine(directory.FullName, name), name == "x-wing.wav");
            routing = new CombatAudio(routingHost, directory.FullName, .8f);
            VerifyRouting(routing, directory.FullName);
            File.Delete(Path.Combine(directory.FullName, "xlaser.wav"));
            File.WriteAllBytes(Path.Combine(directory.FullName, "explosion2.wav"), new byte[48]);
            using var partial = new CombatAudio(fallbackHost, directory.FullName, .8f);
            Check(partial.LaserVoice(0) is null && partial.LaunchVoice(0) is not null &&
                partial.ExplosionVoice(0) is null, "missing or invalid clips fall back independently");
            using var silent = new CombatAudio(fallbackHost, null, .8f);
            Check(silent.LaunchVoice(0) is null, "no directory means no sound");
        }
        catch (InvalidOperationException)
        {
            routing?.Dispose();
            throw;
        }
        finally
        {
            fallbackHost.QueueFree();
            foreach (var name in fixtures)
                File.Delete(Path.Combine(directory.FullName, name));
            directory.Delete();
        }
        GD.Print("Combat audio smoke passed: PCM metadata, voices, confirmed launch/combat cues, haptic routing and cleanup.");
        return routing;
    }

    private static void VerifyRouting(CombatAudio audio, string directory)
    {
        Check(audio.Recording("x-wing.wav") is
                { Stereo: false, MixRate: 22050, Format: AudioStreamWav.FormatEnum.Format8Bits } mono &&
            mono.Data.Length == UnpaddedMonoSamples &&
            new FileInfo(Path.Combine(directory, "x-wing.wav")).Length == 44 + UnpaddedMonoSamples &&
            audio.Recording("xlaser.wav") is { Stereo: true, MixRate: 32000, Format: AudioStreamWav.FormatEnum.Format16Bits },
            "PCM format, sample count and unpadded source file preserved");
        Check(ReferenceEquals(audio.LaserVoice(0)!.Player.Stream, audio.LaserVoice(1)!.Player.Stream) &&
            audio.LaserVoice(0)!.Player != audio.LaserVoice(1)!.Player &&
            audio.Recording("tlaser.wav") is not null, "shared stream cache and independent voices");
        Check(CombatAudio.Profiles.SequenceEqual(new[]
        {
            ("x-wing.wav", "xlaser.wav"), ("x-wing.wav", "xlaser.wav"),
            ("tlaunch2.wav", "lazer2.wav"), ("tlaunch2.wav", "lazer2.wav"),
            ("tlaunch.wav", "lazer3.wav"), ("x-wing.wav", "lazer1.wav")
        }), "legacy six-slot profile mapping");

        var input = new LocalInput();
        input.ConnectionChanged(9, true);
        input.ConnectionChanged(3, true);
        var starts = new List<(int Device, float Weak, float Strong, float Duration)>();
        var stops = new List<int>();
        var router = new CombatFeedback(audio, input, 1, (dev, weak, strong, duration) =>
            starts.Add((dev, weak, strong, duration)), stops.Add);
        ShipSnapshot[] ships =
        [
            new(0, 100, 750, 270, 0, 100, ShipFlightPhase.WaitingToLaunch, false),
            new(1, 900, 750, 270, 0, 100, ShipFlightPhase.Launching, false)
        ];
        var fire = new CombatEvent(CombatEventKind.ProjectileFired, 0, 100, 600);
        var hit = new CombatEvent(CombatEventKind.ProjectileImpact, 0, 900, 600, 1);
        var crash = new CombatEvent(CombatEventKind.BoundaryCrash, 1, 930, 600);
        var blast = new CombatEvent(CombatEventKind.ExplosionActivated, 0, 900, 600);
        var death = new CombatEvent(CombatEventKind.ShipDestroyed, 1, 900, 600);
        long tick = 0;
        void Step(params CombatEvent[] events) => router.Consume(1, ++tick, ships, events, SimulationTiming.StepSeconds);
        Step();
        Check(audio.LaunchVoice(0)!.Starts == 0 && audio.LaunchVoice(1)!.Starts == 1, "initial automatic launch only");
        ships[0] = ships[0] with { Phase = ShipFlightPhase.Launching };
        Step();
        Check(audio.LaunchVoice(0)!.Starts == 1 && audio.LaunchVoice(1)!.Starts == 1, "manual launch and no repeat");
        ships[0] = ships[0] with { Phase = ShipFlightPhase.Active, FireRequested = true };
        Step();
        Check(audio.LaserVoice(0)!.Starts == 0 && starts.Count == 0, "unconfirmed fire is silent");
        Step(fire, fire with { ShipSlot = 1, X = 900 });
        router.Consume(1, tick, ships, new[] { fire }, SimulationTiming.StepSeconds);
        Check(audio.LaserVoice(0)!.Starts == 1 && audio.LaserVoice(1)!.Starts == 1 &&
            audio.LaserVoice(0)!.Player.Playing && audio.LaserVoice(1)!.Player.Playing &&
            audio.LaserVoice(0)!.Pan < 0 && audio.LaserVoice(1)!.Pan > 0 &&
            starts.Count == 0, "overlap, panning and deduplication without firing vibration");
        Step(fire, hit);
        Check(audio.LaserVoice(0)!.Starts == 2 && audio.LaserVoice(0)!.Player.MaxPolyphony == 1 &&
            starts.Count == 1 && starts[^1].Device == 3 && starts[^1].Duration == .12f,
            "retrigger same voice and vibrate only the pilot who was hit");
        Step(hit, death, blast);
        Check(starts.Count == 2 && starts[^1].Device == 3 && starts[^1].Duration == .30f &&
            audio.LaunchVoice(1)!.Starts == 2 && audio.ExplosionVoice(0)!.Starts == 1,
            "destruction, automatic relaunch, and one confirmed explosion");
        Step(crash);
        Check(audio.ExplosionVoice(0)!.Starts == 1 && audio.LaunchVoice(1)!.Starts == 3 && starts.Count == 2,
            "suppressed crash blast stays silent, relaunch still plays, repeated pulse is bounded");
        Step(blast, blast, blast, blast);
        Check(Enumerable.Range(0, CombatAudio.ExplosionVoiceLimit).Select(audio.ExplosionVoice)
            .Select(voice => voice!.Starts).SequenceEqual(new[] { 2, 1, 1, 1 }), "overflow reuses a bounded blast voice");
        Check(starts.All(pulse => pulse.Weak is >= 0 and <= 1 && pulse.Strong is >= 0 and <= 1 &&
            pulse.Duration <= .30f), "haptic amplitudes and durations are bounded");

        var hitOnP1 = hit with { ShipSlot = 1, TargetSlot = 0 };
        Step(hitOnP1);
        Check(starts.Count == 3 && starts[^1].Device == 9, "P1 hit activates P1 controller");
        using var key = new InputEventKey { PhysicalKeycode = Key.Up, Pressed = true };
        input.ReadEvent(key);
        var before = starts.Count;
        Step(death with { ShipSlot = 0 }, death with { ShipSlot = 4 });
        Check(starts.Count == before && input.FeedbackDevice(0) is null && input.FeedbackDevice(4) is null,
            "keyboard and automatic-only slots do not vibrate");
        router.StopDevice(3);
        input.ConnectionChanged(3, false);
        Step(hit);
        Check(stops.SequenceEqual(new[] { 3 }) && starts.Count == before, "disconnection stops only that controller");
        ships[0] = ships[0] with { Phase = ShipFlightPhase.WaitingToLaunch };
        ships[1] = ships[1] with { Phase = ShipFlightPhase.WaitingToLaunch };
        router.Consume(2, 1, ships, Array.Empty<CombatEvent>(), SimulationTiming.StepSeconds);
        Check(stops.SequenceEqual(new[] { 3, 9 }) && !audio.LaserVoice(0)!.Player.Playing &&
            !audio.ExplosionVoice(0)!.Player.Playing && !audio.LaunchVoice(1)!.Player.Playing,
            "round restart stops old audio and vibration");

        var singlePlayer = new LocalInput(humanCount: 1);
        singlePlayer.ConnectionChanged(9, true);
        singlePlayer.ConnectionChanged(3, true);
        var mixed = new CombatFeedback(audio, singlePlayer, 1, (dev, weak, strong, duration) =>
            starts.Add((dev, weak, strong, duration)), stops.Add);
        var aiFire = audio.LaserVoice(1)!.Starts;
        var aiLaunch = audio.LaunchVoice(1)!.Starts;
        var aiExplosion = Enumerable.Range(0, CombatAudio.ExplosionVoiceLimit)
            .Sum(slot => audio.ExplosionVoice(slot)!.Starts);
        ships[0] = ships[0] with { Phase = ShipFlightPhase.Active };
        ships[1] = ships[1] with { Phase = ShipFlightPhase.Launching };
        mixed.Consume(1, 1, ships, new[] { fire with { ShipSlot = 1 }, hit, death, blast }, SimulationTiming.StepSeconds);
        Check(audio.LaserVoice(1)!.Starts == aiFire + 1 && audio.LaunchVoice(1)!.Starts == aiLaunch + 1 &&
            Enumerable.Range(0, CombatAudio.ExplosionVoiceLimit)
                .Sum(slot => audio.ExplosionVoice(slot)!.Starts) == aiExplosion + 1 &&
            singlePlayer.FeedbackDevice(1) is null && starts.Count == before,
            "AI sounds play normally with no AI haptics, even with a spare controller");
        mixed.Consume(1, 2, ships, new[] { hit with { ShipSlot = 1, TargetSlot = 0 } }, SimulationTiming.StepSeconds);
        Check(starts.Count == before + 1 && starts[^1].Device == 9 && starts[^1].Duration == .12f,
            "AI hit on a human still vibrates the assigned controller");
        mixed.Reset();
    }

    private static void WriteFixture(string path, bool mono)
    {
        var rate = mono ? 22050 : 32000;
        var stride = mono ? 1 : 4;
        var length = mono ? UnpaddedMonoSamples : rate / 4 * stride;
        using var file = new BinaryWriter(File.Create(path));
        file.Write("RIFF"u8); file.Write(36 + length); file.Write("WAVEfmt "u8);
        file.Write(16); file.Write((short)1); file.Write((short)(mono ? 1 : 2));
        file.Write(rate); file.Write(rate * stride); file.Write((short)stride); file.Write((short)(mono ? 8 : 16));
        file.Write("data"u8); file.Write(length);
        // Silent PCM exercises the engine decoder without shipping or recreating a sound.
        var samples = new byte[length];
        if (mono)
            Array.Fill(samples, (byte)128);
        file.Write(samples);
    }

    private static void Check(bool success, string scenario)
    {
        if (!success)
            throw new InvalidOperationException($"Combat audio smoke: {scenario}.");
    }
}
