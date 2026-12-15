using System;
using System.Collections.Generic;

namespace AoeSim;

public static class CombatSystem
{
    /// <summary>
    /// 空闲单位重扫敌情的间隔 tick 数：按实体 id 与 tick 做确定性错峰，把「附近无敌人」
    /// 时每 tick 一次的空间查询分摊到多个 tick，最多带来该值减 1 个 tick 的索敌延迟。
    /// 取 2 的幂，相位用位与计算，避免取模并保持整数确定性。
    /// </summary>
    private const int AcquireIntervalTicks = 4;

    /// <summary>
    /// 追击移动单位时的共享锚点块边长（格）。目标在同一块内移动时复用同一张锚点流场，
    /// 只有跨块才换锚点，避免每 tick 因目标格抖动而重建整图流场；块取 2 的幂便于位运算。
    /// </summary>
    private const int ChaseAnchorBlock = 4;

    [ThreadStatic]
    private static List<long>? _candidates;

    [ThreadStatic]
    private static List<long>? _已选目标列表;

    [ThreadStatic]
    private static HashSet<long>? _已选目标查重;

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
    /// 读取显式攻击目标并推进追击；目标非法或已死亡时清除锁定并停止移动。
    /// 返回有效的锁定目标 id，无锁定时返回 -1。显式指令优先级高于姿态自动索敌。
    /// </summary>
    private static long LockedTarget(SimWorld world, in CombatLayout layout, TerrainGrid terrain, long attacker)
    {
        if (!layout.攻击目标.组件.Has(attacker))
        {
            return -1;
        }
        long target = layout.攻击目标.组件.Get(attacker, layout.攻击目标.TargetEntity);
        if (!IsValidTarget(world, layout, attacker, target))
        {
            layout.攻击目标.组件.Detach(attacker);
            StopMoving(layout, attacker);
            return -1;
        }
        if (InRange(layout, terrain, attacker, target))
        {
            StopMoving(layout, attacker);
        }
        else
        {
            Chase(layout, attacker, target);
        }
        return target;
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

    private static void ChaseCell(in CombatLayout layout, long attacker, long cellX, long cellY)
    {
        if (!layout.移动.组件.Has(attacker))
        {
            return;
        }
        layout.移动.组件.Set(attacker, layout.移动.TargetX, cellX);
        layout.移动.组件.Set(attacker, layout.移动.TargetY, cellY);
        layout.移动.组件.Set(attacker, layout.移动.Active, 1);
    }

    /// <summary>
    /// 按姿态决定是否自主索敌与追击：禁止还击不索敌；驻守只打射程内；防御短距离追击；
    /// 进攻在较大仇恨半径内追击。玩家移动中的单位不主动接战。
    /// </summary>
    private static void AutoEngage(
        SimWorld world,
        in CombatLayout layout,
        TerrainGrid terrain,
        SpatialHash spatial,
        long attacker,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        if (layout.战斗.组件.Get(attacker, layout.战斗.RangeMax) <= 0)
        {
            return;
        }
        long stance = layout.战斗.组件.Get(attacker, layout.战斗.Stance);
        if (!CombatStance.AutoAcquires(stance))
        {
            ClearEngagement(layout, attacker);
            return;
        }
        long target = EngagedTarget(layout, attacker);
        if (target >= 0 && (!IsValidTarget(world, layout, attacker, target) || !WithinLeash(layout, attacker, stance)))
        {
            ClearEngagement(layout, attacker);
            target = -1;
        }
        if (target < 0)
        {
            if (IsMoving(layout, attacker))
            {
                return;
            }
            // 无目标且静止的单位按 id 错峰重扫：绝大多数 tick 附近仍无敌方，
            // 只有相位命中的 tick 才真正做半径查询，避免每 tick 重复空间遍历。
            if (!AcquireDue(world, attacker))
            {
                return;
            }
            target = AcquireTarget(world, layout, terrain, spatial, attacker, stance);
            if (target < 0)
            {
                return;
            }
            BeginEngagement(layout, attacker, target);
        }
        if (InRange(layout, terrain, attacker, target))
        {
            StopMoving(layout, attacker);
            Attack(world, layout, terrain, spatial, attacker, target, deaths, deathSet, killEvents);
            return;
        }
        if (CombatStance.LeashTiles(stance) == 0)
        {
            ClearEngagement(layout, attacker);
            return;
        }
        Chase(layout, attacker, target);
    }

    private static long EngagedTarget(in CombatLayout layout, long attacker)
    {
        if (!layout.交战.组件.Has(attacker))
        {
            return -1;
        }
        return layout.交战.组件.Get(attacker, layout.交战.AutoTarget);
    }

    private static void BeginEngagement(in CombatLayout layout, long attacker, long target)
    {
        layout.交战.组件.Attach(attacker);
        layout.交战.组件.Set(attacker, layout.交战.AutoTarget, target);
        layout.交战.组件.Set(attacker, layout.交战.OriginX, layout.位置.组件.Get(attacker, layout.位置.X));
        layout.交战.组件.Set(attacker, layout.交战.OriginY, layout.位置.组件.Get(attacker, layout.位置.Y));
    }

    private static void ClearEngagement(in CombatLayout layout, long attacker)
    {
        if (!layout.交战.组件.Has(attacker))
        {
            return;
        }
        layout.交战.组件.Detach(attacker);
        StopMoving(layout, attacker);
    }

    /// <summary>以接战起点衡量是否仍在 leash 内；超出即放弃追击。</summary>
    private static bool WithinLeash(in CombatLayout layout, long attacker, long stance)
    {
        long leashTiles = CombatStance.LeashTiles(stance);
        if (leashTiles == 0)
        {
            return true;
        }
        long distance = CellDistanceBetween(
            layout.位置.组件.Get(attacker, layout.位置.X),
            layout.位置.组件.Get(attacker, layout.位置.Y),
            layout.交战.组件.Get(attacker, layout.交战.OriginX),
            layout.交战.组件.Get(attacker, layout.交战.OriginY));
        return distance <= leashTiles;
    }

    private static bool IsMoving(in CombatLayout layout, long id)
    {
        if (!layout.移动.组件.Has(id))
        {
            return false;
        }
        return layout.移动.组件.Get(id, layout.移动.Active) != 0;
    }

    private static bool IsValidTarget(SimWorld world, in CombatLayout layout, long attacker, long target)
    {
        if (target == attacker || !world.IsAlive(target))
        {
            return false;
        }
        if (!layout.生命.组件.Has(target) || !layout.位置.组件.Has(target))
        {
            return false;
        }
        // 友好玩家（自己或结盟）不可攻击；中立/敌对玩家与 Gaia 目标可攻击，保持原有狩猎行为。
        return !world.Teams.IsFriendly(
            layout.阵营.组件.Get(attacker, layout.阵营.TeamId),
            layout.阵营.组件.Get(target, layout.阵营.TeamId));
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

    private static void Chase(in CombatLayout layout, long attacker, long target)
    {
        if (!layout.移动.组件.Has(attacker))
        {
            return;
        }
        占地矩形 目标矩形 = 占地几何.矩形(layout.位置, layout.占地, target);
        int originX = 目标矩形.原点X;
        int originY = 目标矩形.原点Y;
        int width = 目标矩形.宽;
        int height = 目标矩形.高;
        int attackerX = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.X));
        int attackerY = (int)Fixed.ToInt(layout.位置.组件.Get(attacker, layout.位置.Y));
        if (width > 1 || height > 1)
        {
            // 建筑等大占地目标：统一取建筑中心作为目标格，让所有攻击者共享同一张流场，
            // 而不是各自按所在侧 clamp 到不同的边缘格、各建一张整图流场。
            // 中心不可站立，MovementSystem 会改写成同一个最近的可站立邻格。
            layout.移动.组件.Set(attacker, layout.移动.TargetX, originX + width / 2);
            layout.移动.组件.Set(attacker, layout.移动.TargetY, originY + height / 2);
            layout.移动.组件.Set(attacker, layout.移动.Active, 1);
            ClearChase(in layout, attacker);
            return;
        }
        // 移动单位目标：追击格仍是目标当前格（到达/射程判定不受影响），但流场改用按块量化的
        // 共享锚点，目标在同一块内漂移时命中同一张缓存流场，不再每 tick 重建。
        int goalX = Math.Clamp(attackerX, originX, originX + width - 1);
        int goalY = Math.Clamp(attackerY, originY, originY + height - 1);
        layout.移动.组件.Set(attacker, layout.移动.TargetX, goalX);
        layout.移动.组件.Set(attacker, layout.移动.TargetY, goalY);
        layout.移动.组件.Set(attacker, layout.移动.Active, 1);
        int anchorX = (goalX & ~(ChaseAnchorBlock - 1)) + ChaseAnchorBlock / 2;
        int anchorY = (goalY & ~(ChaseAnchorBlock - 1)) + ChaseAnchorBlock / 2;
        layout.移动.组件.Set(attacker, layout.移动.ChaseActive, 1);
        layout.移动.组件.Set(attacker, layout.移动.ChaseAnchorX, anchorX);
        layout.移动.组件.Set(attacker, layout.移动.ChaseAnchorY, anchorY);
    }

