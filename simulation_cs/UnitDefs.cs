namespace AoeSim;

/// <summary>护甲类型：决定某个兵种挨打时吃哪一档附加伤害。</summary>
public static class UnitArmorClass
{
    public const long Infantry = 0;
    public const long Archer = 1;
    public const long Cavalry = 2;
    public const long Building = 3;

    /// <summary>船只护甲类：供喷火船等专克船只的兵种结算附加伤害。</summary>
    public const long Ship = 4;

    /// <summary>
    /// 骑射手护甲类：同吃骑射手专属克制（枪兵、散兵、骆驼），并享受骑兵系护甲科技，
    /// 与纯骑兵区分开，避免散兵克制误伤所有骑兵。
    /// </summary>
    public const long CavalryArcher = 5;

    /// <summary>
    /// 村民护甲类：村民现在可被攻击、有护甲，但既不吃步兵克制也不允许进入冲车，
    /// 单独归类以免误入军队索敌与步兵相关规则。
    /// </summary>
    public const long 村民 = 6;
}

/// <summary>攻击类型：决定基础攻击抵扣目标哪一档护甲。</summary>
public static class UnitAttackClass
{
    public const long Melee = 0;
    public const long Pierce = 1;
    public const long Siege = 2;
}

/// <summary>单个兵种的全部战斗数值；生成时一次性写进 Combat 列，运行时可由科技改写。</summary>
public sealed class UnitDef
{
    public long MaxHp { get; init; }
    public long AttackDamage { get; init; }
    public long AttackClass { get; init; }
    public long ArmorClass { get; init; }
    public bool IsRanged { get; init; }
    public double MinRangeTiles { get; init; }
    public double MaxRangeTiles { get; init; }
    public double SpeedTilesPerTick { get; init; }

    /// <summary>该兵种自身的视野半径（格）。默认 4 格，侦察骑兵等远视兵种在静态构造里按兵种覆盖。</summary>
    public double SightTiles { get; set; } = 4.0;
    public long Cooldown { get; init; }
    public long ArmorMelee { get; init; }
    public long ArmorPierce { get; init; }
    public long ArmorSiege { get; init; }
}

/// <summary>
/// 数据驱动的兵种表。0..3 为四条通用家族的基础兵，4 为不列颠独特单位，
/// 其后按家族补齐全套升级等级与侦察/散兵/长戟/骆驼等克制位。
/// 固定 id 顺序，禁止 float，保证锁步校验和稳定。
/// </summary>
public static class UnitDefs
{
    public const long Swordsman = 0;
    public const long Spearman = 1;
    public const long Archer = 2;
    public const long Knight = 3;

    /// <summary>通用基础兵数量：0..BaseUnitCount-1 为四条主家族的基础兵，其后为扩展兵种与独特单位。</summary>
    public const long BaseUnitCount = 4;

    /// <summary>不列颠独特单位：射程更远的精锐长弓兵。</summary>
    public const long Longbowman = 4;

    public const long ArmoredInfantry = 5;
    public const long LongSwordsman = 6;
    public const long TwoHandedSwordsman = 7;
    public const long Champion = 8;

    public const long Pikeman = 9;
    public const long Halberdier = 10;

    public const long Crossbowman = 11;
    public const long Arbalest = 12;

    public const long Skirmisher = 13;
    public const long EliteSkirmisher = 14;

    public const long Scout = 15;
    public const long LightCavalry = 16;

    public const long Cavalier = 17;
    public const long Paladin = 18;

    public const long Camel = 19;

    /// <summary>攻城武器：独立兵种，编号接在既有兵种之后，避免打乱既有存档与快照编号。</summary>
    public const long BatteringRam = 20;
    public const long Mangonel = 21;
    public const long Trebuchet = 22;

    /// <summary>火药兵种：研发化学后解锁，编号接在攻城武器之后。</summary>
    public const long HandCannoneer = 23;
    public const long BombardCannon = 24;
    public const long CannonGalleon = 25;

    /// <summary>弩炮线：攻城武器工厂的反步兵远程单位，编号接在火药兵种之后。</summary>
    public const long Scorpion = 26;
    public const long HeavyScorpion = 27;

    /// <summary>骑射手线：靶场的机动骑乘远程单位，编号接在弩炮线之后。</summary>
    public const long CavalryArcher = 28;
    public const long HeavyCavalryArcher = 29;

