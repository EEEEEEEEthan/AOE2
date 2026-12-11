using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private FlowField? BuildReachabilityField(WorldScan scan)
    {
        if (scan.Villagers.Count == 0)
        {
            return null;
        }
        if (!TryFindTownCenterApproachCell(scan, out int goalX, out int goalY))
        {
            CellOf(scan.Villagers[0], out goalX, out goalY);
        }
        var field = new FlowField(Sim.Grid, Sim.Terrain, MovementDomain.Land);
        return field.Compute(Sim.Grid, goalX, goalY) ? field : null;
    }

    private bool TryFindTownCenterApproachCell(WorldScan scan, out int cellX, out int cellY)
    {
        int originX = scan.TownCenterX;
        int originY = scan.TownCenterY;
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

    private static int OccupiesType(WorldScan scan, long type) =>
        scan.CompleteCount(type) + scan.FoundationCount(type);

    private bool CanAffordBuilding(long buildingType)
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

    private bool TryPlace(List<LockstepCommand> commands, long type, WorldScan scan, FlowField? reachField)
    {
        if (!TryFindPlacement(type, scan.TownCenterX, scan.TownCenterY, reachField, out int cellX, out int cellY))
        {
            return false;
        }
        commands.Add(new LockstepCommand(
            Team, LockstepCommand.KindPlaceBuilding, cellX: cellX, cellY: cellY, aux: type));
        return true;
    }

    private bool TryFindPlacement(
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
                        && !FootprintHasUnit(type, candidateX, candidateY)
                        && FootprintHasClearance(type, candidateX, candidateY)
                        && HasBuildableAdjacentTile(type, candidateX, candidateY, reachField))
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
    private bool HasBuildableAdjacentTile(long type, int originX, int originY, FlowField? reachField)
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
                if (InsideAnyBuildingFootprint(cellX, cellY))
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
    private bool FootprintHasClearance(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (InsideAnyBuildingFootprint(cellX, cellY))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool InsideAnyBuildingFootprint(int cellX, int cellY)
    {
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
            if (state == 建筑系统.StateRuins)
            {
                continue;
            }
            long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
            CellOf(id, out int originX, out int originY);
            if (cellX >= originX && cellX < originX + BuildingTypes.SizeWidth(type)
                && cellY >= originY && cellY < originY + BuildingTypes.SizeHeight(type))
            {
                return true;
            }
        }
        return false;
    }

    private bool FootprintHasUnit(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || world.HasComponent(id, SimComponents.Building)
                || !world.HasComponent(id, SimComponents.Position))
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            if (cellX >= originX && cellX < originX + sizeWidth
                && cellY >= originY && cellY < originY + sizeHeight)
            {
                return true;
            }
        }
        return false;
    }
}