    /// <summary>清除追击共享锚点标记；仅在已建列且为激活态时写 0，避免给普通移动凭空建列。</summary>
    private static void ClearChase(in CombatLayout layout, long id)
    {
        if (layout.移动.组件.Get(id, layout.移动.ChaseActive) != 0)
        {
            layout.移动.组件.Set(id, layout.移动.ChaseActive, 0);
        }
    }

    private static void StopMoving(in CombatLayout layout, long id)
    {
        if (!layout.移动.组件.Has(id))
        {
            return;
        }
        layout.移动.组件.Set(id, layout.移动.Active, 0);
        layout.速度.组件.Set(id, layout.速度.X, 0);
        layout.速度.组件.Set(id, layout.速度.Y, 0);
        ClearChase(in layout, id);
    }

    /// <summary>
    /// 本次 tick 是否轮到该单位重扫敌情：相位由实体 id 混合世界 tick 得到，
    /// 纯整数、不引入额外列，跨端与重放一致。
    /// </summary>
    internal static bool AcquireDue(SimWorld world, long id)
    {
        uint phase = (uint)id;
        phase ^= phase >> 16;
        phase *= 0x7feb352dU;
        phase ^= phase >> 15;
        return (((uint)world.Tick + phase) & (AcquireIntervalTicks - 1)) == 0;
    }

