#nullable enable
using System;
using System.Globalization;
using System.IO;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed record UserSettings
{
    internal bool Classic { get; init; }
    internal bool Fullscreen { get; init; }
    internal Vector2I WindowSize { get; init; } = new(1280, 800);
    internal bool LegacyGeometry { get; init; }
    internal bool AutomaticLaunch { get; init; }
    internal float ArtScale { get; init; } = 1.29f;
    internal bool Sound { get; init; } = true;
    internal float Volume { get; init; } = .8f;
    internal bool Vibration { get; init; } = true;
    internal float Rumble { get; init; } = 1f;
    internal CombatVisualSettings Effects { get; init; } = new();
    internal string? Fleet { get; init; }
    internal string? Audio { get; init; }

    internal static UserSettings Load(string path)
    {
        using var config = new ConfigFile();
        var defaults = new UserSettings();
        var result = config.Load(path);
        if (result == Error.FileNotFound)
            return defaults;
        if (result != Error.Ok || config.GetValue("schema", "version", 0).AsInt32() != 1)
        {
            GD.PushWarning($"Settings ignored: {result} or unsupported schema.");
            return defaults;
        }

        Variant Get(string key) => config.HasSectionKey("preferences", key) ? config.GetValue("preferences", key) : default;
        bool Flag(string key, bool fallback) => Get(key) is var v && v.VariantType == Variant.Type.Bool ? v.AsBool() : fallback;
        float Number(string key, float fallback, float min, float max) =>
            Get(key) is var v && v.VariantType is Variant.Type.Float or Variant.Type.Int && v.AsSingle() is var n &&
            n >= min && n <= max ? n : fallback;
        string? Folder(string key) => Get(key) is var v && v.VariantType == Variant.Type.String &&
            CanRemember(v.AsString()) ? v.AsString() : null;
        var size = Get("window");
        var window = size.VariantType == Variant.Type.Vector2I ? size.AsVector2I() : defaults.WindowSize;
        if (window.X is < 640 or > 7680 || window.Y is < 480 or > 4320)
            window = defaults.WindowSize;
        return defaults with
        {
            Classic = Flag("classic", false), Fullscreen = Flag("fullscreen", false), WindowSize = window,
            LegacyGeometry = Flag("legacy_geometry", false), AutomaticLaunch = Flag("automatic_launch", false),
            ArtScale = Number("art_scale", defaults.ArtScale, .5f, 2f), Sound = Flag("sound", true),
            Volume = Number("volume", defaults.Volume, 0, 1), Vibration = Flag("vibration", true),
            Rumble = Number("rumble", defaults.Rumble, 0, 1), Fleet = Folder("fleet"), Audio = Folder("audio"),
            Effects = defaults.Effects with
            {
                Enhanced = Flag("enhanced", true), Shake = Flag("shake", true),
                LaserLength = Number("laser_length", defaults.Effects.LaserLength, .5f, 3f),
                LaserWidth = Number("laser_width", defaults.Effects.LaserWidth, .15f, 1.5f),
                LaserGlow = Number("laser_glow", defaults.Effects.LaserGlow, 0, 1),
                SmokeDensity = Number("smoke", defaults.Effects.SmokeDensity, 0, 1),
                RecoilDistance = Number("recoil", defaults.Effects.RecoilDistance, 0, 12),
                ShakeDistance = Number("shake_distance", defaults.Effects.ShakeDistance, 0, 12)
            }
        };
    }

    internal Error Save(string path)
    {
        using var config = new ConfigFile();
        config.SetValue("schema", "version", 1);
        void Set(string key, Variant value) => config.SetValue("preferences", key, value);
        Set("classic", Classic); Set("fullscreen", Fullscreen); Set("window", WindowSize);
        Set("legacy_geometry", LegacyGeometry); Set("automatic_launch", AutomaticLaunch);
        Set("art_scale", ArtScale); Set("sound", Sound); Set("volume", Volume);
        Set("vibration", Vibration); Set("rumble", Rumble);
        Set("enhanced", Effects.Enhanced); Set("shake", Effects.Shake);
        Set("laser_length", Effects.LaserLength); Set("laser_width", Effects.LaserWidth);
        Set("laser_glow", Effects.LaserGlow); Set("smoke", Effects.SmokeDensity);
        Set("recoil", Effects.RecoilDistance); Set("shake_distance", Effects.ShakeDistance);
        if (CanRemember(Fleet)) Set("fleet", Fleet!);
        if (CanRemember(Audio)) Set("audio", Audio!);
        return config.Save(path);
    }

    internal static bool CanRemember(string? path) => IsExternalDirectory(path) &&
        !Path.GetFullPath(path!).Split(Path.DirectorySeparatorChar)
            .Any(part => part.Equals("session-state", StringComparison.OrdinalIgnoreCase));

    internal static bool IsExternalDirectory(string? path)
    {
        if (path is null || !Path.IsPathFullyQualified(path) || !Directory.Exists(path))
            return false;
        return CombatAudio.IsExternal(path);
    }

    internal UserSettings WithOverrides(string[] args, string? sessionFleet, string? sessionAudio) => this with
    {
        Fleet = LaunchOptions.Value(args, "--reference-fleet=") ?? sessionFleet ?? Fleet,
        Audio = LaunchOptions.Value(args, "--legacy-audio=") ?? sessionAudio ?? Audio,
        Sound = Sound && !args.Contains("--no-audio"),
        Volume = LaunchOptions.Number(args, "--sfx-volume=", Volume * 100, 0, 100) / 100,
        Vibration = Vibration && !args.Contains("--no-vibration"),
        Rumble = LaunchOptions.Number(args, "--rumble-strength=", Rumble * 100, 0, 100) / 100,
        ArtScale = LaunchOptions.Number(args, "--hd-scale=", ArtScale, .5f, 2f),
        Effects = Effects with
        {
            Enhanced = Effects.Enhanced && !args.Contains("--no-enhanced-effects"),
            Shake = Effects.Shake && !args.Contains("--no-screen-shake")
        }
    };
}

internal static class LaunchOptions
{
    internal static string? Value(string[] args, string prefix) =>
        args.FirstOrDefault(arg => arg.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];

    internal static float Number(string[] args, string prefix, float fallback, float min, float max)
    {
        var value = Value(args, prefix);
        if (value is null)
            return fallback;
        if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) &&
            number >= min && number <= max)
            return number;
        GD.PushWarning($"Ignoring {prefix}: expected a number from {min} to {max}.");
        return fallback;
    }

    internal static uint Unsigned(string[] args, string prefix, uint fallback, uint max, uint min = 0)
    {
        var value = Value(args, prefix);
        if (value is null)
            return fallback;
        if (uint.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var number) &&
            number >= min && number <= max)
            return number;
        GD.PushWarning($"Ignoring {prefix}: expected an integer from {min} to {max}.");
        return fallback;
    }
}

internal sealed record LeagueSetup(int Humans, ScoringRules Rules, uint Seed, LaunchMode Launch, ShipGeometry Geometry);