    /// <summary>海军升级线：桨帆船/火船/爆破筏的低阶舰船保留负编号，升级档位接在正编号表末。</summary>
    public const long WarGalley = 30;
    public const long Galleon = 31;
    public const long FastFireShip = 32;
    public const long DemolitionShipUpgraded = 33;
    public const long HeavyDemolitionShip = 34;

    /// <summary>文明独特单位：法兰克掷斧兵、哥特近卫军、蒙古骑射手、条顿武士、拜占庭甲胄骑兵，编号接在海军升级线之后。</summary>
    public const long ThrowingAxeman = 35;
    public const long Huskarl = 36;
    public const long Mangudai = 37;
    public const long TeutonicKnight = 38;
    public const long Cataphract = 39;

    /// <summary>破坏者：城堡时代自杀式攻城步兵，近身引爆后只对敌方建筑造成一次性高额攻城伤害。</summary>
    public const long Petard = 40;

    /// <summary>冲车升级线：装甲冲车、攻城冲车，编号接在破坏者之后，避免打乱既有编号。</summary>
    public const long CappedRam = 41;
    public const long SiegeRam = 42;

    /// <summary>投石车升级线：中型投石车、重型投石车，编号接在冲车线之后。</summary>
    public const long Onager = 43;
    public const long SiegeOnager = 44;

    /// <summary>侦察骑兵线最终阶：翼骑兵，帝王时代由马厩研究解锁，编号接在投石车线之后。</summary>
    public const long Hussar = 45;

    /// <summary>文明独特单位的精锐形态：与基础形态同属一个家族，由城堡精锐升级解锁。</summary>
    public const long EliteLongbowman = 46;
    public const long EliteThrowingAxeman = 47;
    public const long EliteHuskarl = 48;
    public const long EliteMangudai = 49;
    public const long EliteTeutonicKnight = 50;
    public const long EliteCataphract = 51;

    /// <summary>重装骆驼：骆驼兵线的帝王时代升级档，编号接在精锐独特单位之后。</summary>
    public const long HeavyCamel = 52;

    /// <summary>攻城塔：城堡时代攻城武器工厂的运载单位，可搭载步兵翻越城墙，本身无攻击。</summary>
    public const long SiegeTower = 53;

    /// <summary>兵种表总条目数，供家族索引与快照校验使用。</summary>
    public const long Count = 54;

    /// <summary>攻城武器的溅射半径（格）：0 表示单体命中，仅投石车线具备基础范围伤害。</summary>
    public static long 基础溅射半径格数(long unitType) => unitType switch
    {
        Mangonel => 2,
        Onager => 2,
        SiegeOnager => 3,
        _ => 0,
    };

    /// <summary>科研狼牙棒后投石机获得的范围伤害半径（格）。</summary>
    public const long 投石机溅射半径格数 = 1;

    /// <summary>后勤学践踏伤害的固定半径（格）与固定伤害，仅作用于周围敌方地面单位。</summary>
    public const long 践踏半径格数 = 1;
    public const long 践踏伤害 = 5;

    /// <summary>是否属于甲胄骑兵家族：后勤学只赋予该家族额外反步兵与践踏伤害。</summary>
    public static bool 是否甲胄骑兵(long 兵种) =>
        UnitFamilies.FamilyOf(兵种) == UnitFamilies.UniqueCataphract;

    /// <summary>弩炮线弩箭沿发射方向直线穿透，命中沿途多个单位，不按溅射半径结算。</summary>
    public static bool IsPiercingBolt(long unitType) =>
        UnitFamilies.FamilyOf(unitType) == UnitFamilies.Scorpion;


    /// <summary>村民基础最大生命：织布机等科技在此之上叠加。村民可被攻击、受伤并死亡。</summary>
    public const long 村民基础最大生命 = 25;

    /// <summary>非战斗单位没有 Combat 列，单独给一个基础视野：村民/贸易/运输船沿用 4 格，僧侣略远。</summary>
    public const double VillagerSightTiles = 4.0;
    public const double MonkSightTiles = 6.0;

    /// <summary>内嵌兵种表按编号索引的战斗定义；负编号专用单位各有单独条目。</summary>
    private static readonly UnitDef[] Table;
    private static readonly UnitDef WarshipDef;
    private static readonly UnitDef FireShipDef;
    private static readonly UnitDef DemolitionShipDef;

