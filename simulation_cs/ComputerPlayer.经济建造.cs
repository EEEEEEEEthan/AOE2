using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void 规划经济(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (scan.城镇中心 < 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        // 为民用单位预留人口：水图留渔船/运输船，陆图留贸易车与僧侣，避免村民把额度占满。
        int 预留人口 = 0;
        if (Difficulty >= AiDifficulty.普通)
        {
            if (scan.贸易单位.Count == 0)
            {
                预留人口 += 1;
            }
            if (scan.僧侣.Count == 0)
            {
                预留人口 += 1;
            }
        }
        if (scan.水域食物节点数 > 0)
        {
            预留人口 += 3;
        }
        int 村民目标 = Math.Max(3, _档案.目标村民数 - 预留人口);
        bool 可训练村民 = scan.村民.Count < 村民目标
            && Sim.Resource(Team, GameSim.ResourceFood)
                >= UnitDefs.Cost(UnitDefs.Villager).AmountOf(GameSim.ResourceFood)
            && Sim.CanSpawnPopulation(Team, 1)
            && 队列总数(world, scan.城镇中心) < 1;
        if (可训练村民)
        {
            commands.Add(训练指令(scan.城镇中心, UnitDefs.Villager));
        }
    }

    /// <summary>每个决策回合最多落一座地基：兵营最优先，其次补房屋，再按阶梯铺经济/军事/防御/攻城建筑。</summary>
    private void 规划建造(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (scan.城镇中心 < 0)
        {
            return;
        }
        FlowField? reachField = null;
        FlowField? Reach()
        {
            reachField ??= 构建可达域(scan);
            return reachField;
        }
        if (占用类型数(scan, BuildingTypes.Barracks) == 0
            && 建筑资源足够(BuildingTypes.Barracks)
            && 尝试放置(commands, BuildingTypes.Barracks, scan, Reach()))
        {
            return;
        }
        bool needsHouse = !Sim.IsResearched(Team, TechCatalog.TechCivMongolsNomads)
            && scan.房屋地基数 == 0
            && scan.房屋数 < 最大房屋数
            && Sim.PopulationCap(Team) - Sim.PopulationUsed(Team) <= _档案.房屋余量;
        if (needsHouse
            && 建筑资源足够(BuildingTypes.House)
            && 尝试放置(commands, BuildingTypes.House, scan, Reach()))
        {
            return;
        }
        // 水图优先起码头，好尽早开渔业与渡海，避免被陆上产能和人口挤掉。
        if (scan.水域食物节点数 > 0 && 占用类型数(scan, BuildingTypes.Dock) == 0
            && 建筑资源足够(BuildingTypes.Dock)
            && 尝试放置(commands, BuildingTypes.Dock, scan, Reach()))
        {
            return;
        }
        foreach (建造阶梯项 step in 建造阶梯)
        {
            if (占用类型数(scan, step.Type) >= step.MaxCount)
            {
                continue;
            }
            if (BuildingTypes.AgeOf(step.Type) > Sim.PlayerAge(Team))
            {
                continue;
            }
            if (step.Type == BuildingTypes.Wonder && !可开工奇观())
            {
                continue;
            }
            if (!建筑资源足够(step.Type))
            {
                continue;
            }
            if (尝试放置(commands, step.Type, scan, Reach()))
            {
                return;
            }
        }
    }

    private void 规划施工(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (scan.地基列表.Count == 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        var busyBuilders = new HashSet<long>();
        foreach (long villager in scan.村民)
        {
            if (!world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            busyBuilders.Add(world.GetValue(
                villager, SimComponents.Construct, SimComponents.TargetBase));
        }
        var assignedVillagers = new HashSet<long>();
        foreach (long foundation in scan.地基列表)
        {
            if (回收停滞地基(commands, world, foundation, busyBuilders))
            {
                continue;
            }
            if (busyBuilders.Contains(foundation))
            {
                continue;
            }
            long builder = 最近可用村民(scan.村民, assignedVillagers, foundation);
            if (builder < 0)
            {
                continue;
            }
            commands.Add(new LockstepCommand(
                Team, LockstepCommand.KindConstruct, entity: builder, targetEntity: foundation));
            assignedVillagers.Add(builder);
            busyBuilders.Add(foundation);
        }
    }

    /// <summary>
    /// 地基长时间零进度且已有村民在施工，说明通道被后建建筑封死：拆掉地基并解除该村民施工，
    /// 让后续决策换一个可到达的位置重建，避免整类建筑被一个死地基永久占住。
    /// </summary>
    private bool 回收停滞地基(
        List<LockstepCommand> commands, SimWorld world, long 地基, HashSet<long> busyBuilders)
    {
        long 施工进度 = world.GetValue(地基, SimComponents.Building, SimComponents.Progress);
        if (施工进度 > 0 || !busyBuilders.Contains(地基))
        {
            _停滞地基起始回合.Remove(地基);
            return false;
        }
        long 当前回合 = Sim.Lockstep.Turn;
        if (!_停滞地基起始回合.TryGetValue(地基, out long 起始回合))
        {
            _停滞地基起始回合[地基] = 当前回合;
            return false;
        }
        if (当前回合 - 起始回合 < 停滞地基回收回合数)
        {
            return false;
        }
        _停滞地基起始回合.Remove(地基);
        foreach (long villager in world.Entities())
        {
            if (world.IsAlive(villager)
                && world.HasComponent(villager, SimComponents.Construct)
                && world.GetValue(villager, SimComponents.Construct, SimComponents.TargetBase) == 地基)
            {
                commands.Add(new LockstepCommand(Team, LockstepCommand.KindStop, entity: villager));
            }
        }
        commands.Add(new LockstepCommand(Team, LockstepCommand.KindDelete, entity: 地基));
        busyBuilders.Remove(地基);
        return true;
    }

    private long 最近可用村民(
        List<long> villagers, HashSet<long> assignedVillagers, long foundation)
    {
        SimWorld world = Sim.World;
        取格坐标(foundation, out int targetX, out int targetY);
        long bestVillager = -1;
        long bestDistance = long.MaxValue;
        foreach (long villager in villagers)
        {
            if (assignedVillagers.Contains(villager)
                || world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            取格坐标(villager, out int villagerX, out int villagerY);
            long distance = 距离平方(villagerX, villagerY, targetX, targetY);
            if (distance < bestDistance || (distance == bestDistance
                && (bestVillager < 0 || villager < bestVillager)))
            {
                bestDistance = distance;
                bestVillager = villager;
            }
        }
        return bestVillager;
    }
}
