using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑一期：放置校验、多格占地写入寻路层、村民施工推进、摧毁转废墟并释放占地。
/// 训练/人口/科技/驻军/视野只预留组件与指令接口，由后续任务各自实现。
/// </summary>
public static class BuildingSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct BuildingLayout
    {
        public readonly 建筑列 建筑;
        public readonly 战斗列 战斗;
        public readonly 施工列 施工;
        public readonly 投放点列 投放点;
        public readonly 占地列 占地;
        public readonly 驻军列 驻军;
        public readonly 采集列 采集;
        public readonly 生命列 生命;
        public readonly 移动列 移动;
        public readonly 位置列 位置;
        public readonly 生产列 生产;
        public readonly 修理列 修理;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 速度列 速度;
        public readonly 奇观列 奇观;

        public BuildingLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            战斗 = new 战斗列(world);
            施工 = new 施工列(world);
            投放点 = new 投放点列(world);
            占地 = new 占地列(world);
            驻军 = new 驻军列(world);
            采集 = new 采集列(world);
            生命 = new 生命列(world);
            移动 = new 移动列(world);
            位置 = new 位置列(world);
            生产 = new 生产列(world);
            修理 = new 修理列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
            奇观 = new 奇观列(world);
        }
    }

    public const long StateFoundation = 0;
    public const long StateComplete = 1;
    public const long StateRuins = 2;

    public const long ConstructActive = 0;
    public const long ConstructDone = 1;

    /// <summary>城门状态：关闭阻挡通行、开启放行、锁定为关闭的强化语义，均纳入快照与校验和。</summary>
    public const long GateClosed = 0;
    public const long GateOpen = 1;
    public const long GateLocked = 2;

    /// <summary>无队伍上下文的地形放置校验：供地图生成与不涉及敌我关系的既有场景使用。</summary>
    public static bool CanPlace(NavGrid grid, TerrainGrid terrain, long type, int originX, int originY) =>
        CanPlaceOnTerrain(grid, terrain, type, originX, originY);

    /// <summary>
    /// 带队伍上下文的放置校验：地形合法之外，还要避开敌方城镇中心/城堡的禁建区。
    /// 单建筑与城墙段共用本入口，保证正式放置、预览与 AI 选点同源。
    /// </summary>
    public static bool CanPlace(
        SimWorld world, NavGrid grid, TerrainGrid terrain, long type, int originX, int originY, long team) =>
        CanPlaceOnTerrain(grid, terrain, type, originX, originY)
        && !IsInEnemyExclusionZone(world, type, originX, originY, team);

    private static bool CanPlaceOnTerrain(
        NavGrid grid, TerrainGrid terrain, long type, int originX, int originY)
    {
        if (!BuildingTypes.IsKnown(type))
        {
            return false;
        }
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        // 捕鱼陷阱建在水面，其余建筑建在陆地；两者的占地判定方向相反。
        bool waterBuilding = type == BuildingTypes.FishTrap;
        int footprintMinHeight = int.MaxValue;
        int footprintMaxHeight = int.MinValue;
        bool waterAdjacent = false;
        for (int cellY = originY; cellY < originY + sizeHeight; cellY++)
        {
            for (int cellX = originX; cellX < originX + sizeWidth; cellX++)
            {
                if (!grid.InBounds(cellX, cellY) || grid.IsBuildingBlocked(cellX, cellY))
                {
                    return false;
                }
                if (waterBuilding)
                {
                    if (!terrain.IsWaterPassable(cellX, cellY))
                    {
                        return false;
                    }
                    continue;
                }
                // 仍存有资源的格子（树木/矿脉/浆果）不可建造，采空清空资源层后才放行。
                if (grid.IsResourceBlocked(cellX, cellY)
                    || grid.IsTerrainBlocked(cellX, cellY)
                    || !IsBuildableGround(terrain, cellX, cellY))
                {
                    return false;
                }
                footprintMinHeight = System.Math.Min(footprintMinHeight, terrain.CellMinHeight(cellX, cellY));
                footprintMaxHeight = System.Math.Max(footprintMaxHeight, terrain.CellMaxHeight(cellX, cellY));
                if (!waterAdjacent && HasAdjacentWater(terrain, cellX, cellY))
                {
                    waterAdjacent = true;
                }
            }
        }
        if (waterBuilding)
        {
            return true;
        }
        if (type == BuildingTypes.Dock && !waterAdjacent)
        {
            return false;
        }
        return footprintMaxHeight - footprintMinHeight <= TerrainGrid.MaxWalkableSlope;
    }

    /// <summary>
    /// 是否落入敌方城镇中心/城堡的禁建区。距离按两块占地外沿之间隔开的整格数、
    /// 以欧氏距离判定；遍历建筑 id 升序且全程整型运算，保证同世界同输入的判定确定。
    /// </summary>
    private static bool IsInEnemyExclusionZone(
        SimWorld world, long type, int originX, int originY, long team)
    {
        var l = new BuildingLayout(world);
        int targetMaxX = originX + BuildingTypes.SizeWidth(type) - 1;
        int targetMaxY = originY + BuildingTypes.SizeHeight(type) - 1;
        int radius = BuildingTypes.EnemyExclusionRadius;
        int radiusSquared = radius * radius;
        foreach (long id in l.建筑.组件.Store.ActiveIds())
        {
            if (!BuildingTypes.ProjectsEnemyExclusionZone(l.建筑.组件.Get(id, l.建筑.BuildingType)))
            {
                continue;
            }
            if (!world.Teams.AreHostile(team, l.阵营.组件.Get(id, l.阵营.TeamId)))
            {
                continue;
            }
            int enemyOriginX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int enemyOriginY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int enemyMaxX = enemyOriginX + (int)l.建筑.组件.Get(id, l.建筑.SizeWidth) - 1;
            int enemyMaxY = enemyOriginY + (int)l.建筑.组件.Get(id, l.建筑.SizeHeight) - 1;
            int gapX = AxisGap(originX, targetMaxX, enemyOriginX, enemyMaxX);
            int gapY = AxisGap(originY, targetMaxY, enemyOriginY, enemyMaxY);
            if (gapX * gapX + gapY * gapY <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>两段闭区间之间隔开的整格数：重叠或相邻时为 0。</summary>
    private static int AxisGap(int firstMin, int firstMax, int secondMin, int secondMax)
    {
        if (firstMax < secondMin)
        {
            return secondMin - firstMax - 1;
        }
        if (secondMax < firstMin)
        {
            return firstMin - secondMax - 1;
        }
        return 0;
    }

    /// <summary>码头必须临水：四邻中至少一格是水面。</summary>
    private static bool HasAdjacentWater(TerrainGrid terrain, int cellX, int cellY) =>
        terrain.IsWater(cellX + 1, cellY)
        || terrain.IsWater(cellX - 1, cellY)
        || terrain.IsWater(cellX, cellY + 1)
        || terrain.IsWater(cellX, cellY - 1);

    private static bool IsBuildableGround(TerrainGrid terrain, int cellX, int cellY)
    {
        if (!terrain.InBounds(cellX, cellY))
        {
            return false;
        }
        byte type = terrain.TypeAt(cellX, cellY);
        return type != TerrainGrid.TypeWater
            && type != TerrainGrid.TypeCliff
            && !terrain.IsSteep(cellX, cellY);
    }

    public static long Place(SimWorld world, NavGrid grid, TerrainGrid terrain, long type, int originX, int originY, long team)
    {
        var l = new BuildingLayout(world);
        if (!CanPlace(grid, terrain, type, originX, originY))
        {
            return -1;
        }
        long id = world.Spawn();
        l.位置.组件.Attach(id);
        l.生命.组件.Attach(id);
        l.阵营.组件.Attach(id);
        l.建筑.组件.Attach(id);
        l.占地.组件.Attach(id);
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        l.位置.组件.Set(id, l.位置.X, Fixed.Add(Fixed.FromInt(originX), Fixed.Half));
        l.位置.组件.Set(id, l.位置.Y, Fixed.Add(Fixed.FromInt(originY), Fixed.Half));
        // 箭塔按玩家当前塔等级出生：等级决定基础血量，再叠加建筑类科技与文明加成。
        long towerLevel = type == BuildingTypes.Tower ? TechCatalog.TeamTowerLevel(world, team) : 0;
        long baseMaxHp = type == BuildingTypes.Tower
            ? BuildingTypes.TowerMaxHp(towerLevel)
            : BuildingTypes.MaxHp(type);
        long maxHp = TechCatalog.TeamEffectiveStat(
            world, team, TechCatalog.StatMaxHp, baseMaxHp, TechCatalog.BuildingEffectTarget(type));
        l.生命.组件.Set(id, l.生命.Hp, maxHp);
        l.生命.组件.Set(id, l.生命.MaxHp, maxHp);
        l.阵营.组件.Set(id, l.阵营.TeamId, team);
        l.建筑.组件.Set(id, l.建筑.BuildingType, type);
        if (type == BuildingTypes.Tower)
        {
            l.建筑.组件.Set(id, l.建筑.TowerLevel, towerLevel);
        }
        l.建筑.组件.Set(id, l.建筑.SizeWidth, sizeWidth);
        l.建筑.组件.Set(id, l.建筑.SizeHeight, sizeHeight);
        l.建筑.组件.Set(id, l.建筑.Progress, 0);
        l.建筑.组件.Set(id, l.建筑.MaxProgress, BuildingTypes.BuildTicks(type));
        l.建筑.组件.Set(id, l.建筑.State, StateFoundation);
        if (BuildingTypes.IsGate(type))
        {
            l.建筑.组件.Set(id, l.建筑.GateState, GateClosed);
        }
        if (type == BuildingTypes.Wonder)
        {
            // 奇观在落地时即挂载进度组件，完工后才把 Complete 置 1 开始胜利倒计时。
            l.奇观.组件.Attach(id);
            l.奇观.组件.Set(id, l.奇观.Complete, 0);
        }
        l.占地.组件.Set(id, l.占地.FootprintWidth, sizeWidth);
        l.占地.组件.Set(id, l.占地.FootprintHeight, sizeHeight);
        SetBlock(world, l, grid, id, true);
        return id;
    }

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain)
    {
        var l = new BuildingLayout(world);
        ComponentStore constructStore = l.施工.组件.Store;
        if (constructStore.Count == 0)
        {
            return;
        }
        foreach (long id in constructStore.ActiveIds())
        {
            StepWorker(world, l, grid, terrain, id);
        }
    }

    /// <summary>施工完工结算：写满进度、转完成态并一次性发放该建筑的人口上限。</summary>
    public static void Complete(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        if (!l.建筑.组件.Has(id))
        {
            return;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) == StateComplete)
        {
            return;
        }
        long maxProgress = l.建筑.组件.Get(id, l.建筑.MaxProgress);
        l.建筑.组件.Set(id, l.建筑.Progress, maxProgress);
        l.建筑.组件.Set(id, l.建筑.State, StateComplete);
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        // 施工期间若研究完成了塔升级，完工时按最新等级重设血量，避免旧等级出生。
        if (type == BuildingTypes.Tower)
        {
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            long level = TechCatalog.TeamTowerLevel(world, team);
        long maxHp = TechCatalog.TeamEffectiveStat(
            world, team, TechCatalog.StatMaxHp,
            BuildingTypes.TowerMaxHp(level), TechCatalog.TargetBuilding);
            l.建筑.组件.Set(id, l.建筑.TowerLevel, level);
            l.生命.组件.Set(id, l.生命.MaxHp, maxHp);
            l.生命.组件.Set(id, l.生命.Hp, maxHp);
        }
        AddPopulationCap(world, l, id);
        AttachDropSite(world, l, id);
        AttachRelicSlot(world, l, id);
        AttachFoodNode(world, l, id);
        GarrisonSystem.EnsureBuildingCombat(world, id);
        if (type == BuildingTypes.Wonder && l.奇观.组件.Has(id))
        {
            l.奇观.组件.Set(id, l.奇观.Complete, 1);
        }
    }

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
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
        SetBlock(world, l, sim.Grid, id, false);
        world.Despawn(id);
        sim.InvalidateFieldsForUnblockedRect(originX, originY, sizeWidth, sizeHeight);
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

    /// <summary>解绑所有正在施工这座地基的村民，避免他们继续对着已删除的目标推进。</summary>
    private static void DetachBuilders(SimWorld world, in BuildingLayout l, long buildingId)
    {
        ComponentStore store = l.施工.组件.Store;
        if (store.Count == 0)
        {
            return;
        }
        var builders = new List<long>();
        foreach (long worker in store.ActiveIds())
        {
            if (l.施工.组件.Get(worker, l.施工.TargetBase) == buildingId)
            {
                builders.Add(worker);
            }
        }
        foreach (long worker in builders)
        {
            l.施工.组件.Detach(worker);
        }
    }

    /// <summary>完工后按建筑类型挂载投放能力；未完工的施工现场不提供投放点。</summary>
    private static void AttachDropSite(SimWorld world, in BuildingLayout l, long id)
    {
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long mask = BuildingTypes.DropMask(type);
        if (mask == 0)
        {
            return;
        }
        if (!l.投放点.组件.Has(id))
        {
            l.投放点.组件.Attach(id);
        }
        l.投放点.组件.Set(id, l.投放点.AcceptMask, mask);
    }

    /// <summary>
    /// 完工的修道院具备圣物槽：可直接作为「存放圣物」的目标并按周期产金。
    /// 只在完工时挂载，地基与其它建筑不提供存放点。
    /// </summary>
    private static void AttachRelicSlot(SimWorld world, in BuildingLayout l, long id)
    {
        if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Monastery)
        {
            return;
        }
        var slot = new 圣物槽列(world);
        if (!slot.组件.Has(id))
        {
            slot.组件.Attach(id);
        }
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        slot.组件.Set(id, slot.TeamId, team);
        slot.组件.Set(id, slot.GoldRate, BuildingTypes.MonasteryGoldRate);
        slot.组件.Set(id, slot.GoldPeriod, BuildingTypes.MonasteryGoldPeriod);
        slot.组件.Set(id, slot.GoldProgress, 0);
    }

    /// <summary>
    /// 空田重播：只对已完工且已耗尽的农田生效，重置食物节点剩余量。
    /// 扣费与归属校验放在 <see cref="GameSim.IssueReseedFarm"/>。
    /// </summary>
    public static bool ReseedFarm(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
        {
            return false;
        }
        if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
        {
            return false;
        }
        if (l.资源节点.组件.Has(id)
            && l.资源节点.组件.Get(id, l.资源节点.Remaining) > 0)
        {
            return false;
        }
        AttachFoodNode(world, l, id);
        return true;
    }

    /// <summary>
    /// 逐 tick 自动重播：已开启自动重播的玩家，本方已完工且耗尽的农田按实体 id 升序检查，
    /// 木材足够则扣 60 木材并重填食物节点，不足则跳过并保持空田，绝不吞资源。
    /// </summary>
    public static void StepAutoReseed(GameSim sim)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        ComponentStore buildingStore = l.建筑.组件.Store;
        if (buildingStore.Count == 0)
        {
            return;
        }
        // ActiveIds 升序，保证多块空田按实体 id 确定性续种。
        foreach (long id in buildingStore.ActiveIds())
        {
            if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Farm
                || l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
            {
                continue;
            }
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            if (!sim.PlayerAutoReseed(team))
            {
                continue;
            }
            if (!l.资源节点.组件.Has(id)
                || l.资源节点.组件.Get(id, l.资源节点.Remaining) > 0)
            {
                continue;
            }
            if (sim.Resource(team, GameSim.ResourceWood) < BuildingTypes.FarmReseedCost)
            {
                continue;
            }
            if (!ReseedFarm(world, id))
            {
                continue;
            }
            sim.AddResource(team, GameSim.ResourceWood, -BuildingTypes.FarmReseedCost);
        }
    }

    private static void AttachFoodNode(SimWorld world, in BuildingLayout l, long id)
    {
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long amount;
        long subtype;
        if (type == BuildingTypes.Farm)
        {
            // 农田储量 = 基础 175 + 挽具/重犁/作物轮作加成；只在落成或重播时结算，
            // 已建成农田不追溯，符合原作行为。
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            amount = TechCatalog.TeamTechStat(
                world, team, TechCatalog.StatFarmFoodAmount,
                BuildingTypes.FarmFoodAmount, TechCatalog.TargetBuilding);
            subtype = ResourceSubtype.None;
        }
        else if (type == BuildingTypes.FishTrap)
        {
            amount = BuildingTypes.FishTrapFoodAmount;
            // 鱼群子类型让渔船沿用既有采集节奏与鱼群表现。
            subtype = ResourceSubtype.Fish;
        }
        else
        {
            return;
        }
        if (!l.资源节点.组件.Has(id))
        {
            l.资源节点.组件.Attach(id);
        }
        l.资源节点.组件.Set(id, l.资源节点.NodeType, GameSim.ResourceFood);
        // 农田子类型为 None，等同默认值；不写可避免为纯农田局创建空列、扰动既有校验和。
        if (subtype != ResourceSubtype.None)
        {
            l.资源节点.组件.Set(id, l.资源节点.Subtype, subtype);
        }
        l.资源节点.组件.Set(id, l.资源节点.Remaining, amount);
    }

    private static void StepWorker(SimWorld world, in BuildingLayout l, NavGrid grid, TerrainGrid terrain, long id)
    {
        long buildingId = l.施工.组件.Get(id, l.施工.TargetBase);
        if (!IsConstructable(world, l, buildingId))
        {
            l.施工.组件.Detach(id);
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
        if (IsAdjacent(workerX, workerY, originX, originY, sizeWidth, sizeHeight))
        {
            StopWorker(world, id);
            AdvanceProgress(world, l, id, buildingId);
            return;
        }
        Approach(world, grid, terrain, id, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
    }

    private static bool IsConstructable(SimWorld world, in BuildingLayout l, long buildingId)
    {
        if (!world.IsAlive(buildingId) || !l.建筑.组件.Has(buildingId))
        {
            return false;
        }
        return l.建筑.组件.Get(buildingId, l.建筑.State) == StateFoundation;
    }

    internal static bool IsAdjacent(
        int workerX, int workerY, int originX, int originY, int sizeWidth, int sizeHeight)
    {
        int nearX = System.Math.Clamp(workerX, originX, originX + sizeWidth - 1);
        int nearY = System.Math.Clamp(workerY, originY, originY + sizeHeight - 1);
        int distanceX = System.Math.Abs(workerX - nearX);
        int distanceY = System.Math.Abs(workerY - nearY);
        if (distanceX == 0 && distanceY == 0)
        {
            return false;
        }
        return distanceX <= 1 && distanceY <= 1;
    }

    private static void AdvanceProgress(SimWorld world, in BuildingLayout l, long workerId, long buildingId)
    {
        // 建造速度科技（踏轮起重机）以定点比例叠加到每 tick 工作量；无科技时恰为 1 格/tick。
        long team = l.阵营.组件.Has(buildingId)
            ? l.阵营.组件.Get(buildingId, l.阵营.TeamId)
            : -1;
        long workPerTick = Fixed.Scale + TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatBuildSpeed, 0, TechCatalog.TargetBuilding);
        long work = l.建筑.组件.Get(buildingId, l.建筑.BuildWorkRemainder) + workPerTick;
        long progress = l.建筑.组件.Get(buildingId, l.建筑.Progress) + work / Fixed.Scale;
        l.建筑.组件.Set(buildingId, l.建筑.BuildWorkRemainder, work % Fixed.Scale);
        long maxProgress = l.建筑.组件.Get(buildingId, l.建筑.MaxProgress);
        if (progress >= maxProgress)
        {
            Complete(world, buildingId);
            l.施工.组件.Detach(workerId);
            return;
        }
        l.建筑.组件.Set(buildingId, l.建筑.Progress, progress);
    }

    private static void AddPopulationCap(SimWorld world, in BuildingLayout l, long id, long sign = 1)
    {
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long cap = BuildingTypes.PopulationCap(type);
        if (cap == 0)
        {
            return;
        }
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        PopulationSystem.AddCap(world, team, cap * sign);
    }

    internal static void Approach(
        SimWorld world,
        NavGrid grid,
        TerrainGrid terrain,
        long workerId,
        int workerX,
        int workerY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight)
    {
        var l = new BuildingLayout(world);
        if (!l.移动.组件.Has(workerId))
        {
            return;
        }
        // 施工者按自身通行域找相邻空格：村民在陆地、渔船在水面，互不越界。
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, workerX, workerY, originX, originY, sizeWidth, sizeHeight,
            Traversal.DomainOf(world, workerId));
        if (approachX < 0)
        {
            return;
        }
        l.移动.组件.Set(workerId, l.移动.TargetX, approachX);
        l.移动.组件.Set(workerId, l.移动.TargetY, approachY);
        l.移动.组件.Set(workerId, l.移动.Active, 1);
    }

    /// <summary>
    /// 水面贸易船靠泊：在目标建筑占地环内挑最近的通水域邻格，写入移动目标。
    /// 与陆地接近逻辑同构，只是可站立判定换成水面域，保证贸易船不越到陆地。
    /// </summary>
    internal static void ApproachWater(
        SimWorld world,
        NavGrid grid,
        TerrainGrid terrain,
        long shipId,
        int shipX,
        int shipY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight)
    {
        var l = new BuildingLayout(world);
        if (!l.移动.组件.Has(shipId))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, shipX, shipY, originX, originY, sizeWidth, sizeHeight, MovementDomain.Water);
        if (approachX < 0)
        {
            return;
        }
        l.移动.组件.Set(shipId, l.移动.TargetX, approachX);
        l.移动.组件.Set(shipId, l.移动.TargetY, approachY);
        l.移动.组件.Set(shipId, l.移动.Active, 1);
    }

    private static (int, int) ApproachCellInDomain(
        NavGrid grid,
        TerrainGrid terrain,
        int shipX,
        int shipY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight,
        long domain)
    {
        int bestX = -1;
        int bestY = -1;
        int bestDistance = 0;
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (Inside(cellX, cellY, originX, originY, sizeWidth, sizeHeight))
                {
                    continue;
                }
                if (!Traversal.CellPassable(grid, terrain, cellX, cellY, domain))
                {
                    continue;
                }
                int distance = System.Math.Abs(cellX - shipX) + System.Math.Abs(cellY - shipY);
                bool better = bestX < 0
                    || distance < bestDistance
                    || (distance == bestDistance
                        && (cellX < bestX || (cellX == bestX && cellY < bestY)));
                if (better)
                {
                    bestX = cellX;
                    bestY = cellY;
                    bestDistance = distance;
                }
            }
        }
        return (bestX, bestY);
    }

    private static bool Inside(
        int cellX, int cellY, int originX, int originY, int sizeWidth, int sizeHeight) =>
        cellX >= originX && cellX < originX + sizeWidth
        && cellY >= originY && cellY < originY + sizeHeight;

    internal static void StopWorker(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        l.移动.组件.Set(id, l.移动.Active, 0);
        l.速度.组件.Set(id, l.速度.X, 0);
        l.速度.组件.Set(id, l.速度.Y, 0);
    }

    /// <summary>
    /// 放置指令落地：校验已知类型、玩家库存与造价后写入占地，扣费并按占地失效流场。
    /// 锁步入口只做玩家合法性转发，真正的校验与状态改写在这里。
    /// </summary>
    public static long IssuePlace(GameSim sim, long type, int cellX, int cellY, long player)
    {
        SimWorld world = sim.World;
        if (!BuildingTypes.IsKnown(type))
        {
            return -1;
        }
        if (!sim.HasInventory(player))
        {
            return -1;
        }
        // 奇观按原作要求限城堡时代起建，其余建筑的时代限制仍由 HUD 按钮控制。
        if (type == BuildingTypes.Wonder
            && sim.PlayerAge(player) < BuildingTypes.AgeOf(type))
        {
            return -1;
        }
        if (!CanPlace(world, sim.Grid, sim.Terrain, type, cellX, cellY, player))
        {
            return -1;
        }
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            if (sim.Resource(player, resourceKind) < cost.AmountOf(resourceKind))
            {
                return -1;
            }
        }
        long id = Place(world, sim.Grid, sim.Terrain, type, cellX, cellY, player);
        if (id < 0)
        {
            return -1;
        }
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(player, resourceKind, -cost.AmountOf(resourceKind));
        }
        sim.InvalidateFieldsForBlockedRect(
            cellX, cellY, BuildingTypes.SizeWidth(type), BuildingTypes.SizeHeight(type));
        return id;
    }

    /// <summary>
    /// 按段拖拽放置城墙体系：起止两格经 <see cref="WallSegment.Rasterize"/> 展开为整段，
    /// 单回合内原子落位——任一格非法或总造价不足则整段拒绝、不扣费、不落地。
    /// </summary>
    public static long[] IssuePlaceWallSegment(
        GameSim sim, long type, int startX, int startY, int endX, int endY, long player)
    {
        SimWorld world = sim.World;
        if (!BuildingTypes.IsWallLike(type))
        {
            return System.Array.Empty<long>();
        }
        if (!sim.HasInventory(player))
        {
            return System.Array.Empty<long>();
        }
        List<(int X, int Y)> cells = WallSegment.Rasterize(startX, startY, endX, endY);
        foreach ((int cellX, int cellY) in cells)
        {
            if (!CanPlace(world, sim.Grid, sim.Terrain, type, cellX, cellY, player))
            {
                return System.Array.Empty<long>();
            }
        }
        ResourceCost unitCost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            if (sim.Resource(player, resourceKind) < unitCost.AmountOf(resourceKind) * cells.Count)
            {
                return System.Array.Empty<long>();
            }
        }
        var ids = new long[cells.Count];
        for (int index = 0; index < cells.Count; index++)
        {
            ids[index] = Place(
                world, sim.Grid, sim.Terrain, type, cells[index].X, cells[index].Y, player);
        }
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(player, resourceKind, -unitCost.AmountOf(resourceKind) * cells.Count);
        }
        foreach ((int cellX, int cellY) in cells)
        {
            sim.InvalidateFieldsForBlockedRect(cellX, cellY, 1, 1);
        }
        return ids;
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
        int gateX = (int)Fixed.ToInt(l.位置.组件.Get(gate, l.位置.X));
        int gateY = (int)Fixed.ToInt(l.位置.组件.Get(gate, l.位置.Y));
        int gateWidth = (int)l.建筑.组件.Get(gate, l.建筑.SizeWidth);
        int gateHeight = (int)l.建筑.组件.Get(gate, l.建筑.SizeHeight);
        if (targetState == GateOpen)
        {
            sim.InvalidateFieldsForUnblockedRect(gateX, gateY, gateWidth, gateHeight);
        }
        else
        {
            sim.InvalidateFieldsForBlockedRect(gateX, gateY, gateWidth, gateHeight);
        }
        return true;
    }

    /// <summary>空田手动重播：仅本方已完工且耗尽的农田可用，扣木材后重填食物节点。</summary>
    public static bool IssueReseedFarm(GameSim sim, long building, long player)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.BuildingType)
            != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.State) != StateComplete)
        {
            return false;
        }
        if (l.阵营.组件.Get(building, l.阵营.TeamId) != player)
        {
            return false;
        }
        if (!l.资源节点.组件.Has(building))
        {
            return false;
        }
        if (l.资源节点.组件.Get(building, l.资源节点.Remaining) > 0)
        {
            return false;
        }
        if (sim.Resource(player, GameSim.ResourceWood) < BuildingTypes.FarmReseedCost)
        {
            return false;
        }
        if (!ReseedFarm(world, building))
        {
            return false;
        }
        sim.AddResource(player, GameSim.ResourceWood, -BuildingTypes.FarmReseedCost);
        return true;
    }

    /// <summary>村民开工：把已落位的地基交给 Construct 组件，清空采集状态并卸下修理。</summary>
    public static void IssueConstruct(SimWorld world, long villager, long building)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(villager) || !l.移动.组件.Has(villager))
        {
            return;
        }
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return;
        }
        if (l.建筑.组件.Get(building, l.建筑.State) != StateFoundation)
        {
            return;
        }
        if (l.采集.组件.Has(villager))
        {
            l.采集.组件.Set(villager, l.采集.GatherState, GatherSystem.GatherStateIdle);
            l.采集.组件.Set(villager, l.采集.NodeEntity, -1);
            l.采集.组件.Set(villager, l.采集.Progress, 0);
        }
        l.施工.组件.Attach(villager);
        l.施工.组件.Set(villager, l.施工.TargetBase, building);
        l.施工.组件.Set(villager, l.施工.State, ConstructActive);
        l.修理.组件.Detach(villager);
    }

    /// <summary>村民修理受损友方建筑或可修理单位：校验归属与目标状态后挂载 Repair 组件。</summary>
    public static bool IssueRepair(SimWorld world, long villager, long target, long player)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(villager) || !l.采集.组件.Has(villager))
        {
            return false;
        }
        if (l.阵营.组件.Get(villager, l.阵营.TeamId) != player)
        {
            return false;
        }
        if (!RepairSystem.CanRepair(world, villager, target))
        {
            return false;
        }
        l.采集.组件.Set(villager, l.采集.GatherState, GatherSystem.GatherStateIdle);
        l.采集.组件.Set(villager, l.采集.NodeEntity, -1);
        l.采集.组件.Set(villager, l.采集.Progress, 0);
        l.施工.组件.Detach(villager);
        l.修理.组件.Attach(villager);
        l.修理.组件.Set(villager, l.修理.TargetBase, target);
        l.修理.组件.Set(villager, l.修理.State, RepairSystem.StateActive);
        return true;
    }

    private static void SetBlock(SimWorld world, in BuildingLayout l, NavGrid grid, long id, bool value)
    {
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
        grid.SetBuildingBlockedRect(originX, originY, sizeWidth, sizeHeight, value);
        if (!value)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, false);
        }
    }
}