    static UnitDefs()
    {
        var 映射 = new System.Collections.Generic.Dictionary<long, 兵种记录>();
        foreach (兵种记录 记录 in 目录数据.读取兵种表())
        {
            if (映射.ContainsKey(记录.编号))
            {
                throw new System.InvalidOperationException($"兵种编号重复：{记录.编号}");
            }
            if (记录.最大生命 <= 0 || 记录.攻击力 < 0 || 记录.冷却 <= 0
                || 记录.速度 <= 0 || 记录.最小射程 <= 0 || 记录.最大射程 < 记录.最小射程)
            {
                throw new System.InvalidOperationException($"兵种 {记录.编号} 的战斗数值不合法");
            }
            映射[记录.编号] = 记录;
        }
        Table = new UnitDef[Count];
        for (long 编号 = 0; 编号 < Count; 编号++)
        {
            Table[(int)编号] = 转换为定义(读取记录(映射, 编号));
        }
        WarshipDef = 转换为定义(读取记录(映射, Warship));
        FireShipDef = 转换为定义(读取记录(映射, FireShip));
        DemolitionShipDef = 转换为定义(读取记录(映射, DemolitionShip));
    }

    private static 兵种记录 读取记录(
        System.Collections.Generic.Dictionary<long, 兵种记录> 映射, long 编号) =>
        映射.TryGetValue(编号, out 兵种记录? 记录)
            ? 记录
            : throw new System.InvalidOperationException($"兵种编号缺失：{编号}");

    private static UnitDef 转换为定义(兵种记录 记录) => new()
    {
        MaxHp = 记录.最大生命,
        AttackDamage = 记录.攻击力,
        AttackClass = 记录.攻击类型,
        ArmorClass = 记录.护甲类型,
        IsRanged = 记录.是否远程,
        MinRangeTiles = 记录.最小射程,
        MaxRangeTiles = 记录.最大射程,
        SpeedTilesPerTick = 记录.速度,
        SightTiles = 记录.视野,
        Cooldown = 记录.冷却,
        ArmorMelee = 记录.近战护甲,
        ArmorPierce = 记录.远程护甲,
        ArmorSiege = 记录.攻城护甲,
    };

    public const long Villager = -1;

    /// <summary>运输船没有战斗组件，单独用一个负类型表记，生产入口按码头特判。</summary>
    public const long TransportShip = -2;

    /// <summary>僧侣、贸易车、渔船、战舰、贸易船走各自的专用生成入口，用负类型表记，避免打乱既有正数编号。</summary>
    public const long Monk = -3;
    public const long TradeCart = -4;
    public const long FishingShip = -5;
    public const long Warship = -6;

    /// <summary>贸易船：码头生产，水面往返于两座码头之间产金。</summary>
    public const long TradeShip = -7;

    /// <summary>喷火船：近距高伤、专克船只的短程舰。</summary>
    public const long FireShip = -8;

    /// <summary>爆破船：接近目标后自爆，对周围船只造成一次性范围伤害。</summary>
    public const long DemolitionShip = -9;

    /// <summary>爆破船自爆的溅射半径（格）。</summary>
    public const long 爆破船溅射半径格数 = 2;

    /// <summary>破坏者自爆的溅射半径（格）：只结算该范围内的敌方建筑。</summary>
    public const long 破坏者溅射半径格数 = 1;

    /// <summary>破坏者：近身引爆后自毁，只对敌方建筑造成一次性高额攻城伤害。</summary>
    public static bool IsPetard(long unitType) => unitType == Petard;

    public static UnitDef Get(long unitType) => unitType switch
    {
        Warship => WarshipDef,
        FireShip => FireShipDef,
        DemolitionShip => DemolitionShipDef,
        _ => unitType >= 0 && unitType < Table.Length ? Table[(int)unitType] : Table[Swordsman],
    };

    /// <summary>是否属于爆破船家族：自爆逻辑按家族而非单一编号判定，升级档位同样生效。</summary>
    public static bool IsDemolitionShip(long unitType) =>
        UnitFamilies.FamilyOf(unitType) == UnitFamilies.ShipDemolition;

    /// <summary>是否属于冲车家族：三档冲车都可搭载步兵并随驻军提速。</summary>
    public static bool IsRam(long unitType) =>
        UnitFamilies.FamilyOf(unitType) == UnitFamilies.Ram;

    /// <summary>是否为攻城塔：可搭载步兵并让乘员翻越城墙，无主动攻击。</summary>
    public static bool IsSiegeTower(long unitType) => unitType == SiegeTower;

    /// <summary>是否属于可搭载步兵的运载攻城单位（冲车线或攻城塔）。</summary>
    public static bool IsGarrisonCarrier(long unitType) => IsRam(unitType) || IsSiegeTower(unitType);

