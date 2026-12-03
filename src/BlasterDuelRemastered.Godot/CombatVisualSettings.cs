internal sealed record CombatVisualSettings
{
    internal bool Enhanced { get; init; } = true;
    internal bool MaximumDamageEffectsOnHit { get; init; }
    internal bool Shake { get; init; } = true;
    internal float LaserLength { get; init; } = 1.25f;
    internal float LaserWidth { get; init; } = .48f;
    internal float LaserGlow { get; init; } = .55f;
    internal float SmokeDensity { get; init; } = .55f;
    internal float RecoilDistance { get; init; } = 5f;
    internal float RecoilSeconds { get; init; } = .15f;
    internal float ShakeDistance { get; init; } = 4f;
    internal float ShakeSeconds { get; init; } = .30f;
}
