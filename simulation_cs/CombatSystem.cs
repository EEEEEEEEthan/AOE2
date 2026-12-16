using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    [ThreadStatic]
    private static List<long>? _候选缓冲;

    /// <summary>最近一次爆破船自爆经空间哈希取到的候选数，供热点回归测试断言不再全量扫描。</summary>
    public static int LastDetonationCandidates { get; private set; }

    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct 战斗布局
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

        public 战斗布局(SimWorld 世界)
        {
            战斗 = new 战斗列(世界, 立即建列: true);
            位置 = new 位置列(世界, 立即建列: true);
            速度 = new 速度列(世界, 立即建列: true);
            移动 = new 移动列(世界, 立即建列: true);
            阵营 = new 阵营列(世界);
            生命 = new 生命列(世界, 立即建列: true);
            攻击目标 = new 攻击目标列(世界);
            攻地 = new 攻地列(世界);
            交战 = new 交战列(世界, 立即建列: true);
            驻守 = new 驻守列(世界);
            乘载 = new 乘载列(世界);
            建筑 = new 建筑列(世界);
            占地 = new 占地列(世界);
            投石机 = new 投石机列(世界);
            驻军 = new 驻军列(世界);
            猎物 = new 猎物列(世界);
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
        SimWorld 世界,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        var 布局 = new 战斗布局(世界);
        if (布局.战斗.组件.Store.Count == 0)
        {
            return;
        }
        foreach (long 编号 in 布局.战斗.组件.Store.ActiveIds())
        {
            if (!世界.IsAlive(编号))
            {
                continue;
            }
            // 驻军中的单位已移出世界占位，不再参与索敌与射击。
            if (布局.驻守.组件.Has(编号))
            {
                continue;
            }
            // 运输船上的乘员同样不参战，也不把船的结算卷入乘员。
            if (布局.乘载.组件.Has(编号))
            {
                continue;
            }
            long 显式目标 = 锁定目标(世界, 布局, 地形, 编号);
            long 剩余冷却 = 布局.战斗.组件.Get(编号, 布局.战斗.CooldownLeft);
            if (剩余冷却 > 0)
            {
                布局.战斗.组件.Set(编号, 布局.战斗.CooldownLeft, 剩余冷却 - 1);
                continue;
            }
            if (显式目标 >= 0)
            {
                if (在射程内(布局, 地形, 编号, 显式目标))
                {
                    执行攻击(世界, 布局, 地形, 空间哈希, 编号, 显式目标, 死亡列表, 死亡集合, 击杀事件);
                }
                continue;
            }
            if (布局.攻地.组件.Has(编号))
            {
                攻击地面(世界, 布局, 地形, 编号);
                continue;
            }
            自动接战(世界, 布局, 地形, 空间哈希, 编号, 死亡列表, 死亡集合, 击杀事件);
        }
    }

    /// <summary>
    /// 攻击地面：射程外先移动到落点，进入射程后按投石机架设规则开火。
    /// 落点是固定格坐标，命中由 <see cref="ProjectileSystem.LaunchGround"/> 统一做范围结算。
    /// </summary>
    private static void 攻击地面(SimWorld 世界, in 战斗布局 布局, TerrainGrid 地形, long 攻击者)
    {
        long 格子横坐标 = 布局.攻地.组件.Get(攻击者, 布局.攻地.X);
        long 格子纵坐标 = 布局.攻地.组件.Get(攻击者, 布局.攻地.Y);
        int 攻击者横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.X));
        int 攻击者纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.Y));
        long 距离 = Math.Max(Math.Abs(攻击者横坐标 - 格子横坐标), Math.Abs(攻击者纵坐标 - 格子纵坐标));
        bool 远程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.IsRanged) != 0;
        int 档差 = 远程
            ? (地形.CellLevel(攻击者横坐标, 攻击者纵坐标) - 地形.CellLevel((int)格子横坐标, (int)格子纵坐标)) / 高地每档层数
            : 0;
        long 最大射程 = 射程加成(布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMax), 档差);
        if (距离 > 最大射程)
        {
            追击格子(布局, 攻击者, 格子横坐标, 格子纵坐标);
            return;
        }
        停止移动(布局, 攻击者);
        if (布局.投石机.组件.Has(攻击者))
        {
            long 投石机状态 = 布局.投石机.组件.Get(攻击者, 布局.投石机.State);
            if (投石机状态 != TrebuchetSystem.StateUnpacked)
            {
                if (投石机状态 == TrebuchetSystem.StatePacked)
                {
                    TrebuchetSystem.BeginUnpack(世界, 攻击者);
                }
                return;
            }
        }
        long 冷却 = 布局.战斗.组件.Get(攻击者, 布局.战斗.Cooldown);
        布局.战斗.组件.Set(攻击者, 布局.战斗.CooldownLeft, Math.Max(1, 冷却));
        ProjectileSystem.LaunchGround(世界, 攻击者, 格子横坐标, 格子纵坐标);
        布局.攻地.组件.Detach(攻击者);
    }

    private static bool 在射程内(in 战斗布局 布局, TerrainGrid 地形, long 攻击者, long 目标)
    {
        long 最小射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMin);
        long 最大射程 = 有效最大射程(布局, 地形, 攻击者, 目标);
        long 距离 = 占地距离(布局, 攻击者, 目标);
        return 距离 >= 最小射程 && 距离 <= 最大射程;
    }

    /// <summary>
    /// 攻击者格到目标 footprint 边缘的切比雪夫距离：贴边站立即为 1，落在占地内为 0。
    /// 占地口径统一由 <see cref="占地几何"/> 提供，近战与弹道共用。
    /// </summary>
    private static long 占地距离(in 战斗布局 布局, long 攻击者, long 目标)
    {
        占地矩形 矩形 = 占地几何.矩形(布局.位置, 布局.占地, 目标);
        int 攻击者横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.X));
        int 攻击者纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻击者, 布局.位置.Y));
        return 占地几何.边缘距离(矩形, 攻击者横坐标, 攻击者纵坐标);
    }

    private static long 两格切比雪夫距离(long 第一横坐标, long 第一纵坐标, long 第二横坐标, long 第二纵坐标) =>
        Math.Max(
            Math.Abs((int)Fixed.ToInt(第二横坐标) - (int)Fixed.ToInt(第一横坐标)),
            Math.Abs((int)Fixed.ToInt(第二纵坐标) - (int)Fixed.ToInt(第一纵坐标)));

    private static void 执行攻击(
        SimWorld 世界,
        in 战斗布局 布局,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        long 攻击者,
        long 目标,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        // 投石机在射程内先架设，架设完成后才开火；收起/收起中一律不攻击。
        if (布局.投石机.组件.Has(攻击者))
        {
            long 投石机状态 = 布局.投石机.组件.Get(攻击者, 布局.投石机.State);
            if (投石机状态 != TrebuchetSystem.StateUnpacked)
            {
                if (投石机状态 == TrebuchetSystem.StatePacked)
                {
                    TrebuchetSystem.BeginUnpack(世界, 攻击者);
                }
                return;
            }
        }
        // 爆破船不做常规对射：进入近战射程后立即自爆，对周围敌船造成一次性范围伤害。
        if (UnitDefs.IsDemolitionShip(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType)))
        {
            引爆爆破船(世界, 布局, 空间哈希, 攻击者, 死亡列表, 死亡集合, 击杀事件);
            return;
        }
        // 破坏者同样不做常规对射：贴到目标后自爆，只对周围敌方建筑结算一次性攻城伤害。
        if (UnitDefs.IsPetard(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType)))
        {
            引爆破坏者(世界, 布局, 地形, 空间哈希, 攻击者, 死亡列表, 死亡集合, 击杀事件);
            return;
        }
        // 攻城塔无主动攻击：只负责运载步兵翻越城墙，不参与常规伤害结算。
        if (UnitDefs.IsSiegeTower(布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType)))
        {
            return;
        }
        long 伤害 = 结算伤害(世界, 布局, 地形, 攻击者, 目标);
        long 冷却 = 布局.战斗.组件.Get(攻击者, 布局.战斗.Cooldown);
        布局.战斗.组件.Set(攻击者, 布局.战斗.CooldownLeft, Math.Max(1, 冷却));
        if (布局.战斗.组件.Get(攻击者, 布局.战斗.IsRanged) == 0)
        {
            long 击杀方队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
            应用伤害(布局, 目标, 伤害, 死亡列表, 死亡集合, 击杀事件, 击杀方队伍);
            结算甲胄骑兵践踏(世界, 布局, 空间哈希, 攻击者, 目标, 死亡列表, 死亡集合, 击杀事件);
        }
        else
        {
            ProjectileSystem.Launch(世界, 攻击者, 目标, 伤害);
            // 可驻军建筑每次齐射按驻军人数逐支追加箭矢：多箭可分别索敌、各自结算护甲与附加伤害。
            // 火炮塔按原作只提供驻军庇护，不追加箭矢。
            long 追加箭数 = 0;
            if (布局.建筑.组件.Has(攻击者) && 布局.驻军.组件.Has(攻击者)
                && BuildingTypes.驻军追加箭矢(
                    布局.建筑.组件.Get(攻击者, 布局.建筑.BuildingType)))
            {
                追加箭数 = 布局.驻军.组件.Get(攻击者, 布局.驻军.Count);
            }
            if (追加箭数 > 0)
            {
                发射追加箭矢(世界, 布局, 地形, 空间哈希, 攻击者, 目标, 伤害, 追加箭数);
            }
        }
    }
}
