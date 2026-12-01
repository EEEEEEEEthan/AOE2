using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 远程弹道：按格子距离与弹速算出命中所需 tick，到达时才结算伤害。
/// 投石车/投石机命中按落点做范围溅射，遍历实体按 id 升序、全程整数，保证确定性。
/// </summary>
public static class ProjectileSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct ProjectileLayout
    {
        public readonly ComponentAccess Aboard;
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess Footprint;
        public readonly ComponentAccess Garrisoned;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess PlayerProgress;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Projectile;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Combat_ArmorClass;
        public readonly ColumnSlot Combat_Damage;
        public readonly ColumnSlot Combat_IsRanged;
        public readonly ColumnSlot Combat_UnitType;
        public readonly ColumnSlot Footprint_FootprintHeight;
        public readonly ColumnSlot Footprint_FootprintWidth;
        public readonly ColumnSlot Health_Hp;
        public readonly ColumnSlot PlayerProgress_Research;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Projectile_ProjectileAttackClass;
        public readonly ColumnSlot Projectile_ProjectileDamage;
        public readonly ColumnSlot Projectile_ProjectileImpactX;
        public readonly ColumnSlot Projectile_ProjectileImpactY;
        public readonly ColumnSlot Projectile_ProjectileRadius;
        public readonly ColumnSlot Projectile_ProjectileRawDamage;
        public readonly ColumnSlot Projectile_ProjectileSource;
        public readonly ColumnSlot Projectile_ProjectileTarget;
        public readonly ColumnSlot Projectile_ProjectileTicksLeft;
        public readonly ColumnSlot Projectile_ProjectileUnitType;
        public readonly ColumnSlot Team_TeamId;

        public readonly ColumnSlot Combat_ArmorMelee;
        public readonly ColumnSlot Combat_ArmorPierce;
        public readonly ColumnSlot Combat_ArmorSiege;
        public readonly ColumnSlot Combat_AttackClass;

        public ProjectileLayout(SimWorld world)
        {
            Aboard = world.Access(SimComponents.Aboard);
            Building = world.Access(SimComponents.Building);
            Combat = world.Access(SimComponents.Combat);
            Footprint = world.Access(SimComponents.Footprint);
            Garrisoned = world.Access(SimComponents.Garrisoned);
            Health = world.Access(SimComponents.Health);
            PlayerProgress = world.Access(SimComponents.PlayerProgress);
            Position = world.Access(SimComponents.Position);
            Projectile = world.Access(SimComponents.Projectile);
            Team = world.Access(SimComponents.Team);
            Combat_ArmorClass = Combat.Slot(SimComponents.ArmorClass);
            Combat_Damage = Combat.Slot(SimComponents.Damage);
            Combat_IsRanged = Combat.Slot(SimComponents.IsRanged);
            Combat_UnitType = Combat.Slot(SimComponents.UnitType);
            Footprint_FootprintHeight = Footprint.Slot(SimComponents.FootprintHeight);
            Footprint_FootprintWidth = Footprint.Slot(SimComponents.FootprintWidth);
            Health_Hp = Health.Slot(SimComponents.Hp);
            PlayerProgress_Research = PlayerProgress.Slot(SimComponents.Research);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Projectile_ProjectileAttackClass = Projectile.Slot(SimComponents.ProjectileAttackClass);
            Projectile_ProjectileDamage = Projectile.Slot(SimComponents.ProjectileDamage);
            Projectile_ProjectileImpactX = Projectile.Slot(SimComponents.ProjectileImpactX);
            Projectile_ProjectileImpactY = Projectile.Slot(SimComponents.ProjectileImpactY);
            Projectile_ProjectileRadius = Projectile.Slot(SimComponents.ProjectileRadius);
            Projectile_ProjectileRawDamage = Projectile.Slot(SimComponents.ProjectileRawDamage);
            Projectile_ProjectileSource = Projectile.Slot(SimComponents.ProjectileSource);
            Projectile_ProjectileTarget = Projectile.Slot(SimComponents.ProjectileTarget);
            Projectile_ProjectileTicksLeft = Projectile.Slot(SimComponents.ProjectileTicksLeft);
            Projectile_ProjectileUnitType = Projectile.Slot(SimComponents.ProjectileUnitType);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
                    Combat_ArmorMelee = Combat.Slot(SimComponents.ArmorMelee);
            Combat_ArmorPierce = Combat.Slot(SimComponents.ArmorPierce);
            Combat_ArmorSiege = Combat.Slot(SimComponents.ArmorSiege);
            Combat_AttackClass = Combat.Slot(SimComponents.AttackClass);
}
    }

    public const long SpeedCellsPerTick = 2;
    private static readonly long SpeedFixed = Fixed.FromInt(SpeedCellsPerTick);
    /// <summary>世界内最大建筑占地 5×5，origin 到其最远格相差 4 格，用于放大溅射查询半径。</summary>
    private const long MaxFootprintEdgeCells = 4;

    /// <summary>最近一次溅射经空间哈希取到的候选数，供热点回归测试断言不再全量扫描。</summary>
    public static int LastSplashCandidates { get; private set; }

    public static long Launch(SimWorld world, long attacker, long target, long damage)
    {
        var l = new ProjectileLayout(world);
        long impactX = l.Position.Get(target, l.Position_X);
        long impactY = l.Position.Get(target, l.Position_Y);
        return Spawn(world, l, attacker, target, impactX, impactY, damage);
    }

    /// <summary>对地发射：落点为格坐标原点，命中后按溅射半径结算范围内所有可受伤实体。</summary>
    public static long LaunchGround(SimWorld world, long attacker, long cellX, long cellY)
    {
        var l = new ProjectileLayout(world);
        long impactX = Fixed.FromInt(cellX);
        long impactY = Fixed.FromInt(cellY);
        long damage = l.Combat.Get(attacker, l.Combat_Damage);
        return Spawn(world, l, attacker, -1, impactX, impactY, damage);
    }

    private static long Spawn(
        SimWorld world, in ProjectileLayout l,
        long attacker,
        long target,
        long impactX,
        long impactY,
        long damage)
    {
        long id = world.Spawn();
        l.Projectile.Attach(id);
        l.Projectile.Set(id, l.Projectile_ProjectileTarget, target);
        l.Projectile.Set(id, l.Projectile_ProjectileDamage, damage);
        long splashRadius = SplashRadius(world, l, attacker);
        if (splashRadius > 0)
        {
            // 仅溅射弹道写入扩展列，普通箭矢保持原有列集合，避免无谓地改变校验和构成。
            l.Projectile.Set(id, l.Projectile_ProjectileSource, attacker);
            l.Projectile.Set(id, l.Projectile_ProjectileImpactX, impactX);
            l.Projectile.Set(id, l.Projectile_ProjectileImpactY, impactY);
            l.Projectile.Set(id, l.Projectile_ProjectileRadius, splashRadius);
            l.Projectile.Set(id, l.Projectile_ProjectileRawDamage, l.Combat.Get(attacker, l.Combat_Damage));
            l.Projectile.Set(id, l.Projectile_ProjectileAttackClass, l.Combat.Get(attacker, l.Combat_AttackClass));
            l.Projectile.Set(id, l.Projectile_ProjectileUnitType, l.Combat.Get(attacker, l.Combat_UnitType));
        }
        long travelTicks = TravelTicks(world, l, attacker, impactX, impactY);
        if (HasBallistics(world, l, attacker))
        {
            // 弹道学：远程单位提前预判，箭矢飞行时间缩短一 tick（至少 1）。
            travelTicks = Math.Max(1, travelTicks - 1);
        }
        l.Projectile.Set(id, l.Projectile_ProjectileTicksLeft, travelTicks);
        // 记录发射方阵营，命中时用于击杀归属；发射者可能在弹道飞行中阵亡。
        if (l.Team.Has(attacker))
        {
            l.Team.Attach(id);
            l.Team.Set(id, l.Team_TeamId, l.Team.Get(attacker, l.Team_TeamId));
        }
        return id;
    }

    public static List<long> Step(SimWorld world, SpatialHash spatial, List<KillEvent>? kills = null)
    {
        var l = new ProjectileLayout(world);
        var dead = new List<long>();
        ComponentStore store = l.Projectile.Store;
        if (store.Count == 0)
        {
            return dead;
        }
        var spent = new List<long>();
        var deadSet = new HashSet<long>();
        // 复用候选缓冲：每条溅射弹道只做一次半径查询，不逐条分配。
        var splashCandidates = new List<long>();
        foreach (long id in store.ActiveIds())
        {
            long ticksLeft = l.Projectile.Get(id, l.Projectile_ProjectileTicksLeft) - 1;
            if (ticksLeft > 0)
            {
                l.Projectile.Set(id, l.Projectile_ProjectileTicksLeft, ticksLeft);
                continue;
            }
            long splashRadius = l.Projectile.Get(id, l.Projectile_ProjectileRadius);
            if (splashRadius > 0)
            {
                ApplySplash(world, l, spatial, splashCandidates, id, splashRadius, dead, deadSet, kills);
                spent.Add(id);
                continue;
            }
            long target = l.Projectile.Get(id, l.Projectile_ProjectileTarget);
            long damage = l.Projectile.Get(id, l.Projectile_ProjectileDamage);
            if (world.IsAlive(target) && l.Health.Has(target))
            {
                long hp = l.Health.Get(target, l.Health_Hp) - damage;
                l.Health.Set(target, l.Health_Hp, hp);
                if (hp <= 0 && deadSet.Add(target))
                {
                    dead.Add(target);
                    if (kills != null
                        && l.Team.Has(id)
                        && l.Team.Has(target))
                    {
                        kills.Add(new KillEvent(
                            target,
                            l.Team.Get(id, l.Team_TeamId),
                            l.Team.Get(target, l.Team_TeamId)));
                    }
                }
            }
            spent.Add(id);
        }
        foreach (long id in spent)
        {
            world.Despawn(id);
        }
        return dead;
    }

    /// <summary>
    /// 落点溅射：用空间哈希取半径内候选，按实体 id 升序收集健康且可受伤的单位/建筑，
    /// 按切比雪夫格距线性衰减。对同样队目标也造成伤害（友军误伤），但不伤及发射者自身。
    /// </summary>
    private static void ApplySplash(
        SimWorld world, in ProjectileLayout l,
        SpatialHash spatial,
        List<long> candidates,
        long projectile,
        long splashRadius,
        List<long> dead,
        HashSet<long> deadSet,
        List<KillEvent>? kills)
    {
        long source = l.Projectile.Get(projectile, l.Projectile_ProjectileSource);
        long impactXFixed = l.Projectile.Get(projectile, l.Projectile_ProjectileImpactX);
        long impactYFixed = l.Projectile.Get(projectile, l.Projectile_ProjectileImpactY);
        int impactX = (int)Fixed.ToInt(impactXFixed);
        int impactY = (int)Fixed.ToInt(impactYFixed);
        long rawDamage = l.Projectile.Get(projectile, l.Projectile_ProjectileRawDamage);
        long attackClass = l.Projectile.Get(projectile, l.Projectile_ProjectileAttackClass);
        long unitType = l.Projectile.Get(projectile, l.Projectile_ProjectileUnitType);
        long killerTeam = l.Team.Has(projectile)
            ? l.Team.Get(projectile, l.Team_TeamId)
            : -1;
        // 哈希以实体 origin 建桶，大建筑 origin 可能在溅射半径外而占地仍覆盖落点，
        // 故查询半径按最大占地 5×5 放大 4 格，再用 FootprintCellDistance 精确过滤。
        long queryRadius = Fixed.FromInt(splashRadius + MaxFootprintEdgeCells);
        spatial.QueryRadius(impactXFixed, impactYFixed, queryRadius, candidates);
        // QueryRadius 返回桶内插入序，这里恢复 id 升序以保证结算与校验和确定。
        candidates.Sort();
        LastSplashCandidates = candidates.Count;
        foreach (long victim in candidates)
        {
            if (victim == projectile || victim == source)
            {
                continue;
            }
            if (!world.IsAlive(victim) || !IsDamageable(world, l, victim))
            {
                continue;
            }
            long distance = FootprintCellDistance(world, l, victim, impactX, impactY);
            if (distance > splashRadius)
            {
                continue;
            }
            long damage = ResolveDamage(world, l, victim, rawDamage, attackClass, unitType);
            long scaled = damage * (splashRadius + 1 - distance) / (splashRadius + 1);
            if (scaled < 1)
            {
                scaled = 1;
            }
            long hp = l.Health.Get(victim, l.Health_Hp) - scaled;
            l.Health.Set(victim, l.Health_Hp, hp);
            if (hp <= 0 && deadSet.Add(victim))
            {
                dead.Add(victim);
                if (kills != null && killerTeam >= 0)
                {
                    long victimTeam = l.Team.Has(victim)
                        ? l.Team.Get(victim, l.Team_TeamId)
                        : -1;
                    kills.Add(new KillEvent(victim, killerTeam, victimTeam));
                }
            }
        }
    }

    private static bool IsDamageable(SimWorld world, in ProjectileLayout l, long id)
    {
        if (!l.Health.Has(id))
        {
            return false;
        }
        if (!l.Combat.Has(id)
            && !l.Building.Has(id))
        {
            return false;
        }
        // 驻军与船上乘员已移出世界占位，不参与范围结算。
        return !l.Garrisoned.Has(id)
            && !l.Aboard.Has(id);
    }

    /// <summary>落点格到目标 footprint 边缘的切比雪夫距离；落在占地内为 0。</summary>
    private static long FootprintCellDistance(SimWorld world, in ProjectileLayout l, long target, int impactX, int impactY)
    {
        int originX = (int)Fixed.ToInt(l.Position.Get(target, l.Position_X));
        int originY = (int)Fixed.ToInt(l.Position.Get(target, l.Position_Y));
        int width = 1;
        int height = 1;
        if (l.Footprint.Has(target))
        {
            width = Math.Max(1, (int)l.Footprint.Get(target, l.Footprint_FootprintWidth));
            height = Math.Max(1, (int)l.Footprint.Get(target, l.Footprint_FootprintHeight));
        }
        int deltaX = Math.Max(0, Math.Max(originX - impactX, impactX - (originX + width - 1)));
        int deltaY = Math.Max(0, Math.Max(originY - impactY, impactY - (originY + height - 1)));
        return Math.Max(deltaX, deltaY);
    }

    private static long ResolveDamage(
        SimWorld world, in ProjectileLayout l,
        long victim,
        long rawDamage,
        long attackClass,
        long unitType)
    {
        long armor;
        long targetArmorClass;
        if (l.Building.Has(victim))
        {
            armor = 0;
            targetArmorClass = UnitArmorClass.Building;
        }
        else
        {
            ColumnSlot column = attackClass switch
            {
                UnitAttackClass.Pierce => l.Combat_ArmorPierce,
                UnitAttackClass.Siege => l.Combat_ArmorSiege,
                _ => l.Combat_ArmorMelee,
            };
            armor = l.Combat.Get(victim, column);
            targetArmorClass = l.Combat.Get(victim, l.Combat_ArmorClass);
        }
        long damage = Math.Max(rawDamage - armor, 1);
        damage += UnitDefs.BonusDamage(unitType, targetArmorClass);
        return Math.Max(damage, 1);
    }

    private static long SplashRadius(SimWorld world, in ProjectileLayout l, long attacker)
    {
        if (!l.Combat.Has(attacker))
        {
            return 0;
        }
        long unitType = l.Combat.Get(attacker, l.Combat_UnitType);
        return UnitDefs.SplashRadiusCells(unitType);
    }

    /// <summary>发射方是否已研究弹道学且属于非建筑的远程单位。</summary>
    private static bool HasBallistics(SimWorld world, in ProjectileLayout l, long attacker)
    {
        if (!l.Combat.Has(attacker)
            || l.Building.Has(attacker)
            || !l.Team.Has(attacker)
            || l.Combat.Get(attacker, l.Combat_IsRanged) == 0)
        {
            return false;
        }
        long team = l.Team.Get(attacker, l.Team_TeamId);
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long progress))
        {
            return false;
        }
        long research = l.PlayerProgress.Get(progress, l.PlayerProgress_Research);
        return TechCatalog.IsResearched(research, TechCatalog.TechBallistics);
    }

    private static long TravelTicks(SimWorld world, in ProjectileLayout l, long attacker, long targetX, long targetY)
    {
        int attackerX = (int)Fixed.ToInt(l.Position.Get(attacker, l.Position_X));
        int attackerY = (int)Fixed.ToInt(l.Position.Get(attacker, l.Position_Y));
        int impactX = (int)Fixed.ToInt(targetX);
        int impactY = (int)Fixed.ToInt(targetY);
        int distance = Math.Max(Math.Abs(impactX - attackerX), Math.Abs(impactY - attackerY));
        long ticks = (Fixed.FromInt(distance) + SpeedFixed - 1) / SpeedFixed;
        return Math.Max(1, ticks);
    }
}
