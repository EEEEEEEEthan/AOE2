using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑驻军与城镇警钟：单位进入城镇中心/塔楼后移出世界占位（摘掉 Position 等运行时组件），
/// 建筑每次齐射按驻军人数逐支追加箭矢；城镇警钟一键召集本玩家村民进最近的城镇中心，解除时按原工作复原。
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
        应用建筑战斗属性(world, building, false);

    /// <summary>按建筑当前所属队伍的科技与文明重算攻击/射程/冷却/驻军容量，供建筑易主后刷新。</summary>
    public static void RecalculateBuildingCombat(SimWorld world, long building) =>
        应用建筑战斗属性(world, building, true);

    private static void 应用建筑战斗属性(SimWorld world, long building, bool overwriteExisting)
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
        long 目标 = TechCatalog.建筑效果对象(type);
        long damage = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatDamage,
            baseDamage, 目标);
        long rangeMax = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatRangeMax,
            baseRange, 目标);
        long cooldown = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatCooldown,
            baseCooldown, 目标);
        // 可驻军建筑默认最小射程 2 格：贴边（切比雪夫距离 1）的攻城单位处于盲区；
        // 射击孔把最小射程降 1 格，从而能攻击贴边单位。火炮塔无贴身盲区。
        long 基础最小射程 = type == BuildingTypes.BombardTower ? 0 : 2;
        long rangeMin = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatMinRange,
            基础最小射程, 目标);
        rangeMin = System.Math.Max(0, rangeMin);
        if (!l.战斗.组件.Has(building))
        {
            l.战斗.组件.Attach(building);
            l.战斗.组件.Set(building, l.战斗.CooldownLeft, 0);
            l.战斗.组件.Set(building, l.战斗.Stance, CombatStance.StandGround);
            // 火炮塔按火炮口径结算：攻城攻击类型、兵种借用火炮以吃对建筑加成。
            bool 火炮塔 = type == BuildingTypes.BombardTower;
            l.战斗.组件.Set(
                building, l.战斗.UnitType,
                火炮塔 ? UnitDefs.BombardCannon : UnitDefs.Swordsman);
            l.战斗.组件.Set(
                building, l.战斗.AttackClass,
                火炮塔 ? UnitAttackClass.Siege : UnitAttackClass.Pierce);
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
        if (l.建筑.组件.Get(building, l.建筑.State) != 建筑系统.StateComplete)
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
        l.驻守.组件.Attach(unit);
        l.驻守.组件.Set(unit, l.驻守.TargetEntity, building);
        l.驻守.组件.Set(unit, l.驻守.TownBell, townBell ? TownBellSummoned : TownBellOff);
        l.驻守.组件.Set(unit, l.驻守.HadGather, l.采集.组件.Has(unit) ? 1 : 0);

        long count = l.驻军.组件.Get(building, l.驻军.Count) + 1;
        l.驻军.组件.Set(building, l.驻军.Count, count);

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
        bool hadGather = l.驻守.组件.Get(unit, l.驻守.HadGather) != 0;

        if (world.IsAlive(building) && l.驻军.组件.Has(building))
        {
            long count = l.驻军.组件.Get(building, l.驻军.Count);
            l.驻军.组件.Set(building, l.驻军.Count, count > 0 ? count - 1 : 0);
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

    /// <summary>把建筑内的驻军逐个放出到建筑周边。用于玩家主动放出、建筑易主或主动删除；建筑被摧毁时应走 <see cref="击杀驻军"/> 令驻军随建筑阵亡。</summary>
    public static int 放出全部驻军(SimWorld world, NavGrid grid, TerrainGrid terrain, long building)
    {
        var 布局 = new GarrisonLayout(world);
        var 单位列表 = new List<long>();
        ComponentStore 驻守列 = 布局.驻守.组件.Store;
        foreach (long 编号 in 驻守列.ActiveIds())
        {
            if (布局.驻守.组件.Get(编号, 布局.驻守.TargetEntity) == building)
            {
                单位列表.Add(编号);
            }
        }
        int 放出数 = 0;
        foreach (long 编号 in 单位列表)
        {
            if (Release(world, grid, terrain, 编号))
            {
                放出数 += 1;
            }
        }
        return 放出数;
    }

    /// <summary>
    /// 建筑被摧毁时按驻军账本清除其中全部单位：先归还其占用的人口再销毁实体，令驻军随建筑一同阵亡，
    /// 废墟不留人也不回到世界（口径对标运输船 <see cref="TransportSystem.SinkPassengers"/>、冲车 <see cref="RamGarrisonSystem.KillPassengers"/>）。
    /// 主动「放出驻军」仍走 <see cref="放出全部驻军"/>，不受影响。
    /// </summary>
    public static int 击杀驻军(SimWorld world, long building)
    {
        var 布局 = new GarrisonLayout(world);
        var 单位列表 = new List<long>();
        ComponentStore 驻守列 = 布局.驻守.组件.Store;
        foreach (long 编号 in 驻守列.ActiveIds())
        {
            if (布局.驻守.组件.Get(编号, 布局.驻守.TargetEntity) == building)
            {
                单位列表.Add(编号);
            }
        }
        foreach (long 编号 in 单位列表)
        {
            PopulationSystem.Release(world, 编号);
            world.Despawn(编号);
        }
        return 单位列表.Count;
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
            if (l.建筑.组件.Get(id, l.建筑.State) != 建筑系统.StateComplete)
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

    /// <summary>每 tick 让驻军单位按固定速率回血（封顶于上限），并把建筑伤害与冷却锁回不使用驻军加成的基础值。</summary>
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
            // 驻军不再叠伤害或缩短冷却，改由 CombatSystem 按人数逐支追加箭矢。
            l.战斗.组件.Set(id, l.战斗.Damage, l.驻军.组件.Get(id, l.驻军.BaseDamage));
            l.战斗.组件.Set(id, l.战斗.Cooldown, l.驻军.组件.Get(id, l.驻军.BaseCooldown));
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
