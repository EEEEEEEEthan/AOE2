using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑驻军与城镇警钟：单位进入城镇中心/塔楼后移出世界占位（摘掉 Position 等运行时组件），
/// 建筑按驻军数量与构成提升攻击；城镇警钟一键召集本玩家村民进最近的城镇中心，解除时按原工作复原。
/// 全部结算只用整数与实体 id 升序，随世界校验和同步。
/// </summary>
public static class GarrisonSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct GarrisonLayout
    {
        public readonly ComponentAccess AttackTarget;
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess Engage;
        public readonly ComponentAccess Footprint;
        public readonly ComponentAccess Garrison;
        public readonly ComponentAccess Garrisoned;
        public readonly ComponentAccess Gather;
        public readonly ComponentAccess Monk;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Order;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Velocity;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Combat_ArmorClass;
        public readonly ColumnSlot Combat_AttackClass;
        public readonly ColumnSlot Combat_Cooldown;
        public readonly ColumnSlot Combat_CooldownLeft;
        public readonly ColumnSlot Combat_Damage;
        public readonly ColumnSlot Combat_IsRanged;
        public readonly ColumnSlot Combat_RangeMax;
        public readonly ColumnSlot Combat_RangeMin;
        public readonly ColumnSlot Combat_Stance;
        public readonly ColumnSlot Combat_UnitType;
        public readonly ColumnSlot Footprint_FootprintHeight;
        public readonly ColumnSlot Footprint_FootprintWidth;
        public readonly ColumnSlot Garrison_BaseCooldown;
        public readonly ColumnSlot Garrison_BaseDamage;
        public readonly ColumnSlot Garrison_BonusDamage;
        public readonly ColumnSlot Garrison_Capacity;
        public readonly ColumnSlot Garrison_Count;
        public readonly ColumnSlot Garrisoned_Contribution;
        public readonly ColumnSlot Garrisoned_HadGather;
        public readonly ColumnSlot Garrisoned_TargetEntity;
        public readonly ColumnSlot Garrisoned_TownBell;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;

        public GarrisonLayout(SimWorld world)
        {
            AttackTarget = world.Access(SimComponents.AttackTarget);
            Building = world.Access(SimComponents.Building);
            Combat = world.Access(SimComponents.Combat);
            Engage = world.Access(SimComponents.Engage);
            Footprint = world.Access(SimComponents.Footprint);
            Garrison = world.Access(SimComponents.Garrison);
            Garrisoned = world.Access(SimComponents.Garrisoned);
            Gather = world.Access(SimComponents.Gather);
            Monk = world.Access(SimComponents.Monk);
            Move = world.Access(SimComponents.Move);
            Order = world.Access(SimComponents.Order);
            Position = world.Access(SimComponents.Position);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            Team = world.Access(SimComponents.Team);
            Velocity = world.Access(SimComponents.Velocity);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Combat_ArmorClass = Combat.Slot(SimComponents.ArmorClass);
            Combat_AttackClass = Combat.Slot(SimComponents.AttackClass);
            Combat_Cooldown = Combat.Slot(SimComponents.Cooldown);
            Combat_CooldownLeft = Combat.Slot(SimComponents.CooldownLeft);
            Combat_Damage = Combat.Slot(SimComponents.Damage);
            Combat_IsRanged = Combat.Slot(SimComponents.IsRanged);
            Combat_RangeMax = Combat.Slot(SimComponents.RangeMax);
            Combat_RangeMin = Combat.Slot(SimComponents.RangeMin);
            Combat_Stance = Combat.Slot(SimComponents.Stance);
            Combat_UnitType = Combat.Slot(SimComponents.UnitType);
            Footprint_FootprintHeight = Footprint.Slot(SimComponents.FootprintHeight);
            Footprint_FootprintWidth = Footprint.Slot(SimComponents.FootprintWidth);
            Garrison_BaseCooldown = Garrison.Slot(SimComponents.BaseCooldown);
            Garrison_BaseDamage = Garrison.Slot(SimComponents.BaseDamage);
            Garrison_BonusDamage = Garrison.Slot(SimComponents.BonusDamage);
            Garrison_Capacity = Garrison.Slot(SimComponents.Capacity);
            Garrison_Count = Garrison.Slot(SimComponents.Count);
            Garrisoned_Contribution = Garrisoned.Slot(SimComponents.Contribution);
            Garrisoned_HadGather = Garrisoned.Slot(SimComponents.HadGather);
            Garrisoned_TargetEntity = Garrisoned.Slot(SimComponents.TargetEntity);
            Garrisoned_TownBell = Garrisoned.Slot(SimComponents.TownBell);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
        }
    }

    public const long TownBellOff = 0;
    public const long TownBellSummoned = 1;

    /// <summary>完工时为可驻军建筑挂上攻击所需的 Combat 与驻军账本；重复调用只补齐缺失列。</summary>
    public static void EnsureBuildingCombat(SimWorld world, long building)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return;
        }
        long type = l.Building.Get(building, l.Building_BuildingType);
        if (!BuildingTypes.IsGarrisonable(type))
        {
            return;
        }
        long team = l.Team.Has(building)
            ? l.Team.Get(building, l.Team_TeamId)
            : -1;
        long damage = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatDamage,
            BuildingTypes.AttackDamage(type), TechCatalog.TargetBuilding);
        long rangeMax = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatRangeMax,
            BuildingTypes.AttackRange(type), TechCatalog.TargetBuilding);
        long cooldown = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatCooldown,
            BuildingTypes.AttackCooldown(type), TechCatalog.TargetBuilding);
        if (!l.Combat.Has(building))
        {
            l.Combat.Attach(building);
            l.Combat.Set(building, l.Combat_Damage, damage);
            l.Combat.Set(building, l.Combat_RangeMin, 0);
            l.Combat.Set(building, l.Combat_RangeMax, rangeMax);
            l.Combat.Set(building, l.Combat_Cooldown, cooldown);
            l.Combat.Set(building, l.Combat_CooldownLeft, 0);
            l.Combat.Set(building, l.Combat_Stance, CombatStance.StandGround);
            l.Combat.Set(building, l.Combat_UnitType, UnitDefs.Swordsman);
            l.Combat.Set(building, l.Combat_AttackClass, UnitAttackClass.Pierce);
            l.Combat.Set(building, l.Combat_ArmorClass, UnitArmorClass.Building);
            l.Combat.Set(building, l.Combat_IsRanged, 1);
        }
        if (!l.Garrison.Has(building))
        {
            l.Garrison.Attach(building);
            l.Garrison.Set(building, l.Garrison_Count, 0);
            l.Garrison.Set(building, l.Garrison_Capacity, BuildingTypes.GarrisonCapacity(type));
            l.Garrison.Set(building, l.Garrison_BaseDamage, damage);
            l.Garrison.Set(building, l.Garrison_BaseCooldown, cooldown);
            l.Garrison.Set(building, l.Garrison_BonusDamage, 0);
        }
    }

    public static long GarrisonCount(SimWorld world, long building)
    {
        var l = new GarrisonLayout(world);
        return l.Garrison.Has(building)
            ? l.Garrison.Get(building, l.Garrison_Count)
            : 0;
    }

    public static bool CanGarrison(SimWorld world, long unit, long building)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(unit) || !l.Position.Has(unit)
            || !l.Move.Has(unit)
            || l.Garrisoned.Has(unit))
        {
            return false;
        }
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return false;
        }
        long type = l.Building.Get(building, l.Building_BuildingType);
        if (!BuildingTypes.IsGarrisonable(type))
        {
            return false;
        }
        if (l.Building.Get(building, l.Building_State) != BuildingSystem.StateComplete)
        {
            return false;
        }
        if (l.Building.Has(unit)
            || l.ResourceNode.Has(unit)
            || l.Monk.Has(unit))
        {
            return false;
        }
        if (l.Team.Get(unit, l.Team_TeamId)
            != l.Team.Get(building, l.Team_TeamId))
        {
            return false;
        }
        EnsureBuildingCombat(world, building);
        long count = l.Garrison.Get(building, l.Garrison_Count);
        long capacity = l.Garrison.Get(building, l.Garrison_Capacity);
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
        l.Garrisoned.Attach(unit);
        l.Garrisoned.Set(unit, l.Garrisoned_TargetEntity, building);
        l.Garrisoned.Set(unit, l.Garrisoned_TownBell, townBell ? TownBellSummoned : TownBellOff);
        l.Garrisoned.Set(unit, l.Garrisoned_Contribution, contribution);
        l.Garrisoned.Set(unit, l.Garrisoned_HadGather, l.Gather.Has(unit) ? 1 : 0);

        long count = l.Garrison.Get(building, l.Garrison_Count) + 1;
        l.Garrison.Set(building, l.Garrison_Count, count);
        long bonus = l.Garrison.Get(building, l.Garrison_BonusDamage) + contribution;
        l.Garrison.Set(building, l.Garrison_BonusDamage, bonus);

        if (l.Move.Has(unit))
        {
            l.Move.Set(unit, l.Move_Active, 0);
        }
        l.Position.Detach(unit);
        l.Move.Detach(unit);
        l.Velocity.Detach(unit);
        l.Footprint.Detach(unit);
        l.Order.Detach(unit);
        l.Gather.Detach(unit);
        l.AttackTarget.Detach(unit);
        l.Engage.Detach(unit);
        return true;
    }

    /// <summary>解除单个单位驻军，在建筑周边就近落位；采集组件按进入前的记录决定是否复原。</summary>
    public static bool Release(SimWorld world, NavGrid grid, TerrainGrid terrain, long unit)
    {
        var l = new GarrisonLayout(world);
        if (!world.IsAlive(unit) || !l.Garrisoned.Has(unit))
        {
            return false;
        }
        long building = l.Garrisoned.Get(unit, l.Garrisoned_TargetEntity);
        long contribution = l.Garrisoned.Get(unit, l.Garrisoned_Contribution);
        bool hadGather = l.Garrisoned.Get(unit, l.Garrisoned_HadGather) != 0;

        if (world.IsAlive(building) && l.Garrison.Has(building))
        {
            long count = l.Garrison.Get(building, l.Garrison_Count);
            long bonus = l.Garrison.Get(building, l.Garrison_BonusDamage);
            l.Garrison.Set(building, l.Garrison_Count, count > 0 ? count - 1 : 0);
            long next = bonus - contribution;
            l.Garrison.Set(building, l.Garrison_BonusDamage, next > 0 ? next : 0);
        }

        int cellX = 0;
        int cellY = 0;
        if (world.IsAlive(building) && l.Position.Has(building))
        {
            (cellX, cellY) = FindReleaseCell(world, l, grid, terrain, building);
        }
        l.Position.Attach(unit);
        l.Position.Set(unit, l.Position_X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        l.Position.Set(unit, l.Position_Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        l.Move.Attach(unit);
        l.Move.Set(unit, l.Move_TargetX, cellX);
        l.Move.Set(unit, l.Move_TargetY, cellY);
        l.Move.Set(unit, l.Move_Active, 0);
        l.Velocity.Attach(unit);
        l.Velocity.Set(unit, l.Velocity_X, 0);
        l.Velocity.Set(unit, l.Velocity_Y, 0);
        l.Footprint.Attach(unit);
        l.Footprint.Set(unit, l.Footprint_FootprintWidth, 1);
        l.Footprint.Set(unit, l.Footprint_FootprintHeight, 1);
        if (hadGather)
        {
            l.Gather.Attach(unit);
        }
        l.Garrisoned.Detach(unit);
        return true;
    }

    /// <summary>建筑被摧毁时把其中的驻军全部放出，避免单位被锁在废墟里。</summary>
    public static int ReleaseAll(SimWorld world, NavGrid grid, TerrainGrid terrain, long building)
    {
        var l = new GarrisonLayout(world);
        var units = new List<long>();
        ComponentStore store = l.Garrisoned.Store;
        foreach (long id in store.ActiveIds())
        {
            if (l.Garrisoned.Get(id, l.Garrisoned_TargetEntity) == building)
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
            if (!world.IsAlive(id) || !l.Building.Has(id))
            {
                continue;
            }
            if (l.Building.Get(id, l.Building_BuildingType) != BuildingTypes.TownCenter)
            {
                continue;
            }
            if (l.Building.Get(id, l.Building_State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) != team)
            {
                continue;
            }
            EnsureBuildingCombat(world, id);
            centers.Add(id);
            counts.Add(l.Garrison.Get(id, l.Garrison_Count));
            capacities.Add(l.Garrison.Get(id, l.Garrison_Capacity));
        }
        if (centers.Count == 0)
        {
            return 0;
        }

        var villagers = new List<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id)
                || !l.Position.Has(id)
                || !l.Gather.Has(id)
                || l.Garrisoned.Has(id))
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) != team)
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
            int villagerX = (int)Fixed.ToInt(l.Position.Get(villager, l.Position_X));
            int villagerY = (int)Fixed.ToInt(l.Position.Get(villager, l.Position_Y));
            for (int index = 0; index < centers.Count; index++)
            {
                if (counts[index] >= capacities[index])
                {
                    continue;
                }
                int centerX = (int)Fixed.ToInt(l.Position.Get(centers[index], l.Position_X));
                int centerY = (int)Fixed.ToInt(l.Position.Get(centers[index], l.Position_Y));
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
        ComponentStore store = l.Garrisoned.Store;
        foreach (long id in store.ActiveIds())
        {
            if (l.Garrisoned.Get(id, l.Garrisoned_TownBell) != TownBellSummoned)
            {
                continue;
            }
            if (!world.IsAlive(id)
                || l.Team.Get(id, l.Team_TeamId) != team)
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

    /// <summary>每 tick 按驻军数量刷新建筑伤害与冷却；弓兵（远程）计入双倍伤害，人数越多射速越快。</summary>
    public static void Step(SimWorld world)
    {
        var l = new GarrisonLayout(world);
        ComponentStore store = l.Garrison.Store;
        if (store.Count == 0)
        {
            return;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || !l.Combat.Has(id))
            {
                continue;
            }
            long baseDamage = l.Garrison.Get(id, l.Garrison_BaseDamage);
            long bonus = l.Garrison.Get(id, l.Garrison_BonusDamage);
            long baseCooldown = l.Garrison.Get(id, l.Garrison_BaseCooldown);
            long count = l.Garrison.Get(id, l.Garrison_Count);
            l.Combat.Set(id, l.Combat_Damage, baseDamage + bonus);
            long cooldown = baseCooldown - count / 5;
            if (cooldown < 2)
            {
                cooldown = 2;
            }
            l.Combat.Set(id, l.Combat_Cooldown, cooldown);
        }
    }

    private static long ContributionOf(SimWorld world, in GarrisonLayout l, long unit)
    {
        if (!l.Combat.Has(unit))
        {
            return 1;
        }
        long ranged = l.Combat.Get(unit, l.Combat_IsRanged);
        long unitType = l.Combat.Get(unit, l.Combat_UnitType);
        return ranged != 0 || unitType == UnitDefs.Archer ? 2 : 1;
    }

    private static (int, int) FindReleaseCell(
        SimWorld world, in GarrisonLayout l, NavGrid grid, TerrainGrid terrain, long building)
    {
        int originX = (int)Fixed.ToInt(l.Position.Get(building, l.Position_X));
        int originY = (int)Fixed.ToInt(l.Position.Get(building, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(building, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(building, l.Building_SizeHeight);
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
