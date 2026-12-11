using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void PlanGather(List<LockstepCommand> commands, WorldScan scan)
    {
        SimWorld world = Sim.World;
        foreach (long villager in scan.Villagers)
        {
            if (world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            if (world.GetValue(villager, SimComponents.Gather, SimComponents.GatherState)
                != GatherSystem.GatherStateIdle)
            {
                continue;
            }
            long desired = GatherMix[_rng.NextIntRange(0, GatherMix.Length - 1)];
            long node = 寻找最近节点(villager, desired, 取水域: false);
            if (node < 0)
            {
                node = 寻找最近节点(villager, -1, 取水域: false);
            }
            if (node >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindGather, entity: villager, targetEntity: node,
                    dropEntity: -1));
            }
        }
    }

    /// <summary>渔船采集：空闲渔船就近开往水面鱼群，由码头自动接收食物。</summary>
    private void 规划渔业(List<LockstepCommand> 指令, WorldScan 扫描)
    {
        if (扫描.渔船.Count == 0)
        {
            return;
        }
        SimWorld 世界 = Sim.World;
        foreach (long 船只 in 扫描.渔船)
        {
            if (世界.GetValue(船只, SimComponents.Gather, SimComponents.GatherState)
                != GatherSystem.GatherStateIdle)
            {
                continue;
            }
            long 节点 = 寻找最近节点(船只, GameSim.ResourceFood, 取水域: true);
            if (节点 < 0)
            {
                节点 = 寻找最近节点(船只, -1, 取水域: true);
            }
            if (节点 >= 0)
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindGather, entity: 船只, targetEntity: 节点,
                    dropEntity: -1));
            }
        }
    }

    private long 寻找最近节点(long 单位, long 资源类型, bool 取水域)
    {
        SimWorld 世界 = Sim.World;
        CellOf(单位, out int 起点X, out int 起点Y);
        long 最佳节点 = -1;
        long 最近距离 = long.MaxValue;
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || !世界.HasComponent(编号, SimComponents.ResourceNode))
            {
                continue;
            }
            if (世界.GetValue(编号, SimComponents.ResourceNode, SimComponents.Remaining) <= 0)
            {
                continue;
            }
            if (资源类型 >= 0
                && 世界.GetValue(编号, SimComponents.ResourceNode, SimComponents.NodeType)
                    != 资源类型)
            {
                continue;
            }
            CellOf(编号, out int 节点X, out int 节点Y);
            if (Sim.Terrain.IsWater(节点X, 节点Y) != 取水域)
            {
                continue;
            }
            long 距离 = DistanceSquared(起点X, 起点Y, 节点X, 节点Y);
            if (距离 < 最近距离 || (距离 == 最近距离
                && (最佳节点 < 0 || 编号 < 最佳节点)))
            {
                最近距离 = 距离;
                最佳节点 = 编号;
            }
        }
        return 最佳节点;
    }
}
