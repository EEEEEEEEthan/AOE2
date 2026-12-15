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
    /// 驻军齐射的追加箭矢：按最近优先、编号 升序在射程内为每支箭挑选尚未被本轮锁定的敌方目标，
    /// 目标不够时多余的箭继续打主目标。每支箭独立结算伤害，可同时命中多个目标。
    /// </summary>
    private static void 发射追加箭矢(
        SimWorld 世界,
        in 战斗布局 布局,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        long 攻击者,
        long 主目标,
        long 主目标伤害,
        long 追加箭数)
    {
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        long 最小射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMin);
        long 最大射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMax);
        long 横坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.X);
        long 纵坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.Y);
        long 查询半径 = Fixed.Add(Fixed.FromInt(最大射程 * 2), Fixed.Half);
        List<long> 候选列表 = _候选缓冲 ??= new List<long>();
        空间哈希.QueryRadius(横坐标, 纵坐标, 查询半径, 候选列表);
        // QueryRadius 返回桶内插入序，先按 编号 升序保证跨端确定性，再按距离挑选。
        候选列表.Sort();
        List<long> 已选目标列表 = _已选目标列表 ??= new List<long>();
        已选目标列表.Clear();
        HashSet<long> 已选目标查重 = _已选目标查重 ??= new HashSet<long>();
        已选目标查重.Clear();
        for (long 箭序号 = 0; 箭序号 < 追加箭数; 箭序号++)
        {
            long 最优目标 = -1;
            long 最优格距离 = 0;
            long 最优距离平方 = 0;
            foreach (long 候选单位 in 候选列表)
            {
                if (候选单位 == 攻击者 || 候选单位 == 主目标 || 已选目标查重.Contains(候选单位))
                {
                    continue;
                }
                if (!世界.IsAlive(候选单位)
                    || !布局.生命.组件.Has(候选单位)
                    || !布局.位置.组件.Has(候选单位)
                    || !布局.阵营.组件.Has(候选单位))
                {
                    continue;
                }
                long 候选队伍 = 布局.阵营.组件.Get(候选单位, 布局.阵营.TeamId);
                if (!可自动索敌(布局, 世界.Teams, 队伍, 候选队伍, 候选单位))
                {
                    continue;
                }
                long 格距离 = 占地距离(布局, 攻击者, 候选单位);
                if (格距离 < 最小射程 || 格距离 > 有效最大射程(布局, 地形, 攻击者, 候选单位))
                {
                    continue;
                }
                long 横坐标差 = Fixed.Sub(布局.位置.组件.Get(候选单位, 布局.位置.X), 横坐标);
                long 纵坐标差 = Fixed.Sub(布局.位置.组件.Get(候选单位, 布局.位置.Y), 纵坐标);
                long 距离平方 = Fixed.Add(Fixed.Mul(横坐标差, 横坐标差), Fixed.Mul(纵坐标差, 纵坐标差));
                if (最优目标 < 0
                    || 格距离 < 最优格距离
                    || (格距离 == 最优格距离
                        && (距离平方 < 最优距离平方 || (距离平方 == 最优距离平方 && 候选单位 < 最优目标))))
                {
                    最优目标 = 候选单位;
                    最优格距离 = 格距离;
                    最优距离平方 = 距离平方;
                }
            }
            if (最优目标 < 0)
            {
                break;
            }
            已选目标列表.Add(最优目标);
            已选目标查重.Add(最优目标);
        }
        foreach (long 目标 in 已选目标列表)
        {
            long 伤害 = 结算伤害(世界, 布局, 地形, 攻击者, 目标);
            ProjectileSystem.Launch(世界, 攻击者, 目标, 伤害);
        }
        // 敌人少于箭数时，余下的箭继续打主目标，直观呈现「驻军越多箭越多」。
        for (int 索引 = 已选目标列表.Count; 索引 < 追加箭数; 索引++)
        {
            ProjectileSystem.Launch(世界, 攻击者, 主目标, 主目标伤害);
        }
    }

    /// <summary>
    /// 爆破船自爆：以自身坐标走空间哈希取半径内候选，再按现有「只伤水面非同队敌船」条件
    /// 精确过滤，按实体 编号 升序结算一次性固定伤害，随后把自身标记死亡。全整数，保证锁步确定性。
    /// </summary>
    private static void 引爆爆破船(
        SimWorld 世界,
        in 战斗布局 布局,
        SpatialHash 空间哈希,
        long 攻击者,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        long 攻击者队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        long 伤害 = 布局.战斗.组件.Get(攻击者, 布局.战斗.Damage);
        long 横坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.X);
        long 纵坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.Y);
        long 溅射半径 = UnitDefs.爆破船溅射半径格数;
        List<long> 候选列表 = _候选缓冲 ??= new List<long>();
        空间哈希.QueryRadius(横坐标, 纵坐标, Fixed.FromInt(溅射半径), 候选列表);
        // QueryRadius 返回桶内插入序，这里恢复 编号 升序以保证结算与校验和确定。
        候选列表.Sort();
        LastDetonationCandidates = 候选列表.Count;
        foreach (long 受击单位 in 候选列表)
        {
            if (受击单位 == 攻击者 || !世界.IsAlive(受击单位) || !布局.生命.组件.Has(受击单位))
            {
                continue;
            }
            if (Traversal.DomainOf(世界, 受击单位) != MovementDomain.Water
                || !布局.阵营.组件.Has(受击单位)
                || !世界.Teams.AreHostile(攻击者队伍, 布局.阵营.组件.Get(受击单位, 布局.阵营.TeamId)))
            {
                continue;
            }
            long 距离 = 两格切比雪夫距离(
                横坐标,
                纵坐标,
                布局.位置.组件.Get(受击单位, 布局.位置.X),
                布局.位置.组件.Get(受击单位, 布局.位置.Y));
            if (距离 > 溅射半径)
            {
                continue;
            }
            应用伤害(布局, 受击单位, 伤害, 死亡列表, 死亡集合, 击杀事件, 攻击者队伍);
        }
        if (死亡集合.Add(攻击者))
        {
            死亡列表.Add(攻击者);
        }
    }

    /// <summary>
    /// 破坏者自爆：以自身坐标走空间哈希取溅射半径内的候选，只结算非同队敌方建筑，
    /// 伤害走统一 <see cref="结算伤害"/>，因此能吃到对建筑的高额攻城加成。
    /// 按实体 编号 升序结算、最后标记自身死亡，保证锁步确定性。
    /// </summary>
    private static void 引爆破坏者(
        SimWorld 世界,
        in 战斗布局 布局,
        TerrainGrid 地形,
        SpatialHash 空间哈希,
        long 攻击者,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件)
    {
        long 攻击者队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        long 横坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.X);
        long 纵坐标 = 布局.位置.组件.Get(攻击者, 布局.位置.Y);
        long 溅射半径 = UnitDefs.破坏者溅射半径格数;
        List<long> 候选列表 = _候选缓冲 ??= new List<long>();
        空间哈希.QueryRadius(横坐标, 纵坐标, Fixed.FromInt(溅射半径), 候选列表);
        // QueryRadius 返回桶内插入序，这里恢复 编号 升序以保证结算与校验和确定。
        候选列表.Sort();
        LastDetonationCandidates = 候选列表.Count;
        foreach (long 受击单位 in 候选列表)
        {
            if (受击单位 == 攻击者
                || !世界.IsAlive(受击单位)
                || !布局.生命.组件.Has(受击单位)
                || !布局.建筑.组件.Has(受击单位)
                || !布局.阵营.组件.Has(受击单位)
                || !世界.Teams.AreHostile(攻击者队伍, 布局.阵营.组件.Get(受击单位, 布局.阵营.TeamId)))
            {
                continue;
            }
            long 距离 = 两格切比雪夫距离(
                横坐标,
                纵坐标,
                布局.位置.组件.Get(受击单位, 布局.位置.X),
                布局.位置.组件.Get(受击单位, 布局.位置.Y));
            if (距离 > 溅射半径)
            {
                continue;
            }
            应用伤害(
                布局, 受击单位, 结算伤害(世界, 布局, 地形, 攻击者, 受击单位),
                死亡列表, 死亡集合, 击杀事件, 攻击者队伍);
        }
        if (死亡集合.Add(攻击者))
        {
            死亡列表.Add(攻击者);
        }
    }

    /// <summary>
    /// 后勤学践踏：甲胄骑兵近战命中时对目标周围固定半径内的敌方地面单位造成固定伤害，
    /// 只结算单位、不伤建筑，按实体 编号 升序走空间哈希，保证跨端确定性。
    /// </summary>
    private static void 结算甲胄骑兵践踏(
        SimWorld 世界,
        in 战斗布局 布局,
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
        List<long> 候选单位 = _候选缓冲 ??= new List<long>();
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
            long 距离 = 两格切比雪夫距离(
                目标横坐标,
                目标纵坐标,
                布局.位置.组件.Get(受击单位, 布局.位置.X),
                布局.位置.组件.Get(受击单位, 布局.位置.Y));
            if (距离 > 践踏半径)
            {
                continue;
            }
            应用伤害(
                布局, 受击单位, UnitDefs.践踏伤害, 死亡列表, 死亡集合, 击杀事件, 攻击者队伍);
        }
    }
}
