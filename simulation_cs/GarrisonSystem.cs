using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑驻军与城镇警钟：单位进入城镇中心/塔楼后移出世界占位（摘掉 Position 等运行时组件），
/// 建筑按驻军数量与构成提升攻击；城镇警钟一键召集本玩家村民进最近的城镇中心，解除时按原工作复原。
/// 全部结算只用整数与实体 id 升序，随世界校验和同步。
/// </summary>
public static class GarrisonSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct GarrisonLayout
    {
        public readonly 攻击目标列 攻击目标;
        public readonly 建筑列 建筑;
        public readonly 战斗列 战斗;
        public readonly 交战列 交战;
        public readonly 占地列 占地;
        public readonly 生命列 生命;
        public readonly 驻军列 驻军;
        public readonly 驻守列 驻守;
        public readonly 采集列 采集;
        public readonly 僧侣列 僧侣;
        public readonly 移动列 移动;
        public readonly 指令列 指令;
        public readonly 位置列 位置;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 速度列 速度;

        public GarrisonLayout(SimWorld world)
        {
            攻击目标 = new 攻击目标列(world);
            建筑 = new 建筑列(world);
            战斗 = new 战斗列(world);
            交战 = new 交战列(world);
            占地 = new 占地列(world);
            生命 = new 生命列(world);
            驻军 = new 驻军列(world);
            驻守 = new 驻守列(world);
            采集 = new 采集列(world);
            僧侣 = new 僧侣列(world);
            移动 = new 移动列(world);
            指令 = new 指令列(world);
            位置 = new 位置列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
        }
    }

    public const long TownBellOff = 0;
    public const long TownBellSummoned = 1;

    /// <summary>驻军单位每 tick 的回血点数，速率远慢于僧侣，体现建筑休整的生存价值。</summary>
    public const long HpPerTick = 1;

    /// <summary>完工时为可驻军建筑挂上攻击所需的 Combat 与驻军账本；重复调用只补齐缺失列。</summary>
    public static void EnsureBuildingCombat(SimWorld world, long building) =>
        ApplyBuildingCombat(world, building, false);

    /// <summary>按建筑当前所属队伍的科技与文明重算攻击/射程/冷却/驻军容量，供建筑易主后刷新。</summary>
    public static void RecalculateBuildingCombat(SimWorld world, long building) =>
        ApplyBuildingCombat(world, building, true);

    private static void ApplyBuildingCombat(SimWorld world, long building, bool overwriteExisting)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return;
        }
        long type = l.建筑.组件.Get(building, l.建筑.BuildingType);
        if (!BuildingTypes.IsGarrisonable(type))
        {
            return;
        }
        long team = l.阵营.组件.Has(building)
            ? l.阵营.组件.Get(building, l.阵营.TeamId)
            : -1;
        // 箭塔攻击与驻军容量随塔等级提升，其余可驻军建筑沿用固定值。
        long towerLevel = type == BuildingTypes.Tower
            ? l.建筑.组件.Get(building, l.建筑.TowerLevel)
            : 0;
        long baseDamage = type == BuildingTypes.Tower
            ? BuildingTypes.TowerAttackDamage(towerLevel)
            : BuildingTypes.AttackDamage(type);
        long baseRange = type == BuildingTypes.Tower
            ? BuildingTypes.TowerAttackRange(towerLevel)
            : BuildingTypes.AttackRange(type);
        long baseCooldown = type == BuildingTypes.Tower
            ? BuildingTypes.TowerAttackCooldown(towerLevel)
            : BuildingTypes.AttackCooldown(type);
        long baseCapacity = type == BuildingTypes.Tower
            ? BuildingTypes.TowerGarrisonCapacity(towerLevel)
            : BuildingTypes.GarrisonCapacity(type);
        long damage = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatDamage,
            baseDamage, TechCatalog.TargetBuilding);
        long rangeMax = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatRangeMax,
            baseRange, TechCatalog.TargetBuilding);
        long cooldown = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatCooldown,
            baseCooldown, TechCatalog.TargetBuilding);
        // 可驻军建筑默认最小射程 2 格：贴边（切比雪夫距离 1）的攻城单位处于盲区；
        // 射击孔把最小射程降 1 格，从而能攻击贴边单位。距离口径见 CombatSystem.FootprintDistance。
        long rangeMin = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatMinRange,
            2, TechCatalog.TargetBuilding);
        rangeMin = System.Math.Max(0, rangeMin);
        if (!l.战斗.组件.Has(building))
        {
            l.战斗.组件.Attach(building);
            l.战斗.组件.Set(building, l.战斗.CooldownLeft, 0);
            l.战斗.组件.Set(building, l.战斗.Stance, CombatStance.StandGround);
            l.战斗.组件.Set(building, l.战斗.UnitType, UnitDefs.Swordsman);
            l.战斗.组件.Set(building, l.战斗.AttackClass, UnitAttackClass.Pierce);
            l.战斗.组件.Set(building, l.战斗.ArmorClass, UnitArmorClass.Building);
            l.战斗.组件.Set(building, l.战斗.IsRanged, 1);
        }
        else if (!overwriteExisting)
        {
            return;
        }
        l.战斗.组件.Set(building, l.战斗.Damage, damage);
        l.战斗.组件.Set(building, l.战斗.RangeMin, rangeMin);
        l.战斗.组件.Set(building, l.战斗.RangeMax, rangeMax);
        l.战斗.组件.Set(building, l.战斗.Cooldown, cooldown);
        if (!l.驻军.组件.Has(building))
        {
            l.驻军.组件.Attach(building);
            l.驻军.组件.Set(building, l.驻军.Count, 0);
            l.驻军.组件.Set(building, l.驻军.BonusDamage, 0);
        }
        l.驻军.组件.Set(building, l.驻军.Capacity, baseCapacity);
        l.驻军.组件.Set(building, l.驻军.BaseDamage, damage);
        l.驻军.组件.Set(building, l.驻军.BaseCooldown, cooldown);
    }

    public static long GarrisonCount(SimWorld world, long building)
    {
        var l = new GarrisonLayout(world);
        return l.驻军.组件.Has(building)
            ? l.驻军.组件.Get(building, l.驻军.Count)
            : 0;
    }

    public static bool CanGarrison(SimWorld world, long unit, long building)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(unit) || !l.位置.组件.Has(unit)
            || !l.移动.组件.Has(unit)
            || l.驻守.组件.Has(unit))
        {
            return false;
        }
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        long type = l.建筑.组件.Get(building, l.建筑.BuildingType);
        if (!BuildingTypes.IsGarrisonable(type))
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.State) != BuildingSystem.StateComplete)
        {
            return false;
        }
        if (l.建筑.组件.Has(unit)
            || l.资源节点.组件.Has(unit)
            || l.僧侣.组件.Has(unit))
        {
            return false;
        }
        if (l.阵营.组件.Get(unit, l.阵营.TeamId)
            != l.阵营.组件.Get(building, l.阵营.TeamId))
        {
            return false;
        }
        EnsureBuildingCombat(world, building);
        long count = l.驻军.组件.Get(building, l.驻军.Count);
        long capacity = l.驻军.组件.Get(building, l.驻军.Capacity);
        return count < capacity;
    }

    /// <summary>把单位收入建筑：记录其贡献与是否在采集，随后摘掉占位/移动/指令/采集组件，从世界与选择集中隐藏。</summary>
    public static bool TryGarrison(SimWorld world, long unit, long building, bool townBell)
    {
        var l = new GarrisonLayout(world);
        if (!CanGarrison(world, unit, building))
        {
            return false;
        }
        long contribution = ContributionOf(world, l, unit);
        l.驻守.组件.Attach(unit);
        l.驻守.组件.Set(unit, l.驻守.TargetEntity, building);
        l.驻守.组件.Set(unit, l.驻守.TownBell, townBell ? TownBellSummoned : TownBellOff);
        l.驻守.组件.Set(unit, l.驻守.Contribution, contribution);
        l.驻守.组件.Set(unit, l.驻守.HadGather, l.采集.组件.Has(unit) ? 1 : 0);

        long count = l.驻军.组件.Get(building, l.驻军.Count) + 1;
        l.驻军.组件.Set(building, l.驻军.Count, count);
        long bonus = l.驻军.组件.Get(building, l.驻军.BonusDamage) + contribution;
        l.驻军.组件.Set(building, l.驻军.BonusDamage, bonus);

        if (l.移动.组件.Has(unit))
        {
            l.移动.组件.Set(unit, l.移动.Active, 0);
        }
        l.位置.组件.Detach(unit);
        l.移动.组件.Detach(unit);
        l.速度.组件.Detach(unit);
        l.占地.组件.Detach(unit);
        l.指令.组件.Detach(unit);
        l.采集.组件.Detach(unit);
        l.攻击目标.组件.Detach(unit);
        l.交战.组件.Detach(unit);
        return true;
    }

    /// <summary>解除单个单位驻军，在建筑周边就近落位；采集组件按进入前的记录决定是否复原。</summary>
    public static bool Release(SimWorld world, NavGrid grid, TerrainGrid terrain, long unit)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(unit) || !l.驻守.组件.Has(unit))
        {
            return false;
        }
        long building = l.驻守.组件.Get(unit, l.驻守.TargetEntity);
        long contribution = l.驻守.组件.Get(unit, l.驻守.Contribution);
        bool hadGather = l.驻守.组件.Get(unit, l.驻守.HadGather) != 0;

        if (world.IsAlive(building) && l.驻军.组件.Has(building))
        {
            long count = l.驻军.组件.Get(building, l.驻军.Count);
            long bonus = l.驻军.组件.Get(building, l.驻军.BonusDamage);
            l.驻军.组件.Set(building, l.驻军.Count, count > 0 ? count - 1 : 0);
            long next = bonus - contribution;
            l.驻军.组件.Set(building, l.驻军.BonusDamage, next > 0 ? next : 0);
        }

        int cellX = 0;
        int cellY = 0;
        if (world.IsAlive(building) && l.位置.组件.Has(building))
        {
            (cellX, cellY) = FindReleaseCell(world, l, grid, terrain, building);
        }
        l.位置.组件.Attach(unit);
        l.位置.组件.Set(unit, l.位置.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        l.位置.组件.Set(unit, l.位置.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        l.移动.组件.Attach(unit);
        l.移动.组件.Set(unit, l.移动.TargetX, cellX);
        l.移动.组件.Set(unit, l.移动.TargetY, cellY);
        l.移动.组件.Set(unit, l.移动.Active, 0);
        l.速度.组件.Attach(unit);
        l.速度.组件.Set(unit, l.速度.X, 0);
        l.速度.组件.Set(unit, l.速度.Y, 0);
        l.占地.组件.Attach(unit);
        l.占地.组件.Set(unit, l.占地.FootprintWidth, 1);
        l.占地.组件.Set(unit, l.占地.FootprintHeight, 1);
        if (hadGather)
        {
            l.采集.组件.Attach(unit);
        }
        l.驻守.组件.Detach(unit);
        return true;
    }

    /// <summary>建筑被摧毁时把其中的驻军全部放出，避免单位被锁在废墟里。</summary>
    public static int ReleaseAll(SimWorld world, NavGrid grid, TerrainGrid terrain, long building)
    {
        var l = new GarrisonLayout(world);
        var units = new List<long>();
        ComponentStore store = l.驻守.组件.Store;
        foreach (long id in store.ActiveIds())
        {
            if (l.驻守.组件.Get(id, l.驻守.TargetEntity) == building)
            {
                units.Add(id);
            }
        }
        int released = 0;
        foreach (long id in units)
        {
            if (Release(world, grid, terrain, id))
            {
                released += 1;
            }
        }
        return released;
    }

    /// <summary>城镇警钟召集：本玩家所有在野外采集的村民就近进入有容量的己方城镇中心，容量满者留在外面。</summary>
    public static int SummonTownBell(SimWorld world, NavGrid grid, TerrainGrid terrain, long team)
    {
        var l = new GarrisonLayout(world);
        var centers = new List<long>();
        var counts = new List<long>();
        var capacities = new List<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.TownCenter)
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            EnsureBuildingCombat(world, id);
            centers.Add(id);
            counts.Add(l.驻军.组件.Get(id, l.驻军.Count));
            capacities.Add(l.驻军.组件.Get(id, l.驻军.Capacity));
        }
        if (centers.Count == 0)
        {
            return 0;
        }

        var villagers = new List<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id)
                || !l.位置.组件.Has(id)
                || !l.采集.组件.Has(id)
                || l.驻守.组件.Has(id))
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            villagers.Add(id);
        }

        int summoned = 0;
        foreach (long villager in villagers)
        {
            int best = -1;
            long bestDistance = 0;
            int villagerX = (int)Fixed.ToInt(l.位置.组件.Get(villager, l.位置.X));
            int villagerY = (int)Fixed.ToInt(l.位置.组件.Get(villager, l.位置.Y));
            for (int index = 0; index < centers.Count; index++)
            {
                if (counts[index] >= capacities[index])
                {
                    continue;
                }
                int centerX = (int)Fixed.ToInt(l.位置.组件.Get(centers[index], l.位置.X));
                int centerY = (int)Fixed.ToInt(l.位置.组件.Get(centers[index], l.位置.Y));
                long distance = System.Math.Abs(villagerX - centerX) + System.Math.Abs(villagerY - centerY);
                if (best < 0 || distance < bestDistance
                    || (distance == bestDistance && centers[index] < centers[best]))
                {
                    best = index;
                    bestDistance = distance;
                }
            }
            if (best < 0)
            {
                continue;
            }
            if (TryGarrison(world, villager, centers[best], true))
            {
                counts[best] += 1;
                summoned += 1;
            }
        }
        return summoned;
    }

    /// <summary>城镇警钟解除：只放出由警钟召集的村民，手动驻军的单位不受影响。</summary>
    public static int DismissTownBell(SimWorld world, NavGrid grid, TerrainGrid terrain, long team)
    {
        var l = new GarrisonLayout(world);
        var units = new List<long>();
        ComponentStore store = l.驻守.组件.Store;
        foreach (long id in store.ActiveIds())
        {
            if (l.驻守.组件.Get(id, l.驻守.TownBell) != TownBellSummoned)
            {
                continue;
            }
            if (!world.IsAlive(id)
                || l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            units.Add(id);
        }
        int dismissed = 0;
        foreach (long id in units)
        {
            if (Release(world, grid, terrain, id))
            {
                dismissed += 1;
            }
        }
        return dismissed;
    }

    /// <summary>每 tick 让驻军单位按固定速率回血（封顶于上限），再按驻军数量刷新建筑伤害与冷却；弓兵（远程）计入双倍伤害，人数越多射速越快。</summary>
    public static void Step(SimWorld world)
    {
        var l = new GarrisonLayout(world);
        HealGarrisonedUnits(world, l);
        ComponentStore store = l.驻军.组件.Store;
        if (store.Count == 0)
        {
            return;
        }
        foreach (long id in store.ActiveIds())
        {
            // 冲车等非建筑载体只借驻军账本记人数，不参与建筑箭矢的伤害/冷却结算。
            if (!world.IsAlive(id) || !l.战斗.组件.Has(id) || !l.建筑.组件.Has(id))
            {
                continue;
            }
            long baseDamage = l.驻军.组件.Get(id, l.驻军.BaseDamage);
            long bonus = l.驻军.组件.Get(id, l.驻军.BonusDamage);
            long baseCooldown = l.驻军.组件.Get(id, l.驻军.BaseCooldown);
            long count = l.驻军.组件.Get(id, l.驻军.Count);
            l.战斗.组件.Set(id, l.战斗.Damage, baseDamage + bonus);
            long cooldown = baseCooldown - count / 5;
            if (cooldown < 2)
            {
                cooldown = 2;
            }
            l.战斗.组件.Set(id, l.战斗.Cooldown, cooldown);
        }
    }

    /// <summary>逐个存活驻军单位按所属建筑登记回血；建筑已毁（异常）或满血时跳过，整数运算随校验和同步。</summary>
    private static void HealGarrisonedUnits(SimWorld world, in GarrisonLayout l)
    {
        ComponentStore store = l.驻守.组件.Store;
        if (store.Count == 0)
        {
            return;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || !l.生命.组件.Has(id))
            {
                continue;
            }
            long building = l.驻守.组件.Get(id, l.驻守.TargetEntity);
            // 只有建筑驻军回血，冲车乘员不回血（保留建筑休整语义）。
            if (!world.IsAlive(building)
                || !l.驻军.组件.Has(building)
                || !l.建筑.组件.Has(building))
            {
                continue;
            }
            long hp = l.生命.组件.Get(id, l.生命.Hp);
            long maxHp = l.生命.组件.Get(id, l.生命.MaxHp);
            if (hp >= maxHp)
            {
                continue;
            }
            l.生命.组件.Set(id, l.生命.Hp, System.Math.Min(maxHp, hp + HpPerTick));
        }
    }

    private static long ContributionOf(SimWorld world, in GarrisonLayout l, long unit)
    {
        if (!l.战斗.组件.Has(unit))
        {
            return 1;
        }
        long ranged = l.战斗.组件.Get(unit, l.战斗.IsRanged);
        long unitType = l.战斗.组件.Get(unit, l.战斗.UnitType);
        return ranged != 0 || unitType == UnitDefs.Archer ? 2 : 1;
    }

    private static (int, int) FindReleaseCell(
        SimWorld world, in GarrisonLayout l, NavGrid grid, TerrainGrid terrain, long building)
    {
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(building, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(building, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(building, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(building, l.建筑.SizeHeight);
        if (sizeWidth < 1)
        {
            sizeWidth = 1;
        }
        if (sizeHeight < 1)
        {
            sizeHeight = 1;
        }
        int centerX = originX + sizeWidth / 2;
        int centerY = originY + sizeHeight / 2;
        int bestX = -1;
        int bestY = -1;
        long bestDistance = 0;
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (cellX >= originX && cellX < originX + sizeWidth
                    && cellY >= originY && cellY < originY + sizeHeight)
                {
                    continue;
                }
                if (!grid.InBounds(cellX, cellY) || grid.IsBlocked(cellX, cellY))
                {
                    continue;
                }
                byte terrainType = terrain.TypeAt(cellX, cellY);
                if (terrainType == TerrainGrid.TypeWater || terrainType == TerrainGrid.TypeCliff)
                {
                    continue;
                }
                long distance = System.Math.Abs(cellX - centerX) + System.Math.Abs(cellY - centerY);
                if (bestX < 0 || distance < bestDistance
                    || (distance == bestDistance
                        && (cellX < bestX || (cellX == bestX && cellY < bestY))))
                {
                    bestX = cellX;
                    bestY = cellY;
                    bestDistance = distance;
                }
            }
        }
        if (bestX < 0)
        {
            return (originX, originY);
        }
        return (bestX, bestY);
    }
}
