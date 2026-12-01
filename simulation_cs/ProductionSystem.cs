namespace AoeSim;

/// <summary>
/// 生产队列：挂在完工建筑上的 PRODUCTION 组件，按实体 id 升序结算。
/// 入队立即扣费，取消按原价退款；当前项计时归零后在建筑邻格生成单位，
/// 有集结点则复用 <see cref="OrderSystem.ApplyRally"/> 下发一次移动。
/// 全部状态落在组件列里，天然进校验和；结算只用整数与确定性格子扫描。
/// </summary>
public static class ProductionSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct ProductionLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Production;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Production_ProdCurrent;
        public readonly ColumnSlot Production_ProdQueueCount;
        public readonly ColumnSlot Production_ProdRepeat;
        public readonly ColumnSlot Production_ProdRepeatType;
        public readonly ColumnSlot Production_ProdTicksLeft;
        public readonly ColumnSlot Production_ProdTicksTotal;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot[] Production_ProdQueueColumns;

        public ProductionLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            Position = world.Access(SimComponents.Position);
            Production = world.Access(SimComponents.Production);
            Team = world.Access(SimComponents.Team);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Production_ProdCurrent = Production.Slot(SimComponents.ProdCurrent);
            Production_ProdQueueCount = Production.Slot(SimComponents.ProdQueueCount);
            Production_ProdRepeat = Production.Slot(SimComponents.ProdRepeat);
            Production_ProdRepeatType = Production.Slot(SimComponents.ProdRepeatType);
            Production_ProdTicksLeft = Production.Slot(SimComponents.ProdTicksLeft);
            Production_ProdTicksTotal = Production.Slot(SimComponents.ProdTicksTotal);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Production_ProdQueueColumns = new[] { Production.Slot("prod_q0"), Production.Slot("prod_q1"), Production.Slot("prod_q2"), Production.Slot("prod_q3"), Production.Slot("prod_q4") };
        }
    }

    /// <summary>空槽哨兵：村民类型本身是 -1，因此空槽必须用另一个不可达值。</summary>
    public const long None = -1_000_000;

    /// <summary>某建筑当前生效的生产组件是否存在。</summary>
    public static bool Has(SimWorld world, long building)
    {
        var l = new ProductionLayout(world);
        return world.IsAlive(building) && l.Production.Has(building);
    }

    /// <summary>给建筑补上生产组件；已存在则原样返回。仅对已知生产建筑生效。</summary>
    public static bool Ensure(SimWorld world, long building)
    {
        var l = new ProductionLayout(world);
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return false;
        }
        if (l.Production.Has(building))
        {
            return true;
        }
        long type = l.Building.Get(building, l.Building_BuildingType);
        if (!IsProductionBuilding(type))
        {
            return false;
        }
        l.Production.Attach(building);
        l.Production.Set(building, l.Production_ProdCurrent, None);
        l.Production.Set(building, l.Production_ProdTicksLeft, 0);
        l.Production.Set(building, l.Production_ProdTicksTotal, 0);
        l.Production.Set(building, l.Production_ProdQueueCount, 0);
        l.Production.Set(building, l.Production_ProdRepeat, 0);
        l.Production.Set(building, l.Production_ProdRepeatType, None);
        foreach (ColumnSlot column in l.Production_ProdQueueColumns)
        {
            l.Production.Set(building, column, None);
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
        long buildingType = l.Building.Get(building, l.Building_BuildingType);
        long team = l.Team.Get(building, l.Team_TeamId);
        if (!UnitCatalog.IsProducible(sim, team, buildingType, unitType))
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
        if (l.Production.Get(building, l.Production_ProdCurrent) == None)
        {
            Start(world, l, building, unitType);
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
        long team = l.Team.Get(building, l.Team_TeamId);
        if (slot == 0)
        {
            long current = l.Production.Get(building, l.Production_ProdCurrent);
            if (current == None)
            {
                return false;
            }
            Refund(sim, team, current);
            PullFront(world, l, building);
            return true;
        }
        long count = l.Production.Get(building, l.Production_ProdQueueCount);
        long index = slot - 1;
        if (index < 0 || index >= count)
        {
            return false;
        }
        ColumnSlot column = l.Production_ProdQueueColumns[(int)index];
        Refund(sim, team, l.Production.Get(building, column));
        for (long from = index + 1; from < count; from++)
        {
            l.Production.Set(building, l.Production_ProdQueueColumns[(int)from - 1], l.Production.Get(building, l.Production_ProdQueueColumns[(int)from]));
        }
        l.Production.Set(building, l.Production_ProdQueueColumns[(int)count - 1], None);
        l.Production.Set(building, l.Production_ProdQueueCount, count - 1);
        return true;
    }

    public static bool SetRepeat(SimWorld world, long building, bool repeat)
    {
        var l = new ProductionLayout(world);
        if (!Has(world, building))
        {
            return false;
        }
        l.Production.Set(building, l.Production_ProdRepeat, repeat ? 1 : 0);
        return true;
    }

    public static void Step(SimWorld world, GameSim sim)
    {
        var l = new ProductionLayout(world);
        ComponentStore store = l.Production.Store;
        if (store.Count == 0)
        {
            return;
        }
        foreach (long id in world.Entities())
        {
            if (!store.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            StepBuilding(world, l, sim, id);
        }
    }

    private static void StepBuilding(SimWorld world, in ProductionLayout l, GameSim sim, long id)
    {
        if (!l.Building.Has(id))
        {
            return;
        }
        if (l.Building.Get(id, l.Building_State) != BuildingSystem.StateComplete)
        {
            return;
        }
        long team = l.Team.Get(id, l.Team_TeamId);
        long current = l.Production.Get(id, l.Production_ProdCurrent);
        if (current == None)
        {
            if (l.Production.Get(id, l.Production_ProdQueueCount) > 0)
            {
                PullFront(world, l, id);
                return;
            }
            TryRepeat(world, l, sim, id, team);
            return;
        }
        long ticksLeft =
            l.Production.Get(id, l.Production_ProdTicksLeft) - 1;
        if (ticksLeft > 0)
        {
            l.Production.Set(id, l.Production_ProdTicksLeft, ticksLeft);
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
            l.Production.Set(id, l.Production_ProdTicksLeft, 0);
            return;
        }
        if (!TryFindSpawnCell(sim, id, unitType, out int cellX, out int cellY))
        {
            l.Production.Set(id, l.Production_ProdTicksLeft, 0);
            return;
        }
        long spawned = Spawn(sim, team, unitType, cellX, cellY, pop);
        if (spawned < 0)
        {
            l.Production.Set(id, l.Production_ProdTicksLeft, 0);
            return;
        }
        sim.ApplyRallyTo(id, spawned);
        l.Production.Set(id, l.Production_ProdCurrent, None);
        l.Production.Set(id, l.Production_ProdTicksLeft, 0);
        l.Production.Set(id, l.Production_ProdTicksTotal, 0);
        l.Production.Set(id, l.Production_ProdRepeatType, unitType);
    }

    private static long Spawn(GameSim sim, long team, long unitType, int cellX, int cellY, long pop)
    {
        if (unitType == UnitDefs.Villager)
        {
            return sim.SpawnVillager(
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
        // 队列里存家族基础兵，出生时按当前研究位图解析到最新等级。
        long resolved = UnitFamilies.ResolveUnit(sim.PlayerResearch(team), unitType);
        return sim.SpawnUnit(cellX, cellY, team, resolved, CombatStance.Aggressive, pop);
    }

    private static void TryRepeat(SimWorld world, in ProductionLayout l, GameSim sim, long id, long team)
    {
        if (l.Production.Get(id, l.Production_ProdRepeat) == 0)
        {
            return;
        }
        long repeatType =
            l.Production.Get(id, l.Production_ProdRepeatType);
        if (repeatType == None || !CanAfford(sim, team, repeatType))
        {
            return;
        }
        Pay(sim, team, repeatType);
        Start(world, l, id, repeatType);
    }

    private static bool IsReadyBuilding(SimWorld world, in ProductionLayout l, long building)
    {
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return false;
        }
        return l.Building.Get(building, l.Building_State)
            == BuildingSystem.StateComplete;
    }

    private static long QueuedTotal(SimWorld world, in ProductionLayout l, long building)
    {
        long current = l.Production.Get(building, l.Production_ProdCurrent);
        long count = l.Production.Get(building, l.Production_ProdQueueCount);
        return count + (current != None ? 1 : 0);
    }

    private static void Start(SimWorld world, in ProductionLayout l, long building, long unitType)
    {
        long ticks = UnitCatalog.Ticks(unitType);
        l.Production.Set(building, l.Production_ProdCurrent, unitType);
        l.Production.Set(building, l.Production_ProdTicksLeft, ticks);
        l.Production.Set(building, l.Production_ProdTicksTotal, ticks);
    }

    private static void PullFront(SimWorld world, in ProductionLayout l, long building)
    {
        long count = l.Production.Get(building, l.Production_ProdQueueCount);
        if (count <= 0)
        {
            l.Production.Set(building, l.Production_ProdCurrent, None);
            l.Production.Set(building, l.Production_ProdTicksLeft, 0);
            l.Production.Set(building, l.Production_ProdTicksTotal, 0);
            return;
        }
        long front = l.Production.Get(building, l.Production_ProdQueueColumns[0]);
        for (long from = 1; from < count; from++)
        {
            l.Production.Set(building, l.Production_ProdQueueColumns[(int)from - 1], l.Production.Get(building, l.Production_ProdQueueColumns[(int)from]));
        }
        l.Production.Set(building, l.Production_ProdQueueColumns[(int)count - 1], None);
        l.Production.Set(building, l.Production_ProdQueueCount, count - 1);
        Start(world, l, building, front);
    }

    private static void Enqueue(SimWorld world, in ProductionLayout l, long building, long unitType)
    {
        long count = l.Production.Get(building, l.Production_ProdQueueCount);
        if (count < 0 || count >= UnitCatalog.QueueDepth)
        {
            return;
        }
        l.Production.Set(building, l.Production_ProdQueueColumns[(int)count], unitType);
        l.Production.Set(building, l.Production_ProdQueueCount, count + 1);
    }

    private static bool CanAfford(GameSim sim, long team, long unitType)
    {
        for (long kind = 0; kind < 4; kind++)
        {
            if (sim.Resource(team, kind) < UnitDefs.Cost(unitType).AmountOf(kind))
            {
                return false;
            }
        }
        return true;
    }

    private static void Pay(GameSim sim, long team, long unitType)
    {
        for (long kind = 0; kind < 4; kind++)
        {
            long cost = UnitDefs.Cost(unitType).AmountOf(kind);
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
        for (long kind = 0; kind < 4; kind++)
        {
            long cost = UnitDefs.Cost(unitType).AmountOf(kind);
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
        long domain = IsWaterUnit(unitType) ? MovementDomain.Water : MovementDomain.Land;
        SimWorld world = sim.World;
        var l = new ProductionLayout(world);
        int originX = (int)Fixed.ToInt(l.Position.Get(building, l.Position_X));
        int originY = (int)Fixed.ToInt(l.Position.Get(building, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(building, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(building, l.Building_SizeHeight);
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

    private static bool IsWaterUnit(long unitType) =>
        unitType == UnitDefs.TransportShip
        || unitType == UnitDefs.FishingShip
        || unitType == UnitDefs.Warship
        || unitType == UnitDefs.TradeShip;

    private static bool Inside(
        int cellX, int cellY, int originX, int originY, int sizeWidth, int sizeHeight) =>
        cellX >= originX && cellX < originX + sizeWidth
        && cellY >= originY && cellY < originY + sizeHeight;
}
