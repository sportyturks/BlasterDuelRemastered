using BlasterDuelRemastered.Core;

namespace BlasterDuelRemastered.Tests;

public class EnemyAiTests
{
    [Fact]
    public void NearestIgnoresInactiveAndSelfBreaksTiesBySlotAndDoesNotWrap()
    {
        var (round, draw, ai) = Setup(2, 1, 1);
        Place(round, 5, 25, 300);
        Place(round, 0, 1000, 300);
        Place(round, 1, 24, 300).IsActive = false;
        Place(round, 2, 125, 300);
        Place(round, 3, 25, 400);
        Assert.True(ai.Decide(Ships(round), 0, 2).Fire);
        Assert.Equal(2, ai.State.TargetSlot);
        Assert.Equal(1, draw.Count);
    }

    [Theory]
    [InlineData(300, 310, 55, false, false, true)]
    [InlineData(300, 310, 56, true, false, false)]
    [InlineData(300, 310, -45, false, false, true)]
    [InlineData(300, 310, -46, false, true, false)]
    [InlineData(300, 310, 359, false, false, true)]
    [InlineData(300, 310, 315, false, false, true)]
    [InlineData(300, 310, 314, false, true, false)]
    [InlineData(100, 300, 0, false, false, true)] // Left-axis aim is zero; the -1 sentinel is retained.
    public void SteeringUsesSignedRemainderAndStrictDeadband(float targetX, float targetY, float heading,
        bool left, bool right, bool fire)
    {
        var (round, _, ai) = Setup(0);
        Place(round, 5, 200, 300, heading);
        Place(round, 0, targetX, targetY);
        Assert.Equal(new PlayerCommand(left, right, fire), ai.Decide(Ships(round), 0, 0));
    }

    [Fact]
    public void AimRetainsLastAngleForCoincidentTargets()
    {
        var (round, _, ai) = Setup(0);
        Place(round, 5, 200, 300, 55);
        var target = Place(round, 0, 300, 310);
        var ships = Ships(round);
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        target.X = 200;
        target.Y = 300;
        Assert.True(ai.Decide(ships, 0, 0).Fire);

        var (otherRound, _, firstAim) = Setup(0);
        Place(otherRound, 5, 200, 300, 50);
        Place(otherRound, 0, 200, 300);
        Assert.True(firstAim.Decide(Ships(otherRound), 0, 0).TurnLeft); // 50 - (-1) is 51.
    }

    [Fact]
    public void AimThresholdDoesNotAdoptSmallChanges()
    {
        var (round, _, ai) = Setup(0);
        Place(round, 5, 200, 300, -42);
        var target = Place(round, 0, 300, 310);
        var ships = Ships(round);
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        target.Y = 316; // A four-degree change would make the heading error -51.
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        target.Y = 318;
        Assert.True(ai.Decide(ships, 0, 0).TurnRight);
    }

    [Theory]
    [InlineData(49, 300, true)]
    [InlineData(50, 0, false)]
    [InlineData(550, 0, false)]
    [InlineData(551, 200, true)]
    public void ChaseBreakUsesStrictBoundariesAndUnclampedTruncatedX(float y, int rallyY, bool breaks)
    {
        var (round, draw, ai) = Setup(0, 0, 0);
        Place(round, 5, 20.25f, y);
        Place(round, 0, 600, 300);
        ai.Decide(Ships(round), 0, 0);
        Assert.Equal(breaks, ai.State.IsRallying);
        if (breaks)
            Assert.Equal(new AiDecisionState(null, true, -279, rallyY), ai.State);
        Assert.Equal(breaks ? 3 : 1, draw.Count);
    }

    [Fact]
    public void ArrivalUsesInclusiveExpandedStoredBoundsAndDrawsBeforeImmediateRefresh()
    {
        var (round, draw, ai) = Setup(1, 191, 91, 13, 14, 1, 777, 399);
        var ship = Place(round, 5, 200, 300);
        var ships = Ships(round);
        var edgeX = ship.Bounds.Left - 20;
        var edgeY = ship.Bounds.Top - 20;
        Assert.Equal((191, 291), (edgeX, edgeY));
        ai.Decide(ships, 0, 0);
        Assert.Equal(new AiDecisionState(null, true, edgeX, edgeY), ai.State);
        ai.Decide(ships, 0, 0);
        Assert.Equal(8, draw.Count);
        Assert.Equal(new AiDecisionState(null, true, 777, 599), ai.State);
    }

    [Fact]
    public void ExpiryRequestsRefreshOnCheckAfterZeroIncludingWhileLaunching()
    {
        var (round, draw, ai) = Setup(0, 1, 600, 100);
        var ship = Place(round, 5, 200, 300);
        Place(round, 0, 350, 300);
        var ships = Ships(round);
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        ship.IsActive = false;
        Assert.Equal(default, ai.Decide(ships, 30, 2));
        ship.IsActive = true;
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        ship.IsActive = false;
        Assert.Equal(default, ai.Decide(ships, 1, 2));
        Assert.Equal(1, draw.Count);
        ship.IsActive = true;
        Assert.True(ai.Decide(ships, 0, 2).Fire); // Rally in deadband retains the original shoot flag.
        Assert.Equal(new AiDecisionState(null, true, 600, 300), ai.State);
        Assert.Equal(4, draw.Count);
    }

    [Fact]
    public void LosingEnemyRalliesBeforeTheFollowingDecisionRetargets()
    {
        var (round, draw, ai) = Setup(0, 700, 300, 15, 2);
        Place(round, 5, 200, 300);
        var target = Place(round, 0, 350, 300);
        var ships = Ships(round);
        ai.Decide(ships, 0, 0);
        target.IsActive = false;
        Place(round, 1, 450, 300);
        Assert.Equal(new PlayerCommand(false, false, true), ai.Decide(ships, 0, 1));
        Assert.Equal(new AiDecisionState(null, true, 700, 500), ai.State);
        Assert.Equal(4, draw.Count);
        Assert.True(ai.Decide(ships, 0, 0).Fire);
        Assert.Equal(1, ai.State.TargetSlot);
    }

    internal static (RoundSimulation Round, Script Draw, EnemyAi Ai) Setup(params uint[] values)
    {
        var draw = new Script(values);
        return (new RoundSimulation(1, geometry: ShipGeometry.Legacy), draw, new EnemyAi(5, draw.Next));
    }

    internal static ShipState[] Ships(RoundSimulation round) =>
        Enumerable.Range(0, RoundRoster.ShipCount).Select(round.ShipAt).ToArray();

    internal static ShipState Place(RoundSimulation round, int slot, float x, float y, float heading = 0)
    {
        var ship = round.ShipAt(slot);
        ship.AuthorizeLaunch();
        ship.X = x;
        ship.Y = y;
        ship.Heading = heading;
        ship.IsActive = ship.LaunchInitialized = true;
        ship.LegacySpeed = 6;
        ship.RefreshBounds();
        return ship;
    }

    internal sealed class Script(params uint[] values)
    {
        internal int Count { get; private set; }
        internal uint Next() => values[Count++];
    }
}