    /// <summary>
    /// 是否为军事单位：村民、僧侣、贸易车/船、运输船、渔船属于非军事单位，
    /// 征兵只缩短军事单位的生产耗时。
    /// </summary>
    public static bool IsMilitaryUnit(long unitType) =>
        unitType != Villager
        && unitType != Monk
        && unitType != TradeCart
        && unitType != TradeShip
        && unitType != TransportShip
        && unitType != FishingShip;

    /// <summary>是否水面单位：包括渔船、运输船、贸易船与全部作战舰。</summary>
    public static bool IsWaterUnit(long unitType) =>
        unitType == TransportShip
        || unitType == FishingShip
        || unitType == Warship
        || unitType == FireShip
        || unitType == DemolitionShip
        || unitType == TradeShip
        || unitType == CannonGalleon;

    /// <summary>
    /// 可被村民修理的单位：攻城器械与船只；普通步弓骑只由僧侣治疗。
    /// 表现层与模拟层共用此判定，避免两边名单漂移。
    /// </summary>
    public static bool IsRepairableUnitType(long unitType) =>
        unitType == BatteringRam
        || unitType == CappedRam
        || unitType == SiegeRam
        || unitType == Mangonel
        || unitType == Onager
        || unitType == SiegeOnager
        || unitType == Trebuchet
        || unitType == SiegeTower
        || unitType == BombardCannon
        || unitType == Scorpion
        || unitType == HeavyScorpion
        || unitType == TransportShip
        || unitType == FishingShip
        || unitType == TradeShip
        || unitType == Warship
        || unitType == FireShip
        || unitType == DemolitionShip
        || unitType == CannonGalleon
        || unitType == WarGalley
        || unitType == Galleon
        || unitType == FastFireShip
        || unitType == DemolitionShipUpgraded
        || unitType == HeavyDemolitionShip;

    /// <summary>独特单位及其精锐形态不属于通用兵种线，只有其所属文明可用。</summary>
    public static bool IsUnique(long unitType) =>
        unitType == Longbowman
        || unitType == ThrowingAxeman
        || unitType == Huskarl
        || unitType == Mangudai
        || unitType == TeutonicKnight
        || unitType == Cataphract
        || unitType == EliteLongbowman
        || unitType == EliteThrowingAxeman
        || unitType == EliteHuskarl
        || unitType == EliteMangudai
        || unitType == EliteTeutonicKnight
        || unitType == EliteCataphract;

    public static string DisplayName(long unitType) => unitType switch
    {
        Villager => "村民",
        TransportShip => "运输船",
        Monk => "僧侣",
        TradeCart => "贸易车",
        FishingShip => "渔船",
        Warship => "桨帆船",
        TradeShip => "贸易船",
        FireShip => "火船",
        DemolitionShip => "爆破筏",
        Swordsman => "剑士",
        Spearman => "长枪兵",
        Archer => "弓兵",
        Knight => "骑士",
        Longbowman => "长弓兵",
        ArmoredInfantry => "装甲步兵",
        LongSwordsman => "长剑士",
        TwoHandedSwordsman => "双手剑士",
        Champion => "冠军剑士",
        Pikeman => "长戟兵",
        Halberdier => "戟兵",
        Crossbowman => "弩手",
        Arbalest => "劲弩手",
        Skirmisher => "散兵",
        EliteSkirmisher => "精锐散兵",
        Scout => "侦察骑兵",
        LightCavalry => "轻骑兵",
        Hussar => "翼骑兵",
        Cavalier => "重装骑士",
        Paladin => "圣骑士",
        Camel => "骆驼兵",
        HeavyCamel => "重装骆驼",
        BatteringRam => "冲车",
        Mangonel => "投石车",
        Trebuchet => "投石机",
        HandCannoneer => "火枪手",
        BombardCannon => "火炮",
        CannonGalleon => "炮船",
        Scorpion => "弩炮",
        HeavyScorpion => "重型弩炮",
        CavalryArcher => "骑射手",
        HeavyCavalryArcher => "重装骑射手",
        WarGalley => "战船",
        Galleon => "盖伦",
        FastFireShip => "快速火船",
        DemolitionShipUpgraded => "爆破船",
        HeavyDemolitionShip => "重型爆破船",
        ThrowingAxeman => "掷斧兵",
        Huskarl => "近卫军",
        Mangudai => "蒙古骑射手",
        TeutonicKnight => "条顿武士",
        Cataphract => "甲胄骑兵",
        EliteLongbowman => "精锐长弓兵",
        EliteThrowingAxeman => "精锐掷斧兵",
        EliteHuskarl => "精锐近卫军",
        EliteMangudai => "精锐蒙古骑射手",
        EliteTeutonicKnight => "精锐条顿武士",
        EliteCataphract => "精锐甲胄骑兵",
        Petard => "破坏者",
        CappedRam => "装甲冲车",
        SiegeRam => "攻城冲车",
        Onager => "中型投石车",
        SiegeOnager => "重型投石车",
        SiegeTower => "攻城塔",
        _ => "单位",
    };

