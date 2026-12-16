namespace AoeSim;

/// <summary>文明单条加成：某属性作用于某一类目标，数值为整数，禁止 float。</summary>
public readonly struct CivilizationBonus
{
    public readonly long Stat;
    public readonly long Target;
    public readonly long Amount;

    public CivilizationBonus(long stat, long target, long amount)
    {
        Stat = stat;
        Target = target;
        Amount = amount;
    }
}

/// <summary>单个文明的定义：独特单位、按目标分类的属性加成、造价折扣与被禁科技位图。</summary>
public sealed class CivilizationDef
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public long UniqueUnit { get; init; } = -1;
    /// <summary>按「属性 + 目标分类」的加成表，复刻原作的兵种/建筑定向加成，不再作用于全民。</summary>
    public CivilizationBonus[] Bonuses { get; init; } = System.Array.Empty<CivilizationBonus>();
    /// <summary>额外指定具体兵种的造价折扣列表（如拜占庭的散兵/长枪/骆驼）。</summary>
    public long[] CheapUnitTypes { get; init; } = System.Array.Empty<long>();
    /// <summary>上述具体兵种的造价百分比（100 表示原价）；仅当兵种命中 <see cref="CheapUnitTypes"/> 时生效。</summary>
    public long CheapUnitPercent { get; init; } = 100;
    /// <summary>团队加成的描述；是否已在模拟层实现见 <see cref="TeamBonusImplemented"/>。</summary>
    public string TeamBonus { get; init; } = "";
    /// <summary>团队加成是否已在模拟层真正生效；六个可选文明均为 true，通用保持 false。</summary>
    public bool TeamBonusImplemented { get; init; }
    /// <summary>文明历史简介正文；空字符串表示暂无资料，展示层须显式标注。</summary>
    public string History { get; init; } = "";
    /// <summary>被本文明禁用的科技位图；位为 1 表示不可研究。</summary>
    public 研究位图 DisabledTechMask { get; init; }
}

/// <summary>
/// 文明定义表：通用（0）仅作内部基准与非法编号回落，玩家界面不展示；
/// 可选文明为不列颠、法兰克、哥特、蒙古、条顿、拜占庭六个经典文明，
/// 每个都有独特单位、按目标分类的加成与被禁科技位图；后续铺开全文明内容另开 issue。
/// 全部是整数常量，禁止 float，保证锁步校验和稳定。
/// 加成按原作近似：属性加成对指定兵种/建筑生效，造价折扣由 <see cref="UnitCostPercent"/> 结算；
/// 团队加成由 <see cref="团队加成"/> 在模拟层结算，并以 <see cref="CivilizationDef.TeamBonusImplemented"/> 标注。
/// </summary>
public static class CivilizationCatalog
{
    public const long Generic = 0;
    public const long Longbow = 1;
    public const long Franks = 2;
    public const long Goths = 3;
    public const long Mongols = 4;
    public const long Teutons = 5;
    public const long Byzantines = 6;
    public const long Count = 7;

    /// <summary>
    /// 玩家可见、可选的文明池：仅六个原作文明。通用（0）只作内部基准与非法编号回落，
    /// 不出现在任何玩家界面，也不参与随机文明抽取。
    /// </summary>
    public const long 可选文明数量 = 6;
    private static readonly long[] 可选文明编号 =
    {
        Longbow, Franks, Goths, Mongols, Teutons, Byzantines,
    };
    public static System.Collections.Generic.IReadOnlyList<long> 可选文明编号列表 => 可选文明编号;

    /// <summary>该文明是否属于玩家可选池；通用文明返回 false。</summary>
    public static bool 是否可选文明(long civ) => civ > Generic && civ < Count;

    /// <summary>造价百分比加成：正值为涨价、负值为折扣；100 表示原价。仅对目标兵种生效。</summary>
    public const long StatCostPercent = 100;

    /// <summary>内嵌文明表，按文明 id 索引；数据在 数据/文明表.json。</summary>
    private static readonly CivilizationDef[] Table = 载入文明();

    private static CivilizationDef[] 载入文明()
    {
        文明记录[] 记录 = 目录数据.读取文明表();
        if (记录.Length != Count)
        {
            throw new System.InvalidOperationException(
                $"文明条数 {记录.Length} 与 Count {Count} 不一致");
        }
        var 表 = new CivilizationDef[Count];
        for (int 下标 = 0; 下标 < 记录.Length; 下标++)
        {
            文明记录 条目 = 记录[下标];
            if (条目.编号 != 下标)
            {
                throw new System.InvalidOperationException($"文明编号错位：{条目.编号} != {下标}");
            }
            if (条目.名称.Length == 0 || 条目.独特兵种 < -1 || 条目.折扣百分比 <= 0)
            {
                throw new System.InvalidOperationException($"文明 {下标} 基础字段不合法");
            }
            var 加成 = new CivilizationBonus[条目.加成.Length];
            for (int 序 = 0; 序 < 加成.Length; 序++)
            {
                文明加成记录 位 = 条目.加成[序];
                if (位.属性 < 0 || 位.对象 < TechCatalog.TargetAll
                    || 位.对象 >= TechCatalog.效果目标总数)
                {
                    throw new System.InvalidOperationException($"文明 {下标} 加成越界");
                }
                加成[序] = new CivilizationBonus(位.属性, 位.对象, 位.数值);
            }
            研究位图 禁用 = 研究位图.空;
            foreach (long 科技 in 条目.禁用科技)
            {
                if (科技 < 0 || 科技 >= TechCatalog.TechCount)
                {
                    throw new System.InvalidOperationException($"文明 {下标} 禁用科技越界：{科技}");
                }
                禁用 = 禁用.置位(科技);
            }
            表[下标] = new CivilizationDef
            {
                Id = 条目.编号,
                Name = 条目.名称,
                UniqueUnit = 条目.独特兵种,
                Bonuses = 加成,
                CheapUnitTypes = 条目.折扣兵种,
                CheapUnitPercent = 条目.折扣百分比,
                TeamBonus = 条目.团队加成,
                TeamBonusImplemented = 条目.团队加成已实现,
                History = 条目.历史,
                DisabledTechMask = 禁用,
            };
        }
        return 表;
    }

