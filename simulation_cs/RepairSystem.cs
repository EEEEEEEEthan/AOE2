namespace AoeSim;

/// <summary>
/// 村民修理：贴近受损友方建筑后按 tick 扣木材回血，满血或木材不足即停手。
/// 与施工共用邻接寻路与贴近判定，遍历按实体 id 升序，保证确定性。
/// </summary>
public static class RepairSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct RepairLayout
    {
        public readonly 建筑列 建筑;
        public readonly 生命列 生命;
        public readonly 位置列 位置;
        public readonly 修理列 修理;
        public readonly 阵营列 阵营;

        public RepairLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            生命 = new 生命列(world);
            位置 = new 位置列(world);
            修理 = new 修理列(world);
            阵营 = new 阵营列(world);
        }
    }

    public const long StateActive = 0;
    public const long HpPerTick = 10;
    public const long WoodPerTick = 1;

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        var l = new RepairLayout(world);
        ComponentStore repairStore = l.修理.组件.Store;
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
            StepWorker(world, l, grid, terrain, sim, id);
        }
    }

    /// <summary>目标是活着的、已完工的、受损的友方建筑；废墟、地基与满血建筑都不可修。</summary>
    public static bool CanRepair(SimWorld world, long villager, long building)
    {
        var l = new RepairLayout(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        if (!l.生命.组件.Has(building)
            || !l.位置.组件.Has(building))
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.State)
            != BuildingSystem.StateComplete)
        {
            return false;
        }
        if (l.阵营.组件.Get(building, l.阵营.TeamId)
            != l.阵营.组件.Get(villager, l.阵营.TeamId))
        {
            return false;
        }
        long hp = l.生命.组件.Get(building, l.生命.Hp);
        long maxHp = l.生命.组件.Get(building, l.生命.MaxHp);
        return hp < maxHp;
    }

    private static void StepWorker(
        SimWorld world, in RepairLayout l, NavGrid grid, TerrainGrid terrain, GameSim sim, long id)
    {
        long buildingId = l.修理.组件.Get(id, l.修理.TargetBase);
        if (!CanRepair(world, id, buildingId))
        {
            l.修理.组件.Detach(id);
            return;
        }
        if (!l.位置.组件.Has(id))
        {
            return;
        }
        int originX = (int)Fixed.ToInt(
            l.位置.组件.Get(buildingId, l.位置.X));
        int originY = (int)Fixed.ToInt(
            l.位置.组件.Get(buildingId, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(buildingId, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(buildingId, l.建筑.SizeHeight);
        int workerX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int workerY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        if (BuildingSystem.IsAdjacent(workerX, workerY, originX, originY, sizeWidth, sizeHeight))
        {
            BuildingSystem.StopWorker(world, id);
            Advance(world, l, sim, id, buildingId);
            return;
        }
        BuildingSystem.Approach(world, grid, terrain, id, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
    }

    private static void Advance(SimWorld world, in RepairLayout l, GameSim sim, long id, long buildingId)
    {
        long hp = l.生命.组件.Get(buildingId, l.生命.Hp);
        long maxHp = l.生命.组件.Get(buildingId, l.生命.MaxHp);
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        if (sim.Resource(team, GameSim.ResourceWood) < WoodPerTick)
        {
            return;
        }
        sim.AddResource(team, GameSim.ResourceWood, -WoodPerTick);
        long healed = System.Math.Min(HpPerTick, maxHp - hp);
        l.生命.组件.Set(buildingId, l.生命.Hp, hp + healed);
        if (hp + healed >= maxHp)
        {
            l.修理.组件.Detach(id);
        }
    }
}
