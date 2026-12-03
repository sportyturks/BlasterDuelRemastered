#nullable enable

using System;
using System.Collections.Generic;
using BlasterDuelRemastered.Core;
using Godot;

internal sealed partial class CombatEffects
{
    internal const int ParticleLimit = 384;
    internal const int BurstLimit = 64;
    internal const float DebrisMaxSeconds = 5f;
    private const float MuzzleLife = .105f;
    private const float HitLife = .32f;
    private const float BlastLife = .85f;
    private static readonly Color[] LaserColours =
    [
        new("#369bff"), new("#3cff79"), new("#ff3f51"),
        new("#bb59ff"), new("#ffeb3d"), new("#ff902e")
    ];
    private static readonly Color[] BlastColours =
    [
        Colors.White, Colors.White, new("#fff8eb"), new("#fff1da"),
        new("#ff9a22"), new("#ff9a22"), new("#ffb443"), new("#ff771f"),
        new("#ff6adb"), new("#67eaff")
    ];
    private static readonly Color[] NeonSparkColours =
    [
        new("#ff8b24"), new("#ffbb49"), new("#4de9ff"), new("#ff59d9")
    ];
    private static readonly Vector2 Pivot = new(ShipGeometry.AnchorToPivotX, ShipGeometry.AnchorToPivotY);
    private readonly List<Particle> _particles = new(ParticleLimit);
    private readonly List<Burst> _bursts = new(BurstLimit);
    private readonly Dictionary<ProjectileId, Vector2> _laserLaunchOffsets = new(12);
    private readonly Attachment[] _ships = new Attachment[ArenaView.PaletteSize];
    private readonly int[] _eventCounts = new int[Enum.GetValues<CombatEventKind>().Length];
    private long _round = -1;
    private long _lastTick = -1;
    private double _time;
    private uint _noise = 1;
    private double _shakeAt = double.NegativeInfinity;
    private float _shakePhase;

    internal CombatVisualSettings Settings { get; set; } = new();
    internal int ConsumedEventCount { get; private set; }
    internal int Count(CombatEventKind kind) => _eventCounts[(int)kind];
    internal int ParticleCount => _particles.Count;
    internal int BurstCount => _bursts.Count;
    internal float LargestExplosionSize
    {
        get
        {
            var size = 0f;
            foreach (var burst in _bursts)
                if (burst.Kind == CombatEventKind.ExplosionActivated)
                    size = Mathf.Max(size, burst.Size);
            return size;
        }
    }

    internal int ActiveBursts(CombatEventKind kind)
    {
        var count = 0;
        foreach (var burst in _bursts)
            if (burst.Kind == kind)
                count++;
        return count;
    }
    internal int SmokeEmitted { get; private set; }
    internal int WrapResets { get; private set; }

    internal static Color LaserColour(int slot) => LaserColours[slot];

    private enum ParticleKind { Smoke, Spark, BlastSpark, NeonSpark, Debris, RockChip }
    private readonly record struct Particle(ParticleKind Kind, Vector2 At, Vector2 Velocity, Color Colour,
        float Size, float Life, double Birth, float DriftPhase, float Opacity);
    private readonly record struct Burst(CombatEventKind Kind, Vector2 At, Vector2 Direction, Color Colour,
        float Size, float Life, double Birth);
    private struct Attachment
    {
        internal Vector2 Jolt;
        internal double HitAt;
        internal Color HitColour;
        internal Vector2 HitSide;
        internal bool Damaged;
        internal double SmokeCredit;
    }

    internal void Reset()
    {
        _round = _lastTick = -1;
        _time = 0;
        _noise = 1;
        _shakeAt = double.NegativeInfinity;
        _shakePhase = 0;
        _particles.Clear();
        _bursts.Clear();
        _laserLaunchOffsets.Clear();
        Array.Clear(_ships);
        Array.Clear(_eventCounts);
        ConsumedEventCount = SmokeEmitted = WrapResets = 0;
    }

