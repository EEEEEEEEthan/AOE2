using System;

namespace AoeSim;

/// <summary>
/// 近战与弹道共用的伤害基座：按攻击类型取目标护甲（建筑走建筑物表），
/// 再叠加攻击者兵种对目标护甲类的克制附加。两套系统都只在此处结算「护甲 + 克制」，
/// 各自独有口径（对建筑/长枪兵科技、船只加成、高地修正）留在系统外层，
/// 保证新增护甲规则或克制系数时只有一份实现。
/// </summary>
internal static class 伤害结算
{
    /// <summary>目标护甲：建筑从建筑物表按攻击类型取，单位按攻击类型映射近战/穿刺/攻城列。</summary>
    public static long 护甲值(in 战斗列 战斗, in 建筑列 建筑, long 目标, long 攻击类型)
    {
        if (建筑.组件.Has(目标))
        {
            long 建筑类型 = 建筑.组件.Get(目标, 建筑.BuildingType);
            return BuildingTypes.Armor(建筑类型, 攻击类型);
        }
        ColumnSlot 列 = 攻击类型 switch
        {
            UnitAttackClass.Pierce => 战斗.ArmorPierce,
            UnitAttackClass.Siege => 战斗.ArmorSiege,
            _ => 战斗.ArmorMelee,
        };
        return 战斗.组件.Get(目标, 列);
    }

    /// <summary>目标护甲类：建筑归 Building，用于克制附加表；单位取自身护甲类。</summary>
    public static long 目标护甲类(in 战斗列 战斗, in 建筑列 建筑, long 目标) =>
        建筑.组件.Has(目标)
            ? UnitArmorClass.Building
            : 战斗.组件.Get(目标, 战斗.ArmorClass);

    /// <summary>
    /// 基础伤害：先扣护甲（最少 1），再叠加攻击者兵种对目标护甲类的克制附加。
    /// 调用方在返回值之上再叠加自身独有修正并再次保底 1。
    /// </summary>
    public static long 基础伤害(
        in 战斗列 战斗,
        in 建筑列 建筑,
        long 目标,
        long 攻击类型,
        long 原始伤害,
        long 攻击者兵种,
        long 攻击者建筑类型 = BuildingTypes.None)
    {
        long 伤害 = Math.Max(原始伤害 - 护甲值(战斗, 建筑, 目标, 攻击类型), 1);
        long 目标护甲 = 目标护甲类(战斗, 建筑, 目标);
        伤害 += UnitDefs.BonusDamage(攻击者兵种, 目标护甲);
        // 火炮塔对船只额外加伤，直击与溅射共用本口径。
        if (攻击者建筑类型 == BuildingTypes.BombardTower
            && 目标护甲 == UnitArmorClass.Ship)
        {
            伤害 += BuildingTypes.BombardTowerBonusVsShip;
        }
        return Math.Max(伤害, 1);
    }
}

/// <summary>目标占地的行列范围，原点为左上角格、含端点；单位为 1×1，建筑按 footprint 列。</summary>
internal readonly struct 占地矩形
{
    public readonly int 原点X;
    public readonly int 原点Y;
    public readonly int 宽;
    public readonly int 高;

    public 占地矩形(int 原点X, int 原点Y, int 宽, int 高)
    {
        this.原点X = 原点X;
        this.原点Y = 原点Y;
        this.宽 = 宽;
        this.高 = 高;
    }

    public int 末X => 原点X + 宽 - 1;
    public int 末Y => 原点Y + 高 - 1;
}

/// <summary>
/// 近战与弹道共用的占地几何：从位置列与占地列读出 footprint 矩形，
/// 并计算某格到矩形边缘的切比雪夫距离。仅此一处口径，避免两系统各写一份。
/// </summary>
internal static class 占地几何
{
    /// <summary>读取目标 footprint 矩形；无占地列时按 1×1，宽高至少为 1。</summary>
    public static 占地矩形 矩形(in 位置列 位置, in 占地列 占地, long 目标)
    {
        int 原点X = (int)Fixed.ToInt(位置.组件.Get(目标, 位置.X));
        int 原点Y = (int)Fixed.ToInt(位置.组件.Get(目标, 位置.Y));
        int 宽 = 1;
        int 高 = 1;
        if (占地.组件.Has(目标))
        {
            宽 = Math.Max(1, (int)占地.组件.Get(目标, 占地.FootprintWidth));
            高 = Math.Max(1, (int)占地.组件.Get(目标, 占地.FootprintHeight));
        }
        return new 占地矩形(原点X, 原点Y, 宽, 高);
    }

    /// <summary>某格到矩形边缘的切比雪夫距离：落在占地内为 0，贴边为 1。</summary>
    public static long 边缘距离(in 占地矩形 矩形, int 格X, int 格Y)
    {
        int 差X = Math.Max(0, Math.Max(矩形.原点X - 格X, 格X - 矩形.末X));
        int 差Y = Math.Max(0, Math.Max(矩形.原点Y - 格Y, 格Y - 矩形.末Y));
        return Math.Max(差X, 差Y);
    }
}
