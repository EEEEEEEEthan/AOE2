using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private FlowField? 构建可达域(世界扫描 scan)
    {
        if (scan.村民.Count == 0)
        {
            return null;
        }
        if (!尝试寻找城镇中心邻近格(scan, out int goalX, out int goalY))
        {
            取格坐标(scan.村民[0], out goalX, out goalY);
        }
        var field = new FlowField(Sim.Grid, Sim.Terrain, MovementDomain.Land);
        return field.Compute(Sim.Grid, goalX, goalY) ? field : null;
    }

    private bool 尝试寻找城镇中心邻近格(世界扫描 scan, out int cellX, out int cellY)
    {
        int originX = scan.城镇中心X;
        int originY = scan.城镇中心Y;
        int sizeWidth = BuildingTypes.SizeWidth(BuildingTypes.TownCenter);
        int sizeHeight = BuildingTypes.SizeHeight(BuildingTypes.TownCenter);
        for (int cell = originY - 1; cell <= originY + sizeHeight; cell++)
        {
            for (int column = originX - 1; column <= originX + sizeWidth; column++)
            {
                bool insideFootprint = column >= originX && column < originX + sizeWidth
                    && cell >= originY && cell < originY + sizeHeight;
                if (insideFootprint)
                {
                    continue;
                }
                if (Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, column, cell, MovementDomain.Land))
                {
                    cellX = column;
                    cellY = cell;
                    return true;
                }
            }
        }
        cellX = originX;
        cellY = originY;
        return false;
    }

    private static int 占用类型数(世界扫描 scan, long type) =>
        scan.完工数量(type) + scan.地基数量(type);

    private bool 建筑资源足够(long buildingType)
    {
        ResourceCost cost = BuildingTypes.Cost(buildingType);
        for (long kind = 0; kind < 4; kind++)
        {
            if (Sim.Resource(Team, kind) < cost.AmountOf(kind))
            {
                return false;
            }
        }
        return true;
    }

    private bool 尝试放置(List<LockstepCommand> commands, long type, 世界扫描 scan, FlowField? reachField)
    {
        if (!尝试寻找放置点(type, scan.城镇中心X, scan.城镇中心Y, reachField, out int cellX, out int cellY))
        {
            return false;
        }
        commands.Add(new LockstepCommand(
            Team, LockstepCommand.KindPlaceBuilding, cellX: cellX, cellY: cellY, aux: type));
        return true;
    }

    private bool 尝试寻找放置点(
        long type, int centerX, int centerY, FlowField? reachField, out int cellX, out int cellY)
    {
        for (int radius = 2; radius <= 16; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int candidateX = centerX + offsetX;
                    int candidateY = centerY + offsetY;
                    if (建筑系统.CanPlace(Sim.World, Sim.Grid, Sim.Terrain, type, candidateX, candidateY, Team)
                        && !占地内有单位(type, candidateX, candidateY)
                        && 占地留有间隙(type, candidateX, candidateY)
                        && 有可建造邻格(type, candidateX, candidateY, reachField))
                    {
                        cellX = candidateX;
                        cellY = candidateY;
                        return true;
                    }
                }
            }
        }
        cellX = 0;
        cellY = 0;
        return false;
    }

    /// <summary>地基外圈至少要有 1 格陆地可站立且不被其它建筑占地，否则村民永远贴不到边、无法完工。</summary>
    private bool 有可建造邻格(long type, int originX, int originY, FlowField? reachField)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                bool insideFootprint = cellX >= originX && cellX < originX + sizeWidth
                    && cellY >= originY && cellY < originY + sizeHeight;
                if (insideFootprint)
                {
                    continue;
                }
                if (!Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Land))
                {
                    continue;
                }
                if (位于任一建筑占地(cellX, cellY))
                {
                    continue;
                }
                if (reachField != null && !reachField.Reachable(cellX, cellY))
                {
                    continue;
                }
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 新建筑占地（含外扩 1 格）不得与任何现存建筑相邻，强制建筑之间留出一条通道。
    /// 否则一排地基会把资源区与城镇中心之间的走廊封死，村民出不去也回不来。
    /// </summary>
    private bool 占地留有间隙(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (位于任一建筑占地(cellX, cellY))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool 位于任一建筑占地(int cellX, int cellY)
    {
        foreach (建筑占地记录 记录 in _当前索引!.建筑占地列表)
        {
            if (cellX >= 记录.格X
                && cellX < 记录.格X + BuildingTypes.SizeWidth(记录.建筑类型)
                && cellY >= 记录.格Y
                && cellY < 记录.格Y + BuildingTypes.SizeHeight(记录.建筑类型))
            {
                return true;
            }
        }
        return false;
    }

    private bool 占地内有单位(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        foreach (位置占用记录 记录 in _当前索引!.位置占用列表)
        {
            if (记录.格X >= originX && 记录.格X < originX + sizeWidth
                && 记录.格Y >= originY && 记录.格Y < originY + sizeHeight)
            {
                return true;
            }
        }
        return false;
    }
}
