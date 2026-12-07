using System.Collections.Generic;

namespace AoeSim;

public static partial class BuildingSystem
{
    /// <summary>
    /// 切换已完工城门状态：开启时把占地标记为可通行，关闭/锁定时恢复阻挡。
    /// 状态写入 Building 组件，随校验和与快照同步；调用方负责重算流场。
    /// </summary>
    public static bool SetGateState(SimWorld world, NavGrid grid, long id, long state)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
        {
            return false;
        }
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        if (!BuildingTypes.IsGate(type))
        {
            return false;
        }
        if (state < GateClosed || state > GateLocked)
        {
            return false;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
        {
            return false;
        }
        l.建筑.组件.Set(id, l.建筑.GateState, state);
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
        grid.SetStructurePassableRect(
            originX, originY, sizeWidth, sizeHeight, state == GateOpen);
        return true;
    }

    public static void Ruin(SimWorld world, NavGrid grid, long id)
    {
        var l = new BuildingLayout(world);
        if (!l.建筑.组件.Has(id))
        {
            return;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) == StateRuins)
        {
            return;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) == StateComplete)
        {
            AddPopulationCap(world, l, id, -1);
        }
        l.建筑.组件.Set(id, l.建筑.State, StateRuins);
        l.生命.组件.Set(id, l.生命.Hp, 0);
        l.生命.组件.Detach(id);
        l.占地.组件.Detach(id);
        l.资源节点.组件.Detach(id);
        l.投放点.组件.Detach(id);
        l.战斗.组件.Detach(id);
        l.驻军.组件.Detach(id);
        // 建筑被摧毁时生产队列随之丢失。
        l.生产.组件.Detach(id);
        if (l.奇观.组件.Has(id))
        {
            // 奇观被摧毁则胜利倒计时清零，残存的废墟不计入奇观胜利。
            l.奇观.组件.Set(id, l.奇观.Complete, 0);
        }
        SetBlock(world, l, grid, id, false);
    }

    /// <summary>
    /// 删除己方建筑（地基或完工）：派驻军先落位，地基按剩余进度退还造价并解除施工村民，
    /// 完工建筑扣回人口上限；随后释放占地、失效流场并销毁实体，不转废墟。
    /// 归属校验由 <see cref="GameSim.IsCommandAllowed"/> 负责。
    /// </summary>
    public static bool Delete(GameSim sim, long id)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
        {
            return false;
        }
        long state = l.建筑.组件.Get(id, l.建筑.State);
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        GarrisonSystem.ReleaseAll(world, sim.Grid, sim.Terrain, id);
        if (state == StateComplete)
        {
            AddPopulationCap(world, l, id, -1);
        }
        else if (state == StateFoundation)
        {
            RefundFoundationCost(sim, id, type);
        }
        DetachBuilders(world, l, id);
        ResearchSystem.RefundBeforeRemoval(sim, id);
        int 起点X = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int 起点Y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int 宽 = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
        int 高 = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
        SetBlock(world, l, sim.Grid, id, false);
        world.Despawn(id);
        sim.失效解除阻挡矩形(起点X, 起点Y, 宽, 高);
        return true;
    }

    /// <summary>取消地基按未完成比例退还造价；整数向下取整，进度越少退得越多。</summary>
    private static void RefundFoundationCost(GameSim sim, long id, long type)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        long maxProgress = l.建筑.组件.Get(id, l.建筑.MaxProgress);
        long progress = l.建筑.组件.Get(id, l.建筑.Progress);
        long remaining = maxProgress > progress ? maxProgress - progress : 0;
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            long amount = cost.AmountOf(resourceKind);
            if (amount <= 0)
            {
                continue;
            }
            long refund = maxProgress <= 0 ? amount : amount * remaining / maxProgress;
            if (refund > 0)
            {
                sim.AddResource(team, resourceKind, refund);
            }
        }
    }

    /// <summary>
    /// 城门开合/锁定：只允许本方已完工城门，targetState 取 0 关 / 1 开 / 2 锁定；
    /// 成功后重建流场，让寻路立刻按新通行性生效。
    /// </summary>
    public static bool IssueToggleGate(GameSim sim, long gate, long player, long targetState)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(gate) || !l.建筑.组件.Has(gate))
        {
            return false;
        }
        if (l.阵营.组件.Get(gate, l.阵营.TeamId) != player)
        {
            return false;
        }
        if (!SetGateState(world, sim.Grid, gate, targetState))
        {
            return false;
        }
        int 门X = (int)Fixed.ToInt(l.位置.组件.Get(gate, l.位置.X));
        int 门Y = (int)Fixed.ToInt(l.位置.组件.Get(gate, l.位置.Y));
        int 门宽 = (int)l.建筑.组件.Get(gate, l.建筑.SizeWidth);
        int 门高 = (int)l.建筑.组件.Get(gate, l.建筑.SizeHeight);
        if (targetState == GateOpen)
        {
            sim.失效解除阻挡矩形(门X, 门Y, 门宽, 门高);
        }
        else
        {
            sim.InvalidateFieldsForBlockedRect(门X, 门Y, 门宽, 门高);
        }
        return true;
    }

}
