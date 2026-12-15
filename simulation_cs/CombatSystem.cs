using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    [ThreadStatic]
    private static List<long>? _candidates;

    /// <summary>最近一次爆破船自爆经空间哈希取到的候选数，供热点回归测试断言不再全量扫描。</summary>
    public static int LastDetonationCandidates { get; private set; }

    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct CombatLayout
    {
        public readonly 战斗列 战斗;
        public readonly 位置列 位置;
        public readonly 速度列 速度;
        public readonly 移动列 移动;
        public readonly 阵营列 阵营;
        public readonly 生命列 生命;
        public readonly 攻击目标列 攻击目标;
        public readonly 攻地列 攻地;
        public readonly 交战列 交战;
        public readonly 驻守列 驻守;
        public readonly 乘载列 乘载;
        public readonly 建筑列 建筑;
        public readonly 占地列 占地;
        public readonly 投石机列 投石机;
        public readonly 驻军列 驻军;
        public readonly 猎物列 猎物;

        public CombatLayout(SimWorld world)
        {
            战斗 = new 战斗列(world, 立即建列: true);
            位置 = new 位置列(world, 立即建列: true);
            速度 = new 速度列(world, 立即建列: true);
            移动 = new 移动列(world, 立即建列: true);
            阵营 = new 阵营列(world);
            生命 = new 生命列(world, 立即建列: true);
            攻击目标 = new 攻击目标列(world);
            攻地 = new 攻地列(world);
            交战 = new 交战列(world, 立即建列: true);
            驻守 = new 驻守列(world);
            乘载 = new 乘载列(world);
            建筑 = new 建筑列(world);
            占地 = new 占地列(world);
            投石机 = new 投石机列(world);
            驻军 = new 驻军列(world);
            猎物 = new 猎物列(world);
        }
    }

    // 高地战斗是本作刻意的额外规则：原作 2D 无高低差、高差只影响伤害且不改射程，
    // 本作让高差同时影响伤害与远程射程，详见 AGENTS.md「地形约定」，勿当回归 bug 删除。
    /// <summary>高度以层计，每档若干层（约一个可通行坡度单位）折算一档优势。</summary>
    private const int 高地每档层数 = 4;
    /// <summary>每档优势带来的伤害修正，居高为正、居低为负，最终伤害仍保底 1。</summary>
    private const int 高地每档伤害修正 = 1;
    /// <summary>单次伤害修正的绝对值上限，避免极高台地无限增伤。</summary>
    private const int 高地最大伤害修正 = 3;
    /// <summary>远程单位居高时每档提升的最大射程格数，封顶。</summary>
    private const int 高地向射程每档加成 = 1;
    private const int 高地向射程加成上限 = 2;

    public static void Step(
        SimWorld world,
        TerrainGrid terrain,
        SpatialHash spatial,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        var layout = new CombatLayout(world);
        if (layout.战斗.组件.Store.Count == 0)
        {
            return;
        }
        foreach (long id in layout.战斗.组件.Store.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            // 驻军中的单位已移出世界占位，不再参与索敌与射击。
            if (layout.驻守.组件.Has(id))
            {
                continue;
            }
            // 运输船上的乘员同样不参战，也不把船的结算卷入乘员。
            if (layout.乘载.组件.Has(id))
            {
                continue;
            }
            long explicitTarget = LockedTarget(world, layout, terrain, id);
            long cooldownLeft = layout.战斗.组件.Get(id, layout.战斗.CooldownLeft);
            if (cooldownLeft > 0)
            {
                layout.战斗.组件.Set(id, layout.战斗.CooldownLeft, cooldownLeft - 1);
                continue;
            }
            if (explicitTarget >= 0)
            {
                if (InRange(layout, terrain, id, explicitTarget))
                {
                    Attack(world, layout, terrain, spatial, id, explicitTarget, deaths, deathSet, killEvents);
                }
                continue;
            }
            if (layout.攻地.组件.Has(id))
            {
                StepAttackGround(world, layout, terrain, id);
                continue;
            }
            AutoEngage(world, layout, terrain, spatial, id, deaths, deathSet, killEvents);
        }
    }

    /// <summary>
    /// 攻击地面：射程外先移动到落点，进入射程后按投石机架设规则开火。
    /// 落点是固定格坐标，命中由 <see cref="ProjectileSystem.LaunchGround"/> 统一做范围结算。
    /// </summary>
    private static void StepAttackGround(SimWorld world, in CombatLayout layout, TerrainGrid terrain, long attacker)
    {
        long cellX = layout.攻地.组件.Get(attacker, layout.攻地.X);
        long cellY = layout.攻地.组件.Get(attacker, layout.攻地.Y);
        int attackerX = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.X));
        int attackerY = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.Y));
        long distance = Math.Max(Math.Abs(attackerX - cellX), Math.Abs(attackerY - cellY));
        bool 远程 = layout.战斗.组件.Get(attacker, layout.战斗.IsRanged) != 0;
        int 档差 = 远程
            ? (terrain.CellLevel(attackerX, attackerY) - terrain.CellLevel((int)cellX, (int)cellY)) / 高地每档层数
            : 0;
        long rangeMax = 射程加成(layout.战斗.组件.Get(attacker, layout.战斗.RangeMax), 档差);
        if (distance > rangeMax)
        {
            ChaseCell(layout, attacker, cellX, cellY);
            return;
        }
        StopMoving(layout, attacker);
        if (layout.投石机.组件.Has(attacker))
        {
            long trebuchetState = layout.投石机.组件.Get(attacker, layout.投石机.State);
            if (trebuchetState != TrebuchetSystem.StateUnpacked)
            {
                if (trebuchetState == TrebuchetSystem.StatePacked)
                {
                    TrebuchetSystem.BeginUnpack(world, attacker);
                }
                return;
            }
        }
        long cooldown = layout.战斗.组件.Get(attacker, layout.战斗.Cooldown);
        layout.战斗.组件.Set(attacker, layout.战斗.CooldownLeft, Math.Max(1, cooldown));
        ProjectileSystem.LaunchGround(world, attacker, cellX, cellY);
        layout.攻地.组件.Detach(attacker);
    }

    private static bool InRange(in CombatLayout layout, TerrainGrid terrain, long attacker, long target)
    {
        long rangeMin = layout.战斗.组件.Get(attacker, layout.战斗.RangeMin);
        long rangeMax = 有效最大射程(layout, terrain, attacker, target);
        long distance = FootprintDistance(layout, attacker, target);
        return distance >= rangeMin && distance <= rangeMax;
    }

    /// <summary>
    /// 攻击者格到目标 footprint 边缘的切比雪夫距离：贴边站立即为 1，落在占地内为 0。
    /// 占地口径统一由 <see cref="占地几何"/> 提供，近战与弹道共用。
    /// </summary>
    private static long FootprintDistance(in CombatLayout layout, long attacker, long target)
    {
        占地矩形 矩形 = 占地几何.矩形(layout.位置, layout.占地, target);
        int attackerX = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.X));
        int attackerY = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.Y));
        return 占地几何.边缘距离(矩形, attackerX, attackerY);
    }

    private static long CellDistanceBetween(long firstX, long firstY, long secondX, long secondY) =>
        Math.Max(
            Math.Abs((int)Fixed.ToInt(secondX) - (int)Fixed.ToInt(firstX)),
            Math.Abs((int)Fixed.ToInt(secondY) - (int)Fixed.ToInt(firstY)));

    private static void Attack(
        SimWorld world,
        in CombatLayout layout,
        TerrainGrid terrain,
        SpatialHash spatial,
        long attacker,
        long target,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        // 投石机在射程内先架设，架设完成后才开火；收起/收起中一律不攻击。
        if (layout.投石机.组件.Has(attacker))
        {
            long trebuchetState = layout.投石机.组件.Get(attacker, layout.投石机.State);
            if (trebuchetState != TrebuchetSystem.StateUnpacked)
            {
                if (trebuchetState == TrebuchetSystem.StatePacked)
                {
                    TrebuchetSystem.BeginUnpack(world, attacker);
                }
                return;
            }
        }
        // 爆破船不做常规对射：进入近战射程后立即自爆，对周围敌船造成一次性范围伤害。
        if (UnitDefs.IsDemolitionShip(layout.战斗.组件.Get(attacker, layout.战斗.UnitType)))
        {
            DetonateShip(world, layout, spatial, attacker, deaths, deathSet, killEvents);
            return;
        }
        // 破坏者同样不做常规对射：贴到目标后自爆，只对周围敌方建筑结算一次性攻城伤害。
        if (UnitDefs.IsPetard(layout.战斗.组件.Get(attacker, layout.战斗.UnitType)))
        {
            DetonatePetard(world, layout, terrain, spatial, attacker, deaths, deathSet, killEvents);
            return;
        }
        long damage = ResolveDamage(world, layout, terrain, attacker, target);
        long cooldown = layout.战斗.组件.Get(attacker, layout.战斗.Cooldown);
        layout.战斗.组件.Set(attacker, layout.战斗.CooldownLeft, Math.Max(1, cooldown));
        if (layout.战斗.组件.Get(attacker, layout.战斗.IsRanged) == 0)
        {
            long killerTeam = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
            ApplyDamage(layout, target, damage, deaths, deathSet, killEvents, killerTeam);
            结算甲胄骑兵践踏(world, layout, spatial, attacker, target, deaths, deathSet, killEvents);
        }
        else
        {
            ProjectileSystem.Launch(world, attacker, target, damage);
            // 可驻军建筑每次齐射按驻军人数逐支追加箭矢：多箭可分别索敌、各自结算护甲与附加伤害。
            long extraArrows = 0;
            if (layout.建筑.组件.Has(attacker) && layout.驻军.组件.Has(attacker))
            {
                extraArrows = layout.驻军.组件.Get(attacker, layout.驻军.Count);
            }
            if (extraArrows > 0)
            {
                FireExtraArrows(world, layout, terrain, spatial, attacker, target, damage, extraArrows);
            }
        }
    }
}
