using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private 世界扫描 扫描世界()
    {
        var scan = new 世界扫描();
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
                    取格坐标(id, out int 节点X, out int 节点Y);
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
                扫描建筑(scan, id);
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
                    scan.村民.Add(id);
                }
                continue;
            }
            if (world.HasComponent(id, SimComponents.King))
            {
                continue;
            }
            if (world.HasComponent(id, SimComponents.Combat))
            {
                scan.军事.Add(id);
            }
        }
        if (scan.城镇中心 < 0)
        {
            用首个地基作锚点(scan);
        }
        return scan;
    }

    private void 扫描建筑(世界扫描 scan, long id)
    {
        SimWorld world = Sim.World;
        long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
        if (state == 建筑系统.StateRuins)
        {
            return;
        }
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        if (type == BuildingTypes.TownCenter && state == 建筑系统.StateComplete
            && scan.城镇中心 < 0)
        {
            scan.城镇中心 = id;
            取格坐标(id, out scan.城镇中心X, out scan.城镇中心Y);
        }
        if (type == BuildingTypes.House)
        {
            scan.房屋数 += 1;
            if (state == 建筑系统.StateFoundation)
            {
                scan.房屋地基数 += 1;
            }
        }
        if (state == 建筑系统.StateComplete)
        {
            if (!scan.完工建筑.TryGetValue(type, out List<long>? buildings))
            {
                buildings = new List<long>();
                scan.完工建筑[type] = buildings;
            }
            buildings.Add(id);
        }
        else if (state == 建筑系统.StateFoundation)
        {
            scan.地基列表.Add(id);
            scan.地基计数[type] = scan.地基数量(type) + 1;
        }
    }

    private void 用首个地基作锚点(世界扫描 scan)
    {
        foreach (long foundation in scan.地基列表)
        {
            long type = Sim.World.GetValue(
                foundation, SimComponents.Building, SimComponents.BuildingType);
            if (type != BuildingTypes.TownCenter)
            {
                continue;
            }
            scan.城镇中心 = foundation;
            取格坐标(foundation, out scan.城镇中心X, out scan.城镇中心Y);
            return;
        }
    }
}
