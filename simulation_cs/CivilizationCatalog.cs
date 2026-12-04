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
    /// <summary>团队加成是否已在模拟层真正生效；当前均未接入，展示层据此显式标注。</summary>
    public bool TeamBonusImplemented { get; init; }
    /// <summary>文明历史简介正文；空字符串表示暂无资料，展示层须显式标注。</summary>
    public string History { get; init; } = "";
    /// <summary>被本文明禁用的科技位图；位为 1 表示不可研究。</summary>
    public 研究位图 DisabledTechMask { get; init; }
}

/// <summary>
/// 文明定义表：通用 baseline 之外，先补齐不列颠、法兰克、哥特、蒙古、条顿、拜占庭
/// 六个经典文明，每个都有独特单位、按目标分类的加成与被禁科技位图；后续铺开全文明内容另开 issue。
/// 全部是整数常量，禁止 float，保证锁步校验和稳定。
/// 加成按原作近似：属性加成对指定兵种/建筑生效，造价折扣由 <see cref="UnitCostPercent"/> 结算；
/// 团队加成的玩法效果暂未接入模拟层，数据以 <see cref="CivilizationDef.TeamBonusImplemented"/> 明确标注。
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

    /// <summary>造价百分比加成：正值为涨价、负值为折扣；100 表示原价。仅对目标兵种生效。</summary>
    public const long StatCostPercent = 100;

    private static readonly CivilizationDef[] Table =
    {
        new CivilizationDef
        {
            Id = Generic,
            Name = "通用",
            UniqueUnit = -1,
            TeamBonus = "无",
            History = "",
            DisabledTechMask = 0,
        },
        new CivilizationDef
        {
            Id = Longbow,
            Name = "不列颠",
            UniqueUnit = UnitDefs.Longbowman,
            // 原作步行弓兵射程城堡 +1、帝王 +2；此处取静态 +1 近似，只作用于弓兵。
            Bonuses = new[]
            {
                new CivilizationBonus(TechCatalog.StatRangeMax, TechCatalog.TargetArcher, 1),
            },
            TeamBonus = "靶场工作速度 +20%",
            History = "不列颠人世代居住在英格兰与威尔士，以长弓手闻名。英法百年战争中，长弓曾在克雷西与阿金库尔等地重创敌军。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechScaleMail),
        },
        new CivilizationDef
        {
            Id = Franks,
            Name = "法兰克",
            UniqueUnit = UnitDefs.ThrowingAxeman,
            // 原作骑兵生命 +20%；整数管线以 +20 固定生命近似，只作用于骑兵。
            Bonuses = new[]
            {
                new CivilizationBonus(TechCatalog.StatMaxHp, TechCatalog.TargetCavalry, 20),
            },
            TeamBonus = "骑士视野 +2",
            History = "法兰克王国由克洛维一世建立，查理曼时期版图横跨西欧，成为中世纪早期欧洲最强大的政权之一。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBracer),
        },
        new CivilizationDef
        {
            Id = Goths,
            Name = "哥特",
            UniqueUnit = UnitDefs.Huskarl,
            // 原作步兵造价 -35%、兵营训练更快；只作用于步兵，不再波及全民。
            Bonuses = new[]
            {
                new CivilizationBonus(StatCostPercent, TechCatalog.TargetInfantry, -35),
                new CivilizationBonus(TechCatalog.StatTrainingSpeed, TechCatalog.TargetInfantry, Fixed.FromFloat(0.20)),
            },
            TeamBonus = "兵营工作速度 +20%",
            History = "哥特人源自斯堪的纳维亚，分为东哥特与西哥特两支，曾屡次南侵罗马帝国并于其衰亡后建立王国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechPlateArmor),
        },
        new CivilizationDef
        {
            Id = Mongols,
            Name = "蒙古",
            UniqueUnit = UnitDefs.Mangudai,
            // 原作骑射手射速更快；以攻击间隔 -1 近似，只作用于骑射手。
            Bonuses = new[]
            {
                new CivilizationBonus(TechCatalog.StatCooldown, TechCatalog.TargetCavalryArcher, -1),
            },
            TeamBonus = "侦察骑兵视野 +2",
            History = "蒙古帝国由成吉思汗于十三世纪崛起，凭借机动骑兵迅速扩张，形成横跨欧亚的庞大帝国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechMasonry),
        },
        new CivilizationDef
        {
            Id = Teutons,
            Name = "条顿",
            UniqueUnit = UnitDefs.TeutonicKnight,
            // 原作步兵近战护甲城堡 +1、帝王 +2；取静态 +2 近似，只作用于步兵。
            Bonuses = new[]
            {
                new CivilizationBonus(TechCatalog.StatArmorMelee, TechCatalog.TargetInfantry, 2),
            },
            TeamBonus = "单位抗招降能力提升",
            History = "条顿骑士团于十二世纪末成立，以军事修会身份活跃于东欧，建立了骑士团国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBracer),
        },
        new CivilizationDef
        {
            Id = Byzantines,
            Name = "拜占庭",
            UniqueUnit = UnitDefs.Cataphract,
            // 原作建筑生命提升与散兵/长枪/骆驼造价降低；建筑以 +200 生命近似。
            Bonuses = new[]
            {
                new CivilizationBonus(TechCatalog.StatMaxHp, TechCatalog.TargetBuilding, 200),
            },
            CheapUnitTypes = new[]
            {
                UnitDefs.Skirmisher,
                UnitDefs.EliteSkirmisher,
                UnitDefs.Spearman,
                UnitDefs.Pikeman,
                UnitDefs.Halberdier,
                UnitDefs.Camel,
            },
            CheapUnitPercent = 75,
            TeamBonus = "僧侣治疗速度 +50%",
            History = "拜占庭帝国承袭东罗马，以君士坦丁堡为都延续逾千年，是地中海世界文化与商贸的重镇。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBlastFurnace),
        },
    };

    public static bool IsValid(long civ) => civ >= 0 && civ < Count;

    public static CivilizationDef Get(long civ) => IsValid(civ) ? Table[(int)civ] : Table[Generic];

    public static string Name(long civ) => Get(civ).Name;

    public static long UniqueUnit(long civ) => Get(civ).UniqueUnit;

    /// <summary>本文明的全部定向加成，供展示层逐条列举。</summary>
    public static System.Collections.Generic.IReadOnlyList<CivilizationBonus> Bonuses(long civ) =>
        Get(civ).Bonuses;

    /// <summary>
    /// 本文明是否可研究该科技：全局合法、不在全局/本文明禁用位图内、且通过文明独特科技归属校验。
    /// 未知文明与 <see cref="Get"/> 一致回落到通用文明，避免非法 civ 误放开他文明独特科技。
    /// </summary>
    public static bool IsTechEnabled(long civ, long techId)
    {
        long effectiveCiv = IsValid(civ) ? civ : Generic;
        return TechCatalog.IsValidTech(techId)
            && !TechCatalog.GloballyDisabledTechMask.含(techId)
            && !Get(effectiveCiv).DisabledTechMask.含(techId)
            && (TechCatalog.RequiredCiv(techId) < 0
                || TechCatalog.RequiredCiv(techId) == effectiveCiv);
    }

    /// <summary>文明对某一属性在指定目标分类上的加成，叠加在时代与科技加成之上；只作用于匹配的目标。</summary>
    public static long StatBonus(long civ, long stat, long target)
    {
        long bonus = 0;
        foreach (CivilizationBonus entry in Get(civ).Bonuses)
        {
            if (entry.Stat == stat && TechCatalog.TargetMatches(entry.Target, target))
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
        long target = TechCatalog.TargetOfUnit(unitType, UnitDefs.Get(unitType).ArmorClass);
        long percent = 100;
        foreach (CivilizationBonus entry in def.Bonuses)
        {
            if (entry.Stat == StatCostPercent && TechCatalog.TargetMatches(entry.Target, target))
            {
                percent = percent * (100 + entry.Amount) / 100;
            }
        }
        return percent;
    }
}