    public static ResourceCost Cost(long unitType) => unitType switch
    {
        Villager => new ResourceCost(wood: 0, food: 50, gold: 0, stone: 0),
        TransportShip => new ResourceCost(wood: 100, food: 0, gold: 0, stone: 0),
        Monk => new ResourceCost(wood: 0, food: 0, gold: 100, stone: 0),
        TradeCart => new ResourceCost(wood: 100, food: 0, gold: 50, stone: 0),
        FishingShip => new ResourceCost(wood: 75, food: 0, gold: 0, stone: 0),
        Warship or WarGalley or Galleon => new ResourceCost(wood: 90, food: 0, gold: 30, stone: 0),
        TradeShip => new ResourceCost(wood: 100, food: 0, gold: 50, stone: 0),
        FireShip or FastFireShip => new ResourceCost(wood: 75, food: 0, gold: 25, stone: 0),
        DemolitionShip or DemolitionShipUpgraded or HeavyDemolitionShip =>
            new ResourceCost(wood: 70, food: 0, gold: 25, stone: 0),
        Swordsman or ArmoredInfantry or LongSwordsman or TwoHandedSwordsman or Champion =>
            new ResourceCost(wood: 0, food: 60, gold: 0, stone: 0),
        Spearman or Pikeman or Halberdier =>
            new ResourceCost(wood: 25, food: 35, gold: 0, stone: 0),
        Archer or Crossbowman or Arbalest =>
            new ResourceCost(wood: 25, food: 0, gold: 45, stone: 0),
        Skirmisher or EliteSkirmisher =>
            new ResourceCost(wood: 25, food: 35, gold: 0, stone: 0),
        Knight or Cavalier or Paladin =>
            new ResourceCost(wood: 0, food: 60, gold: 75, stone: 0),
        Scout or LightCavalry or Hussar =>
            new ResourceCost(wood: 0, food: 80, gold: 0, stone: 0),
        Camel or HeavyCamel => new ResourceCost(wood: 0, food: 55, gold: 60, stone: 0),
        Longbowman or EliteLongbowman => new ResourceCost(wood: 35, food: 0, gold: 40, stone: 0),
        BatteringRam or CappedRam or SiegeRam =>
            new ResourceCost(wood: 160, food: 0, gold: 75, stone: 0),
        Mangonel or Onager or SiegeOnager =>
            new ResourceCost(wood: 160, food: 0, gold: 135, stone: 0),
        Trebuchet => new ResourceCost(wood: 200, food: 0, gold: 200, stone: 0),
        HandCannoneer => new ResourceCost(wood: 45, food: 0, gold: 60, stone: 0),
        BombardCannon => new ResourceCost(wood: 225, food: 0, gold: 225, stone: 0),
        CannonGalleon => new ResourceCost(wood: 200, food: 0, gold: 150, stone: 0),
        Scorpion or HeavyScorpion => new ResourceCost(wood: 75, food: 0, gold: 75, stone: 0),
        CavalryArcher or HeavyCavalryArcher =>
            new ResourceCost(wood: 40, food: 0, gold: 60, stone: 0),
        ThrowingAxeman or EliteThrowingAxeman => new ResourceCost(wood: 0, food: 55, gold: 30, stone: 0),
        Huskarl or EliteHuskarl => new ResourceCost(wood: 0, food: 80, gold: 40, stone: 0),
        Mangudai or EliteMangudai => new ResourceCost(wood: 40, food: 0, gold: 60, stone: 0),
        TeutonicKnight or EliteTeutonicKnight => new ResourceCost(wood: 0, food: 85, gold: 40, stone: 0),
        Cataphract or EliteCataphract => new ResourceCost(wood: 0, food: 70, gold: 75, stone: 0),
        Petard => new ResourceCost(wood: 0, food: 60, gold: 20, stone: 0),
        SiegeTower => new ResourceCost(wood: 200, food: 0, gold: 160, stone: 0),
        _ => default,
    };

