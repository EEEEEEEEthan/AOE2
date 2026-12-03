namespace AoeSim;

/// <summary>单个文明的定义：独特单位、全局属性加成与被禁科技位图。</summary>
public sealed class CivilizationDef
{
    public long Id { get; init; }
    public string Name { get; init; } = "";
    public long UniqueUnit { get; init; } = -1;
    public long BonusMaxHp { get; init; }
    public long BonusDamage { get; init; }
    public long BonusRangeMax { get; init; }
    public long BonusCooldown { get; init; }
    /// <summary>团队加成的人类可读描述；空字符串表示该文明没有队伍加成。</summary>
    public string TeamBonus { get; init; } = "";
    /// <summary>文明历史简介正文；空字符串表示暂无资料，展示层须显式标注。</summary>
    public string History { get; init; } = "";
    /// <summary>被本文明禁用的科技位图；位为 1 表示不可研究。</summary>
    public 研究位图 DisabledTechMask { get; init; }
}

/// <summary>
/// 文明定义表：通用 baseline 之外，先补齐不列颠、法兰克、哥特、蒙古、条顿、拜占庭
/// 六个经典文明，每个都有独特单位、全局属性加成与被禁科技位图；后续铺开全文明内容另开 issue。
/// 全部是整数常量，禁止 float，保证锁步校验和稳定。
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
            BonusDamage = 1,
            TeamBonus = "靶场工作速度 +20%",
            History = "不列颠人世代居住在英格兰与威尔士，以长弓手闻名。英法百年战争中，长弓曾在克雷西与阿金库尔等地重创敌军。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechScaleMail),
        },
        new CivilizationDef
        {
            Id = Franks,
            Name = "法兰克",
            UniqueUnit = UnitDefs.ThrowingAxeman,
            BonusMaxHp = 10,
            TeamBonus = "骑士视野 +2",
            History = "法兰克王国由克洛维一世建立，查理曼时期版图横跨西欧，成为中世纪早期欧洲最强大的政权之一。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBracer),
        },
        new CivilizationDef
        {
            Id = Goths,
            Name = "哥特",
            UniqueUnit = UnitDefs.Huskarl,
            BonusDamage = 1,
            TeamBonus = "兵营工作速度 +20%",
            History = "哥特人源自斯堪的纳维亚，分为东哥特与西哥特两支，曾屡次南侵罗马帝国并于其衰亡后建立王国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechPlateArmor),
        },
        new CivilizationDef
        {
            Id = Mongols,
            Name = "蒙古",
            UniqueUnit = UnitDefs.Mangudai,
            BonusCooldown = -1,
            TeamBonus = "侦察骑兵视野 +2",
            History = "蒙古帝国由成吉思汗于十三世纪崛起，凭借机动骑兵迅速扩张，形成横跨欧亚的庞大帝国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechMasonry),
        },
        new CivilizationDef
        {
            Id = Teutons,
            Name = "条顿",
            UniqueUnit = UnitDefs.TeutonicKnight,
            BonusMaxHp = 20,
            TeamBonus = "单位抗招降能力提升",
            History = "条顿骑士团于十二世纪末成立，以军事修会身份活跃于东欧，建立了骑士团国。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBracer),
        },
        new CivilizationDef
        {
            Id = Byzantines,
            Name = "拜占庭",
            UniqueUnit = UnitDefs.Cataphract,
            BonusMaxHp = 15,
            TeamBonus = "僧侣治疗速度 +50%",
            History = "拜占庭帝国承袭东罗马，以君士坦丁堡为都延续逾千年，是地中海世界文化与商贸的重镇。",
            DisabledTechMask = TechCatalog.ResearchBit(TechCatalog.TechBlastFurnace),
        },
    };

    public static bool IsValid(long civ) => civ >= 0 && civ < Count;

    public static CivilizationDef Get(long civ) => IsValid(civ) ? Table[(int)civ] : Table[Generic];

    public static string Name(long civ) => Get(civ).Name;

    public static long UniqueUnit(long civ) => Get(civ).UniqueUnit;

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

    /// <summary>文明对某一属性的全局加成，叠加在时代与科技加成之上。</summary>
    public static long StatBonus(long civ, long stat)
    {
        CivilizationDef def = Get(civ);
        return stat switch
        {
            TechCatalog.StatMaxHp => def.BonusMaxHp,
            TechCatalog.StatDamage => def.BonusDamage,
            TechCatalog.StatRangeMax => def.BonusRangeMax,
            TechCatalog.StatCooldown => def.BonusCooldown,
            _ => 0,
        };
    }
}
