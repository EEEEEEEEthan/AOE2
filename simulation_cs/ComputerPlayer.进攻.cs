using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void PlanAttack(List<LockstepCommand> commands, WorldScan scan, long turn)
    {
        if (scan.Military.Count == 0)
        {
            return;
        }
        if (!_attacking)
        {
            if (scan.Military.Count < _profile.AttackThreshold
                || turn < _profile.FirstAttackTurn)
            {
                return;
            }
            _attacking = true;
            _targetX = -1;
            _targetY = -1;
        }
        if (!TryFindAttackTarget(scan, out int targetX, out int targetY))
        {
            return;
        }
        bool targetChanged = targetX != _targetX || targetY != _targetY;
        foreach (long unit in scan.Military)
        {
            if (Sim.World.HasComponent(unit, SimComponents.AttackTarget))
            {
                continue;
            }
            if (!targetChanged && IsMarchingTo(unit, targetX, targetY))
            {
                continue;
            }
            commands.Add(new LockstepCommand(
                Team, LockstepCommand.KindAttackMove, entity: unit,
                cellX: targetX, cellY: targetY));
        }
        _targetX = targetX;
        _targetY = targetY;
    }

    private bool TryFindAttackTarget(WorldScan scan, out int targetX, out int targetY)
    {
        SimWorld world = Sim.World;
        VisionGrid? vision = Sim.VisionFor(Team);
        int anchorX = scan.TownCenterX;
        int anchorY = scan.TownCenterY;
        long defendUnit = -1;
        long defendDistance = long.MaxValue;
        int defendX = 0;
        int defendY = 0;
        long enemyDistance = long.MaxValue;
        int enemyX = 0;
        int enemyY = 0;
        long closestEnemy = -1;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Team)
                || !world.HasComponent(id, SimComponents.Position)
                || !world.HasComponent(id, SimComponents.Health))
            {
                continue;
            }
            long owner = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            if (owner == Team || owner == GameSim.GaiaTeam)
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            if (vision != null && !vision.VisibleAt(cellX, cellY))
            {
                continue;
            }
            long distance = DistanceSquared(cellX, cellY, anchorX, anchorY);
            bool isBuilding = world.HasComponent(id, SimComponents.Building);
            if (!isBuilding && world.HasComponent(id, SimComponents.Combat)
                && distance <= DefenseRadiusCells * DefenseRadiusCells)
            {
                if (distance < defendDistance || (distance == defendDistance
                    && (defendUnit < 0 || id < defendUnit)))
                {
                    defendDistance = distance;
                    defendUnit = id;
                    defendX = cellX;
                    defendY = cellY;
                }
            }
            if (distance < enemyDistance || (distance == enemyDistance
                && (closestEnemy < 0 || id < closestEnemy)))
            {
                enemyDistance = distance;
                closestEnemy = id;
                enemyX = cellX;
                enemyY = cellY;
            }
        }
        if (defendUnit >= 0)
        {
            return TryApproachCell(defendX, defendY, out targetX, out targetY);
        }
        if (closestEnemy >= 0)
        {
            return TryApproachCell(enemyX, enemyY, out targetX, out targetY);
        }
        if (!TryFindEnemyAnchor(scan, out int fallbackX, out int fallbackY))
        {
            targetX = 0;
            targetY = 0;
            return false;
        }
        return TryApproachCell(fallbackX, fallbackY, out targetX, out targetY);
    }

    /// <summary>目标格可能落在建筑占地内而不可达，改为取最近的可站立邻格。</summary>
    private bool TryApproachCell(int targetX, int targetY, out int cellX, out int cellY)
    {
        if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, targetX, targetY, MovementDomain.Land))
        {
            cellX = targetX;
            cellY = targetY;
            return true;
        }
        for (int radius = 1; radius <= 10; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int candidateX = targetX + offsetX;
                    int candidateY = targetY + offsetY;
                    if (Traversal.CellPassable(
                        Sim.Grid, Sim.Terrain, candidateX, candidateY, MovementDomain.Land))
                    {
                        cellX = candidateX;
                        cellY = candidateY;
                        return true;
                    }
                }
            }
        }
        cellX = targetX;
        cellY = targetY;
        return false;
    }

    private bool TryFindEnemyAnchor(WorldScan scan, out int anchorX, out int anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        if (_enemyStartX.Length == 0)
        {
            anchorX = Sim.Grid.Width / 2;
            anchorY = Sim.Grid.Height / 2;
            return true;
        }
        long bestDistance = long.MaxValue;
        int bestIndex = -1;
        for (int index = 0; index < _enemyStartX.Length; index++)
        {
            long distance = DistanceSquared(
                scan.TownCenterX, scan.TownCenterY, _enemyStartX[index], _enemyStartY[index]);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = index;
            }
        }
        anchorX = _enemyStartX[bestIndex];
        anchorY = _enemyStartY[bestIndex];
        return true;
    }

    private bool IsMarchingTo(long unit, int cellX, int cellY)
    {
        SimWorld world = Sim.World;
        if (!world.HasComponent(unit, SimComponents.Order))
        {
            return false;
        }
        if (world.GetValue(unit, SimComponents.Order, SimComponents.OrderType)
            != OrderSystem.TypeAttackMove)
        {
            return false;
        }
        return world.GetValue(unit, SimComponents.Order, SimComponents.TargetX) == cellX
            && world.GetValue(unit, SimComponents.Order, SimComponents.TargetY) == cellY;
    }
}
