using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    /// <summary>贸易路线：空闲贸易车就近对接同队市场、贸易船对接码头，两端不同且同域。</summary>
    private void 规划贸易路线(List<LockstepCommand> 指令, WorldScan 扫描)
    {
        if (扫描.贸易单位.Count == 0)
        {
            return;
        }
        SimWorld 世界 = Sim.World;
        foreach (long 单位 in 扫描.贸易单位)
        {
            if (世界.GetValue(单位, SimComponents.Trade, SimComponents.TradeHome) >= 0)
            {
                continue;
            }
            long 站点类型 = Traversal.DomainOf(世界, 单位) == MovementDomain.Water
                ? BuildingTypes.Dock
                : BuildingTypes.Market;
            List<long>? 站点列表 = 扫描.CompleteBuildingsOfType(站点类型);
            if (站点列表 == null || 站点列表.Count < 2)
            {
                continue;
            }
            CellOf(单位, out int 单位X, out int 单位Y);
            long 家乡 = -1;
            long 家乡距离 = long.MaxValue;
            long 目标 = -1;
            foreach (long 站点 in 站点列表)
            {
                CellOf(站点, out int 站点X, out int 站点Y);
                long 距离 = DistanceSquared(单位X, 单位Y, 站点X, 站点Y);
                if (家乡 < 0 || 距离 < 家乡距离)
                {
                    家乡 = 站点;
                    家乡距离 = 距离;
                }
            }
            foreach (long 站点 in 站点列表)
            {
                if (站点 != 家乡)
                {
                    目标 = 站点;
                    break;
                }
            }
            if (家乡 >= 0 && 目标 >= 0)
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindTradeRoute, entity: 单位,
                    targetEntity: 目标, dropEntity: 家乡));
            }
        }
    }

    /// <summary>僧侣：空闲时优先拾取附近无主圣物，其次治疗附近受伤友军，再次招降视野内敌军。</summary>
    private void 规划僧侣(List<LockstepCommand> 指令, WorldScan 扫描)
    {
        if (扫描.僧侣.Count == 0)
        {
            return;
        }
        SimWorld 世界 = Sim.World;
        VisionGrid? 视野 = Sim.VisionFor(Team);
        foreach (long 僧侣 in 扫描.僧侣)
        {
            if (世界.GetValue(僧侣, SimComponents.Monk, SimComponents.State) != MonkSystem.StateIdle)
            {
                continue;
            }
            CellOf(僧侣, out int 僧侣X, out int 僧侣Y);
            long 圣物 = 寻找最近圣物(僧侣X, 僧侣Y);
            if (圣物 >= 0)
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindPickupRelic, entity: 僧侣, targetEntity: 圣物));
                continue;
            }
            long 伤员 = 寻找最近受伤友军(僧侣, 僧侣X, 僧侣Y);
            if (伤员 >= 0)
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindHeal, entity: 僧侣, targetEntity: 伤员));
                continue;
            }
            long 敌军 = 寻找最近可见敌军(僧侣X, 僧侣Y, 视野);
            if (敌军 >= 0)
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindConvert, entity: 僧侣, targetEntity: 敌军));
            }
        }
    }

    private long 寻找最近圣物(int 起点X, int 起点Y)
    {
        SimWorld 世界 = Sim.World;
        long 最佳 = -1;
        long 最近距离 = long.MaxValue;
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || !世界.HasComponent(编号, SimComponents.Relic))
            {
                continue;
            }
            if (世界.GetValue(编号, SimComponents.Relic, SimComponents.Carrier) >= 0
                || 世界.GetValue(编号, SimComponents.Relic, SimComponents.StoredIn) >= 0)
            {
                continue;
            }
            CellOf(编号, out int 格X, out int 格Y);
            long 距离 = DistanceSquared(起点X, 起点Y, 格X, 格Y);
            if (距离 < 最近距离 || (距离 == 最近距离 && (最佳 < 0 || 编号 < 最佳)))
            {
                最近距离 = 距离;
                最佳 = 编号;
            }
        }
        return 最佳;
    }

    private long 寻找最近受伤友军(long 僧侣, int 起点X, int 起点Y)
    {
        SimWorld 世界 = Sim.World;
        long 最佳 = -1;
        long 最近距离 = long.MaxValue;
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || 编号 == 僧侣 || !世界.HasComponent(编号, SimComponents.Health)
                || 世界.HasComponent(编号, SimComponents.Building))
            {
                continue;
            }
            if (!世界.HasComponent(编号, SimComponents.Team)
                || 世界.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != Team)
            {
                continue;
            }
            long 生命 = 世界.GetValue(编号, SimComponents.Health, SimComponents.Hp);
            long 最大生命 = 世界.GetValue(编号, SimComponents.Health, SimComponents.MaxHp);
            if (生命 >= 最大生命)
            {
                continue;
            }
            CellOf(编号, out int 格X, out int 格Y);
            long 距离 = DistanceSquared(起点X, 起点Y, 格X, 格Y);
            if (距离 < 最近距离 || (距离 == 最近距离 && (最佳 < 0 || 编号 < 最佳)))
            {
                最近距离 = 距离;
                最佳 = 编号;
            }
        }
        return 最佳;
    }

    private long 寻找最近可见敌军(int 起点X, int 起点Y, VisionGrid? 视野)
    {
        SimWorld 世界 = Sim.World;
        long 最佳 = -1;
        long 最近距离 = long.MaxValue;
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || !世界.HasComponent(编号, SimComponents.Health)
                || 世界.HasComponent(编号, SimComponents.Building)
                || !世界.HasComponent(编号, SimComponents.Team))
            {
                continue;
            }
            long 归属 = 世界.GetValue(编号, SimComponents.Team, SimComponents.TeamId);
            if (归属 == Team || 归属 == GameSim.GaiaTeam)
            {
                continue;
            }
            CellOf(编号, out int 格X, out int 格Y);
            if (视野 != null && !视野.VisibleAt(格X, 格Y))
            {
                continue;
            }
            long 距离 = DistanceSquared(起点X, 起点Y, 格X, 格Y);
            if (距离 < 最近距离 || (距离 == 最近距离 && (最佳 < 0 || 编号 < 最佳)))
            {
                最近距离 = 距离;
                最佳 = 编号;
            }
        }
        return 最佳;
    }
}