    /// <summary>
    /// 自动索敌的敌我判定：普通玩家按外交矩阵敌对即可锁定；Gaia 队伍按物种细分，
    /// 仅狼等主动敌对野兽（<see cref="AnimalSpecies.ActivelyHostile"/>）可被自动锁定并还击，
    /// 羊/鹿与未激怒野猪继续只吃显式指令，保持原有狩猎行为。
    /// </summary>
    private static bool 可自动索敌(in CombatLayout layout, TeamAlliance teams, long team, long candidateTeam, long candidate)
    {
        if (teams.AreHostile(team, candidateTeam))
        {
            return true;
        }
        if (candidateTeam != GameSim.GaiaTeam || !layout.猎物.组件.Has(candidate))
        {
            return false;
        }
        return AnimalSpecies.ActivelyHostile(layout.猎物.组件.Get(candidate, layout.猎物.Species));
    }

    /// <summary>按姿态索敌：驻守只看射程内，防御/进攻在射程外再放宽若干格。</summary>
    private static long AcquireTarget(
        SimWorld world,
        in CombatLayout layout,
        TerrainGrid terrain,
        SpatialHash spatial,
        long attacker,
        long stance)
    {
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        long rangeMin = layout.战斗.组件.Get(attacker, layout.战斗.RangeMin);
        long rangeMax = layout.战斗.组件.Get(attacker, layout.战斗.RangeMax);
        long acquireTiles = CombatStance.AcquireTiles(stance);
        bool 远程 = layout.战斗.组件.Get(attacker, layout.战斗.IsRanged) != 0;
        long queryMax = rangeMax + (远程 ? 高地向射程加成上限 : 0) + acquireTiles;
        long x = layout.位置.组件.Get(attacker, layout.位置.X);
        long y = layout.位置.组件.Get(attacker, layout.位置.Y);
        long queryRadius = Fixed.Add(Fixed.FromInt(queryMax * 2), Fixed.Half);
        TeamAlliance teams = world.Teams;
        bool petard = UnitDefs.IsPetard(layout.战斗.组件.Get(attacker, layout.战斗.UnitType));
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(x, y, queryRadius, candidates);
        long best = -1;
        long bestCellDistance = 0;
        long bestDistanceSq = 0;
        foreach (long candidate in candidates)
        {
            if (candidate == attacker)
            {
                continue;
            }
            if (!world.IsAlive(candidate))
            {
                continue;
            }
            if (!layout.生命.组件.Has(candidate))
            {
                continue;
            }
            long candidateTeam = layout.阵营.组件.Get(candidate, layout.阵营.TeamId);
            // 只对敌对关系自动索敌：盟友与中立都不主动攻击；敌对 Gaia（狼）可被还击，普通猎物仍不吃自动索敌。
            if (!可自动索敌(layout, teams, team, candidateTeam, candidate))
            {
                continue;
            }
            // 破坏者只针对建筑自动索敌，避免把一次性自爆浪费在普通单位上。
            if (petard && !layout.建筑.组件.Has(candidate))
            {
                continue;
            }
            long candidateX = layout.位置.组件.Get(candidate, layout.位置.X);
            long candidateY = layout.位置.组件.Get(candidate, layout.位置.Y);
            long cellDistance = FootprintDistance(layout, attacker, candidate);
            long candidateAcquireMax = 有效最大射程(layout, terrain, attacker, candidate) + acquireTiles;
            if (cellDistance < rangeMin || cellDistance > candidateAcquireMax)
            {
                continue;
            }
            long deltaX = Fixed.Sub(candidateX, x);
            long deltaY = Fixed.Sub(candidateY, y);
            long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
            if (best < 0
                || cellDistance < bestCellDistance
                || (cellDistance == bestCellDistance && (distanceSq < bestDistanceSq || (distanceSq == bestDistanceSq && candidate < best))))
            {
                best = candidate;
                bestCellDistance = cellDistance;
                bestDistanceSq = distanceSq;
            }
        }
        return best;
    }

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
            ApplyCataphractTrample(world, layout, spatial, attacker, target, deaths, deathSet, killEvents);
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
        long radius = UnitDefs.DemolitionSplashRadiusCells;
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
        long radius = UnitDefs.PetardSplashRadiusCells;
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
    /// 原作式伤害：按攻击类型扣目标对应护甲，最少 1，再叠加兵种克制附加伤害。
    /// 全程整数，保证跨端确定性。
    /// </summary>
    private static long ResolveDamage(
        SimWorld world, in CombatLayout layout, TerrainGrid terrain, long attacker, long target)
    {
        long attackClass = layout.战斗.组件.Get(attacker, layout.战斗.AttackClass);
        long baseDamage = layout.战斗.组件.Get(attacker, layout.战斗.Damage);
        long attackerType = layout.战斗.组件.Get(attacker, layout.战斗.UnitType);
        long damage = 伤害结算.基础伤害(layout.战斗, layout.建筑, target, attackClass, baseDamage, attackerType);
        damage += ShipDamageBonus(world, layout, attacker, target);
        damage += BuildingDamageTechBonus(world, layout, attacker, target);
        damage += AntiSpearTechBonus(world, layout, attacker, target);
        damage += AntiInfantryTechBonus(world, layout, attacker, target);
        damage += 高地伤害修正(layout, terrain, attacker, target);
        return Math.Max(damage, 1);
    }

