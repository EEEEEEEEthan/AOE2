using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    /// <summary>
    /// 空闲单位重扫敌情的间隔 tick 数：按实体 编号 与 tick 做确定性错峰，把「附近无敌人」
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
    /// 返回有效的锁定目标 编号，无锁定时返回 -1。显式指令优先级高于姿态自动索敌。
    /// </summary>
    private static long 锁定目标(SimWorld 世界, in 战斗布局 布局, TerrainGrid 地形, long 攻击者)
    {
        if (!布局.攻击目标.组件.Has(攻击者))
        {
            return -1;
        }
        if (布局.战斗.组件.Has(攻击者)
            && UnitDefs.IsSiegeTower(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType)))
        {
            布局.攻击目标.组件.Detach(攻击者);
            停止移动(布局, 攻击者);
            return -1;
        }
        long 目标 = 布局.攻击目标.组件.Get(攻击者, 布局.攻击目标.TargetEntity);
        if (!是有效目标(世界, 布局, 攻击者, 目标))
        {
            布局.攻击目标.组件.Detach(攻击者);
            停止移动(布局, 攻击者);
            return -1;
        }
        if (在射程内(布局, 地形, 攻击者, 目标))
        {
            停止移动(布局, 攻击者);
        }
        else
        {
            追击(布局, 攻击者, 目标);
        }
        return 目标;
    }

    private static void 追击格子(in 战斗布局 布局, long 攻击者, long 格子横坐标, long 格子纵坐标)
    {
        if (!布局.移动.组件.Has(攻击者))
        {
            return;
        }
        布局.移动.组件.Set(攻击者, 布局.移动.TargetX, 格子横坐标);
        布局.移动.组件.Set(攻击者, 布局.移动.TargetY, 格子纵坐标);
        布局.移动.组件.Set(攻击者, 布局.移动.Active, 1);
    }

    /// <summary>
    /// 按姿态决定是否自主索敌与追击：禁止还击不索敌；驻守只打射程内；防御短距离追击；
    /// 进攻在较大仇恨半径内追击。玩家移动中的单位不主动接战。
    /// </summary>
    private static void 自动接战(
        SimWorld 世界,
        in 战斗布局 布局,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        long 攻击者,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        if (布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMax) <= 0)
        {
            return;
        }
        if (UnitDefs.IsSiegeTower(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType)))
        {
            return;
        }
        long 姿态 = 布局.战斗.组件.Get(攻击者, 布局.战斗.Stance);
        if (!CombatStance.AutoAcquires(姿态))
        {
            清除接战(布局, 攻击者);
            return;
        }
        long 目标 = 已接战目标(布局, 攻击者);
        if (目标 >= 0 && (!是有效目标(世界, 布局, 攻击者, 目标) || !仍在束缚半径内(布局, 攻击者, 姿态)))
        {
            清除接战(布局, 攻击者);
            目标 = -1;
        }
        if (目标 < 0)
        {
            if (正在移动(布局, 攻击者))
            {
                return;
            }
            // 无目标且静止的单位按 编号 错峰重扫：绝大多数 tick 附近仍无敌方，
            // 只有相位命中的 tick 才真正做半径查询，避免每 tick 重复空间遍历。
            if (!是否到达索敌时机(世界, 攻击者))
            {
                return;
            }
            目标 = 搜索目标(世界, 布局, 地形, 空间哈希, 攻击者, 姿态);
            if (目标 < 0)
            {
                return;
            }
            开始接战(布局, 攻击者, 目标);
        }
        if (在射程内(布局, 地形, 攻击者, 目标))
        {
            停止移动(布局, 攻击者);
            执行攻击(世界, 布局, 地形, 空间哈希, 攻击者, 目标, 死亡列表, 死亡集合, 击杀事件);
            return;
        }
        if (CombatStance.LeashTiles(姿态) == 0)
        {
            清除接战(布局, 攻击者);
            return;
        }
        追击(布局, 攻击者, 目标);
    }

    private static long 已接战目标(in 战斗布局 布局, long 攻击者)
    {
        if (!布局.交战.组件.Has(攻击者))
        {
            return -1;
        }
        return 布局.交战.组件.Get(攻击者, 布局.交战.AutoTarget);
    }

    private static void 开始接战(in 战斗布局 布局, long 攻击者, long 目标)
    {
        布局.交战.组件.Attach(攻击者);
        布局.交战.组件.Set(攻击者, 布局.交战.AutoTarget, 目标);
        布局.交战.组件.Set(攻击者, 布局.交战.OriginX, 布局.位置.组件.Get(攻击者, 布局.位置.X));
        布局.交战.组件.Set(攻击者, 布局.交战.OriginY, 布局.位置.组件.Get(攻击者, 布局.位置.Y));
    }

    private static void 清除接战(in 战斗布局 布局, long 攻击者)
    {
        if (!布局.交战.组件.Has(攻击者))
        {
            return;
        }
        布局.交战.组件.Detach(攻击者);
        停止移动(布局, 攻击者);
    }

    /// <summary>以接战起点衡量是否仍在 leash 内；超出即放弃追击。</summary>
    private static bool 仍在束缚半径内(in 战斗布局 布局, long 攻击者, long 姿态)
    {
        long 束缚格数 = CombatStance.LeashTiles(姿态);
        if (束缚格数 == 0)
        {
            return true;
        }
        long 距离 = 两格切比雪夫距离(
            布局.位置.组件.Get(攻击者, 布局.位置.X),
            布局.位置.组件.Get(攻击者, 布局.位置.Y),
            布局.交战.组件.Get(攻击者, 布局.交战.OriginX),
            布局.交战.组件.Get(攻击者, 布局.交战.OriginY));
        return 距离 <= 束缚格数;
    }

    private static bool 正在移动(in 战斗布局 布局, long 编号)
    {
        if (!布局.移动.组件.Has(编号))
        {
            return false;
        }
        return 布局.移动.组件.Get(编号, 布局.移动.Active) != 0;
    }

    private static bool 是有效目标(SimWorld 世界, in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (目标 == 攻击者 || !世界.IsAlive(目标))
        {
            return false;
        }
        if (!布局.生命.组件.Has(目标) || !布局.位置.组件.Has(目标))
        {
            return false;
        }
        // 友好玩家（自己或结盟）不可攻击；中立/敌对玩家与 Gaia 目标可攻击，保持原有狩猎行为。
        return !世界.Teams.IsFriendly(
            布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId),
            布局.阵营.组件.Get(目标, 布局.阵营.TeamId));
    }

    private static void 追击(in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (!布局.移动.组件.Has(攻击者))
        {
            return;
        }
        占地矩形 目标矩形 = 占地几何.矩形(布局.位置, 布局.占地, 目标);
        int 原点横坐标 = 目标矩形.原点X;
        int 原点纵坐标 = 目标矩形.原点Y;
        int 宽度 = 目标矩形.宽;
        int 高度 = 目标矩形.高;
        int 攻击者横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.X));
        int 攻击者纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.Y));
        if (宽度 > 1 || 高度 > 1)
        {
            // 建筑等大占地目标：统一取建筑中心作为目标格，让所有攻击者共享同一张流场，
            // 而不是各自按所在侧 clamp 到不同的边缘格、各建一张整图流场。
            // 中心不可站立，MovementSystem 会改写成同一个最近的可站立邻格。
            布局.移动.组件.Set(攻击者, 布局.移动.TargetX, 原点横坐标 + 宽度 / 2);
            布局.移动.组件.Set(攻击者, 布局.移动.TargetY, 原点纵坐标 + 高度 / 2);
            布局.移动.组件.Set(攻击者, 布局.移动.Active, 1);
            清除追击锚点(in 布局, 攻击者);
            return;
        }
        // 移动单位目标：追击格仍是目标当前格（到达/射程判定不受影响），但流场改用按块量化的
        // 共享锚点，目标在同一块内漂移时命中同一张缓存流场，不再每 tick 重建。
        int 目标格横坐标 = Math.Clamp(攻击者横坐标, 原点横坐标, 原点横坐标 + 宽度 - 1);
        int 目标格纵坐标 = Math.Clamp(攻击者纵坐标, 原点纵坐标, 原点纵坐标 + 高度 - 1);
        布局.移动.组件.Set(攻击者, 布局.移动.TargetX, 目标格横坐标);
        布局.移动.组件.Set(攻击者, 布局.移动.TargetY, 目标格纵坐标);
        布局.移动.组件.Set(攻击者, 布局.移动.Active, 1);
        int 锚点横坐标 = (目标格横坐标 & ~(追击锚点块边长 - 1)) + 追击锚点块边长 / 2;
        int 锚点纵坐标 = (目标格纵坐标 & ~(追击锚点块边长 - 1)) + 追击锚点块边长 / 2;
        布局.移动.组件.Set(攻击者, 布局.移动.ChaseActive, 1);
        布局.移动.组件.Set(攻击者, 布局.移动.ChaseAnchorX, 锚点横坐标);
        布局.移动.组件.Set(攻击者, 布局.移动.ChaseAnchorY, 锚点纵坐标);
    }

    /// <summary>清除追击共享锚点标记；仅在已建列且为激活态时写 0，避免给普通移动凭空建列。</summary>
    private static void 清除追击锚点(in 战斗布局 布局, long 编号)
    {
        if (布局.移动.组件.Get(编号, 布局.移动.ChaseActive) != 0)
        {
            布局.移动.组件.Set(编号, 布局.移动.ChaseActive, 0);
        }
    }

    private static void 停止移动(in 战斗布局 布局, long 编号)
    {
        if (!布局.移动.组件.Has(编号))
        {
            return;
        }
        布局.移动.组件.Set(编号, 布局.移动.Active, 0);
        布局.速度.组件.Set(编号, 布局.速度.X, 0);
        布局.速度.组件.Set(编号, 布局.速度.Y, 0);
        清除追击锚点(in 布局, 编号);
    }

    /// <summary>
    /// 本次 tick 是否轮到该单位重扫敌情：相位由实体 编号 混合世界 tick 得到，
    /// 纯整数、不引入额外列，跨端与重放一致。
    /// </summary>
    internal static bool 是否到达索敌时机(SimWorld 世界, long 编号)
    {
        uint 相位 = (uint)编号;
        相位 ^= 相位 >> 16;
        相位 *= 0x7feb352dU;
        相位 ^= 相位 >> 15;
        return (((uint)世界.Tick + 相位) & (索敌间隔刻数 - 1)) == 0;
    }

    /// <summary>
    /// 自动索敌的敌我判定：普通玩家按外交矩阵敌对即可锁定；Gaia 队伍按物种细分，
    /// 仅狼等主动敌对野兽（<see cref="AnimalSpecies.ActivelyHostile"/>）可被自动锁定并还击，
    /// 羊/鹿与未激怒野猪继续只吃显式指令，保持原有狩猎行为。
    /// </summary>
    private static bool 可自动索敌(in 战斗布局 布局, TeamAlliance 外交关系, long 队伍, long 候选队伍, long 候选单位)
    {
        if (外交关系.AreHostile(队伍, 候选队伍))
        {
            return true;
        }
        if (候选队伍 != GameSim.GaiaTeam || !布局.猎物.组件.Has(候选单位))
        {
            return false;
        }
        return AnimalSpecies.ActivelyHostile(布局.猎物.组件.Get(候选单位, 布局.猎物.Species));
    }

    /// <summary>按姿态索敌：驻守只看射程内，防御/进攻在射程外再放宽若干格。</summary>
    private static long 搜索目标(
        SimWorld 世界,
        in 战斗布局 布局,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        long 攻击者,
        long 姿态)
    {
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        long 最小射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMin);
        long 最大射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMax);
        long 索敌格数 = CombatStance.AcquireTiles(姿态);
        bool 远程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.IsRanged) != 0;
        long 查询最大距离 = 最大射程 + (远程 ? 高地向射程加成上限 : 0) + 索敌格数;
        long 横坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.X);
        long 纵坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.Y);
        long 查询半径 = Fixed.Add(Fixed.FromInt(查询最大距离 * 2), Fixed.Half);
        TeamAlliance 外交关系 = 世界.Teams;
        bool 破坏者 = UnitDefs.IsPetard(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType));
        List<long> 候选列表 = _候选缓冲 ??= new List<long>();
        空间哈希.QueryRadius(横坐标, 纵坐标, 查询半径, 候选列表);
        long 最优目标 = -1;
        long 最优格距离 = 0;
        long 最优距离平方 = 0;
        foreach (long 候选单位 in 候选列表)
        {
            if (候选单位 == 攻击者)
            {
                continue;
            }
            if (!世界.IsAlive(候选单位))
            {
                continue;
            }
            if (!布局.生命.组件.Has(候选单位))
            {
                continue;
            }
            long 候选队伍 = 布局.阵营.组件.Get(候选单位, 布局.阵营.TeamId);
            // 只对敌对关系自动索敌：盟友与中立都不主动攻击；敌对 Gaia（狼）可被还击，普通猎物仍不吃自动索敌。
            if (!可自动索敌(布局, 外交关系, 队伍, 候选队伍, 候选单位))
            {
                continue;
            }
            // 破坏者只针对建筑自动索敌，避免把一次性自爆浪费在普通单位上。
            if (破坏者 && !布局.建筑.组件.Has(候选单位))
            {
                continue;
            }
            long 候选横坐标 = 布局.位置.组件.Get(候选单位, 布局.位置.X);
            long 候选纵坐标 = 布局.位置.组件.Get(候选单位, 布局.位置.Y);
            long 格距离 = 占地距离(布局, 攻击者, 候选单位);
            long 候选索敌最大距离 = 有效最大射程(布局, 地形, 攻击者, 候选单位) + 索敌格数;
            if (格距离 < 最小射程 || 格距离 > 候选索敌最大距离)
            {
                continue;
            }
            long 横坐标差 = Fixed.Sub(候选横坐标, 横坐标);
            long 纵坐标差 = Fixed.Sub(候选纵坐标, 纵坐标);
            long 距离平方 = Fixed.Add(Fixed.Mul(横坐标差, 横坐标差), Fixed.Mul(纵坐标差, 纵坐标差));
            if (最优目标 < 0
                || 格距离 < 最优格距离
                || (格距离 == 最优格距离 && (距离平方 < 最优距离平方 || (距离平方 == 最优距离平方 && 候选单位 < 最优目标))))
            {
                最优目标 = 候选单位;
                最优格距离 = 格距离;
                最优距离平方 = 距离平方;
            }
        }
        return 最优目标;
    }
}
