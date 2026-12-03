namespace AoeSim;

/// <summary>
/// 建筑被僧侣招降后的统一易主结算：先清出旧驻军并结算旧主的研究退款，
/// 再清空生产队列与集结点，迁移人口上限与圣物槽归属，最后按新队伍重算血量与战斗属性。
/// 占地方块不随易主变化，导航阻塞保持原样，视野由增量视野系统按队伍变化自行刷新。
/// </summary>
public static class 建筑易主结算
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct 易主布局
    {
        public readonly 建筑列 建筑;
        public readonly 生命列 生命;
        public readonly 阵营列 阵营;
        public readonly 生产列 生产;
        public readonly 集结点列 集结点;
        public readonly 圣物槽列 圣物槽;

        public 易主布局(SimWorld world)
        {
            建筑 = new 建筑列(world);
            生命 = new 生命列(world);
            阵营 = new 阵营列(world);
            生产 = new 生产列(world);
            集结点 = new 集结点列(world);
            圣物槽 = new 圣物槽列(world);
        }
    }

    /// <summary>把已完工建筑整体移交给新队伍；未完工建筑或同队目标拒绝。成功返回 true。</summary>
    public static bool Transfer(GameSim sim, long building, long newTeam)
    {
        SimWorld world = sim.World;
        var l = new 易主布局(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.State) != BuildingSystem.StateComplete)
        {
            return false;
        }
        long oldTeam = l.阵营.组件.Get(building, l.阵营.TeamId);
        if (oldTeam == newTeam)
        {
            return false;
        }
        long type = l.建筑.组件.Get(building, l.建筑.BuildingType);

        GarrisonSystem.ReleaseAll(world, sim.Grid, sim.Terrain, building);
        ResearchSystem.CancelAt(sim, oldTeam, building);
        l.生产.组件.Detach(building);
        l.集结点.组件.Detach(building);

        long populationCap = BuildingTypes.PopulationCap(type);
        if (populationCap > 0)
        {
            PopulationSystem.AddCap(world, oldTeam, -populationCap);
            PopulationSystem.AddCap(world, newTeam, populationCap);
        }

        l.阵营.组件.Set(building, l.阵营.TeamId, newTeam);
        if (l.圣物槽.组件.Has(building))
        {
            l.圣物槽.组件.Set(building, l.圣物槽.TeamId, newTeam);
        }

        RefreshStructure(world, l, building, type, newTeam);
        return true;
    }

    /// <summary>按新队伍的塔等级与科技重算血量上限（按比例迁移当前血量）并刷新战斗属性。</summary>
    private static void RefreshStructure(
        SimWorld world, in 易主布局 l, long building, long type, long team)
    {
        long towerLevel = type == BuildingTypes.Tower
            ? TechCatalog.TeamTowerLevel(world, team)
            : 0;
        if (type == BuildingTypes.Tower)
        {
            l.建筑.组件.Set(building, l.建筑.TowerLevel, towerLevel);
        }
        long baseMaxHp = type == BuildingTypes.Tower
            ? BuildingTypes.TowerMaxHp(towerLevel)
            : BuildingTypes.MaxHp(type);
        long newMaxHp = TechCatalog.TeamEffectiveStat(
            world, team, TechCatalog.StatMaxHp, baseMaxHp, TechCatalog.TargetBuilding);
        long oldMaxHp = l.生命.组件.Get(building, l.生命.MaxHp);
        long oldHp = l.生命.组件.Get(building, l.生命.Hp);
        long newHp = oldMaxHp > 0 ? oldHp * newMaxHp / oldMaxHp : newMaxHp;
        newHp = System.Math.Clamp(newHp, 0, newMaxHp);
        if (oldHp > 0 && newHp <= 0)
        {
            newHp = 1;
        }
        l.生命.组件.Set(building, l.生命.MaxHp, newMaxHp);
        l.生命.组件.Set(building, l.生命.Hp, newHp);
        GarrisonSystem.RecalculateBuildingCombat(world, building);
    }
}
