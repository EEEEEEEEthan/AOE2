using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private WorldScan ScanWorld()
    {
        var scan = new WorldScan();
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (world.HasComponent(id, SimComponents.ResourceNode))
            {
                if (world.GetValue(id, SimComponents.ResourceNode, SimComponents.Remaining) > 0
                    && world.GetValue(id, SimComponents.ResourceNode, SimComponents.NodeType)
                        == GameSim.ResourceFood)
                {
                    CellOf(id, out int 节点X, out int 节点Y);
                    if (Sim.Terrain.IsWater(节点X, 节点Y))
                    {
                        scan.水域食物节点数 += 1;
                    }
                }
                continue;
            }
            if (!world.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != Team)
            {
                continue;
            }
            if (world.HasComponent(id, SimComponents.Building))
            {
                ScanBuilding(scan, id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Transport))
            {
                scan.运输船.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Trade))
            {
                scan.贸易单位.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Monk))
            {
                scan.僧侣.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Gather))
            {
                if (Traversal.DomainOf(world, id) == MovementDomain.Water)
                {
                    scan.渔船.Add(id);
                }
                else
                {
                    scan.Villagers.Add(id);
                }
                continue;
            }
            if (world.HasComponent(id, SimComponents.Combat))
            {
                scan.Military.Add(id);
            }
        }
        if (scan.TownCenter < 0)
        {
            UseFirstFoundationAsAnchor(scan);
        }
        return scan;
    }

    private void ScanBuilding(WorldScan scan, long id)
    {
        SimWorld world = Sim.World;
        long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
        if (state == 建筑系统.StateRuins)
        {
            return;
        }
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        if (type == BuildingTypes.TownCenter && state == 建筑系统.StateComplete
            && scan.TownCenter < 0)
        {
            scan.TownCenter = id;
            CellOf(id, out scan.TownCenterX, out scan.TownCenterY);
        }
        if (type == BuildingTypes.House)
        {
            scan.HouseCount += 1;
            if (state == 建筑系统.StateFoundation)
            {
                scan.HouseFoundationCount += 1;
            }
        }
        if (state == 建筑系统.StateComplete)
        {
            if (!scan.CompleteBuildings.TryGetValue(type, out List<long>? buildings))
            {
                buildings = new List<long>();
                scan.CompleteBuildings[type] = buildings;
            }
            buildings.Add(id);
        }
        else if (state == 建筑系统.StateFoundation)
        {
            scan.Foundations.Add(id);
            scan.FoundationCounts[type] = scan.FoundationCount(type) + 1;
        }
    }

    private void UseFirstFoundationAsAnchor(WorldScan scan)
    {
        foreach (long foundation in scan.Foundations)
        {
            long type = Sim.World.GetValue(
                foundation, SimComponents.Building, SimComponents.BuildingType);
            if (type != BuildingTypes.TownCenter)
            {
                continue;
            }
            scan.TownCenter = foundation;
            CellOf(foundation, out scan.TownCenterX, out scan.TownCenterY);
            return;
        }
    }
}
