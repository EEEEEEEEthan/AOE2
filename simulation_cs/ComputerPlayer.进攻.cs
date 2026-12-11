using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void 规划进攻(List<LockstepCommand> commands, 世界扫描 scan, long turn)
    {
        if (scan.军事.Count == 0)
        {
            return;
        }
        if (!_进攻中)
        {
            if (scan.军事.Count < _档案.进攻兵力阈值
                || turn < _档案.首次进攻回合)
            {
                return;
            }
            _进攻中 = true;
            _目标X = -1;
            _目标Y = -1;
        }
        if (!尝试寻找进攻目标(scan, out int targetX, out int targetY))
        {
            return;
        }
        bool targetChanged = targetX != _目标X || targetY != _目标Y;
        foreach (long unit in scan.军事)
        {
            if (Sim.World.HasComponent(unit, SimComponents.AttackTarget))
            {
                continue;
            }
            if (!targetChanged && 正进攻移动至(unit, targetX, targetY))
            {
                continue;
            }
            commands.Add(new LockstepCommand(
                Team, LockstepCommand.KindAttackMove, entity: unit,
                cellX: targetX, cellY: targetY));
        }
        _目标X = targetX;
        _目标Y = targetY;
    }

    private bool 尝试寻找进攻目标(世界扫描 scan, out int targetX, out int targetY)
    {
        SimWorld world = Sim.World;
        VisionGrid? vision = Sim.VisionFor(Team);
        int anchorX = scan.城镇中心X;
        int anchorY = scan.城镇中心Y;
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
            取格坐标(id, out int cellX, out int cellY);
            if (vision != null && !vision.VisibleAt(cellX, cellY))
            {
                continue;
            }
            long distance = 距离平方(cellX, cellY, anchorX, anchorY);
            bool isBuilding = world.HasComponent(id, SimComponents.Building);
            if (!isBuilding && world.HasComponent(id, SimComponents.Combat)
                && distance <= 防御半径格数 * 防御半径格数)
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
            return 尝试寻找邻近格(defendX, defendY, out targetX, out targetY);
        }
        if (closestEnemy >= 0)
        {
            return 尝试寻找邻近格(enemyX, enemyY, out targetX, out targetY);
        }
        if (!尝试寻找敌方锚点(scan, out int fallbackX, out int fallbackY))
        {
            targetX = 0;
            targetY = 0;
            return false;
        }
        return 尝试寻找邻近格(fallbackX, fallbackY, out targetX, out targetY);
    }

    /// <summary>目标格可能落在建筑占地内而不可达，改为取最近的可站立邻格。</summary>
    private bool 尝试寻找邻近格(int targetX, int targetY, out int cellX, out int cellY)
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

    private bool 尝试寻找敌方锚点(世界扫描 scan, out int anchorX, out int anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        if (_敌方起点X.Length == 0)
        {
            anchorX = Sim.Grid.Width / 2;
            anchorY = Sim.Grid.Height / 2;
            return true;
        }
        long bestDistance = long.MaxValue;
        int bestIndex = -1;
        for (int index = 0; index < _敌方起点X.Length; index++)
        {
            long distance = 距离平方(
                scan.城镇中心X, scan.城镇中心Y, _敌方起点X[index], _敌方起点Y[index]);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = index;
            }
        }
        anchorX = _敌方起点X[bestIndex];
        anchorY = _敌方起点Y[bestIndex];
        return true;
    }

    private bool 正进攻移动至(long unit, int cellX, int cellY)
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
