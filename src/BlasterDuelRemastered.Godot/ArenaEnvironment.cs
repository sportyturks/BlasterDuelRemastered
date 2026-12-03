#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed class ArenaEnvironment
{
    private const string AssetRoot = "res://assets/arena/";
    internal const float CeilingDepth = 23;
    internal const float LowerSurfaceY = 660; // Active ship anchor threshold (ArenaRules).
    private const float TerrainWidth = 1750;
    private const float TopCrop = .40f;
    private const float BottomCrop = .63f;
    private const float BottomCurve = .65f;
    private const float ProjectileGroundY = 690; // Existing bolt retirement limit, not the ship crash line.
    private readonly float[] _ceilingProfile, _floorProfile;
    private readonly ShaderMaterial _material;
    private readonly ColorRect _layer;
    private readonly Vector2 _stageSize;
    private readonly Random _random = new();
    private readonly float _speed, _cometRate;
    private readonly bool _moon;
    private float _moonTime, _cometTime;
    private float _nextComet;
    private Vector2 _cometStart, _cometDirection;
    private float _cometVelocity, _cometSize;
    private float _span;

    internal ArenaEnvironment(ArenaView arena, string[] args)
    {
        _stageSize = arena.StageSize;
        _speed = LaunchOptions.Number(args, "--environment-speed=", 1, 0, 3);
        _cometRate = LaunchOptions.Number(args, "--comet-rate=", 1, 0, 3);
        _moon = !args.Contains("--no-moon");
        _nextComet = _cometRate == 0 ? float.PositiveInfinity : Range(14, 27) / _cometRate;
        _material = new ShaderMaterial { Shader = GD.Load<Shader>(AssetRoot + "environment.gdshader") };
        _material.SetShaderParameter("stars", GD.Load<Texture2D>(AssetRoot + "starfield.webp"));
        _material.SetShaderParameter("moon", GD.Load<Texture2D>(AssetRoot + "moon.webp"));
        var top = GD.Load<Texture2D>(AssetRoot + "asteroid-top.webp");
        var bottom = GD.Load<Texture2D>(AssetRoot + "asteroid-bottom.webp");
        _ceilingProfile = ReadProfile(top, ceiling: true);
        _floorProfile = ReadProfile(bottom, ceiling: false);
        _material.SetShaderParameter("top_rock", top);
        _material.SetShaderParameter("bottom_rock", bottom);
        _material.SetShaderParameter("ceiling_depth", CeilingDepth);
        _material.SetShaderParameter("lower_surface_y", LowerSurfaceY);
        _material.SetShaderParameter("terrain_width", TerrainWidth);
        _material.SetShaderParameter("top_crop", TopCrop);
        _material.SetShaderParameter("bottom_crop", BottomCrop);
        _material.SetShaderParameter("bottom_curve", BottomCurve);
        _layer = new ColorRect
        {
            Name = "SpaceEnvironment", ShowBehindParent = true, Material = _material,
            MouseFilter = Control.MouseFilterEnum.Ignore
        };
        arena.AddChild(_layer);
        SetMargin(0);
        UpdateMoonPose();
    }

    internal void SetMargin(float margin)
    {
        _span = _stageSize.X + 2 * margin;
        _layer.Position = new(-margin, 0);
        _layer.Size = new(_span, ArenaView.LogicalSize.Y);
        _material.SetShaderParameter("arena_size", _layer.Size);
    }

    private static float[] ReadProfile(Texture2D texture, bool ceiling)
    {
        using var image = texture.GetImage();
        image.Convert(Image.Format.Rgb8);
        var pixels = image.GetData();
        var width = image.GetWidth();
        var profile = new float[width];
        var height = image.GetHeight();
        var crop = (int)(height * (ceiling ? TopCrop : BottomCrop));
        bool IsRock(int x, int y)
        {
            var i = (y * width + x) * 3;
            return Math.Max(pixels[i], Math.Max(pixels[i + 1], pixels[i + 2])) >= 26;
        }
        for (var x = 0; x < profile.Length; x++)
        {
            var start = ceiling ? crop : crop + 1;
            var step = ceiling ? -1 : 1;
            var y = start;
            for (; y > 0 && y < height - 1; y += step)
                if (IsRock(x, y) && IsRock(x, y + step))
                    break;
            var v = (y + .5f) / height;
            profile[x] = ceiling ? CeilingDepth * Mathf.Clamp(v / TopCrop, 0, 1) :
                Mathf.Lerp(LowerSurfaceY, ArenaView.LogicalSize.Y,
                    Mathf.Pow(Mathf.Clamp((v - BottomCrop) / (1 - BottomCrop), 0, 1), 1 / BottomCurve));
        }
        return profile;
    }

    internal Vector2 SurfaceAt(float x, bool ceiling)
    {
        var profile = ceiling ? _ceilingProfile : _floorProfile;
        var u = .5f + (x - _stageSize.X / 2) / Mathf.Max(_span, TerrainWidth);
        var sample = Mathf.Clamp(u * profile.Length - .5f, 0, profile.Length - 1);
        var column = (int)sample;
        return new(x, Mathf.Lerp(profile[column], profile[Math.Min(column + 1, profile.Length - 1)], sample - column));
    }

    internal void EmitLaserImpacts(IReadOnlyList<ProjectileSnapshot> before, IReadOnlyList<ProjectileSnapshot> after,
        IReadOnlyList<CombatEvent> events, ShipGeometry geometry, CombatEffects effects)
    {
        for (var i = 0; i < before.Count && i < after.Count; i++)
        {
            var shot = before[i];
            if (!shot.IsActive || after[i].IsActive || shot.Id != after[i].Id ||
                shot.X <= 0 || shot.X >= _stageSize.X ||
                (shot.Y > 0 && shot.Y <= ProjectileGroundY))
                continue;

            // A ship can intercept a bolt on the same tick it would leave the arena.
            var shipHit = false;
            foreach (var item in events)
                if (item.Kind == CombatEventKind.ProjectileImpact && item.Projectile == shot.Id)
                {
                    shipHit = true;
                    break;
                }
            if (shipHit)
                continue;

            var ceiling = shot.Y <= 0;
            var x = shot.X + geometry.ProjectileWidth / 2f;
            effects.SprayRockImpact(SurfaceAt(x, ceiling), ceiling ? Vector2.Down : Vector2.Up, geometry.Scale);
        }
    }

    internal void Advance(double delta)
    {
        var elapsed = (float)delta * _speed;
        if (elapsed == 0)
            return;

        if (_moon)
        {
            _moonTime = (_moonTime + elapsed) % 160;
            UpdateMoonPose();
        }

        _cometTime += elapsed;
        if (_cometTime >= _nextComet)
        {
            _cometTime = 0;
            _nextComet = Range(23, 45) / _cometRate;
            _cometStart = new(Range(.18f, .82f), Range(.28f, .56f));
            var sign = _random.Next(2) == 0 ? -1 : 1;
            _cometDirection = new Vector2(sign, Range(-.48f, .48f)).Normalized();
            _cometVelocity = Range(76, 110);
            _cometSize = Range(18, 30);
        }
        var fade = Mathf.SmoothStep(0, .35f, _cometTime) * (1 - Mathf.SmoothStep(.95f, 1.65f, _cometTime));
        var head = _cometStart * new Vector2(_span, ArenaView.LogicalSize.Y) + _cometDirection * (_cometVelocity * _cometTime);
        _material.SetShaderParameter("comet_pose", new Vector4(head.X, head.Y, _cometSize, fade));
        _material.SetShaderParameter("comet_direction", _cometDirection);
    }

    private void UpdateMoonPose()
    {
        var phase = _moonTime * Mathf.Tau / 160;
        _material.SetShaderParameter("moon_pose", new Vector4(
            .72f + .045f * Mathf.Cos(phase), .38f + .025f * Mathf.Sin(phase), 410, _moon ? 1 : 0));
    }

    private float Range(float min, float max) => Mathf.Lerp(min, max, _random.NextSingle());
}
