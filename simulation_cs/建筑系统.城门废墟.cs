using System.Collections.Generic;

namespace AoeSim;

public static partial class 建筑系统
{
    /// <summary>
    /// 切换已完工城门状态：开启时把占地标记为可通行，关闭/锁定时恢复阻挡。
    /// 状态写入 Building 组件，随校验和与快照同步；调用方负责重算流场。
    /// </summary>
    public static bool SetGateState(SimWorld world, NavGrid grid, long id, long state)
    {
        var l = new 建筑列组(world);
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
        grid.设置城门归属矩形(originX, originY, sizeWidth, sizeHeight, l.阵营.组件.Get(id, l.阵营.TeamId));
        grid.SetStructurePassableRect(
            originX, originY, sizeWidth, sizeHeight, state == GateOpen);
        return true;
    }

    public static void Ruin(SimWorld world, NavGrid grid, long id)
    {
        var l = new 建筑列组(world);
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
        var l = new 建筑列组(world);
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
        var l = new 建筑列组(world);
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
        var l = new 建筑列组(world);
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

    /// <summary>城门自动开合判定半径（格）：友军进入此范围，处于关闭态的城门自动打开。</summary>
    private const int 城门自动判定半径格 = 2;

    /// <summary>
    /// 每 tick 结算城门自动开合：锁定恒关、手动开启恒开，关闭态则按是否有友军靠近自动开合。
    /// 只改「开启」通行层（仅友军可穿），敌方始终被队伍判定拒之门外；状态变化才失效受影响流场，
    /// 保证寻路与流场按最近的通行性生效。遍历按实体 id 升序，判定确定性。
    /// </summary>
    public static void 自动开关城门(GameSim sim)
    {
        SimWorld world = sim.World;
        var l = new 建筑列组(world);
        if (l.建筑.组件.Store.Count == 0)
        {
            return;
        }
        foreach (long id in l.建筑.组件.Store.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
            if (!BuildingTypes.IsGate(type)
                || l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
            {
                continue;
            }
            long state = l.建筑.组件.Get(id, l.建筑.GateState);
            int 起点X = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int 起点Y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int 宽 = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
            int 高 = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
            bool 目标开启;
            if (state == GateLocked)
            {
                目标开启 = false;
            }
            else if (state == GateOpen)
            {
                目标开启 = true;
            }
            else
            {
                目标开启 = 有友军靠近(sim, l, id, 起点X, 起点Y, 宽, 高);
            }
            if (sim.Grid.城门是否开启(起点X, 起点Y) == 目标开启)
            {
                continue;
            }
            sim.Grid.SetStructurePassableRect(起点X, 起点Y, 宽, 高, 目标开启);
            if (目标开启)
            {
                sim.失效解除阻挡矩形(起点X, 起点Y, 宽, 高);
            }
            else
            {
                sim.InvalidateFieldsForBlockedRect(起点X, 起点Y, 宽, 高);
            }
        }
    }

    /// <summary>
    /// 以城门占地几何中心为圆心，判断半径内是否存在与门主同队/同盟的陆地单位：
    /// 建筑本身与水面单位（船只）不计，避免靠水城门被船只误开。
    /// </summary>
    private static bool 有友军靠近(
        GameSim sim, in 建筑列组 l, long gateId, int 起点X, int 起点Y, int 宽, int 高)
    {
        long owner = l.阵营.组件.Get(gateId, l.阵营.TeamId);
        // 占地中心 = 起点 + 尺寸/2（尺寸单位是格，用 Half 做定点半格避免整除丢精度）。
        long centerX = Fixed.Add(Fixed.FromInt(起点X), Fixed.MulInt(Fixed.Half, 宽));
        long centerY = Fixed.Add(Fixed.FromInt(起点Y), Fixed.MulInt(Fixed.Half, 高));
        long radius = Fixed.FromInt(城门自动判定半径格);
        long radiusSquared = radius * radius;
        List<long> 候选 = new();
        sim.Spatial.QueryRadius(centerX, centerY, radius, 候选);
        SimWorld world = sim.World;
        foreach (long candidate in 候选)
        {
            if (candidate == gateId || !world.IsAlive(candidate))
            {
                continue;
            }
            if (!world.HasComponent(candidate, SimComponents.Team)
                || !world.HasComponent(candidate, SimComponents.Position)
                || world.HasComponent(candidate, SimComponents.Building))
            {
                continue;
            }
            long 域 = world.HasComponent(candidate, SimComponents.Domain)
                ? world.GetValue(candidate, SimComponents.Domain, SimComponents.DomainId)
                : MovementDomain.Land;
            if (域 == MovementDomain.Water)
            {
                continue;
            }
            long team = world.GetValue(candidate, SimComponents.Team, SimComponents.TeamId);
            if (!sim.Teams.IsFriendly(team, owner))
            {
                continue;
            }
            long cx = world.GetValue(candidate, SimComponents.Position, SimComponents.X);
            long cy = world.GetValue(candidate, SimComponents.Position, SimComponents.Y);
            long dx = cx - centerX;
            long dy = cy - centerY;
            if (dx * dx + dy * dy <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 读档后按建筑实体重建城门归属层与开启通行层：派生层不进存档，
    /// 按 GateState 重新写入，手动开启的城门恢复到可通行状态。
    /// </summary>
    public static void 重建城门层(SimWorld world, NavGrid grid)
    {
        var l = new 建筑列组(world);
        if (l.建筑.组件.Store.Count == 0)
        {
            return;
        }
        foreach (long id in l.建筑.组件.Store.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
            if (!BuildingTypes.IsGate(type))
            {
                continue;
            }
            int 起点X = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int 起点Y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int 宽 = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
            int 高 = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            bool 开启 = l.建筑.组件.Get(id, l.建筑.State) == StateComplete
                && l.建筑.组件.Get(id, l.建筑.GateState) == GateOpen;
            grid.设置城门归属矩形(起点X, 起点Y, 宽, 高, team);
            grid.SetStructurePassableRect(起点X, 起点Y, 宽, 高, 开启);
        }
    }

}
