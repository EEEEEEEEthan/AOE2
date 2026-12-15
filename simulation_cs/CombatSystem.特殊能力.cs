using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    [ThreadStatic]
    private static List<long>? _已选目标列表;

    [ThreadStatic]
    private static HashSet<long>? _已选目标查重;

    /// <summary>
    /// 驻军齐射的追加箭矢：按最近优先、id 升序在射程内为每支箭挑选尚未被本轮锁定的敌方目标，
    /// 目标不够时多余的箭继续打主目标。每支箭独立结算伤害，可同时命中多个目标。
    /// </summary>
    private static void FireExtraArrows(
        SimWorld world,
        in CombatLayout layout,
        TerrainGrid terrain,
        SpatialHash spatial,
        long attacker,
        long primaryTarget,
        long primaryDamage,
        long extraArrows)
    {
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        long rangeMin = layout.战斗.组件.Get(attacker, layout.战斗.RangeMin);
        long rangeMax = layout.战斗.组件.Get(attacker, layout.战斗.RangeMax);
        long x = layout.位置.组件.Get(attacker, layout.位置.X);
        long y = layout.位置.组件.Get(attacker, layout.位置.Y);
        long queryRadius = Fixed.Add(Fixed.FromInt(rangeMax * 2), Fixed.Half);
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(x, y, queryRadius, candidates);
        // QueryRadius 返回桶内插入序，先按 id 升序保证跨端确定性，再按距离挑选。
        candidates.Sort();
        List<long> 已选目标列表 = _已选目标列表 ??= new List<long>();
        已选目标列表.Clear();
        HashSet<long> 已选目标查重 = _已选目标查重 ??= new HashSet<long>();
        已选目标查重.Clear();
        for (long arrow = 0; arrow < extraArrows; arrow++)
        {
            long best = -1;
            long bestCellDistance = 0;
            long bestDistanceSq = 0;
            foreach (long candidate in candidates)
            {
                if (candidate == attacker || candidate == primaryTarget || 已选目标查重.Contains(candidate))
                {
                    continue;
                }
                if (!world.IsAlive(candidate)
                    || !layout.生命.组件.Has(candidate)
                    || !layout.位置.组件.Has(candidate)
                    || !layout.阵营.组件.Has(candidate))
                {
                    continue;
                }
                long candidateTeam = layout.阵营.组件.Get(candidate, layout.阵营.TeamId);
                if (!可自动索敌(layout, world.Teams, team, candidateTeam, candidate))
                {
                    continue;
                }
                long cellDistance = FootprintDistance(layout, attacker, candidate);
                if (cellDistance < rangeMin || cellDistance > 有效最大射程(layout, terrain, attacker, candidate))
                {
                    continue;
                }
                long deltaX = Fixed.Sub(layout.位置.组件.Get(candidate, layout.位置.X), x);
                long deltaY = Fixed.Sub(layout.位置.组件.Get(candidate, layout.位置.Y), y);
                long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
                if (best < 0
                    || cellDistance < bestCellDistance
                    || (cellDistance == bestCellDistance
                        && (distanceSq < bestDistanceSq || (distanceSq == bestDistanceSq && candidate < best))))
                {
                    best = candidate;
                    bestCellDistance = cellDistance;
                    bestDistanceSq = distanceSq;
                }
            }
            if (best < 0)
            {
                break;
            }
            已选目标列表.Add(best);
            已选目标查重.Add(best);
        }
        foreach (long target in 已选目标列表)
        {
            long damage = ResolveDamage(world, layout, terrain, attacker, target);
            ProjectileSystem.Launch(world, attacker, target, damage);
        }
        // 敌人少于箭数时，余下的箭继续打主目标，直观呈现「驻军越多箭越多」。
        for (int index = 已选目标列表.Count; index < extraArrows; index++)
        {
            ProjectileSystem.Launch(world, attacker, primaryTarget, primaryDamage);
        }
    }

    /// <summary>
    /// 爆破船自爆：以自身坐标走空间哈希取半径内候选，再按现有「只伤水面非同队敌船」条件
    /// 精确过滤，按实体 id 升序结算一次性固定伤害，随后把自身标记死亡。全整数，保证锁步确定性。
    /// </summary>
    private static void DetonateShip(
        SimWorld world,
        in CombatLayout layout,
        SpatialHash spatial,
        long attacker,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        long attackerTeam = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        long damage = layout.战斗.组件.Get(attacker, layout.战斗.Damage);
        long x = layout.位置.组件.Get(attacker, layout.位置.X);
        long y = layout.位置.组件.Get(attacker, layout.位置.Y);
        long radius = UnitDefs.爆破船溅射半径格数;
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(x, y, Fixed.FromInt(radius), candidates);
        // QueryRadius 返回桶内插入序，这里恢复 id 升序以保证结算与校验和确定。
        candidates.Sort();
        LastDetonationCandidates = candidates.Count;
        foreach (long victim in candidates)
        {
            if (victim == attacker || !world.IsAlive(victim) || !layout.生命.组件.Has(victim))
            {
                continue;
            }
            if (Traversal.DomainOf(world, victim) != MovementDomain.Water
                || !layout.阵营.组件.Has(victim)
                || !world.Teams.AreHostile(attackerTeam, layout.阵营.组件.Get(victim, layout.阵营.TeamId)))
            {
                continue;
            }
            long distance = CellDistanceBetween(
                x,
                y,
                layout.位置.组件.Get(victim, layout.位置.X),
                layout.位置.组件.Get(victim, layout.位置.Y));
            if (distance > radius)
            {
                continue;
            }
            ApplyDamage(layout, victim, damage, deaths, deathSet, killEvents, attackerTeam);
        }
        if (deathSet.Add(attacker))
        {
            deaths.Add(attacker);
        }
    }

    /// <summary>
    /// 破坏者自爆：以自身坐标走空间哈希取溅射半径内的候选，只结算非同队敌方建筑，
    /// 伤害走统一 <see cref="ResolveDamage"/>，因此能吃到对建筑的高额攻城加成。
    /// 按实体 id 升序结算、最后标记自身死亡，保证锁步确定性。
    /// </summary>
    private static void DetonatePetard(
        SimWorld world,
        in CombatLayout layout,
        TerrainGrid terrain,
        SpatialHash spatial,
        long attacker,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        long attackerTeam = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        long x = layout.位置.组件.Get(attacker, layout.位置.X);
        long y = layout.位置.组件.Get(attacker, layout.位置.Y);
        long radius = UnitDefs.破坏者溅射半径格数;
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(x, y, Fixed.FromInt(radius), candidates);
        // QueryRadius 返回桶内插入序，这里恢复 id 升序以保证结算与校验和确定。
        candidates.Sort();
        LastDetonationCandidates = candidates.Count;
        foreach (long victim in candidates)
        {
            if (victim == attacker
                || !world.IsAlive(victim)
                || !layout.生命.组件.Has(victim)
                || !layout.建筑.组件.Has(victim)
                || !layout.阵营.组件.Has(victim)
                || !world.Teams.AreHostile(attackerTeam, layout.阵营.组件.Get(victim, layout.阵营.TeamId)))
            {
                continue;
            }
            long distance = CellDistanceBetween(
                x,
                y,
                layout.位置.组件.Get(victim, layout.位置.X),
                layout.位置.组件.Get(victim, layout.位置.Y));
            if (distance > radius)
            {
                continue;
            }
            ApplyDamage(
                layout, victim, ResolveDamage(world, layout, terrain, attacker, victim),
                deaths, deathSet, killEvents, attackerTeam);
        }
        if (deathSet.Add(attacker))
        {
            deaths.Add(attacker);
        }
    }

    /// <summary>
    /// 后勤学践踏：甲胄骑兵近战命中时对目标周围固定半径内的敌方地面单位造成固定伤害，
    /// 只结算单位、不伤建筑，按实体 id 升序走空间哈希，保证跨端确定性。
    /// </summary>
    private static void 结算甲胄骑兵践踏(
        SimWorld 世界,
        in CombatLayout 布局,
        SpatialHash 空间哈希,
        long 攻击者,
        long 目标,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        if (!布局.战斗.组件.Has(攻击者) || !布局.阵营.组件.Has(攻击者))
        {
            return;
        }
        long 攻击者兵种 = 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType);
        if (!UnitDefs.是否甲胄骑兵(攻击者兵种))
        {
            return;
        }
        long 攻击者队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        if (!TechCatalog.TeamResearched(世界, 攻击者队伍, TechCatalog.TechCivByzantinesLogistica))
        {
            return;
        }
        long 目标横坐标 = 布局.位置.组件.Get(目标, 布局.位置.X);
        long 目标纵坐标 = 布局.位置.组件.Get(目标, 布局.位置.Y);
        long 践踏半径 = UnitDefs.践踏半径格数;
        List<long> 候选单位 = _candidates ??= new List<long>();
        空间哈希.QueryRadius(目标横坐标, 目标纵坐标, Fixed.FromInt(践踏半径), 候选单位);
        候选单位.Sort();
        foreach (long 受击单位 in 候选单位)
        {
            if (受击单位 == 攻击者 || 受击单位 == 目标
                || !世界.IsAlive(受击单位)
                || !布局.生命.组件.Has(受击单位)
                || !布局.战斗.组件.Has(受击单位)
                || !布局.位置.组件.Has(受击单位)
                || 布局.建筑.组件.Has(受击单位)
                || 布局.驻守.组件.Has(受击单位)
                || 布局.乘载.组件.Has(受击单位)
                || !布局.阵营.组件.Has(受击单位)
                || Traversal.DomainOf(世界, 受击单位) == MovementDomain.Water
                || !世界.Teams.AreHostile(攻击者队伍, 布局.阵营.组件.Get(受击单位, 布局.阵营.TeamId)))
            {
                continue;
            }
            long 距离 = CellDistanceBetween(
                目标横坐标,
                目标纵坐标,
                布局.位置.组件.Get(受击单位, 布局.位置.X),
                布局.位置.组件.Get(受击单位, 布局.位置.Y));
            if (距离 > 践踏半径)
            {
                continue;
            }
            ApplyDamage(
                布局, 受击单位, UnitDefs.践踏伤害, 死亡列表, 死亡集合, 击杀事件, 攻击者队伍);
        }
    }
}
