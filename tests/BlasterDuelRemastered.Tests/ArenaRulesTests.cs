using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class ArenaRulesTests
{
    private static ArenaRules Arena => ArenaRules.Legacy;

    [Fact]
    public void WidescreenAlignsWrapFireProjectilesAndFlyoutWithStageEdges()
    {
        var stage = ArenaRules.Widescreen;
        Assert.Equal((1366, 768), (stage.Width, stage.Height));
        Assert.Equal(0.25f, stage.WrapShipX(1366.25f));
        Assert.Equal(1365.75f, stage.WrapShipX(-0.25f));
        Assert.Equal(1200f, stage.WrapShipX(1200f));
        Assert.True(stage.CanFireAt(1200));
        Assert.False(stage.CanFireAt(1356));
        Assert.True(stage.IsProjectileInPlay(1365.75f, 600));
        Assert.False(stage.IsProjectileInPlay(1366, 600));
        Assert.False(stage.HasReachedFlyoutEdge(1365.75f));
        Assert.True(stage.HasReachedFlyoutEdge(1366));
    }

    [Fact]
    public void WidescreenLeagueSpreadsSpawnsAndRetainsThemAcrossRestart()
    {
        var session = new MatchSession(new RoundRoster(1), arena: ArenaRules.Widescreen);
        float[] expected = [93, 309, 525, 741, 957, 1173];
        Assert.Equal(expected, session.Snapshot.Round.Ships.Select(ship => ship.X));
        Assert.True(session.RestartRound(LaunchMode.ManualForHumanSlots, ShipGeometry.Legacy));
        Assert.Equal(expected, session.Snapshot.Round.Ships.Select(ship => ship.X));
    }

    [Fact]
    public void LegacyArenaKeepsLogicalDimensionsAndAllSixSpawns()
    {
        Assert.Equal(1024, Arena.Width);
        Assert.Equal(768, Arena.Height);
        Assert.Equal(new[] { 70, 232, 394, 556, 718, 880 },
            Enumerable.Range(0, ArenaRules.ShipSlotCount).Select(ArenaRules.SpawnX));
        Assert.Equal(750, ArenaRules.SpawnY);
        Assert.Equal(270, ArenaRules.SpawnHeading);
    }

    [Theory]
    [InlineData(-50.25f, 1024f)]
    [InlineData(-50f, -50f)]
    [InlineData(1049f, 1049f)]
    [InlineData(1049.25f, -40f)]
    public void WrapUsesStrictAsymmetricThresholds(float x, float expected) =>
        Assert.Equal(expected, Arena.WrapShipX(x));

    [Theory]
    [InlineData(-0.25f, false, true)]
    [InlineData(-0.25f, true, true)]
    [InlineData(0f, true, false)]
    [InlineData(660f, true, false)]
    [InlineData(660.25f, true, true)]
    [InlineData(660.25f, false, false)]
    public void CrashUsesStrictThresholdsAndShipActivity(float y, bool isActive, bool expected) =>
        Assert.Equal(expected, ArenaRules.IsBoundaryCrash(y, isActive));

    [Theory]
    [InlineData(10f, false)]
    [InlineData(10.25f, true)]
    [InlineData(1013.75f, true)]
    [InlineData(1014f, false)]
    public void FireHasSeparateStrictHorizontalBounds(float x, bool expected) =>
        Assert.Equal(expected, ArenaRules.IsWithinFireBounds(x));

    [Theory]
    [InlineData(0f, 100f, false)]
    [InlineData(1024f, 100f, false)]
    [InlineData(100f, 0f, false)]
    [InlineData(100f, 700f, false)]
    [InlineData(0.25f, 0.25f, true)]
    [InlineData(1023.75f, 699.75f, true)]
    public void ProjectileAnchorUsesStrictInPlayBounds(float x, float y, bool expected) =>
        Assert.Equal(expected, Arena.IsProjectileInPlay(x, y));

    [Fact]
    public void GroundRallyAndFlyoutKeepTheirOwnConstants()
    {
        Assert.Equal(690, ArenaRules.ProjectileGroundY);
        Assert.Equal((200, 600), (ArenaRules.RallyMinY, ArenaRules.RallyMaxYExclusive));
        Assert.Equal((50, 550), (ArenaRules.UpperChaseBreakY, ArenaRules.LowerChaseBreakY));
        Assert.Equal(300, ArenaRules.NearbyRallyXRadius);
        Assert.Equal((300, 500), (ArenaRules.UpperBreakRallyMinY, ArenaRules.UpperBreakRallyMaxYExclusive));
        Assert.Equal((200, 400), (ArenaRules.LowerBreakRallyMinY, ArenaRules.LowerBreakRallyMaxYExclusive));
        Assert.Equal((-100, 100, 50), (ArenaRules.FlyoutStartX, ArenaRules.FirstFlyoutY, ArenaRules.FlyoutSpacingY));
        Assert.False(Arena.HasReachedFlyoutEdge(1023.75f));
        Assert.True(Arena.HasReachedFlyoutEdge(1024f));
    }
}
