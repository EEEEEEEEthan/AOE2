using System.Collections.Generic;

namespace AoeSim;

public static partial class BuildingSystem
{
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

}