    internal Vector2 Recoil(int slot)
    {
        ref var hull = ref _ships[slot];
        var decay = 1 - Progress(hull.HitAt, Settings.RecoilSeconds);
        return Settings.Enhanced ? hull.Jolt * (decay * decay) : Vector2.Zero;
    }

    internal Vector2 ShakeOffset
    {
        get
        {
            if (!Settings.Shake)
                return Vector2.Zero;
            var t = Progress(_shakeAt, Settings.ShakeSeconds);
            var decay = (1 - t) * (1 - t);
            return Vector2.FromAngle(_shakePhase + t * 26) * (Settings.ShakeDistance * decay);
        }
    }

    internal bool Consume(RoundSnapshot before, RoundSnapshot after, double seconds, float stageWidth) =>
        Consume(after.RoundId, after.Tick, after.Geometry, before.Ships, before.Projectiles,
            after.Ships, after.CombatEvents, seconds, stageWidth);

    internal bool Consume(long round, long tick, ShipGeometry geometry, IReadOnlyList<ShipSnapshot> before,
        IReadOnlyList<ProjectileSnapshot> previousShots, IReadOnlyList<ShipSnapshot> after,
        IReadOnlyList<CombatEvent> events, double seconds, float? stageWidth = null)
    {
        if (round != _round)
        {
            Reset();
            _round = round;
        }
        if (tick <= _lastTick)
            return false;
        _lastTick = tick;
        _time += seconds;
        for (var i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            if (_time - p.Birth < p.Life)
                continue;
            _particles[i] = _particles[^1];
            _particles.RemoveAt(_particles.Count - 1);
        }
        for (var i = _bursts.Count - 1; i >= 0; i--)
            if (_time - _bursts[i].Birth >= _bursts[i].Life)
                _bursts.RemoveAt(i);

        int? precedingContactOwner = null;
        foreach (var item in events)
        {
            // Core emits ShipContact immediately before that pair's single explosion activation.
            var collisionBlast = item.Kind == CombatEventKind.ExplosionActivated && precedingContactOwner == item.ShipSlot;
            precedingContactOwner = item.Kind == CombatEventKind.ShipContact ? item.ShipSlot : null;
            ConsumedEventCount++;
            _eventCounts[(int)item.Kind]++;
            var at = new Vector2(item.X, item.Y);
            var colour = LaserColour(item.ShipSlot);
            switch (item.Kind)
            {
                case CombatEventKind.ProjectileFired:
                    if (Settings.Enhanced)
                    {
                        var shooter = before[item.ShipSlot];
                        var muzzle = new Vector2(shooter.X, shooter.Y) + Pivot + Recoil(item.ShipSlot);
                        if (item.Projectile is { } fired)
                            _laserLaunchOffsets[fired] = muzzle - (at + ProjectileHalfSize(geometry));
                        AddBurst(item.Kind, muzzle, Heading(shooter), colour, geometry.Scale, MuzzleLife);
                    }
                    break;
                case CombatEventKind.ProjectileImpact:
                    if (!Settings.Enhanced || item.TargetSlot is not int target)
                        break;
                    var direction = Heading(before[item.ShipSlot]);
                    if (item.Projectile is { } id)
                    {
                        foreach (var shot in previousShots)
                        {
                            if (shot.Id != id || !shot.IsActive)
                                continue;
                            direction = Vector2.FromAngle(Mathf.DegToRad(shot.HeadingDegrees));
                            break;
                        }
                    }
                    // A fresh shot absent from the previous snapshot uses the shooter's pre-turn heading.
                    AddBurst(item.Kind, at, direction, colour, geometry.Scale, HitLife);
                    SprayImpact(at, direction, colour, geometry.Scale);
                    AddParticle(ParticleKind.Smoke, at, direction * 13, new Color("#83848e"),
                        9 * geometry.Scale, .42f);
                    ref var hull = ref _ships[target];
                    hull.Jolt = (Recoil(target) + direction * Settings.RecoilDistance).LimitLength(Settings.RecoilDistance);
                    hull.HitAt = _time;
                    hull.HitColour = colour;
                    hull.HitSide = -direction;
                    hull.Damaged = true;
                    break;
                case CombatEventKind.ExplosionActivated:
                    if (Settings.Shake)
                    {
                        if (_time != _shakeAt)
                            _shakePhase = Random01() * Mathf.Tau;
                        _shakeAt = _time;
                    }
                    if (Settings.Enhanced)
                    {
                        var multiplier = collisionBlast ? 2 : 1;
                        AddBurst(item.Kind, at, Vector2.Zero, colour, geometry.ExplosionSize * multiplier, BlastLife);
                        SprayExplosion(at, geometry.Scale * multiplier, multiplier);
                    }
                    break;
                case CombatEventKind.ShipDestroyed:
                case CombatEventKind.BoundaryCrash:
                    _ships[item.ShipSlot] = default;
                    break;
            }
        }

        if (!Settings.Enhanced)
            return true;
        foreach (var ship in after)
        {
            ref var hull = ref _ships[ship.Slot];
            if (!ship.IsActive || ship.Energy >= 100)
            {
                hull = default;
                continue;
            }
            // Detect the visual discontinuity, not the Core wrap thresholds. Never interpolate particles across it.
            if (Mathf.Abs(ship.X - before[ship.Slot].X) > (stageWidth ?? ArenaRules.Legacy.Width) / 2f)
            {
                WrapResets++;
                hull.Jolt = Vector2.Zero;
                hull.HitAt = double.NegativeInfinity;
                hull.SmokeCredit = 0;
            }
            var tier = DamageTier(ship);
            if (tier == 0)
                continue;
            var (rate, size, life, opacity) = tier switch
            {
                1 => (14f, 9f, .60f, .32f),
                2 => (34f, 18f, 1.05f, .51f),
                _ => (52f, 26f, 1.45f, .65f)
            };
            hull.SmokeCredit += seconds * rate * Settings.SmokeDensity;
            while (hull.SmokeCredit >= 1)
            {
                hull.SmokeCredit--;
                EmitDamageSmoke(ship, geometry.Scale, size, life, opacity);
            }
        }
        return true;
    }

