using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 远程弹道：按格子距离与弹速算出命中所需 tick，到达时才结算伤害。
/// 投石车/投石机命中按落点做范围溅射，遍历实体按 id 升序、全程整数，保证确定性。
/// </summary>
public static class ProjectileSystem
{
    public const long SpeedCellsPerTick = 2;
    private static readonly long SpeedFixed = Fixed.FromInt(SpeedCellsPerTick);

    public static long Launch(SimWorld world, long attacker, long target, long damage)
    {
        long impactX = world.GetValue(target, SimComponents.Position, SimComponents.X);
        long impactY = world.GetValue(target, SimComponents.Position, SimComponents.Y);
        return Spawn(world, attacker, target, impactX, impactY, damage);
    }

    /// <summary>对地发射：落点为格坐标原点，命中后按溅射半径结算范围内所有可受伤实体。</summary>
    public static long LaunchGround(SimWorld world, long attacker, long cellX, long cellY)
    {
        long impactX = Fixed.FromInt(cellX);
        long impactY = Fixed.FromInt(cellY);
        long damage = world.GetValue(attacker, SimComponents.Combat, SimComponents.Damage);
        return Spawn(world, attacker, -1, impactX, impactY, damage);
    }

    private static long Spawn(
        SimWorld world,
        long attacker,
        long target,
        long impactX,
        long impactY,
        long damage)
    {
        long id = world.Spawn();
        world.Attach(id, SimComponents.Projectile);
        world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileTarget, target);
        world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileDamage, damage);
        long splashRadius = SplashRadius(world, attacker);
        if (splashRadius > 0)
        {
            // 仅溅射弹道写入扩展列，普通箭矢保持原有列集合，避免无谓地改变校验和构成。
            world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileSource, attacker);
            world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileImpactX, impactX);
            world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileImpactY, impactY);
            world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileRadius, splashRadius);
            world.SetValue(
                id,
                SimComponents.Projectile,
                SimComponents.ProjectileRawDamage,
                world.GetValue(attacker, SimComponents.Combat, SimComponents.Damage));
            world.SetValue(
                id,
                SimComponents.Projectile,
                SimComponents.ProjectileAttackClass,
                world.GetValue(attacker, SimComponents.Combat, SimComponents.AttackClass));
            world.SetValue(
                id,
                SimComponents.Projectile,
                SimComponents.ProjectileUnitType,
                world.GetValue(attacker, SimComponents.Combat, SimComponents.UnitType));
        }
        long travelTicks = TravelTicks(world, attacker, impactX, impactY);
        if (HasBallistics(world, attacker))
        {
            // 弹道学：远程单位提前预判，箭矢飞行时间缩短一 tick（至少 1）。
            travelTicks = Math.Max(1, travelTicks - 1);
        }
        world.SetValue(id, SimComponents.Projectile, SimComponents.ProjectileTicksLeft, travelTicks);
        // 记录发射方阵营，命中时用于击杀归属；发射者可能在弹道飞行中阵亡。
        if (world.HasComponent(attacker, SimComponents.Team))
        {
            world.Attach(id, SimComponents.Team);
            world.SetValue(
                id,
                SimComponents.Team,
                SimComponents.TeamId,
                world.GetValue(attacker, SimComponents.Team, SimComponents.TeamId));
        }
        return id;
    }

    public static List<long> Step(SimWorld world, List<KillEvent>? kills = null)
    {
        var dead = new List<long>();
        ComponentStore store = world.Store(SimComponents.Projectile);
        if (store.Count == 0)
        {
            return dead;
        }
        var spent = new List<long>();
        var deadSet = new HashSet<long>();
        foreach (long id in store.ActiveIds())
        {
            long ticksLeft = store.GetValue(id, SimComponents.ProjectileTicksLeft) - 1;
            if (ticksLeft > 0)
            {
                store.SetValue(id, SimComponents.ProjectileTicksLeft, ticksLeft);
                continue;
            }
            long splashRadius = store.GetValue(id, SimComponents.ProjectileRadius);
            if (splashRadius > 0)
            {
                ApplySplash(world, store, id, splashRadius, dead, deadSet, kills);
                spent.Add(id);
                continue;
            }
            long target = store.GetValue(id, SimComponents.ProjectileTarget);
            long damage = store.GetValue(id, SimComponents.ProjectileDamage);
            if (world.IsAlive(target) && world.HasComponent(target, SimComponents.Health))
            {
                long hp = world.GetValue(target, SimComponents.Health, SimComponents.Hp) - damage;
                world.SetValue(target, SimComponents.Health, SimComponents.Hp, hp);
                if (hp <= 0 && deadSet.Add(target))
                {
                    dead.Add(target);
                    if (kills != null
                        && world.HasComponent(id, SimComponents.Team)
                        && world.HasComponent(target, SimComponents.Team))
                    {
                        kills.Add(new KillEvent(
                            target,
                            world.GetValue(id, SimComponents.Team, SimComponents.TeamId),
                            world.GetValue(target, SimComponents.Team, SimComponents.TeamId)));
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
    /// 落点溅射：按实体 id 升序收集健康且可受伤的单位/建筑，按切比雪夫格距线性衰减。
    /// 对同样队目标也造成伤害（友军误伤），但不伤及发射者自身。
    /// </summary>
    private static void ApplySplash(
        SimWorld world,
        ComponentStore store,
        long projectile,
        long splashRadius,
        List<long> dead,
        HashSet<long> deadSet,
        List<KillEvent>? kills)
    {
        long source = store.GetValue(projectile, SimComponents.ProjectileSource);
        int impactX = (int)Fixed.ToInt(store.GetValue(projectile, SimComponents.ProjectileImpactX));
        int impactY = (int)Fixed.ToInt(store.GetValue(projectile, SimComponents.ProjectileImpactY));
        long rawDamage = store.GetValue(projectile, SimComponents.ProjectileRawDamage);
        long attackClass = store.GetValue(projectile, SimComponents.ProjectileAttackClass);
        long unitType = store.GetValue(projectile, SimComponents.ProjectileUnitType);
        long killerTeam = world.HasComponent(projectile, SimComponents.Team)
            ? world.GetValue(projectile, SimComponents.Team, SimComponents.TeamId)
            : -1;
        foreach (long victim in world.Entities())
        {
            if (victim == projectile || victim == source)
            {
                continue;
            }
            if (!world.IsAlive(victim) || !IsDamageable(world, victim))
            {
                continue;
            }
            long distance = FootprintCellDistance(world, victim, impactX, impactY);
            if (distance > splashRadius)
            {
                continue;
            }
            long damage = ResolveDamage(world, victim, rawDamage, attackClass, unitType);
            long scaled = damage * (splashRadius + 1 - distance) / (splashRadius + 1);
            if (scaled < 1)
            {
                scaled = 1;
            }
            long hp = world.GetValue(victim, SimComponents.Health, SimComponents.Hp) - scaled;
            world.SetValue(victim, SimComponents.Health, SimComponents.Hp, hp);
            if (hp <= 0 && deadSet.Add(victim))
            {
                dead.Add(victim);
                if (kills != null && killerTeam >= 0)
                {
                    long victimTeam = world.HasComponent(victim, SimComponents.Team)
                        ? world.GetValue(victim, SimComponents.Team, SimComponents.TeamId)
                        : -1;
                    kills.Add(new KillEvent(victim, killerTeam, victimTeam));
                }
            }
        }
    }

    private static bool IsDamageable(SimWorld world, long id)
    {
        if (!world.HasComponent(id, SimComponents.Health))
        {
            return false;
        }
        if (!world.HasComponent(id, SimComponents.Combat)
            && !world.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        // 驻军与船上乘员已移出世界占位，不参与范围结算。
        return !world.HasComponent(id, SimComponents.Garrisoned)
            && !world.HasComponent(id, SimComponents.Aboard);
    }

    /// <summary>落点格到目标 footprint 边缘的切比雪夫距离；落在占地内为 0。</summary>
    private static long FootprintCellDistance(SimWorld world, long target, int impactX, int impactY)
    {
        int originX = (int)Fixed.ToInt(world.GetValue(target, SimComponents.Position, SimComponents.X));
        int originY = (int)Fixed.ToInt(world.GetValue(target, SimComponents.Position, SimComponents.Y));
        int width = 1;
        int height = 1;
        if (world.HasComponent(target, SimComponents.Footprint))
        {
            width = Math.Max(1, (int)world.GetValue(target, SimComponents.Footprint, SimComponents.FootprintWidth));
            height = Math.Max(1, (int)world.GetValue(target, SimComponents.Footprint, SimComponents.FootprintHeight));
        }
        int deltaX = Math.Max(0, Math.Max(originX - impactX, impactX - (originX + width - 1)));
        int deltaY = Math.Max(0, Math.Max(originY - impactY, impactY - (originY + height - 1)));
        return Math.Max(deltaX, deltaY);
    }

    private static long ResolveDamage(
        SimWorld world,
        long victim,
        long rawDamage,
        long attackClass,
        long unitType)
    {
        long armor;
        long targetArmorClass;
        if (world.HasComponent(victim, SimComponents.Building))
        {
            armor = 0;
            targetArmorClass = UnitArmorClass.Building;
        }
        else
        {
            string column = attackClass switch
            {
                UnitAttackClass.Pierce => SimComponents.ArmorPierce,
                UnitAttackClass.Siege => SimComponents.ArmorSiege,
                _ => SimComponents.ArmorMelee,
            };
            armor = world.GetValue(victim, SimComponents.Combat, column);
            targetArmorClass = world.GetValue(victim, SimComponents.Combat, SimComponents.ArmorClass);
        }
        long damage = Math.Max(rawDamage - armor, 1);
        damage += UnitDefs.BonusDamage(unitType, targetArmorClass);
        return Math.Max(damage, 1);
    }

    private static long SplashRadius(SimWorld world, long attacker)
    {
        if (!world.HasComponent(attacker, SimComponents.Combat))
        {
            return 0;
        }
        long unitType = world.GetValue(attacker, SimComponents.Combat, SimComponents.UnitType);
        return UnitDefs.SplashRadiusCells(unitType);
    }

    /// <summary>发射方是否已研究弹道学且属于非建筑的远程单位。</summary>
    private static bool HasBallistics(SimWorld world, long attacker)
    {
        if (!world.HasComponent(attacker, SimComponents.Combat)
            || world.HasComponent(attacker, SimComponents.Building)
            || !world.HasComponent(attacker, SimComponents.Team)
            || world.GetValue(attacker, SimComponents.Combat, SimComponents.IsRanged) == 0)
        {
            return false;
        }
        long team = world.GetValue(attacker, SimComponents.Team, SimComponents.TeamId);
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long progress))
        {
            return false;
        }
        long research = world.GetValue(progress, SimComponents.PlayerProgress, SimComponents.Research);
        return TechCatalog.IsResearched(research, TechCatalog.TechBallistics);
    }

    private static long TravelTicks(SimWorld world, long attacker, long targetX, long targetY)
    {
        int attackerX = (int)Fixed.ToInt(world.GetValue(attacker, SimComponents.Position, SimComponents.X));
        int attackerY = (int)Fixed.ToInt(world.GetValue(attacker, SimComponents.Position, SimComponents.Y));
        int impactX = (int)Fixed.ToInt(targetX);
        int impactY = (int)Fixed.ToInt(targetY);
        int distance = Math.Max(Math.Abs(impactX - attackerX), Math.Abs(impactY - attackerY));
        long ticks = (Fixed.FromInt(distance) + SpeedFixed - 1) / SpeedFixed;
        return Math.Max(1, ticks);
    }
}