    /// <summary>「随机文明」哨兵编号：仅出现在对局设置/大厅座位，开局前解析为具体文明。</summary>
    public const long 随机文明 = -1;

    public static bool IsValid(long civ) => civ >= 0 && civ < Count;

    /// <summary>是否为「随机文明」哨兵，区别于越界的非法编号。</summary>
    public static bool 是否随机文明(long civ) => civ == 随机文明;

    /// <summary>
    /// 把每个玩家的文明编号解析成具体文明：随机哨兵用对局种子驱动的确定性随机挑选
    /// （只从六个可选文明中抽取，不含通用），其余合法编号原样保留（含旧存档中的通用 0）、
    /// 非法编号回落通用文明。种子相同则结果一致，主机与各端、录像回放可复现。
    /// </summary>
    public static long[] 解析随机文明(long[] 文明编号列表, int 玩家数, long 种子)
    {
        var 随机数 = new SimRng(种子 ^ 0x5DEECE66D);
        var 结果 = new long[玩家数];
        for (int 玩家 = 0; 玩家 < 玩家数; 玩家++)
        {
            long 文明 = 文明编号列表 != null && 玩家 < 文明编号列表.Length
                ? 文明编号列表[玩家]
                : Generic;
            if (是否随机文明(文明))
            {
                文明 = 随机数.NextIntRange(Longbow, Byzantines);
            }
            结果[玩家] = IsValid(文明) ? 文明 : Generic;
        }
        return 结果;
    }

    public static CivilizationDef Get(long civ) => IsValid(civ) ? Table[(int)civ] : Table[Generic];

    public static string Name(long civ) => Get(civ).Name;

    public static long UniqueUnit(long civ) => Get(civ).UniqueUnit;

    /// <summary>本文明的全部定向加成，供展示层逐条列举。</summary>
    public static System.Collections.Generic.IReadOnlyList<CivilizationBonus> Bonuses(long civ) =>
        Get(civ).Bonuses;

    /// <summary>
    /// 本文明是否可研究该科技：全局合法、不在全局/本文明禁用位图内、且通过文明独特科技归属校验。
    /// 全科技开启时忽略本文明禁用位图，但全局禁用与独特科技归属仍保留。
    /// 未知文明与 <see cref="Get"/> 一致回落到通用文明，避免非法 civ 误放开他文明独特科技。
    /// </summary>
    public static bool IsTechEnabled(long civ, long techId, bool allTechs = false)
    {
        long effectiveCiv = IsValid(civ) ? civ : Generic;
        return TechCatalog.IsValidTech(techId)
            && !TechCatalog.GloballyDisabledTechMask.含(techId)
            && (allTechs || !Get(effectiveCiv).DisabledTechMask.含(techId))
            && (TechCatalog.RequiredCiv(techId) < 0
                || TechCatalog.RequiredCiv(techId) == effectiveCiv);
    }

    /// <summary>文明对某一属性在指定目标分类上的加成，叠加在时代与科技加成之上；只作用于匹配的目标。</summary>
    public static long StatBonus(long civ, long stat, long target)
    {
        long bonus = 0;
        foreach (CivilizationBonus entry in Get(civ).Bonuses)
        {
            if (entry.Stat == stat && TechCatalog.科技目标匹配(entry.Target, target))
            {
                bonus += entry.Amount;
            }
        }
        return bonus;
    }

    /// <summary>
    /// 本文明训练该兵种的造价百分比（100 为原价）：先按具体兵种折扣表，再按目标分类折扣叠加。
    /// </summary>
    public static long UnitCostPercent(long civ, long unitType)
    {
        CivilizationDef def = Get(civ);
        foreach (long cheapUnit in def.CheapUnitTypes)
        {
            if (cheapUnit == unitType)
            {
                return def.CheapUnitPercent;
            }
        }
        long target = TechCatalog.兵种效果对象(unitType, UnitDefs.Get(unitType).ArmorClass);
        long percent = 100;
        foreach (CivilizationBonus entry in def.Bonuses)
        {
            if (entry.Stat == StatCostPercent && TechCatalog.科技目标匹配(entry.Target, target))
            {
                percent = percent * (100 + entry.Amount) / 100;
            }
        }
        return percent;
    }
}