    public static long PopulationCost(long unitType) =>
        unitType == Villager
        || unitType == TransportShip
        || unitType == Monk
        || unitType == TradeCart
        || unitType == TradeShip
        || unitType == FishingShip
        || unitType == Warship
        || unitType == FireShip
        || unitType == DemolitionShip
        || unitType >= 0
            ? 1
            : 0;

    /// <summary>通用与升级兵种所有文明可用；独特单位及其精锐形态只有其所属文明可用。</summary>
    public static bool IsUnitAvailable(long civ, long unitType)
    {
        if (unitType < 0 || unitType >= Table.Length)
        {
            return false;
        }
        if (!IsUnique(unitType))
        {
            return true;
        }
        long civUnique = CivilizationCatalog.UniqueUnit(civ);
        return civUnique >= 0
            && UnitFamilies.FamilyOf(civUnique) == UnitFamilies.FamilyOf(unitType);
    }

    /// <summary>
    /// 攻击方兵种对目标护甲类型的附加伤害。克制按家族与等级取值：
    /// 长枪/长戟/戟兵克骑兵，骆驼克骑兵，散兵克弓兵，弓兵系克步兵；攻城武器对建筑高额加成。
    /// </summary>
    public static long BonusDamage(long attackerType, long targetArmorClass)
    {
        // 火船家族专克船只：对船体护甲类叠加随等级提高的近战附加伤害。
        if (UnitFamilies.FamilyOf(attackerType) == UnitFamilies.ShipFire
            && targetArmorClass == UnitArmorClass.Ship)
        {
            return 30 + UnitFamilies.LevelOf(attackerType) * 10;
        }
        if (attackerType == BatteringRam && targetArmorClass == UnitArmorClass.Building)
        {
            return 90;
        }
        if (attackerType == CappedRam && targetArmorClass == UnitArmorClass.Building)
        {
            return 120;
        }
        if (attackerType == SiegeRam && targetArmorClass == UnitArmorClass.Building)
        {
            return 150;
        }
        if (attackerType == Petard && targetArmorClass == UnitArmorClass.Building)
        {
            // 破坏者一次性自爆，对建筑追加远高于冲车的攻城伤害。
            return 500;
        }
        if (attackerType == Mangonel && targetArmorClass == UnitArmorClass.Building)
        {
            return 40;
        }
        if (attackerType == Onager && targetArmorClass == UnitArmorClass.Building)
        {
            return 60;
        }
        if (attackerType == SiegeOnager && targetArmorClass == UnitArmorClass.Building)
        {
            return 80;
        }
        if (attackerType == Trebuchet && targetArmorClass == UnitArmorClass.Building)
        {
            return 200;
        }
        if (attackerType == HandCannoneer && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 8;
        }
        if (attackerType == ThrowingAxeman && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 2;
        }
        if (attackerType == EliteThrowingAxeman && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 3;
        }
        if (attackerType == Cataphract && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 8;
        }
        if (attackerType == EliteCataphract && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 12;
        }
        if (attackerType == BombardCannon && targetArmorClass == UnitArmorClass.Building)
        {
            return 200;
        }
        if (attackerType == CannonGalleon && targetArmorClass == UnitArmorClass.Building)
        {
            return 150;
        }
        long family = UnitFamilies.FamilyOf(attackerType);
        long level = UnitFamilies.LevelOf(attackerType);
        if (level < 0)
        {
            return 0;
        }
        if (family == UnitFamilies.Spear
            && (targetArmorClass == UnitArmorClass.Cavalry
                || targetArmorClass == UnitArmorClass.CavalryArcher))
        {
            return 15 + level * 7;
        }
        if (family == UnitFamilies.Camel
            && (targetArmorClass == UnitArmorClass.Cavalry
                || targetArmorClass == UnitArmorClass.CavalryArcher))
        {
            // 基础骆驼 18，重装骆驼随等级继续提高反骑强度。
            return 18 + level * 8;
        }
        if (family == UnitFamilies.Skirmisher
            && (targetArmorClass == UnitArmorClass.Archer
                || targetArmorClass == UnitArmorClass.CavalryArcher))
        {
            return 3 + level * 2;
        }
        if ((family == UnitFamilies.Archer || family == UnitFamilies.CavalryArcher)
            && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 1 + level;
        }
        if (family == UnitFamilies.Scorpion && targetArmorClass == UnitArmorClass.Infantry)
        {
            return 10 + level * 4;
        }
        return 0;
    }
}
