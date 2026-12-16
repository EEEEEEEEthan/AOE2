using System;
using System.Collections.Generic;

namespace AoeSim;

public static partial class CombatSystem
{
    /// <summary>
    /// 原作式伤害：按攻击类型扣目标对应护甲，最少 1，再叠加兵种克制附加伤害。
    /// 全程整数，保证跨端确定性。
    /// </summary>
    private static long 结算伤害(
        SimWorld 世界, in 战斗布局 布局, TerrainGrid 地形, long 攻击者, long 目标)
    {
        long 攻击类型 = 布局.战斗.组件.Get(攻击者, 布局.战斗.AttackClass);
        long 基础伤害 = 布局.战斗.组件.Get(攻击者, 布局.战斗.Damage);
        long 攻击者兵种 = 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType);
        long 攻击者建筑类型 = 布局.建筑.组件.Has(攻击者)
            ? 布局.建筑.组件.Get(攻击者, 布局.建筑.BuildingType)
            : BuildingTypes.None;
        long 伤害 = 伤害结算.基础伤害(
            布局.战斗, 布局.建筑, 目标, 攻击类型, 基础伤害, 攻击者兵种, 攻击者建筑类型);
        伤害 += 对船只伤害加成(世界, 布局, 攻击者, 目标);
        伤害 += 对建筑科技加成(世界, 布局, 攻击者, 目标);
        伤害 += 对长枪兵科技加成(世界, 布局, 攻击者, 目标);
        伤害 += 对步兵科技加成(世界, 布局, 攻击者, 目标);
        伤害 += 高地伤害修正(布局, 地形, 攻击者, 目标);
        return Math.Max(伤害, 1);
    }

    /// <summary>
    /// 对步兵附加伤害科技：目前由后勤学提供，目标为步兵护甲类时按攻击者的作用对象累计
    /// 属性对步兵额外伤害，甲胄骑兵专属对象保证不扩散到其它骑兵。
    /// </summary>
    private static long 对步兵科技加成(
        SimWorld 世界, in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (!布局.战斗.组件.Has(目标)
            || 布局.战斗.组件.Get(目标, 布局.战斗.ArmorClass) != UnitArmorClass.Infantry)
        {
            return 0;
        }
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        if (队伍 < 0)
        {
            return 0;
        }
        long 攻击者兵种 = 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType);
        return TechCatalog.TeamTechStatForUnit(
            世界, 队伍, TechCatalog.属性对步兵额外伤害, 0,
            攻击者兵种, 布局.战斗.组件.Get(攻击者, 布局.战斗.ArmorClass));
    }

    /// <summary>
    /// 对建筑附加伤害科技：目标为建筑时，按攻击者归类（步兵/村民）叠加纵火与工兵。
    /// 村民走独立目标，避免与步兵科技互相误伤；无对应科技时返回 0。
    /// </summary>
    private static long 对建筑科技加成(
        SimWorld 世界, in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (!布局.建筑.组件.Has(目标))
        {
            return 0;
        }
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        if (队伍 < 0)
        {
            return 0;
        }
        long 攻击者兵种 = 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType);
        if (攻击者兵种 == UnitDefs.Villager)
        {
            return TechCatalog.TeamTechStat(
                世界, 队伍, TechCatalog.StatBonusVsBuilding, 0, TechCatalog.TargetVillager);
        }
        return TechCatalog.TeamTechStatForUnit(
            世界, 队伍, TechCatalog.StatBonusVsBuilding, 0,
            攻击者兵种, 布局.战斗.组件.Get(攻击者, 布局.战斗.ArmorClass));
    }

    /// <summary>
    /// 对长枪兵家族的攻击附加伤害科技：目前由帕提亚战术提供，目标为长枪兵家族时
    /// 按攻击者的作用对象累计 StatBonusVsSpear。长枪兵与剑士同属 Infantry 护甲类，
    /// 故按目标兵种家族判定，而非护甲类，避免误伤其它步兵。
    /// </summary>
    private static long 对长枪兵科技加成(
        SimWorld 世界, in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (!布局.战斗.组件.Has(目标))
        {
            return 0;
        }
        long 目标兵种 = 布局.战斗.组件.Get(目标, 布局.战斗.UnitType);
        if (UnitFamilies.FamilyOf(目标兵种) != UnitFamilies.Spear)
        {
            return 0;
        }
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        if (队伍 < 0)
        {
            return 0;
        }
        long 攻击者兵种 = 布局.战斗.组件.Get(攻击者, 布局.战斗.UnitType);
        return TechCatalog.TeamTechStatForUnit(
            世界, 队伍, TechCatalog.StatBonusVsSpear, 0,
            攻击者兵种, 布局.战斗.组件.Get(攻击者, 布局.战斗.ArmorClass));
    }

    /// <summary>
    /// 攻击方站位相对目标站位的高度档差：取双方占地中彼此最近的代表格，用格高度层相减后
    /// 按 <see cref="高地每档层数"/> 折算，纯整数、结果确定。正数代表居高，负数代表居低。
    /// </summary>
    private static int 高度档差(in 战斗布局 布局, TerrainGrid 地形, long 攻击者, long 目标)
    {
        占地矩形 攻方矩形 = 占地几何.矩形(布局.位置, 布局.占地, 攻击者);
        占地矩形 目标矩形 = 占地几何.矩形(布局.位置, 布局.占地, 目标);
        int 攻方代表X = Math.Clamp(目标矩形.原点X, 攻方矩形.原点X, 攻方矩形.末X);
        int 攻方代表Y = Math.Clamp(目标矩形.原点Y, 攻方矩形.原点Y, 攻方矩形.末Y);
        int 目标代表X = Math.Clamp(攻方矩形.原点X, 目标矩形.原点X, 目标矩形.末X);
        int 目标代表Y = Math.Clamp(攻方矩形.原点Y, 目标矩形.原点Y, 目标矩形.末Y);
        int 高差 = 地形.CellLevel(攻方代表X, 攻方代表Y) - 地形.CellLevel(目标代表X, 目标代表Y);
        return 高差 / 高地每档层数;
    }

    /// <summary>伤害修正：按高度档差线性增减并对称封顶，低于目标时削减但仍由外层保底 1。</summary>
    private static int 高地伤害修正(in 战斗布局 布局, TerrainGrid 地形, long 攻击者, long 目标) =>
        Math.Clamp(高度档差(布局, 地形, 攻击者, 目标), -高地最大伤害修正, 高地最大伤害修正)
        * 高地每档伤害修正;

    /// <summary>远程单位居高时按档差抬升最大射程，近战不享受射程加成。</summary>
    private static long 有效最大射程(in 战斗布局 布局, TerrainGrid 地形, long 攻击者, long 目标)
    {
        long 最大射程 = 布局.战斗.组件.Get(攻击者, 布局.战斗.RangeMax);
        if (布局.战斗.组件.Get(攻击者, 布局.战斗.IsRanged) == 0)
        {
            return 最大射程;
        }
        return 射程加成(最大射程, 高度档差(布局, 地形, 攻击者, 目标));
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
    private static long 对船只伤害加成(
        SimWorld 世界, in 战斗布局 布局, long 攻击者, long 目标)
    {
        if (!布局.建筑.组件.Has(攻击者)
            || Traversal.DomainOf(世界, 目标) != MovementDomain.Water)
        {
            return 0;
        }
        long 队伍 = 布局.阵营.组件.Get(攻击者, 布局.阵营.TeamId);
        return 队伍 >= 0
            ? TechCatalog.TeamTechStat(
                世界, 队伍, TechCatalog.StatDamageVsShip, 0, TechCatalog.TargetBuilding)
            : 0;
    }

    private static void 应用伤害(
        in 战斗布局 布局,
        long 目标,
        long 伤害,
        List<long> 死亡列表,
        HashSet<long> 死亡集合,
        List<KillEvent> 击杀事件,
        long 击杀方队伍)
    {
        long 生命值 = 布局.生命.组件.Get(目标, 布局.生命.Hp) - 伤害;
        布局.生命.组件.Set(目标, 布局.生命.Hp, 生命值);
        if (生命值 <= 0 && 死亡集合.Add(目标))
        {
            死亡列表.Add(目标);
            if (击杀方队伍 >= 0 && 布局.阵营.组件.Has(目标))
            {
                击杀事件.Add(new KillEvent(目标, 击杀方队伍, 布局.阵营.组件.Get(目标, 布局.阵营.TeamId)));
            }
        }
    }
}
