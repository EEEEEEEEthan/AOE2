using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    /// <summary>
    /// 空闲单位重扫敌情的间隔 tick 数：按实体 id 与 tick 做确定性错峰，把「附近无敌人」
    /// 时每 tick 一次的空间查询分摊到多个 tick，最多带来该值减 1 个 tick 的索敌延迟。
    /// 取 2 的幂，相位用位与计算，避免取模并保持整数确定性。
    /// </summary>
    private const int 索敌间隔刻数 = 4;

    /// <summary>
    /// 追击移动单位时的共享锚点块边长（格）。目标在同一块内移动时复用同一张锚点流场，
    /// 只有跨块才换锚点，避免每 tick 因目标格抖动而重建整图流场；块取 2 的幂便于位运算。
    /// </summary>
    private const int 追击锚点块边长 = 4;

    /// <summary>
    /// 读取显式攻击目标并推进追击；目标非法或已死亡时清除锁定并停止移动。
    /// 返回有效的锁定目标 id，无锁定时返回 -1。显式指令优先级高于姿态自动索敌。
    /// </summary>
    private static long 锁定目标(SimWorld world, in 战斗布局 layout, TerrainGrid terrain, long attacker)
    {
        if (!layout.攻击目标.组件.Has(attacker))
        {
            return -1;
        }
        long target = layout.攻击目标.组件.Get(attacker, layout.攻击目标.TargetEntity);
        if (!是有效目标(world, layout, attacker, target))
        {
            layout.攻击目标.组件.Detach(attacker);
            停止移动(layout, attacker);
            return -1;
        }
        if (InRange(layout, terrain, attacker, target))
        {
            停止移动(layout, attacker);
        }
        else
        {
            追击(layout, attacker, target);
        }
        return target;
    }

    private static void 追击格子(in 战斗布局 layout, long attacker, long cellX, long cellY)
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
    private static void 自动接战(
        SimWorld world,
        in 战斗布局 layout,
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
            清除接战(layout, attacker);
            return;
        }
        long target = 已接战目标(layout, attacker);
        if (target >= 0 && (!是有效目标(world, layout, attacker, target) || !仍在束缚半径内(layout, attacker, stance)))
        {
            清除接战(layout, attacker);
            target = -1;
        }
        if (target < 0)
        {
            if (正在移动(layout, attacker))
            {
                return;
            }
            // 无目标且静止的单位按 id 错峰重扫：绝大多数 tick 附近仍无敌方，
            // 只有相位命中的 tick 才真正做半径查询，避免每 tick 重复空间遍历。
            if (!是否到达索敌时机(world, attacker))
            {
                return;
            }
            target = 搜索目标(world, layout, terrain, spatial, attacker, stance);
            if (target < 0)
            {
                return;
            }
            开始接战(layout, attacker, target);
        }
        if (InRange(layout, terrain, attacker, target))
        {
            停止移动(layout, attacker);
            执行攻击(world, layout, terrain, spatial, attacker, target, deaths, deathSet, killEvents);
            return;
        }
        if (CombatStance.LeashTiles(stance) == 0)
        {
            清除接战(layout, attacker);
            return;
        }
        追击(layout, attacker, target);
    }

    private static long 已接战目标(in 战斗布局 layout, long attacker)
    {
        if (!layout.交战.组件.Has(attacker))
        {
            return -1;
        }
        return layout.交战.组件.Get(attacker, layout.交战.AutoTarget);
    }

    private static void 开始接战(in 战斗布局 layout, long attacker, long target)
    {
        layout.交战.组件.Attach(attacker);
        layout.交战.组件.Set(attacker, layout.交战.AutoTarget, target);
        layout.交战.组件.Set(attacker, layout.交战.OriginX, layout.位置.组件.Get(attacker, layout.位置.X));
        layout.交战.组件.Set(attacker, layout.交战.OriginY, layout.位置.组件.Get(attacker, layout.位置.Y));
    }

    private static void 清除接战(in 战斗布局 layout, long attacker)
    {
        if (!layout.交战.组件.Has(attacker))
        {
            return;
        }
        layout.交战.组件.Detach(attacker);
        停止移动(layout, attacker);
    }

    /// <summary>以接战起点衡量是否仍在 leash 内；超出即放弃追击。</summary>
    private static bool 仍在束缚半径内(in 战斗布局 layout, long attacker, long stance)
    {
        long leashTiles = CombatStance.LeashTiles(stance);
        if (leashTiles == 0)
        {
            return true;
        }
        long distance = 两格切比雪夫距离(
            layout.位置.组件.Get(attacker, layout.位置.X),
            layout.位置.组件.Get(attacker, layout.位置.Y),
            layout.交战.组件.Get(attacker, layout.交战.OriginX),
            layout.交战.组件.Get(attacker, layout.交战.OriginY));
        return distance <= leashTiles;
    }

    private static bool 正在移动(in 战斗布局 layout, long id)
    {
        if (!layout.移动.组件.Has(id))
        {
            return false;
        }
        return layout.移动.组件.Get(id, layout.移动.Active) != 0;
    }

    private static bool 是有效目标(SimWorld world, in 战斗布局 layout, long attacker, long target)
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

    private static void 追击(in 战斗布局 layout, long attacker, long target)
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
            清除追击锚点(in layout, attacker);
            return;
        }
        // 移动单位目标：追击格仍是目标当前格（到达/射程判定不受影响），但流场改用按块量化的
        // 共享锚点，目标在同一块内漂移时命中同一张缓存流场，不再每 tick 重建。
        int goalX = Math.Clamp(attackerX, originX, originX + width - 1);
        int goalY = Math.Clamp(attackerY, originY, originY + height - 1);
        layout.移动.组件.Set(attacker, layout.移动.TargetX, goalX);
        layout.移动.组件.Set(attacker, layout.移动.TargetY, goalY);
        layout.移动.组件.Set(attacker, layout.移动.Active, 1);
        int anchorX = (goalX & ~(追击锚点块边长 - 1)) + 追击锚点块边长 / 2;
        int anchorY = (goalY & ~(追击锚点块边长 - 1)) + 追击锚点块边长 / 2;
        layout.移动.组件.Set(attacker, layout.移动.ChaseActive, 1);
        layout.移动.组件.Set(attacker, layout.移动.ChaseAnchorX, anchorX);
        layout.移动.组件.Set(attacker, layout.移动.ChaseAnchorY, anchorY);
    }

    /// <summary>清除追击共享锚点标记；仅在已建列且为激活态时写 0，避免给普通移动凭空建列。</summary>
    private static void 清除追击锚点(in 战斗布局 layout, long id)
    {
        if (layout.移动.组件.Get(id, layout.移动.ChaseActive) != 0)
        {
            layout.移动.组件.Set(id, layout.移动.ChaseActive, 0);
        }
    }

    private static void 停止移动(in 战斗布局 layout, long id)
    {
        if (!layout.移动.组件.Has(id))
        {
            return;
        }
        layout.移动.组件.Set(id, layout.移动.Active, 0);
        layout.速度.组件.Set(id, layout.速度.X, 0);
        layout.速度.组件.Set(id, layout.速度.Y, 0);
        清除追击锚点(in layout, id);
    }

    /// <summary>
    /// 本次 tick 是否轮到该单位重扫敌情：相位由实体 id 混合世界 tick 得到，
    /// 纯整数、不引入额外列，跨端与重放一致。
    /// </summary>
    internal static bool 是否到达索敌时机(SimWorld world, long id)
    {
        uint phase = (uint)id;
        phase ^= phase >> 16;
        phase *= 0x7feb352dU;
        phase ^= phase >> 15;
        return (((uint)world.Tick + phase) & (索敌间隔刻数 - 1)) == 0;
    }

    /// <summary>
    /// 自动索敌的敌我判定：普通玩家按外交矩阵敌对即可锁定；Gaia 队伍按物种细分，
    /// 仅狼等主动敌对野兽（<see cref="AnimalSpecies.ActivelyHostile"/>）可被自动锁定并还击，
    /// 羊/鹿与未激怒野猪继续只吃显式指令，保持原有狩猎行为。
    /// </summary>
    private static bool 可自动索敌(in 战斗布局 layout, TeamAlliance teams, long team, long candidateTeam, long candidate)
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
    private static long 搜索目标(
        SimWorld world,
        in 战斗布局 layout,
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
        List<long> candidates = _候选缓冲 ??= new List<long>();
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
            long cellDistance = 占地距离(layout, attacker, candidate);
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
}
