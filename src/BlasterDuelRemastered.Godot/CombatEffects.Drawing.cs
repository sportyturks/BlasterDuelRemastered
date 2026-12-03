#nullable enable

using BlasterDuelRemastered.Core;
using Godot;

internal sealed partial class CombatEffects
{
    private static ImageTexture? _softDisc;
    private static ImageTexture? _bolt;

    internal Vector2 LaserSize(ShipGeometry geometry) =>
        new(geometry.ProjectileWidth * Settings.LaserLength, geometry.ProjectileHeight * Settings.LaserWidth);

    private static Vector2 ProjectileHalfSize(ShipGeometry geometry) =>
        new(geometry.ProjectileWidth / 2, geometry.ProjectileHeight / 2);

    internal Vector2 LaserCentre(ProjectileSnapshot shot, ShipGeometry geometry)
    {
        var centre = new Vector2(shot.X, shot.Y) + ProjectileHalfSize(geometry);
        // Keep the first visible move on the muzzle line, then blend back to the true projectile path.
        if (shot.SuccessfulMoves < 3 && _laserLaunchOffsets.TryGetValue(shot.Id, out var offset))
            centre += offset * (shot.SuccessfulMoves == 2 ? .5f : 1f);
        return centre;
    }

    internal void DrawLaser(ArenaView view, ProjectileSnapshot shot, ShipGeometry geometry, Vector2 shake)
    {
        var centre = LaserCentre(shot, geometry);
        var size = LaserSize(geometry);
        var colour = LaserColour(shot.Id.ShipSlot);
        var phase = (float)(_time % 8) * Mathf.Tau * 6 + shot.Id.ShipSlot + shot.Id.WeaponSlot * 1.7f;
        var pulse = .92f + .08f * Mathf.Cos(phase);
        var heading = Mathf.DegToRad(shot.HeadingDegrees);
        view.DrawSetTransform(centre + shake, heading);
        Brush(view, new Vector2(-size.X * .16f, 0), size * new Vector2(2.4f, 5f),
            colour, Settings.LaserGlow * .34f * pulse);
        Brush(view, Vector2.Zero, size * new Vector2(1.17f, 1.23f), colour, Settings.LaserGlow * pulse);
        DrawLaserArc(view, size, colour, phase, Settings.LaserGlow);
        var bolt = _bolt ??= CreateBrush(64, 32, true);
        DrawBrush(view, bolt, Vector2.Zero, size, colour, .91f);
        DrawBrush(view, bolt, new Vector2(size.X * .035f, 0), size * new Vector2(.76f, .20f),
            colour.Lightened(.83f), pulse);
        view.DrawSetTransform(shake);
    }

    private static void DrawLaserArc(ArenaView view, Vector2 size, Color colour, float phase, float glow)
    {
        var previous = new Vector2(-size.X * .65f, 0);
        var tint = new Color(colour.Lightened(.32f), glow * (.36f + .20f * Mathf.Sin(phase)));
        const int segments = 5;
        for (var i = 1; i <= segments; i++)
        {
            var t = (float)i / segments;
            var y = Mathf.Sin(phase + i * 2.6f) * Mathf.Sin(t * Mathf.Pi) * size.Y * .77f;
            var point = new Vector2(size.X * (-.65f + t * 1.17f), y);
            view.DrawLine(previous, point, tint, 1, true);
            previous = point;
        }
    }

