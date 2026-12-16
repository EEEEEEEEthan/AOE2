namespace AoeSim;

/// <summary>
/// 生产队列：挂在完工建筑上的 PRODUCTION 组件，按实体 id 升序结算。
/// 入队立即扣费，取消按原价退款；当前项计时归零后在建筑邻格生成单位，
/// 有集结点则复用 <see cref="OrderSystem.ApplyRally"/> 下发一次移动。
/// 全部状态落在组件列里，天然进校验和；结算只用整数与确定性格子扫描。
/// </summary>
public static class ProductionSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct ProductionLayout
    {
        public readonly 建筑列 建筑;
        public readonly 位置列 位置;
        public readonly 生产列 生产;
        public readonly 阵营列 阵营;

        public ProductionLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            位置 = new 位置列(world);
            生产 = new 生产列(world);
            阵营 = new 阵营列(world);
        }
    }

    /// <summary>空槽哨兵：村民类型本身是 -1，因此空槽必须用另一个不可达值。</summary>
    public const long None = -1_000_000;

    /// <summary>某建筑当前生效的生产组件是否存在。</summary>
    public static bool Has(SimWorld world, long building)
    {
        var l = new ProductionLayout(world);
        return world.IsAlive(building) && l.生产.组件.Has(building);
    }

    /// <summary>给建筑补上生产组件；已存在则原样返回。仅对已知生产建筑生效。</summary>
    public static bool Ensure(SimWorld world, long building)
    {
        var l = new ProductionLayout(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        if (l.生产.组件.Has(building))
        {
            return true;
        }
        long type = l.建筑.组件.Get(building, l.建筑.BuildingType);
        if (!IsProductionBuilding(type))
        {
            return false;
        }
        l.生产.组件.Attach(building);
        l.生产.组件.Set(building, l.生产.ProdCurrent, None);
        l.生产.组件.Set(building, l.生产.ProdTicksLeft, 0);
        l.生产.组件.Set(building, l.生产.ProdTicksTotal, 0);
        l.生产.组件.Set(building, l.生产.ProdQueueCount, 0);
        l.生产.组件.Set(building, l.生产.ProdRepeat, 0);
        l.生产.组件.Set(building, l.生产.ProdRepeatType, None);
        foreach (ColumnSlot column in l.生产.ProdQueueColumns)
        {
            l.生产.组件.Set(building, column, None);
        }
        return true;
    }

    private static bool IsProductionBuilding(long type) =>
        type == BuildingTypes.TownCenter
        || type == BuildingTypes.Barracks
        || type == BuildingTypes.ArcheryRange
        || type == BuildingTypes.Stable
        || type == BuildingTypes.SiegeWorkshop
        || type == BuildingTypes.Castle
        || type == BuildingTypes.Market
        || type == BuildingTypes.Monastery
        || type == BuildingTypes.Dock;

    /// <summary>入队：校验建筑完工、兵种可造、队列未满、资源足够，立刻扣费后排队或直接开工。</summary>
    public static bool Train(GameSim sim, long building, long unitType)
    {
        SimWorld world = sim.World;
        var l = new ProductionLayout(world);
        if (!IsReadyBuilding(world, l, building))
        {
            return false;
        }
        long buildingType = l.建筑.组件.Get(building, l.建筑.BuildingType);
        long team = l.阵营.组件.Get(building, l.阵营.TeamId);
        if (!UnitCatalog.是否可训练(sim, team, buildingType, unitType))
        {
            return false;
        }
        if (QueuedTotal(world, l, building) >= UnitCatalog.QueueDepth)
        {
            return false;
        }
        if (!CanAfford(sim, team, unitType))
        {
            return false;
        }
        if (!Ensure(world, building))
        {
            return false;
        }
        Pay(sim, team, unitType);
        if (l.生产.组件.Get(building, l.生产.ProdCurrent) == None)
        {
            开始生产(world, l, building, unitType, sim, team);
        }
        else
        {
            Enqueue(world, l, building, unitType);
        }
        return true;
    }

    /// <summary>取消训练：slot 0 为进行中的当前项，1..n 为排队位置（1 是最前）。按原价退款。</summary>
    public static bool Cancel(GameSim sim, long building, long slot)
    {
        SimWorld world = sim.World;
        var l = new ProductionLayout(world);
        if (!Has(world, building))
        {
            return false;
        }
        long team = l.阵营.组件.Get(building, l.阵营.TeamId);
        if (slot == 0)
        {
            long current = l.生产.组件.Get(building, l.生产.ProdCurrent);
            if (current == None)
            {
                return false;
            }
            Refund(sim, team, current);
            PullFront(world, l, building, sim, team);
            return true;
        }
        long count = l.生产.组件.Get(building, l.生产.ProdQueueCount);
        long index = slot - 1;
        if (index < 0 || index >= count)
        {
            return false;
        }
        ColumnSlot column = l.生产.ProdQueueColumns[(int)index];
        Refund(sim, team, l.生产.组件.Get(building, column));
        for (long from = index + 1; from < count; from++)
        {
            l.生产.组件.Set(building, l.生产.ProdQueueColumns[(int)from - 1], l.生产.组件.Get(building, l.生产.ProdQueueColumns[(int)from]));
        }
        l.生产.组件.Set(building, l.生产.ProdQueueColumns[(int)count - 1], None);
        l.生产.组件.Set(building, l.生产.ProdQueueCount, count - 1);
        return true;
    }

    public static bool SetRepeat(SimWorld world, long building, bool repeat)
    {
        var l = new ProductionLayout(world);
        if (!Has(world, building))
        {
            return false;
        }
        l.生产.组件.Set(building, l.生产.ProdRepeat, repeat ? 1 : 0);
        return true;
    }

    internal static long 上次遍历实体数;

    public static void Step(SimWorld world, GameSim sim)
    {
        var l = new ProductionLayout(world);
        ComponentStore store = l.生产.组件.Store;
        if (store.Count == 0)
        {
            上次遍历实体数 = 0;
            return;
        }
        System.ReadOnlySpan<long> 活跃编号 = store.ActiveIds();
        上次遍历实体数 = 活跃编号.Length;
        foreach (long id in 活跃编号)
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepBuilding(world, l, sim, id);
        }
    }

    private static void StepBuilding(SimWorld world, in ProductionLayout l, GameSim sim, long id)
    {
        if (!l.建筑.组件.Has(id))
        {
            return;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) != 建筑系统.StateComplete)
        {
            return;
        }
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        long current = l.生产.组件.Get(id, l.生产.ProdCurrent);
        if (current == None)
        {
            if (l.生产.组件.Get(id, l.生产.ProdQueueCount) > 0)
            {
                PullFront(world, l, id, sim, team);
                return;
            }
            TryRepeat(world, l, sim, id, team);
            return;
        }
        long ticksLeft =
            l.生产.组件.Get(id, l.生产.ProdTicksLeft) - 1;
        if (ticksLeft > 0)
        {
            l.生产.组件.Set(id, l.生产.ProdTicksLeft, ticksLeft);
            return;
        }
        CompleteCurrent(world, l, sim, id, team, current);
    }

    private static void CompleteCurrent(SimWorld world, in ProductionLayout l, GameSim sim, long id, long team, long unitType)
    {
        long pop = UnitCatalog.Population(unitType);
        // 人口满员时停在计时 0 等待，绝不吞掉队列项；人口归还后自然继续。
        if (!PopulationSystem.CanSpawn(world, team, pop))
        {
            l.生产.组件.Set(id, l.生产.ProdTicksLeft, 0);
            return;
        }
        if (!TryFindSpawnCell(sim, id, unitType, out int cellX, out int cellY))
        {
            l.生产.组件.Set(id, l.生产.ProdTicksLeft, 0);
            return;
        }
        long spawned = Spawn(sim, team, unitType, cellX, cellY, pop);
        if (spawned < 0)
        {
            l.生产.组件.Set(id, l.生产.ProdTicksLeft, 0);
            return;
        }
        sim.ApplyRallyTo(id, spawned);
        l.生产.组件.Set(id, l.生产.ProdCurrent, None);
        l.生产.组件.Set(id, l.生产.ProdTicksLeft, 0);
        l.生产.组件.Set(id, l.生产.ProdTicksTotal, 0);
        l.生产.组件.Set(id, l.生产.ProdRepeatType, unitType);
    }

    private static long Spawn(GameSim sim, long team, long unitType, int cellX, int cellY, long pop)
    {
        if (unitType == UnitDefs.Villager)
        {
            return sim.生成村民(
                cellX, cellY, team, MapSetup.VillagerSpeed,
                MapSetup.VillagerCarryCapacity, MapSetup.VillagerGatherRate, pop);
        }
        if (unitType == UnitDefs.TransportShip)
        {
            return sim.SpawnTransportShip(cellX, cellY, team, popCost: pop);
        }
        if (unitType == UnitDefs.Monk)
        {
            return sim.SpawnMonk(
                cellX, cellY, team, 30, 0.09, 10, 6, 30, 1.5, 0, pop);
        }
        if (unitType == UnitDefs.TradeCart)
        {
            return sim.SpawnTradeCart(cellX, cellY, team, pop);
        }
        if (unitType == UnitDefs.TradeShip)
        {
            return sim.SpawnTradeShip(cellX, cellY, team, pop);
        }
        if (unitType == UnitDefs.FishingShip)
        {
            return sim.SpawnFishingShip(cellX, cellY, team, popCost: pop);
        }
        if (unitType == UnitDefs.Warship)
        {
            return sim.SpawnWarship(cellX, cellY, team, popCost: pop);
        }
        if (unitType == UnitDefs.FireShip)
        {
            return sim.SpawnFireShip(cellX, cellY, team, popCost: pop);
        }
        if (unitType == UnitDefs.DemolitionShip)
        {
            return sim.SpawnDemolitionShip(cellX, cellY, team, popCost: pop);
        }
        if (unitType == UnitDefs.CannonGalleon)
        {
            return sim.SpawnCannonGalleon(cellX, cellY, team, popCost: pop);
        }
        // 队列里存家族基础兵，出生时按当前研究位图解析到最新等级。
        long resolved = UnitFamilies.ResolveUnit(sim.PlayerResearch(team), unitType);
        return sim.SpawnUnit(cellX, cellY, team, resolved, CombatStance.Aggressive, pop);
    }

    private static void TryRepeat(SimWorld world, in ProductionLayout l, GameSim sim, long id, long team)
    {
        if (l.生产.组件.Get(id, l.生产.ProdRepeat) == 0)
        {
            return;
        }
        long repeatType =
            l.生产.组件.Get(id, l.生产.ProdRepeatType);
        if (repeatType == None || !CanAfford(sim, team, repeatType))
        {
            return;
        }
        Pay(sim, team, repeatType);
        开始生产(world, l, id, repeatType, sim, team);
    }

    private static bool IsReadyBuilding(SimWorld world, in ProductionLayout l, long building)
    {
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        return l.建筑.组件.Get(building, l.建筑.State)
            == 建筑系统.StateComplete;
    }

    private static long QueuedTotal(SimWorld world, in ProductionLayout l, long building)
    {
        long current = l.生产.组件.Get(building, l.生产.ProdCurrent);
        long count = l.生产.组件.Get(building, l.生产.ProdQueueCount);
        return count + (current != None ? 1 : 0);
    }

    /// <summary>
    /// 该兵种在当前研究位图下的实际生产耗时：征兵按定点比例缩短军事单位耗时，
    /// 村民与贸易/运输等非军事单位保持基础值。生产队列与界面读同一个口径。
    /// </summary>
    public static long 有效训练耗时(研究位图 研究, long 单位类型) =>
        有效训练耗时(CivilizationCatalog.Generic, 研究, 单位类型);

    /// <summary>不带承载建筑上下文时只结算全局与按兵种的目标加成，保持既有调用兼容。</summary>
    public static long 有效训练耗时(long 文明, 研究位图 研究, long 单位类型) =>
        有效训练耗时(文明, 研究, 单位类型, -1);

    /// <summary>
    /// 该兵种在当前研究位图、文明加成与承载建筑下的实际生产耗时：征兵等按比例缩短军事单位耗时；
    /// 训练速度百分比加成按承载建筑（马厩/兵营/靶场）区分，+100% 使耗时减半。
    /// 村民与贸易/运输等非军事单位保持基础值。生产队列与界面读同一个口径。
    /// </summary>
    public static long 有效训练耗时(long 文明, 研究位图 研究, long 单位类型, long 建筑类型) =>
        有效训练耗时(文明, 研究, 单位类型, 建筑类型, 0);

    /// <summary>带队伍上下文的训练耗时：在文明/科技之上叠加团队训练速度，供生产与界面同源读取。</summary>
    public static long 有效训练耗时(
        SimWorld 世界, long 玩家, 研究位图 研究, long 单位类型, long 建筑类型)
    {
        long 文明 = 团队加成.读取玩家文明(世界, 玩家);
        long 建筑训练目标 = TechCatalog.训练建筑目标(建筑类型);
        long 团队训练速度 = 建筑训练目标 >= 0
            ? 团队加成.训练速度百分比(世界, 玩家, 建筑训练目标)
            : 0;
        return 有效训练耗时(文明, 研究, 单位类型, 建筑类型, 团队训练速度);
    }

    private static long 有效训练耗时(
        long 文明, 研究位图 研究, long 单位类型, long 建筑类型, long 团队训练速度)
    {
        long 耗时 = UnitCatalog.Ticks(单位类型);
        if (!UnitDefs.IsMilitaryUnit(单位类型))
        {
            return 耗时;
        }
        long 护甲类型 = UnitDefs.Get(单位类型).ArmorClass;
        long 目标 = TechCatalog.兵种效果对象(单位类型, 护甲类型);
        long 速度加成 = TechCatalog.兵种科技加成(
            研究, TechCatalog.StatTrainingSpeed, 单位类型, 护甲类型)
            + CivilizationCatalog.StatBonus(文明, TechCatalog.StatTrainingSpeed, 目标);
        if (速度加成 > 0)
        {
            long 剩余比例 = Fixed.Scale - 速度加成;
            if (剩余比例 < 0)
            {
                剩余比例 = 0;
            }
            耗时 = System.Math.Max(1, 耗时 * 剩余比例 / Fixed.Scale);
        }
        long 建筑训练目标 = TechCatalog.训练建筑目标(建筑类型);
        if (建筑训练目标 >= 0)
        {
            long 训练速度百分比 = TechCatalog.TechBonus(
                研究, TechCatalog.属性训练速度百分比, 建筑训练目标)
                + CivilizationCatalog.StatBonus(
                    文明, TechCatalog.属性训练速度百分比, 建筑训练目标)
                + 团队训练速度;
            if (训练速度百分比 > 0)
            {
                long 分母 = Fixed.Scale + 训练速度百分比;
                long 缩放耗时 = 耗时 * Fixed.Scale;
                耗时 = System.Math.Max(1, 缩放耗时 / 分母);
            }
        }
        return 耗时;
    }

    private static void 开始生产(
        SimWorld 世界, in ProductionLayout 布局, long 建筑, long 单位类型,
        GameSim 模拟, long 玩家)
    {
        long 建筑类型 = 布局.建筑.组件.Has(建筑)
            ? 布局.建筑.组件.Get(建筑, 布局.建筑.BuildingType)
            : -1;
        long 耗时 = 有效训练耗时(世界, 玩家, 模拟.PlayerResearch(玩家), 单位类型, 建筑类型);
        布局.生产.组件.Set(建筑, 布局.生产.ProdCurrent, 单位类型);
        布局.生产.组件.Set(建筑, 布局.生产.ProdTicksLeft, 耗时);
        布局.生产.组件.Set(建筑, 布局.生产.ProdTicksTotal, 耗时);
    }

    private static void PullFront(
        SimWorld world, in ProductionLayout l, long building, GameSim sim, long 玩家)
    {
        long count = l.生产.组件.Get(building, l.生产.ProdQueueCount);
        if (count <= 0)
        {
            l.生产.组件.Set(building, l.生产.ProdCurrent, None);
            l.生产.组件.Set(building, l.生产.ProdTicksLeft, 0);
            l.生产.组件.Set(building, l.生产.ProdTicksTotal, 0);
            return;
        }
        long front = l.生产.组件.Get(building, l.生产.ProdQueueColumns[0]);
        for (long from = 1; from < count; from++)
        {
            l.生产.组件.Set(building, l.生产.ProdQueueColumns[(int)from - 1], l.生产.组件.Get(building, l.生产.ProdQueueColumns[(int)from]));
        }
        l.生产.组件.Set(building, l.生产.ProdQueueColumns[(int)count - 1], None);
        l.生产.组件.Set(building, l.生产.ProdQueueCount, count - 1);
        开始生产(world, l, building, front, sim, 玩家);
    }

    private static void Enqueue(SimWorld world, in ProductionLayout l, long building, long unitType)
    {
        long count = l.生产.组件.Get(building, l.生产.ProdQueueCount);
        if (count < 0 || count >= UnitCatalog.QueueDepth)
        {
            return;
        }
        l.生产.组件.Set(building, l.生产.ProdQueueColumns[(int)count], unitType);
        l.生产.组件.Set(building, l.生产.ProdQueueCount, count + 1);
    }

    private static bool CanAfford(GameSim sim, long team, long unitType)
    {
        研究位图 research = sim.PlayerResearch(team);
        long civ = sim.Civ(team);
        for (long kind = 0; kind < 4; kind++)
        {
            if (sim.Resource(team, kind) < TechCatalog.UnitCostAmount(civ, unitType, kind, research))
            {
                return false;
            }
        }
        return true;
    }

    private static void Pay(GameSim sim, long team, long unitType)
    {
        研究位图 research = sim.PlayerResearch(team);
        long civ = sim.Civ(team);
        for (long kind = 0; kind < 4; kind++)
        {
            long cost = TechCatalog.UnitCostAmount(civ, unitType, kind, research);
            if (cost != 0)
            {
                sim.AddResource(team, kind, -cost);
            }
        }
    }

    private static void Refund(GameSim sim, long team, long unitType)
    {
        if (unitType == None)
        {
            return;
        }
        研究位图 research = sim.PlayerResearch(team);
        long civ = sim.Civ(team);
        for (long kind = 0; kind < 4; kind++)
        {
            long cost = TechCatalog.UnitCostAmount(civ, unitType, kind, research);
            if (cost != 0)
            {
                sim.AddResource(team, kind, cost);
            }
        }
    }

    /// <summary>建筑 footprint 邻格首个可站立格：按 y、x 升序扫描，保证确定性。
    /// 运输船在水面域找格，其余单位在陆地找格。</summary>
    private static bool TryFindSpawnCell(
        GameSim sim, long building, long unitType, out int cellX, out int cellY)
    {
        cellX = -1;
        cellY = -1;
        long domain = UnitDefs.IsWaterUnit(unitType) ? MovementDomain.Water : MovementDomain.Land;
        SimWorld world = sim.World;
        var l = new ProductionLayout(world);
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(building, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(building, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(building, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(building, l.建筑.SizeHeight);
        for (int cellYIndex = originY - 1; cellYIndex <= originY + sizeHeight; cellYIndex++)
        {
            for (int cellXIndex = originX - 1; cellXIndex <= originX + sizeWidth; cellXIndex++)
            {
                if (Inside(cellXIndex, cellYIndex, originX, originY, sizeWidth, sizeHeight))
                {
                    continue;
                }
                if (!Traversal.CellPassable(sim.Grid, sim.Terrain, cellXIndex, cellYIndex, domain))
                {
                    continue;
                }
                cellX = cellXIndex;
                cellY = cellYIndex;
                return true;
            }
        }
        return false;
    }

    private static bool Inside(
        int cellX, int cellY, int originX, int originY, int sizeWidth, int sizeHeight) =>
        cellX >= originX && cellX < originX + sizeWidth
        && cellY >= originY && cellY < originY + sizeHeight;
}
