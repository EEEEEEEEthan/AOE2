using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 远程弹道：按格子距离与弹速算出命中所需 tick，到达时才结算伤害。
/// 普通箭矢按发射瞬间落点结算，目标走开即落空；弹道学按目标速度做整数提前量预判。
/// 投石车/投石机命中按落点做范围溅射；弩炮线弩箭沿发射方向取一条格线直线穿透多个单位。
/// 命中结算遍历实体按 id 升序、全程整数，保证确定性。
/// </summary>
public static class ProjectileSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct ProjectileLayout
    {
        public readonly 乘载列 乘载;
        public readonly 建筑列 建筑;
        public readonly 战斗列 战斗;
        public readonly 占地列 占地;
        public readonly 驻守列 驻守;
        public readonly 生命列 生命;
        public readonly 玩家进度列 玩家进度;
        public readonly 位置列 位置;
        public readonly 速度列 速度;
        public readonly 弹道列 弹道;
        public readonly 阵营列 阵营;

        public ProjectileLayout(SimWorld world)
        {
            乘载 = new 乘载列(world);
            建筑 = new 建筑列(world);
            战斗 = new 战斗列(world);
            占地 = new 占地列(world);
            驻守 = new 驻守列(world);
            生命 = new 生命列(world);
            玩家进度 = new 玩家进度列(world);
            位置 = new 位置列(world);
            速度 = new 速度列(world);
            弹道 = new 弹道列(world);
            阵营 = new 阵营列(world);
        }
    }

    public const long SpeedCellsPerTick = 2;
    private static readonly long SpeedFixed = Fixed.FromInt(SpeedCellsPerTick);
    /// <summary>世界内最大建筑占地 5×5，origin 到其最远格相差 4 格，用于放大溅射查询半径。</summary>
    private const long MaxFootprintEdgeCells = 4;

    /// <summary>弩炮弩箭越过目标后仍继续穿透的格数，用来命中目标身后同一直线上的单位。</summary>
    private const int 弩箭穿透延长格数 = 6;

    /// <summary>最近一次溅射经空间哈希取到的候选数，供热点回归测试断言不再全量扫描。</summary>
    public static int LastSplashCandidates { get; private set; }

    /// <summary>最近一次弩炮穿透经空间哈希取到的候选数，供热点回归测试断言不再全量扫描。</summary>
    public static int LastPierceCandidates { get; private set; }

    public static long Launch(SimWorld world, long attacker, long target, long damage)
    {
        var l = new ProjectileLayout(world);
        long impactX = l.位置.组件.Get(target, l.位置.X);
        long impactY = l.位置.组件.Get(target, l.位置.Y);
        return Spawn(world, l, attacker, target, impactX, impactY, damage);
    }

    /// <summary>对地发射：落点为格坐标原点，命中后按溅射半径结算范围内所有可受伤实体。</summary>
    public static long LaunchGround(SimWorld world, long attacker, long cellX, long cellY)
    {
        var l = new ProjectileLayout(world);
        long impactX = Fixed.FromInt(cellX);
        long impactY = Fixed.FromInt(cellY);
        long damage = l.战斗.组件.Get(attacker, l.战斗.Damage);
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
        l.弹道.组件.Attach(id);
        l.弹道.组件.Set(id, l.弹道.ProjectileTarget, target);
        l.弹道.组件.Set(id, l.弹道.ProjectileDamage, damage);
        投石机散布落点(world, l, attacker, ref impactX, ref impactY);
        long splashRadius = 计算溅射半径(world, l, attacker);
        long travelTicks = TravelTicks(world, l, attacker, impactX, impactY);
        if (splashRadius > 0)
        {
            l.弹道.组件.Set(id, l.弹道.ProjectileSource, attacker);
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactX, impactX);
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactY, impactY);
            l.弹道.组件.Set(id, l.弹道.ProjectileRadius, splashRadius);
            l.弹道.组件.Set(id, l.弹道.ProjectileRawDamage, l.战斗.组件.Get(attacker, l.战斗.Damage));
            l.弹道.组件.Set(id, l.弹道.ProjectileAttackClass, l.战斗.组件.Get(attacker, l.战斗.AttackClass));
            l.弹道.组件.Set(id, l.弹道.ProjectileUnitType, l.战斗.组件.Get(attacker, l.战斗.UnitType));
        }
        else if (IsPiercingBolt(world, l, attacker))
        {
            // 弩炮弩箭：记录发射起点与落点方向，到达后沿该方向取格线穿透结算。
            l.弹道.组件.Set(id, l.弹道.ProjectileSource, attacker);
            l.弹道.组件.Set(id, l.弹道.ProjectileOriginX, l.位置.组件.Get(attacker, l.位置.X));
            l.弹道.组件.Set(id, l.弹道.ProjectileOriginY, l.位置.组件.Get(attacker, l.位置.Y));
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactX, impactX);
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactY, impactY);
            l.弹道.组件.Set(id, l.弹道.ProjectilePierce, 1);
            l.弹道.组件.Set(id, l.弹道.ProjectileRawDamage, l.战斗.组件.Get(attacker, l.战斗.Damage));
            l.弹道.组件.Set(id, l.弹道.ProjectileAttackClass, l.战斗.组件.Get(attacker, l.战斗.AttackClass));
            l.弹道.组件.Set(id, l.弹道.ProjectileUnitType, l.战斗.组件.Get(attacker, l.战斗.UnitType));
        }
        else
        {
            // 非溅射箭矢保存发射瞬间落点；研究弹道学后按目标当前速度做固定提前量预判。
            if (target >= 0
                && 是否已研究弹道学(world, l, attacker)
                && l.速度.组件.Has(target))
            {
                long 速度X = l.速度.组件.Get(target, l.速度.X);
                long 速度Y = l.速度.组件.Get(target, l.速度.Y);
                if (速度X != 0 || 速度Y != 0)
                {
                    long 提前帧数 = Fixed.FromInt(travelTicks);
                    impactX = Fixed.Add(impactX, Fixed.Mul(速度X, 提前帧数));
                    impactY = Fixed.Add(impactY, Fixed.Mul(速度Y, 提前帧数));
                }
            }
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactX, impactX);
            l.弹道.组件.Set(id, l.弹道.ProjectileImpactY, impactY);
        }
        l.弹道.组件.Set(id, l.弹道.ProjectileTicksLeft, travelTicks);
        // 记录发射方阵营，命中时用于击杀归属；发射者可能在弹道飞行中阵亡。
        if (l.阵营.组件.Has(attacker))
        {
            l.阵营.组件.Attach(id);
            l.阵营.组件.Set(id, l.阵营.TeamId, l.阵营.组件.Get(attacker, l.阵营.TeamId));
        }
        return id;
    }

    public static void Step(
        SimWorld world,
        SpatialHash spatial,
        List<long> deaths,
        HashSet<long> deathSet,
        List<long> spentProjectiles,
        List<KillEvent> killEvents)
    {
        var l = new ProjectileLayout(world);
        ComponentStore store = l.弹道.组件.Store;
        if (store.Count == 0)
        {
            return;
        }
        // 复用候选缓冲：每条溅射弹道只做一次半径查询，不逐条分配。
        var splashCandidates = new List<long>();
        var pierceCells = new HashSet<long>();
        var pierceCandidates = new List<long>();
        foreach (long id in store.ActiveIds())
        {
            long ticksLeft = l.弹道.组件.Get(id, l.弹道.ProjectileTicksLeft) - 1;
            if (ticksLeft > 0)
            {
                l.弹道.组件.Set(id, l.弹道.ProjectileTicksLeft, ticksLeft);
                continue;
            }
            long splashRadius = l.弹道.组件.Get(id, l.弹道.ProjectileRadius);
            if (splashRadius > 0)
            {
                ApplySplash(world, l, spatial, splashCandidates, id, splashRadius, deaths, deathSet, killEvents);
                spentProjectiles.Add(id);
                continue;
            }
            if (l.弹道.组件.Get(id, l.弹道.ProjectilePierce) != 0)
            {
                结算穿透命中(world, l, spatial, pierceCells, pierceCandidates, id, deaths, deathSet, killEvents);
                spentProjectiles.Add(id);
                continue;
            }
            long target = l.弹道.组件.Get(id, l.弹道.ProjectileTarget);
            long damage = l.弹道.组件.Get(id, l.弹道.ProjectileDamage);
            long impactX = Fixed.ToInt(l.弹道.组件.Get(id, l.弹道.ProjectileImpactX));
            long impactY = Fixed.ToInt(l.弹道.组件.Get(id, l.弹道.ProjectileImpactY));
            // 按发射落点与目标当前格距判定：目标走开超出占地即判定落空、不扣血。
            if (world.IsAlive(target)
                && l.生命.组件.Has(target)
                && FootprintCellDistance(world, l, target, (int)impactX, (int)impactY) == 0)
            {
                long hp = l.生命.组件.Get(target, l.生命.Hp) - damage;
                l.生命.组件.Set(target, l.生命.Hp, hp);
                if (hp <= 0 && deathSet.Add(target))
                {
                    deaths.Add(target);
                    if (l.阵营.组件.Has(id)
                        && l.阵营.组件.Has(target))
                    {
                        killEvents.Add(new KillEvent(
                            target,
                            l.阵营.组件.Get(id, l.阵营.TeamId),
                            l.阵营.组件.Get(target, l.阵营.TeamId)));
                    }
                }
            }
            spentProjectiles.Add(id);
        }
        foreach (long id in spentProjectiles)
        {
            world.Despawn(id);
        }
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
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        long source = l.弹道.组件.Get(projectile, l.弹道.ProjectileSource);
        long impactXFixed = l.弹道.组件.Get(projectile, l.弹道.ProjectileImpactX);
        long impactYFixed = l.弹道.组件.Get(projectile, l.弹道.ProjectileImpactY);
        int impactX = (int)Fixed.ToInt(impactXFixed);
        int impactY = (int)Fixed.ToInt(impactYFixed);
        long rawDamage = l.弹道.组件.Get(projectile, l.弹道.ProjectileRawDamage);
        long attackClass = l.弹道.组件.Get(projectile, l.弹道.ProjectileAttackClass);
        long unitType = l.弹道.组件.Get(projectile, l.弹道.ProjectileUnitType);
        long killerTeam = l.阵营.组件.Has(projectile)
            ? l.阵营.组件.Get(projectile, l.阵营.TeamId)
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
            long damage = ResolveDamage(
                world, l, source, killerTeam, victim, rawDamage, attackClass, unitType);
            long scaled = damage * (splashRadius + 1 - distance) / (splashRadius + 1);
            if (scaled < 1)
            {
                scaled = 1;
            }
            long hp = l.生命.组件.Get(victim, l.生命.Hp) - scaled;
            l.生命.组件.Set(victim, l.生命.Hp, hp);
            if (hp <= 0 && deathSet.Add(victim))
            {
                deaths.Add(victim);
                if (killerTeam >= 0)
                {
                    long victimTeam = l.阵营.组件.Has(victim)
                        ? l.阵营.组件.Get(victim, l.阵营.TeamId)
                        : -1;
                    killEvents.Add(new KillEvent(victim, killerTeam, victimTeam));
                }
            }
        }
    }

    /// <summary>
    /// 弩炮弩箭直线穿透：以发射起点到落点的方向取一条格线（越过落点再延长若干格），
    /// 命中格线覆盖的所有健康且可受伤实体，按实体 id 升序结算，沿用护甲与附加伤害。
    /// 与溅射一致，对同队目标也造成伤害（友军误伤），但不伤及发射者自身。
    /// </summary>
    private static void 结算穿透命中(
        SimWorld world, in ProjectileLayout l,
        SpatialHash spatial,
        HashSet<long> cells,
        List<long> candidates,
        long projectile,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        long source = l.弹道.组件.Get(projectile, l.弹道.ProjectileSource);
        int originX = (int)Fixed.ToInt(l.弹道.组件.Get(projectile, l.弹道.ProjectileOriginX));
        int originY = (int)Fixed.ToInt(l.弹道.组件.Get(projectile, l.弹道.ProjectileOriginY));
        int impactX = (int)Fixed.ToInt(l.弹道.组件.Get(projectile, l.弹道.ProjectileImpactX));
        int impactY = (int)Fixed.ToInt(l.弹道.组件.Get(projectile, l.弹道.ProjectileImpactY));
        long rawDamage = l.弹道.组件.Get(projectile, l.弹道.ProjectileRawDamage);
        long attackClass = l.弹道.组件.Get(projectile, l.弹道.ProjectileAttackClass);
        long unitType = l.弹道.组件.Get(projectile, l.弹道.ProjectileUnitType);
        long killerTeam = l.阵营.组件.Has(projectile)
            ? l.阵营.组件.Get(projectile, l.阵营.TeamId)
            : -1;
        构建穿透格线(originX, originY, impactX, impactY, cells);
        // 用穿透格线覆盖的包围盒换算成世界 fixed 坐标取空间哈希候选；
        // 大建筑 origin 可能在包围盒外而占地仍覆盖格线，故按最大占地外扩再用占地覆盖格线精确过滤。
        int 最小格X = int.MaxValue;
        int 最小格Y = int.MaxValue;
        int 最大格X = int.MinValue;
        int 最大格Y = int.MinValue;
        foreach (long 格子键 in cells)
        {
            int 格X = (int)(格子键 >> 32);
            int 格Y = (int)(格子键 & 0xFFFF_FFFFL);
            if (格X < 最小格X) 最小格X = 格X;
            if (格X > 最大格X) 最大格X = 格X;
            if (格Y < 最小格Y) 最小格Y = 格Y;
            if (格Y > 最大格Y) 最大格Y = 格Y;
        }
        long 最小格X定点 = Fixed.FromInt(最小格X);
        long 最大格X定点 = Fixed.FromInt(最大格X);
        long 最小格Y定点 = Fixed.FromInt(最小格Y);
        long 最大格Y定点 = Fixed.FromInt(最大格Y);
        long 中心X定点 = (最小格X定点 + 最大格X定点) / 2;
        long 中心Y定点 = (最小格Y定点 + 最大格Y定点) / 2;
        long 半宽定点 = Math.Max(中心X定点 - 最小格X定点, 最大格X定点 - 中心X定点);
        long 半高定点 = Math.Max(中心Y定点 - 最小格Y定点, 最大格Y定点 - 中心Y定点);
        long 查询半径定点 = Math.Max(半宽定点, 半高定点) + Fixed.FromInt(MaxFootprintEdgeCells);
        spatial.QueryRadius(中心X定点, 中心Y定点, 查询半径定点, candidates);
        // QueryRadius 返回桶内插入序，这里恢复 id 升序以保证结算与校验和确定。
        candidates.Sort();
        LastPierceCandidates = candidates.Count;
        // 原地压缩候选：仅保留占据穿透格线的可受伤实体，避免另开缓冲。
        int 候选总数 = candidates.Count;
        int 保留数 = 0;
        for (int 序号 = 0; 序号 < 候选总数; 序号++)
        {
            long victim = candidates[序号];
            if (victim == projectile || victim == source)
            {
                continue;
            }
            if (!IsDamageable(world, l, victim))
            {
                continue;
            }
            if (!占地覆盖格线(world, l, victim, cells))
            {
                continue;
            }
            candidates[保留数] = victim;
            保留数 += 1;
        }
        for (int 序号 = 0; 序号 < 保留数; 序号++)
        {
            long victim = candidates[序号];
            long damage = ResolveDamage(
                world, l, source, killerTeam, victim, rawDamage, attackClass, unitType);
            long hp = l.生命.组件.Get(victim, l.生命.Hp) - damage;
            l.生命.组件.Set(victim, l.生命.Hp, hp);
            if (hp <= 0 && deathSet.Add(victim))
            {
                deaths.Add(victim);
                if (killerTeam >= 0)
                {
                    long victimTeam = l.阵营.组件.Has(victim)
                        ? l.阵营.组件.Get(victim, l.阵营.TeamId)
                        : -1;
                    killEvents.Add(new KillEvent(victim, killerTeam, victimTeam));
                }
            }
        }
    }

    /// <summary>从起点到落点做整数数字线，越过落点后按同一斜率继续延长穿透。</summary>
    private static void 构建穿透格线(int originX, int originY, int impactX, int impactY, HashSet<long> cells)
    {
        cells.Clear();
        int deltaX = impactX - originX;
        int deltaY = impactY - originY;
        int 主轴步数 = Math.Max(Math.Abs(deltaX), Math.Abs(deltaY));
        if (主轴步数 == 0)
        {
            cells.Add(格键(originX, originY));
            return;
        }
        int 总步数 = 主轴步数 + 弩箭穿透延长格数;
        for (int 步 = 0; 步 <= 总步数; 步++)
        {
            int x = originX + 四舍五入除法(deltaX * 步, 主轴步数);
            int y = originY + 四舍五入除法(deltaY * 步, 主轴步数);
            cells.Add(格键(x, y));
        }
    }

    /// <summary>目标占地是否覆盖穿透格线上的任意一格。</summary>
    private static bool 占地覆盖格线(SimWorld world, in ProjectileLayout l, long target, HashSet<long> cells)
    {
        占地矩形 矩形 = 占地几何.矩形(l.位置, l.占地, target);
        for (int y = 矩形.原点Y; y <= 矩形.末Y; y++)
        {
            for (int x = 矩形.原点X; x <= 矩形.末X; x++)
            {
                if (cells.Contains(格键(x, y)))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static long 格键(int x, int y) => ((long)x << 32) ^ (uint)y;

    /// <summary>整数四舍五入除法，除数恒为正；用于把数字线斜率摊到整数格。</summary>
    private static int 四舍五入除法(int 被除数, int 除数) =>
        被除数 >= 0
            ? (被除数 + 除数 / 2) / 除数
            : -((-被除数 + 除数 / 2) / 除数);

    private static bool IsDamageable(SimWorld world, in ProjectileLayout l, long id)
    {
        if (!l.生命.组件.Has(id))
        {
            return false;
        }
        if (!l.战斗.组件.Has(id)
            && !l.建筑.组件.Has(id))
        {
            return false;
        }
        // 驻军与船上乘员已移出世界占位，不参与范围结算。
        return !l.驻守.组件.Has(id)
            && !l.乘载.组件.Has(id);
    }

    /// <summary>落点格到目标 footprint 边缘的切比雪夫距离；落在占地内为 0。</summary>
    private static long FootprintCellDistance(SimWorld world, in ProjectileLayout l, long target, int impactX, int impactY)
    {
        占地矩形 矩形 = 占地几何.矩形(l.位置, l.占地, target);
        return 占地几何.边缘距离(矩形, impactX, impactY);
    }

    private static long ResolveDamage(
        SimWorld world, in ProjectileLayout l,
        long source,
        long killerTeam,
        long victim,
        long rawDamage,
        long attackClass,
        long unitType)
    {
        long 攻击者建筑类型 = world.IsAlive(source) && l.建筑.组件.Has(source)
            ? l.建筑.组件.Get(source, l.建筑.BuildingType)
            : BuildingTypes.None;
        // 与近战共用护甲映射与克制附加基座，建筑同样从建筑物表取护甲。
        long damage = 伤害结算.基础伤害(
            l.战斗, l.建筑, victim, attackClass, rawDamage, unitType, 攻击者建筑类型);
        // 溅射不走外层结算伤害，这里补上火炮塔对船只的加热射击加成。
        if (攻击者建筑类型 == BuildingTypes.BombardTower
            && killerTeam >= 0
            && Traversal.DomainOf(world, victim) == MovementDomain.Water)
        {
            damage += TechCatalog.TeamTechStat(
                world, killerTeam, TechCatalog.StatDamageVsShip, 0, TechCatalog.TargetBuilding);
        }
        return damage;
    }

    /// <summary>火炮塔炮弹的落点溅射半径（格）。</summary>
    private const long 火炮塔溅射半径格数 = 1;

    private static long 计算溅射半径(SimWorld world, in ProjectileLayout l, long attacker)
    {
        if (l.战斗.组件.Has(attacker)
            && l.建筑.组件.Has(attacker)
            && l.建筑.组件.Get(attacker, l.建筑.BuildingType) == BuildingTypes.BombardTower)
        {
            return 火炮塔溅射半径格数;
        }
        if (!l.战斗.组件.Has(attacker))
        {
            return 0;
        }
        long unitType = l.战斗.组件.Get(attacker, l.战斗.UnitType);
        if (unitType == UnitDefs.Trebuchet)
        {
            return 投石机已研究狼牙棒(world, l, attacker)
                ? UnitDefs.投石机溅射半径格数
                : 0;
        }
        return UnitDefs.基础溅射半径格数(unitType);
    }

    /// <summary>投石机未研究狼牙棒时的确定性偏离：按发射时机与落点散列在相邻八格取固定偏移。</summary>
    private static void 投石机散布落点(
        SimWorld 世界, in ProjectileLayout 布局, long 攻击者, ref long 落点横坐标, ref long 落点纵坐标)
    {
        if (!布局.战斗.组件.Has(攻击者)
            || 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType) != UnitDefs.Trebuchet
            || 投石机已研究狼牙棒(世界, 布局, 攻击者))
        {
            return;
        }
        long 落点横格 = Fixed.ToInt(落点横坐标);
        long 落点纵格 = Fixed.ToInt(落点纵坐标);
        long 随机种子 = (攻击者 * 73856093L)
            ^ (世界.Tick * 19349663L)
            ^ (落点横格 * 83492791L)
            ^ (落点纵格 * 2971215073L);
        var 随机数 = new SimRng(随机种子);
        long 偏移序号 = 随机数.NextIntRange(0, 7);
        int 横向偏移 = 偏移序号 switch
        {
            0 => -1,
            1 => 0,
            2 => 1,
            3 => 1,
            4 => 1,
            5 => 0,
            6 => -1,
            _ => -1,
        };
        int 纵向偏移 = 偏移序号 switch
        {
            0 => -1,
            1 => -1,
            2 => -1,
            3 => 0,
            4 => 1,
            5 => 1,
            6 => 1,
            _ => 0,
        };
        落点横坐标 = Fixed.Add(落点横坐标, Fixed.FromInt(横向偏移));
        落点纵坐标 = Fixed.Add(落点纵坐标, Fixed.FromInt(纵向偏移));
    }

    private static bool 投石机已研究狼牙棒(SimWorld 世界, in ProjectileLayout 布局, long 攻击者)
    {
        if (!布局.阵营.组件.Has(攻击者))
        {
            return false;
        }
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        return 是否已研究(世界, 布局, 队伍, TechCatalog.TechCivBritonsWarwolf);
    }

    private static bool 是否已研究(SimWorld 世界, in ProjectileLayout 布局, long 队伍, long 科技编号)
    {
        if (队伍 < 0 || !世界.TryGetPlayerEntity(SimComponents.PlayerProgress, 队伍, out long 进度实体))
        {
            return false;
        }
        var 研究 = new 研究位图(
            布局.玩家进度.组件.Get(进度实体, 布局.玩家进度.Research),
            布局.玩家进度.组件.Get(进度实体, 布局.玩家进度.ResearchHigh));
        return TechCatalog.IsResearched(研究, 科技编号);
    }

    private static bool IsPiercingBolt(SimWorld world, in ProjectileLayout l, long attacker)
    {
        if (!l.战斗.组件.Has(attacker))
        {
            return false;
        }
        long unitType = l.战斗.组件.Get(attacker, l.战斗.UnitType);
        return UnitDefs.IsPiercingBolt(unitType);
    }

    /// <summary>发射方是否已研究弹道学且属于非建筑的远程单位。</summary>
    private static bool 是否已研究弹道学(SimWorld world, in ProjectileLayout l, long attacker)
    {
        if (!l.战斗.组件.Has(attacker)
            || l.建筑.组件.Has(attacker)
            || !l.阵营.组件.Has(attacker)
            || l.战斗.组件.Get(attacker, l.战斗.IsRanged) == 0)
        {
            return false;
        }
        long team = l.阵营.组件.Get(attacker, l.阵营.TeamId);
        return 是否已研究(world, l, team, TechCatalog.TechBallistics);
    }

    private static long TravelTicks(SimWorld world, in ProjectileLayout l, long attacker, long targetX, long targetY)
    {
        int attackerX = (int)Fixed.ToInt(l.位置.组件.Get(attacker, l.位置.X));
        int attackerY = (int)Fixed.ToInt(l.位置.组件.Get(attacker, l.位置.Y));
        int impactX = (int)Fixed.ToInt(targetX);
        int impactY = (int)Fixed.ToInt(targetY);
        int distance = Math.Max(Math.Abs(impactX - attackerX), Math.Abs(impactY - attackerY));
        long ticks = (Fixed.FromInt(distance) + SpeedFixed - 1) / SpeedFixed;
        return Math.Max(1, ticks);
    }
}