    internal void DrawWorld(ArenaView view)
    {
        foreach (var p in _particles)
        {
            var age = (float)(_time - p.Birth);
            var t = age / p.Life;
            var remaining = 1 - t;
            var at = p.At + p.Velocity * (age * (1 - .30f * t));
            if (p.Kind == ParticleKind.Smoke)
            {
                var radius = p.Size * (1 + t * 1.55f);
                var opacity = p.Opacity * remaining * Mathf.Min(1, .32f + t * 6);
                Brush(view, at, new(radius * 1.16f, radius), p.Colour, opacity);
            }
            else if (p.Kind == ParticleKind.RockChip)
            {
                var axis = Vector2.FromAngle(p.DriftPhase + age * 10) * p.Size;
                var side = axis.Orthogonal() * .52f;
                view.DrawColoredPolygon([at + axis * .6f, at + side, at - axis * .48f - side * .4f],
                    new Color(p.Colour, 1 - Mathf.SmoothStep(.35f, 1, t)));
            }
            else if (p.Kind == ParticleKind.Debris)
            {
                var sway = Mathf.Sin(p.DriftPhase + age * (1.2f + p.Size * .4f)) - Mathf.Sin(p.DriftPhase);
                at += p.Velocity.Orthogonal() * (sway * .35f);
                var axis = Vector2.FromAngle(p.DriftPhase + age * (2 + 2 * p.Size));
                var halfLength = axis * p.Size * .5f;
                var opacity = Mathf.SmoothStep(.15f, .55f, age) * (1 - Mathf.SmoothStep(.72f, 1, t));
                view.DrawLine(at - halfLength, at + halfLength, new Color(p.Colour, opacity), 1.25f, true);
            }
            else if (p.Kind == ParticleKind.NeonSpark)
            {
                var length = Mathf.Min(p.Velocity.Length() * age, p.Size * (2 + 4 * remaining));
                var tail = p.Velocity.Normalized() * length;
                var brightness = Mathf.Sqrt(remaining);
                view.DrawLine(at - tail, at, new Color(p.Colour, brightness * .40f), 3f, true);
                view.DrawLine(at - tail, at, new Color(p.Colour.Lightened(.32f), brightness), .9f, true);
                view.DrawLine(at - tail * .36f, at, new Color(Colors.White, brightness), .8f, true);
                Brush(view, at, Vector2.One * (p.Size * 2.6f), p.Colour, brightness * .72f);
            }
            else
            {
                var tail = p.Velocity.Normalized() * (p.Size * (1 + remaining * 1.6f));
                var blast = p.Kind == ParticleKind.BlastSpark;
                view.DrawLine(at - tail, at, new Color(p.Colour, remaining * (blast ? 1f : .86f)), 1.25f, true);
                Brush(view, at, Vector2.One * p.Size * (blast ? 3f : 2.4f), p.Colour, remaining * (blast ? .95f : .75f));
                if (blast)
                {
                    var head = Mathf.Max(.65f, p.Size * remaining * .56f);
                    view.DrawCircle(at, head, new Color(p.Colour.Lightened(.6f), remaining), antialiased: true);
                }
            }
        }

        foreach (var burst in _bursts)
        {
            var t = Progress(burst.Birth, burst.Life);
            var remaining = 1 - t;
            var flash = remaining * remaining;
            switch (burst.Kind)
            {
                case CombatEventKind.ProjectileFired:
                    var muzzle = burst.At + burst.Direction * (4 * burst.Size);
                    Brush(view, muzzle, Vector2.One * (39 * burst.Size), burst.Colour, flash * .73f);
                    Brush(view, burst.At, Vector2.One * (16 * burst.Size), burst.Colour.Lightened(.87f), flash);
                    view.DrawLine(burst.At - burst.Direction * 3, muzzle + burst.Direction * (11 * burst.Size),
                        new Color(burst.Colour.Lightened(.65f), flash), 1.6f, true);
                    break;
                case CombatEventKind.ProjectileImpact:
                    Brush(view, burst.At, Vector2.One * ((26 + 28 * t) * burst.Size), burst.Colour, flash * .66f);
                    Brush(view, burst.At, Vector2.One * (14 * burst.Size), burst.Colour.Lightened(.83f), flash);
                    break;
                case CombatEventKind.ExplosionActivated:
                    DrawExplosion(view, burst, t);
                    break;
            }
        }
    }

    private static void DrawExplosion(ArenaView view, Burst burst, float t)
    {
        var heat = Mathf.Max(0, 1 - t * 1.5f);
        var fireball = burst.Size * (.16f + .66f * Mathf.Sqrt(t));
        var flash = Mathf.Pow(1 - t, 4);
        Brush(view, burst.At, Vector2.One * (burst.Size * 1.35f), new Color("#ffb64f"), flash * .90f);
        Brush(view, burst.At, Vector2.One * (fireball * 1.65f), new Color("#ff802c"), heat * .83f);
        Brush(view, burst.At, Vector2.One * fireball, new Color("#ffe39c"), heat);
        Brush(view, burst.At, Vector2.One * (burst.Size * .61f), Colors.White, flash);
        Brush(view, burst.At, Vector2.One * (burst.Size * .29f), Colors.White, flash);
        var wave = 1 - t;
        view.DrawArc(burst.At, burst.Size * (.10f + t * .58f), 0, Mathf.Tau, 40,
            new Color(new Color("#ffcf90"), wave * wave * .63f), 1.5f, true);
    }

