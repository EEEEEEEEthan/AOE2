namespace AoeSim;

/// <summary>
/// 村民修理：贴近受损友方建筑或可修理单位后按 tick 扣费回血，费用按目标造价分摊到木/食/金/石，
/// 任一所需资源不足即停手。建筑按占地环贴近，单位按当前位置单格贴近；遍历按实体 id 升序，保证确定性。
/// </summary>
public static class RepairSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct 修理布局
    {
        public readonly 建筑列 建筑;
        public readonly 生命列 生命;
        public readonly 位置列 位置;
        public readonly 修理列 修理;
        public readonly 阵营列 阵营;
        public readonly 战斗列 战斗;

        public 修理布局(SimWorld world)
        {
            建筑 = new 建筑列(world);
            生命 = new 生命列(world);
            位置 = new 位置列(world);
            修理 = new 修理列(world);
            阵营 = new 阵营列(world);
            战斗 = new 战斗列(world);
        }
    }

    public const long StateActive = 0;
    public const long HpPerTick = 10;
    public const long WoodPerTick = 1;

    /// <summary>
    /// 每 tick 的费用基准分摊到目标造价的四类资源上：按各类占比向上取整，用到哪类就至少扣 1，
    /// 因此石制建筑耗石、船只与攻城器械耗木/金；总价为零的异常目标退回纯木材。
    /// </summary>
    private static ResourceCost 每步修理费用(SimWorld world, in 修理布局 布局, long targetId)
    {
        ResourceCost 造价 = 目标造价(world, 布局, targetId);
        long 总价 = 造价.Wood + 造价.Food + 造价.Gold + 造价.Stone;
        if (总价 <= 0)
        {
            return new ResourceCost(WoodPerTick, 0, 0, 0);
        }
        return new ResourceCost(
            分摊(造价.Wood, 总价),
            分摊(造价.Food, 总价),
            分摊(造价.Gold, 总价),
            分摊(造价.Stone, 总价));
    }

    private static long 分摊(long 资源造价, long 总价) =>
        资源造价 <= 0 ? 0 : (资源造价 * WoodPerTick + 总价 - 1) / 总价;

    private static ResourceCost 目标造价(SimWorld world, in 修理布局 布局, long targetId)
    {
        if (布局.建筑.组件.Has(targetId))
        {
            return BuildingTypes.Cost(布局.建筑.组件.Get(targetId, 布局.建筑.BuildingType));
        }
        if (布局.战斗.组件.Has(targetId))
        {
            return UnitDefs.Cost(布局.战斗.组件.Get(targetId, 布局.战斗.UnitType));
        }
        return UnitDefs.Cost(UnitDefs.TransportShip);
    }

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        var 布局 = new 修理布局(world);
        ComponentStore repairStore = 布局.修理.组件.Store;
        if (repairStore.Count == 0)
        {
            return;
        }
        foreach (long id in repairStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepWorker(world, 布局, grid, terrain, sim, id);
        }
    }

    /// <summary>
    /// 目标是活着的、己方、受损的可修理对象：已完工建筑，或攻城器械/船只。
    /// 废墟、地基、满血目标与普通步弓骑都不可修。
    /// </summary>
    public static bool CanRepair(SimWorld world, long villager, long target)
    {
        var 布局 = new 修理布局(world);
        return CanRepair(world, 布局, villager, target);
    }

    private static bool CanRepair(SimWorld world, in 修理布局 布局, long villager, long target)
    {
        if (!world.IsAlive(target)
            || !布局.生命.组件.Has(target)
            || !布局.位置.组件.Has(target))
        {
            return false;
        }
        if (布局.阵营.组件.Get(target, 布局.阵营.TeamId)
            != 布局.阵营.组件.Get(villager, 布局.阵营.TeamId))
        {
            return false;
        }
        long hp = 布局.生命.组件.Get(target, 布局.生命.Hp);
        long maxHp = 布局.生命.组件.Get(target, 布局.生命.MaxHp);
        if (hp >= maxHp)
        {
            return false;
        }
        if (布局.建筑.组件.Has(target))
        {
            return 布局.建筑.组件.Get(target, 布局.建筑.State) == 建筑系统.StateComplete;
        }
        return IsRepairableUnit(world, 布局, target);
    }

    /// <summary>船只看通行域，攻城器械看兵种；运输船等无战斗组件的船只也能被识别。</summary>
    private static bool IsRepairableUnit(SimWorld world, in 修理布局 布局, long target)
    {
        if (Traversal.DomainOf(world, target) == MovementDomain.Water)
        {
            return true;
        }
        return 布局.战斗.组件.Has(target)
            && UnitDefs.IsRepairableUnitType(布局.战斗.组件.Get(target, 布局.战斗.UnitType));
    }

    private static void StepWorker(
        SimWorld world, in 修理布局 布局, NavGrid grid, TerrainGrid terrain, GameSim sim, long id)
    {
        long targetId = 布局.修理.组件.Get(id, 布局.修理.TargetBase);
        if (!CanRepair(world, 布局, id, targetId))
        {
            布局.修理.组件.Detach(id);
            return;
        }
        if (!布局.位置.组件.Has(id))
        {
            return;
        }
        int workerX = (int)Fixed.ToInt(布局.位置.组件.Get(id, 布局.位置.X));
        int workerY = (int)Fixed.ToInt(布局.位置.组件.Get(id, 布局.位置.Y));
        int targetX = (int)Fixed.ToInt(布局.位置.组件.Get(targetId, 布局.位置.X));
        int targetY = (int)Fixed.ToInt(布局.位置.组件.Get(targetId, 布局.位置.Y));
        int sizeWidth = 1;
        int sizeHeight = 1;
        if (布局.建筑.组件.Has(targetId))
        {
            sizeWidth = (int)布局.建筑.组件.Get(targetId, 布局.建筑.SizeWidth);
            sizeHeight = (int)布局.建筑.组件.Get(targetId, 布局.建筑.SizeHeight);
        }
        if (建筑系统.IsAdjacent(workerX, workerY, targetX, targetY, sizeWidth, sizeHeight))
        {
            建筑系统.StopWorker(world, id);
            Advance(world, 布局, sim, id, targetId);
            return;
        }
        建筑系统.Approach(
            world, grid, terrain, id, workerX, workerY, targetX, targetY, sizeWidth, sizeHeight);
    }

    private static void Advance(SimWorld world, in 修理布局 布局, GameSim sim, long id, long targetId)
    {
        long hp = 布局.生命.组件.Get(targetId, 布局.生命.Hp);
        long maxHp = 布局.生命.组件.Get(targetId, 布局.生命.MaxHp);
        long team = 布局.阵营.组件.Get(id, 布局.阵营.TeamId);
        ResourceCost 费用 = 每步修理费用(world, 布局, targetId);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            if (sim.Resource(team, resourceKind) < 费用.AmountOf(resourceKind))
            {
                return;
            }
        }
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(team, resourceKind, -费用.AmountOf(resourceKind));
        }
        long healed = System.Math.Min(HpPerTick, maxHp - hp);
        布局.生命.组件.Set(targetId, 布局.生命.Hp, hp + healed);
        if (hp + healed >= maxHp)
        {
            布局.修理.组件.Detach(id);
        }
    }
}
