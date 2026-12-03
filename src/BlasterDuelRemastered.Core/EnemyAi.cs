namespace BlasterDuelRemastered.Core;

public readonly record struct AiDecisionState(int? TargetSlot, bool IsRallying, float TargetX, float TargetY);

internal sealed class EnemyAi(int slot, Func<uint> draw, ArenaRules? arena = null)
{
    private int _targetSlot = -1;
    private float _aim = -1, _targetX = -1, _targetY = -1;
    private bool _rallying, _shoot;
    private bool _noTarget = true, _refresh = true;
    private int _duration = 2;
    private PlayerCommand _turn;

    internal AiDecisionState State =>
        new(_targetSlot >= 0 ? _targetSlot : null, _rallying, _targetX, _targetY);

    internal PlayerCommand Decide(ReadOnlySpan<ShipState> ships, int durationChecks, int fallbackTrials)
    {
        var ship = ships[slot];
        var bounds = ship.Bounds;
        const int arrivalMargin = 20;
        if (_rallying && _targetX >= bounds.Left - arrivalMargin && _targetX <= bounds.Right + arrivalMargin &&
            _targetY >= bounds.Top - arrivalMargin && _targetY <= bounds.Bottom + arrivalMargin)
        {
            ResetTarget();
            Rally();
        }

        for (var check = 0; check < durationChecks; check++)
        {
            if (_duration > 0)
                _duration--;
            else
                _refresh = true;
        }

        if (!ship.IsActive)
            return default;

        if (_noTarget || _refresh)
        {
            var choice = draw() % 3;
            _duration = 30;
            _targetSlot = choice == 1 ? -1 : Nearest(ships, slot);
            _rallying = _targetSlot < 0;
            if (_rallying)
                Rally();
            _noTarget = _refresh = false;
        }

        if (!_rallying)
        {
            var enemy = ships[_targetSlot];
            if (!enemy.IsActive)
            {
                ResetTarget();
                Rally();
            }
            else if (ship.Y < ArenaRules.UpperChaseBreakY || ship.Y > ArenaRules.LowerChaseBreakY)
            {
                ResetTarget();
                var radius = ArenaRules.NearbyRallyXRadius;
                var upper = ship.Y < ArenaRules.UpperChaseBreakY;
                Rally((int)(ship.X - radius), (int)(ship.X + radius),
                    upper ? ArenaRules.UpperBreakRallyMinY : ArenaRules.LowerBreakRallyMinY,
                    upper ? ArenaRules.UpperBreakRallyMaxYExclusive : ArenaRules.LowerBreakRallyMaxYExclusive);
            }
            else
            {
                _targetX = enemy.X;
                _targetY = enemy.Y;
            }
        }

        if (!_noTarget)
            Steer(ship);

        var fire = _shoot;
        if (!_shoot)
        {
            // Consume both trials when legacy deadlines coalesce, even after a success.
            for (var trial = 0; trial < fallbackTrials; trial++)
                fire |= draw() % 15 == 0;
        }
        return _turn with { Fire = fire };
    }

    private static int Nearest(ReadOnlySpan<ShipState> ships, int self)
    {
        var nearest = -1;
        var minimum = float.PositiveInfinity;
        for (var index = 0; index < ships.Length; index++)
        {
            if (index == self || !ships[index].IsActive)
                continue;
            var dx = ships[index].X - ships[self].X;
            var dy = ships[index].Y - ships[self].Y;
            var distance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (distance < minimum)
            {
                nearest = index;
                minimum = distance;
            }
        }
        return nearest;
    }

    private void ResetTarget()
    {
        _targetSlot = -1;
        _targetX = _targetY = _aim = -1;
        _noTarget = _refresh = true;
        _shoot = false;
        _turn = default;
        // The original target reset leaves duration alone.
    }

    private void Rally() => Rally(0, (arena ?? ArenaRules.Legacy).Width, ArenaRules.RallyMinY, ArenaRules.RallyMaxYExclusive);

    private void Rally(int minX, int maxX, int minY, int maxY)
    {
        if (arena == ArenaRules.Widescreen)
        {
            minX = Math.Clamp(minX, 0, arena.Width - 1);
            maxX = Math.Clamp(maxX, minX + 1, arena.Width);
        }
        _rallying = true;
        _targetX = minX + (int)(draw() % (uint)(maxX - minX));
        _targetY = minY + (int)(draw() % (uint)(maxY - minY));
    }

    private void Steer(ShipState ship)
    {
        var dx = _targetX - ship.X;
        var dy = _targetY - ship.Y;
        var candidate = (float)(Math.Atan(dy / dx) * (180.0 / 3.14159));
        if (dx < 0 && dy != 0)
            candidate += 180;
        else if (dx > 0 && dy < 0)
            candidate += 360;
        if (float.IsFinite(candidate) && Math.Abs((int)(candidate - _aim)) >= 5)
            _aim = candidate;

        var heading = (int)ship.Heading % 360;
        var target = (int)_aim % 360;
        _aim = target;
        var error = heading - target;
        if (heading < 180 && target >= 180 + heading)
            error += 360;
        else if (target < 180 && heading >= 180 + target)
            error -= 360;
        _turn = new(error > 50, error < -50, false);
        if (_turn.TurnLeft || _turn.TurnRight)
            _shoot = false;
        else if (!_rallying)
            _shoot = true;
    }
}