    /// <summary>
    /// 后勤学践踏：甲胄骑兵近战命中时对目标周围固定半径内的敌方地面单位造成固定伤害，
    /// 只结算单位、不伤建筑，按实体 id 升序走空间哈希，保证跨端确定性。
    /// </summary>
    private static void ApplyCataphractTrample(
        SimWorld world,
        in CombatLayout layout,
        SpatialHash spatial,
        long attacker,
        long target,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents)
    {
        if (!layout.战斗.组件.Has(attacker) || !layout.阵营.组件.Has(attacker))
        {
            return;
        }
        long attackerType = layout.战斗.组件.Get(attacker, layout.战斗.UnitType);
        if (!UnitDefs.IsCataphract(attackerType))
        {
            return;
        }
        long attackerTeam = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        if (!TechCatalog.TeamResearched(world, attackerTeam, TechCatalog.TechCivByzantinesLogistica))
        {
            return;
        }
        long targetX = layout.位置.组件.Get(target, layout.位置.X);
        long targetY = layout.位置.组件.Get(target, layout.位置.Y);
        long radius = UnitDefs.TrampleRadiusCells;
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(targetX, targetY, Fixed.FromInt(radius), candidates);
        candidates.Sort();
        foreach (long victim in candidates)
        {
            if (victim == attacker || victim == target
                || !world.IsAlive(victim)
                || !layout.生命.组件.Has(victim)
                || !layout.战斗.组件.Has(victim)
                || !layout.位置.组件.Has(victim)
                || layout.建筑.组件.Has(victim)
                || layout.驻守.组件.Has(victim)
                || layout.乘载.组件.Has(victim)
                || !layout.阵营.组件.Has(victim)
                || Traversal.DomainOf(world, victim) == MovementDomain.Water
                || !world.Teams.AreHostile(attackerTeam, layout.阵营.组件.Get(victim, layout.阵营.TeamId)))
            {
                continue;
            }
            long distance = CellDistanceBetween(
                targetX,
                targetY,
                layout.位置.组件.Get(victim, layout.位置.X),
                layout.位置.组件.Get(victim, layout.位置.Y));
            if (distance > radius)
            {
                continue;
            }
            ApplyDamage(
                layout, victim, UnitDefs.TrampleDamage, deaths, deathSet, killEvents, attackerTeam);
        }
    }

