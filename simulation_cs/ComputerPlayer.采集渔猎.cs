using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void 规划采集(List<LockstepCommand> commands, 世界扫描 scan)
    {
        SimWorld world = Sim.World;
        foreach (long villager in scan.村民)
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
            long desired = 采集配比[_随机流.NextIntRange(0, 采集配比.Length - 1)];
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
    private void 规划渔业(List<LockstepCommand> 指令, 世界扫描 扫描)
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
        取格坐标(单位, out int 起点X, out int 起点Y);
        long 最佳节点 = -1;
        long 最近距离 = long.MaxValue;
        foreach (资源节点记录 记录 in _当前索引!.资源节点列表)
        {
            if (资源类型 >= 0 && 记录.节点类型 != 资源类型)
            {
                continue;
            }
            if (记录.在水域 != 取水域)
            {
                continue;
            }
            long 距离 = 距离平方(起点X, 起点Y, 记录.格X, 记录.格Y);
            if (距离 < 最近距离 || (距离 == 最近距离
                && (最佳节点 < 0 || 记录.编号 < 最佳节点)))
            {
                最近距离 = 距离;
                最佳节点 = 记录.编号;
            }
        }
        return 最佳节点;
    }
}
