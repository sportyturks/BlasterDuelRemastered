using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class ShipGeometryTests
{
    [Theory]
    [InlineData(true, 0.60f, 36, 27, 18, 15.6f, 118, 217, 139, 237)]
    [InlineData(false, 1f, 60, 45, 30, 26, 111, 211, 145, 245)]
    public void PresetsScaleDimensionsAndBoundsAroundTheSamePivot(bool remastered, float scale,
        float width, float height, float pivotX, float pivotY, int left, int top, int right, int bottom)
    {
        var geometry = remastered ? ShipGeometry.Remastered : ShipGeometry.Legacy;
        Assert.Equal(scale, geometry.Scale);
        Assert.Equal(width, geometry.Width);
        Assert.Equal(height, geometry.Height);
        Assert.Equal(pivotX, geometry.PivotX);
        Assert.Equal(pivotY, geometry.PivotY, 0.0001f);

        var ship = new ShipState(0, geometry: geometry) { X = 100, Y = 200 };
        ship.RefreshBounds();
        Assert.Equal(new CollisionBounds(left, top, right, bottom), ship.Bounds);
    }

    [Fact]
    public void GeometrySelectionDoesNotChangeSpawnOrManualFlight()
    {
        var remastered = new RoundSimulation(1, LaunchMode.ManualForHumanSlots);
        var legacy = new RoundSimulation(1, LaunchMode.ManualForHumanSlots, geometry: ShipGeometry.Legacy);
        Assert.Same(ShipGeometry.Remastered, remastered.Snapshot.Geometry);
        Assert.Same(ShipGeometry.Legacy, legacy.Snapshot.Geometry);
        Assert.Equal(legacy.Snapshot.Ships.Select(WithoutBounds), remastered.Snapshot.Ships.Select(WithoutBounds));

        for (var tick = 0; tick < 240; tick++)
        {
            var input = new TickInput(new(tick > 80, false, tick % 31 > 5), default, default, default);
            // Flight comparison has no weapon input after activating.
            if (tick >= 72)
                input = input with { Slot0 = input.Slot0 with { Fire = false } };
            Assert.Equal(legacy.Step(input).Ships.Select(WithoutBounds), remastered.Step(input).Ships.Select(WithoutBounds));
        }

    }

    private static ShipSnapshot WithoutBounds(ShipSnapshot ship) => ship with { Bounds = default };
}