    internal int DamageTier(ShipSnapshot ship)
    {
        if (!Settings.Enhanced || !ship.IsActive || ship.Energy is <= 0 or >= 100 || !_ships[ship.Slot].Damaged)
            return 0;
        if (Settings.MaximumDamageEffectsOnHit)
            return 3;
        return ship.Energy switch
        {
            <= 25 => 3,
            <= 50 => 2,
            _ => 1
        };
    }

    private void EmitDamageSmoke(ShipSnapshot ship, float scale, float size, float life, float opacity)
    {
        var aft = -Heading(ship);
        var side = aft.Orthogonal();
        var emit = new Vector2(ship.X, ship.Y) + Pivot + Recoil(ship.Slot) +
            scale * (aft * 16 + side * ((ship.BankFrame - 8) * .5f + 6 + 4 * (Random01() - .5f)));
        var drift = aft * (12 + 15 * Random01()) + side * ((Random01() - .5f) * 18);
        AddParticle(ParticleKind.Smoke, emit, drift, new Color("#8c929c"), scale * size, life, opacity: opacity);
        SmokeEmitted++;
        if (Random01() < .18f)
            AddParticle(ParticleKind.Spark, emit, drift * 2, new Color("#ffc879"), scale * 2.4f, .22f);
    }

    private void SprayImpact(Vector2 at, Vector2 direction, Color colour, float scale)
    {
        for (var i = 0; i < 10; i++)
        {
            var vector = direction.Rotated((Random01() - .5f) * 2.3f);
            AddParticle(ParticleKind.Spark, at, vector * ((45 + 110 * Random01()) * scale),
                colour.Lightened(.33f), scale * (1.7f + 2.4f * Random01()), .20f + .27f * Random01());
        }

    }