    /// <summary>
    /// 对步兵附加伤害科技：目前由后勤学提供，目标为步兵护甲类时按攻击者的作用对象累计
    /// StatBonusVsInfantry，甲胄骑兵专属对象保证不扩散到其它骑兵。
    /// </summary>
    private static long AntiInfantryTechBonus(
        SimWorld world, in CombatLayout layout, long attacker, long target)
    {
        if (!layout.战斗.组件.Has(target)
            || layout.战斗.组件.Get(target, layout.战斗.ArmorClass) != UnitArmorClass.Infantry)
        {
            return 0;
        }
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        if (team < 0)
        {
            return 0;
        }
        long attackerType = layout.战斗.组件.Get(attacker, layout.战斗.UnitType);
        long attackerTarget = TechCatalog.TargetOfUnit(
            attackerType, layout.战斗.组件.Get(attacker, layout.战斗.ArmorClass));
        return TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatBonusVsInfantry, 0, attackerTarget);
    }

    /// <summary>
    /// 对建筑附加伤害科技：目标为建筑时，按攻击者归类（步兵/村民）叠加纵火与工兵。
    /// 村民走独立目标，避免与步兵科技互相误伤；无对应科技时返回 0。
    /// </summary>
    private static long BuildingDamageTechBonus(
        SimWorld world, in CombatLayout layout, long attacker, long target)
    {
        if (!layout.建筑.组件.Has(target))
        {
            return 0;
        }
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        if (team < 0)
        {
            return 0;
        }
        long attackerType = layout.战斗.组件.Get(attacker, layout.战斗.UnitType);
        long attackerTarget = attackerType == UnitDefs.Villager
            ? TechCatalog.TargetVillager
            : TechCatalog.TargetOfUnit(
                attackerType, layout.战斗.组件.Get(attacker, layout.战斗.ArmorClass));
        return TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatBonusVsBuilding, 0, attackerTarget);
    }

    /// <summary>
    /// 对长枪兵家族的攻击附加伤害科技：目前由帕提亚战术提供，目标为长枪兵家族时
    /// 按攻击者的作用对象累计 StatBonusVsSpear。长枪兵与剑士同属 Infantry 护甲类，
    /// 故按目标兵种家族判定，而非护甲类，避免误伤其它步兵。
    /// </summary>
    private static long AntiSpearTechBonus(
        SimWorld world, in CombatLayout layout, long attacker, long target)
    {
        if (!layout.战斗.组件.Has(target))
        {
            return 0;
        }
        long targetType = layout.战斗.组件.Get(target, layout.战斗.UnitType);
        if (UnitFamilies.FamilyOf(targetType) != UnitFamilies.Spear)
        {
            return 0;
        }
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        if (team < 0)
        {
            return 0;
        }
        long attackerType = layout.战斗.组件.Get(attacker, layout.战斗.UnitType);
        long attackerTarget = TechCatalog.TargetOfUnit(
            attackerType, layout.战斗.组件.Get(attacker, layout.战斗.ArmorClass));
        return TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatBonusVsSpear, 0, attackerTarget);
    }

    /// <summary>
    /// 攻击方站位相对目标站位的高度档差：取双方占地中彼此最近的代表格，用格高度层相减后
    /// 按 <see cref="高地每档层数"/> 折算，纯整数、结果确定。正数代表居高，负数代表居低。
    /// </summary>
    private static int 高度档差(in CombatLayout layout, TerrainGrid terrain, long attacker, long target)
    {
        占地矩形 攻方矩形 = 占地几何.矩形(layout.位置, layout.占地, attacker);
        占地矩形 目标矩形 = 占地几何.矩形(layout.位置, layout.占地, target);
        int 攻方代表X = Math.Clamp(目标矩形.原点X, 攻方矩形.原点X, 攻方矩形.末X);
        int 攻方代表Y = Math.Clamp(目标矩形.原点Y, 攻方矩形.原点Y, 攻方矩形.末Y);
        int 目标代表X = Math.Clamp(攻方矩形.原点X, 目标矩形.原点X, 目标矩形.末X);
        int 目标代表Y = Math.Clamp(攻方矩形.原点Y, 目标矩形.原点Y, 目标矩形.末Y);
        int 高差 = terrain.CellLevel(攻方代表X, 攻方代表Y) - terrain.CellLevel(目标代表X, 目标代表Y);
        return 高差 / 高地每档层数;
    }

    /// <summary>伤害修正：按高度档差线性增减并对称封顶，低于目标时削减但仍由外层保底 1。</summary>
    private static int 高地伤害修正(in CombatLayout layout, TerrainGrid terrain, long attacker, long target) =>
        Math.Clamp(高度档差(layout, terrain, attacker, target), -高地最大伤害修正, 高地最大伤害修正)
        * 高地每档伤害修正;

    /// <summary>远程单位居高时按档差抬升最大射程，近战不享受射程加成。</summary>
    private static long 有效最大射程(in CombatLayout layout, TerrainGrid terrain, long attacker, long target)
    {
        long rangeMax = layout.战斗.组件.Get(attacker, layout.战斗.RangeMax);
        if (layout.战斗.组件.Get(attacker, layout.战斗.IsRanged) == 0)
        {
            return rangeMax;
        }
        return 射程加成(rangeMax, 高度档差(layout, terrain, attacker, target));
    }

    /// <summary>把高度档差折算成最大射程加成：居高才加成，逐档递增并封顶，居低与等高不变。</summary>
    private static long 射程加成(long 基础射程, int 档差)
    {
        if (档差 <= 0)
        {
            return 基础射程;
        }
        return 基础射程 + Math.Min(档差 * 高地向射程每档加成, 高地向射程加成上限);
    }

    /// <summary>
    /// 加热射击只增强建筑对船只的伤害：目标须是水面通行域上的船只（含运输/渔船/贸易/战舰），
    /// 建筑自身的基础伤害保持不变，命中陆地单位与建筑时不附加该加成。
    /// </summary>
    private static long ShipDamageBonus(
        SimWorld world, in CombatLayout layout, long attacker, long target)
    {
        if (!layout.建筑.组件.Has(attacker)
            || Traversal.DomainOf(world, target) != MovementDomain.Water)
        {
            return 0;
        }
        long team = layout.阵营.组件.Get(attacker, layout.阵营.TeamId);
        return team >= 0
            ? TechCatalog.TeamTechStat(
                world, team, TechCatalog.StatDamageVsShip, 0, TechCatalog.TargetBuilding)
            : 0;
    }

    private static void ApplyDamage(
        in CombatLayout layout,
        long target,
        long damage,
        List<long> deaths,
        HashSet<long> deathSet,
        List<KillEvent> killEvents,
        long killerTeam)
    {
        long hp = layout.生命.组件.Get(target, layout.生命.Hp) - damage;
        layout.生命.组件.Set(target, layout.生命.Hp, hp);
        if (hp <= 0 && deathSet.Add(target))
        {
            deaths.Add(target);
            if (killerTeam >= 0 && layout.阵营.组件.Has(target))
            {
                killEvents.Add(new KillEvent(target, killerTeam, layout.阵营.组件.Get(target, layout.阵营.TeamId)));
            }
        }
    }
}