    internal void DrawDamageFlames(ArenaView view, ShipSnapshot ship, ShipGeometry geometry, Vector2 centre)
    {
        var count = DamageTier(ship);
        if (count == 0)
            return;

        var aft = -Heading(ship);
        var side = aft.Orthogonal();
        var scale = geometry.Scale;
        var severity = 1 - ship.Energy / 100f;
        var (lengthBoost, widthBoost, sway) = count switch
        {
            1 => (1f, 1f, .12f),
            2 => (1.35f, 1.25f, .18f),
            _ => (1.75f, 1.50f, .25f)
        };
        var bank = (ship.BankFrame - 8) * .5f;
        var phase = (float)(_time * 29 % (Mathf.Tau * 5)) + ship.Slot * 2.3f;
        var shake = ShakeOffset;
        for (var i = 0; i < count; i++)
        {
            var flicker = phase + i * 2.7f;
            var root = centre + scale * (aft * (5 + i * 2) + side * (8 - i * 8 + bank));
            var direction = aft.Rotated(sway * Mathf.Sin(flicker * .8f));
            var length = (8 + 14 * severity) * scale * lengthBoost * (1 + .21f * Mathf.Sin(flicker));
            var width = (4 + 5 * severity) * scale * widthBoost;
            view.DrawSetTransform(root + shake, direction.Angle());
            Brush(view, new Vector2(length * .39f, 0), new(length * 1.35f, width * 1.7f),
                new Color("#ff5418"), .87f);
            Brush(view, new Vector2(length * .34f, 0), new(length, width), new Color("#ff9a24"), 1f);
            Brush(view, new Vector2(length * .18f, 0), new(length * .62f, width * .62f),
                new Color("#fff1ab"), 1f);
        }
        view.DrawSetTransform(shake);
    }

    internal void DrawHullFeedback(ArenaView view, ShipSnapshot ship, ShipGeometry geometry, Vector2 centre)
    {
        ref var hull = ref _ships[ship.Slot];
        var hit = 1 - Progress(hull.HitAt, Settings.RecoilSeconds * 1.45f);
        if (hit <= 0 || !ship.IsActive || hull.HitSide == Vector2.Zero)
            return;
        var angle = hull.HitSide.Angle();
        var radius = (20 + 10 * (1 - hit)) * geometry.Scale;
        Brush(view, centre + hull.HitSide * (radius * .55f), Vector2.One * (31 * geometry.Scale),
            hull.HitColour, hit * hit * .48f);
        // A short impact-side ripple; this is not the launch shield or an immunity cue.
        view.DrawArc(centre, radius, angle - .73f, angle + .73f, 14,
            new Color(hull.HitColour.Lightened(.48f), hit * .68f), 1.45f, true);
    }

    internal void DrawMuzzleLight(ArenaView view, ShipSnapshot ship, ShipGeometry geometry)
    {
        if (!ship.IsActive)
            return;
        var centre = new Vector2(ship.X, ship.Y) + Pivot;
        foreach (var burst in _bursts)
        {
            if (burst.Kind != CombatEventKind.ProjectileFired || burst.At.DistanceSquaredTo(centre) > 32 * 32)
                continue;
            var fade = 1 - Progress(burst.Birth, burst.Life);
            Brush(view, burst.At, Vector2.One * (24 * geometry.Scale), burst.Colour, fade * fade * .28f);
        }
    }

    private static void Brush(ArenaView view, Vector2 centre, Vector2 size, Color colour, float alpha) =>
        DrawBrush(view, _softDisc ??= CreateBrush(48, 48, false), centre, size, colour, alpha);

    private static void DrawBrush(ArenaView view, ImageTexture texture, Vector2 centre, Vector2 size,
        Color colour, float alpha) =>
        view.DrawTextureRect(texture, new Rect2(centre - size / 2, size), false, new Color(colour, alpha));

    private static ImageTexture CreateBrush(int width, int height, bool bolt)
    {
        using var image = Image.CreateEmpty(width, height, false, Image.Format.Rgba8);
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var u = Mathf.Abs(2f * x / (width - 1) - 1);
            var v = Mathf.Abs(2f * y / (height - 1) - 1);
            var radius = bolt
                ? new Vector2(Mathf.Max(0, (u - .61f) / .39f), v).Length()
                : new Vector2(u, v).Length();
            var edge = Mathf.Max(0, 1 - radius);
            var alpha = bolt ? Mathf.SmoothStep(0, .66f, edge) : edge * edge;
            image.SetPixel(x, y, new Color(1, 1, 1, alpha));
        }
        return ImageTexture.CreateFromImage(image);
    }
}