    internal void SprayRockImpact(Vector2 at, Vector2 normal, float shipScale)
    {
        var scale = .65f + .35f * shipScale;
        Vector2 Eject(float spread) => normal.Rotated((Random01() - .5f) * spread);
        for (var i = 0; i < 4; i++)
            AddParticle(ParticleKind.Smoke, at + Eject(2.4f) * 4, Eject(2.2f) * (12 + 25 * Random01()),
                new Color("#96918c"), (13 + 13 * Random01()) * scale, .55f + .40f * Random01(), opacity: .46f);
        for (var i = 0; i < 9; i++)
            AddParticle(ParticleKind.BlastSpark, at, Eject(2.8f) * ((78 + 115 * Random01()) * scale),
                i % 3 == 0 ? new Color("#ffb556") : new Color("#ff792d"), (1.4f + 1.9f * Random01()) * scale,
                .18f + .27f * Random01());
        for (var i = 0; i < 5; i++)
            AddParticle(ParticleKind.RockChip, at, Eject(2.5f) * ((26 + 61 * Random01()) * scale),
                new Color("#938677").Darkened(.32f * Random01()), (1.5f + 2.4f * Random01()) * scale,
                .55f + .45f * Random01(), Random01() * Mathf.Tau);
    }

    private void SprayExplosion(Vector2 at, float scale, int multiplier)
    {
        var count = (28 + (int)(11 * Random01())) * multiplier;
        var debrisCount = (8 + (int)(6 * Random01())) * multiplier;
        for (var i = 0; i < count; i++)
        {
            var direction = Radial();
            var speed = Random01();
            var neon = i % 4 == 0;
            var palette = neon ? NeonSparkColours : BlastColours;
            var colour = palette[(int)(Random01() * palette.Length)];
            var velocity = neon ? 120 + 140 * speed : 35 + 195 * speed * speed;
            AddParticle(neon ? ParticleKind.NeonSpark : ParticleKind.BlastSpark,
                at + direction * (Random01() * 12 * scale), direction * (velocity * scale), colour,
                (1.4f + 4.2f * Random01()) * scale, .18f + .64f * Random01());
        }

        for (var i = 0; i < debrisCount; i++)
        {
            var direction = Radial();
            var grey = .23f + .17f * Random01();
            AddParticle(ParticleKind.Debris, at + direction * ((8 + 24 * Random01()) * scale),
                direction.Rotated((Random01() - .5f) * 1.2f) * ((18 + 34 * Random01()) * scale),
                new Color(grey, grey, grey), (.9f + 2.4f * Random01()) * scale,
                Mathf.Lerp(2.4f, DebrisMaxSeconds, Random01()), Random01() * Mathf.Tau);
        }

        for (var i = 0; i < 9 * multiplier; i++)
            AddParticle(ParticleKind.Smoke, at + Radial() * ((4 + 8 * Random01()) * multiplier),
                Radial() * ((10 + 28 * Random01()) * multiplier), new Color("#5e6069"),
                scale * (16 + 20 * Random01()), 1 + .65f * Random01());
    }

    private void AddBurst(CombatEventKind kind, Vector2 at, Vector2 direction, Color colour, float size, float life)
    {
        if (_bursts.Count == BurstLimit)
            _bursts.RemoveAt(0);
        _bursts.Add(new(kind, at, direction, colour, size, life, _time));
    }

    private void AddParticle(ParticleKind kind, Vector2 at, Vector2 velocity, Color colour, float size, float life,
        float driftPhase = 0, float opacity = .43f)
    {
        if (_particles.Count < ParticleLimit)
            _particles.Add(new(kind, at, velocity, colour, size, life, _time, driftPhase, opacity));
    }

    private float Progress(double since, float life) => life > 0
        ? Mathf.Clamp((float)(_time - since) / life, 0, 1) : 1;

    private static Vector2 Heading(ShipSnapshot ship) => Vector2.FromAngle(Mathf.DegToRad(ship.HeadingDegrees));
    private Vector2 Radial() => Vector2.FromAngle(Random01() * Mathf.Tau);

    private float Random01()
    {
        _noise ^= _noise << 13;
        _noise ^= _noise >> 17;
        _noise ^= _noise << 5;
        return (_noise >> 8) / 16777216f;
    }
}
