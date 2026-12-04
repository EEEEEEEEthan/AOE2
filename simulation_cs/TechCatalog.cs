namespace AoeSim;

/// <summary>时代与科技的静态定义表：整数常量，固定 id 顺序，禁止 float。</summary>
public static class TechCatalog
{
    public const long AgeDark = 0;
    public const long AgeFeudal = 1;
    public const long AgeCastle = 2;
    public const long AgeImperial = 3;
    public const long MaxAge = AgeImperial;

    public const long TechForging = 0;
    public const long TechScaleMail = 1;
    public const long TechFletching = 2;

    // 步兵线：剑士 → 装甲步兵 → 长剑士 → 双手剑士 → 冠军剑士
    public const long TechArmoredInfantry = 3;
    public const long TechLongSwordsman = 4;
    public const long TechTwoHandedSwordsman = 5;
    public const long TechChampion = 6;

    // 长枪线：长枪兵 → 长戟兵 → 戟兵
    public const long TechPikeman = 7;
    public const long TechHalberdier = 8;

    // 弓兵线：弓兵 → 弩手 → 劲弩手
    public const long TechCrossbowman = 9;
    public const long TechArbalest = 10;

    // 散兵线：散兵 → 精锐散兵
    public const long TechEliteSkirmisher = 11;

    // 骑兵线：骑士 → 重装骑士 → 圣骑士
    public const long TechCavalier = 12;
    public const long TechPaladin = 13;

    // 侦察线：侦察骑兵 → 轻骑兵
    public const long TechLightCavalry = 14;

    // 经济科技：采集速度
    public const long TechDoubleBitAxe = 15;
    public const long TechBowSaw = 16;
    public const long TechTwoManSaw = 17;
    public const long TechHorseCollar = 18;
    public const long TechHeavyPlow = 19;
    public const long TechCropRotation = 20;
    public const long TechWheelbarrow = 21;
    public const long TechHandCart = 22;
    public const long TechGoldMining = 23;
    public const long TechGoldShaftMining = 24;
    public const long TechStoneMining = 25;
    public const long TechStoneShaftMining = 26;

    // 铁匠铺攻防线
    public const long TechIronCasting = 27;
    public const long TechBlastFurnace = 28;
    public const long TechBodkinArrow = 29;
    public const long TechBracer = 30;
    public const long TechMailArmor = 31;
    public const long TechPlateArmor = 32;
    public const long TechPaddedArcherArmor = 33;
    public const long TechLeatherArcherArmor = 34;
    public const long TechScaleBardingArmor = 35;
    public const long TechPlateBardingArmor = 36;

    // 大学科技：弹道、建筑与远程强化
    public const long TechBallistics = 37;
    public const long TechMasonry = 38;
    public const long TechArchitecture = 39;
    public const long TechTownWatch = 40;
    public const long TechChemistry = 41;
    public const long TechHeatedShot = 42;
    public const long TechBombardTower = 43;

    // 修道院科技
    public const long TechRedemption = 44;
    public const long TechAtonement = 45;
    public const long TechSanctity = 46;
    public const long TechFervor = 47;
    public const long TechFaith = 48;
    public const long TechHerbalMedicine = 49;
    public const long TechTheocracy = 50;
    public const long TechIllumination = 51;
    public const long TechBlockPrinting = 52;

    // 攻城武器工厂升级线
    public const long TechHeavyScorpion = 53;

    // 塔升级链：箭塔 → 警戒塔 → 大型箭塔 → 要塞，承载建筑为大学。
    public const long TechWatchTower = 54;
    public const long TechLargeTower = 55;
    public const long TechKeep = 56;

    // 骑射手线：骑射手 → 重装骑射手
    public const long TechHeavyCavalryArcher = 57;

    // 文明独特科技（城堡独特科技）：仅所属文明可研究，承载建筑为城堡。
    // 通用文明以两条占位样板补齐维度，不列颠补「自耕农」「狼牙棒」两门原作城堡科技。
    public const long TechCivGenericMilitiaDrill = 58;
    public const long TechCivGenericFortifiedVillage = 59;
    public const long TechCivBritonsYeomen = 60;
    public const long TechCivBritonsWarwolf = 61;

    // 海军升级线：码头承载、逐级前置，带动三类舰船按档位换代。
    public const long TechNavalHullUpgrade1 = 62;
    public const long TechNavalHullUpgrade2 = 63;

    // 码头经济科技位（id 64..67，首次落在高段）：刺网/倾覆维修/干船坞/造船匠。
    public const long TechDockGillnets = 64;
    public const long TechDockCareening = 65;
    public const long TechDockDryDock = 66;
    public const long TechDockShipwright = 67;

    // 大学补充科技（AOE-237）：城镇巡逻为城镇瞭望的续阶，射击孔解除可驻军建筑的贴身盲区，
    // 踏轮起重机加快施工。追加在末尾，不插队、不改旧 id。
    public const long TechTownPatrol = 68;
    public const long TechMurderHoles = 69;
    public const long TechTreadmillCrane = 70;

    // 五文明城堡独特科技（AOE-220）：法兰克/哥特/蒙古/条顿/拜占庭各一门，
    // 承载建筑为城堡，RequiredCiv 指向所属文明。追加在末尾，不改旧 id。
    public const long TechCivFranksBeardedAxe = 71;
    public const long TechCivGothsAnarchy = 72;
    public const long TechCivMongolsDrill = 73;
    public const long TechCivTeutonsIronclad = 74;
    public const long TechCivByzantinesLogistica = 75;

    // 城堡通用科技（AOE-236）：征兵/纵火/工兵/加固工事/间谍，通用科技，承载建筑为城堡。
    public const long TechConscription = 76;
    public const long TechArson = 77;
    public const long TechSappers = 78;
    public const long TechHoardings = 79;
    public const long TechSpies = 80;

    // 攻城武器升级线（AOE-197）：冲车线与投石车线各两阶，追加在末尾、不改旧 id。
    public const long TechCappedRam = 81;
    public const long TechSiegeRam = 82;
    public const long TechOnager = 83;
    public const long TechSiegeOnager = 84;

    // 侦察骑兵线最终阶（AOE-247）：轻骑兵升级为翼骑兵，帝王时代由马厩研究。追加在末尾、不改旧 id。
    public const long TechHussar = 85;

    // 市场进贡科技（AOE-249）：铸币/银行逐步降低进贡手续费，银行以铸币为前置。追加在末尾、不改旧 id。
    public const long TechCoinage = 86;
    public const long TechBanking = 87;

    // 市场贸易科技（AOE-250）：商队加速贸易单位，行会提升贸易到站黄金。追加在末尾、不改旧 id。
    public const long TechCaravan = 88;
    public const long TechGuilds = 89;

    // 铁匠铺护甲补齐三阶（AOE-251）：弓兵环甲补齐射手护甲第三阶，骑兵锁子甲补齐鳞甲与板甲之间的中间阶。
    // 追加在末尾、不改旧 id，两条线各自逐级前置。
    public const long TechRingArcherArmor = 90;
    public const long TechChainBardingArmor = 91;

    // 精锐独特单位（AOE-252）：各文明在城堡把基础独特单位升为精锐形态，仅所属文明可研究。追加在末尾、不改旧 id。
    public const long TechEliteLongbowman = 92;
    public const long TechEliteThrowingAxeman = 93;
    public const long TechEliteHuskarl = 94;
    public const long TechEliteMangudai = 95;
    public const long TechEliteTeutonicKnight = 96;
    public const long TechEliteCataphract = 97;

    // 核心军事科技补齐（AOE-277）：马厩/兵营/靶场/大学承载的一批原作常规兵种强化。
    // 追加在末尾、不改旧 id。育种与步兵操练的「+10%」走 StatSpeedPercent 按基础移速缩放，
    // 避免把百分比当成固定增量而失真；追踪的单位视野由 VisionSystem 动态结算。
    public const long TechBloodlines = 98;
    public const long TechHusbandry = 99;
    public const long TechSquires = 100;
    public const long TechThumbRing = 101;
    public const long TechParthianTactics = 102;
    public const long TechSiegeEngineers = 103;
    public const long TechTracking = 104;

    public const long TechCount = 105;

    // 科技效果属性：同一属性可只作用于特定对象，见 Target* 常量。
    public const long StatMaxHp = 0;
    public const long StatDamage = 1;
    public const long StatRangeMax = 2;
    public const long StatCooldown = 3;
    public const long StatGatherRate = 4;
    public const long StatArmorMelee = 5;
    public const long StatArmorPierce = 6;
    public const long StatArmorSiege = 7;
    public const long StatSpeed = 8;
    public const long StatConvertRate = 9;
    public const long StatHealRate = 10;
    public const long StatConversionResistance = 11;
    public const long StatBallistics = 12;
    // 建筑视野加成（定点格数），与攻击射程无关。
    public const long StatSightRange = 13;
    // 建筑对船只目标的额外伤害，仅在命中水面单位时生效。
    public const long StatDamageVsShip = 14;
    // 施工速度加成（定点比例），供踏轮起重机使用。
    public const long StatBuildSpeed = 15;
    // 建筑最小射程修正（格），射击孔以 -1 把可驻军建筑的贴身盲区清零。
    public const long StatMinRange = 16;
    // 训练速度加成（定点比例），征兵按此缩短军事单位生产耗时。
    public const long StatTrainingSpeed = 17;
    // 对建筑附加伤害（整数），纵火作用于步兵、工兵作用于村民。
    public const long StatBonusVsBuilding = 18;
    // 农田食物储量加成（整份食物），挽具/重犁/作物轮作在农田落成或重播时结算。
    public const long StatFarmFoodAmount = 19;
    // 村民携带量增量（整数），手推车、大粮车按此提高单趟携带上限。
    public const long StatCarryCapacity = 20;
    // 贸易单位移速比例加成（定点），商队按此加速贸易车与贸易船。
    public const long StatTradeSpeed = 21;
    // 贸易到站黄金比例加成（定点），行会按此放大每次往返收益。
    public const long StatTradeGold = 22;
    // 移速比例加成（定点），育种/步兵操练按单位基础移速缩放，区别于 StatSpeed 的固定增量。
    public const long StatSpeedPercent = 23;
    // 对长枪兵家族的攻击附加伤害（整数），帕提亚战术供骑射手追加克制。
    public const long StatBonusVsSpear = 24;
    public const long StatCount = 25;
    public const long StatNone = -1;

    // 效果作用对象：All 为全局，其余按兵种家族、功能或建筑分类。
    public const long TargetAll = 0;
    public const long TargetInfantry = 1;
    public const long TargetArcher = 2;
    public const long TargetCavalry = 3;
    public const long TargetSiege = 4;
    public const long TargetVillager = 5;
    public const long TargetBuilding = 6;
    public const long TargetMonk = 7;
    // 骑射手单独归类：仍计入骑兵护甲，但不吃步兵近战攻击一类科技。
    public const long TargetCavalryArcher = 8;
    // 步兵与近战骑兵的组合目标，供锻造等只加强近战部队的科技使用；不含骑射手。
    public const long TargetMeleeInfantryCavalry = 9;
    // 作战舰船单独归类：供海军家族科技与升级判定。
    public const long TargetShip = 10;
    // 渔船单独归类：采集类科技只加速渔船，不误伤陆地村民；船只通用科技（如移速）也作用到它。
    public const long TargetFishingShip = 11;
    // 城堡单独归类：加固工事只作用于城堡，不扩散到其它建筑；建筑类科技仍经 TargetMatches 作用到城堡。
    public const long TargetCastle = 12;
    // 步兵与骑兵（含骑射手）的组合目标，供追踪这类不加弓兵/攻城/建筑的视野科技使用。
    public const long TargetInfantryCavalry = 13;

    private static readonly long[] TechRequiredAge =
    {
        AgeFeudal, AgeFeudal, AgeCastle,
        AgeFeudal, AgeCastle, AgeImperial, AgeImperial,
        AgeFeudal, AgeCastle,
        AgeCastle, AgeImperial,
        AgeCastle,
        AgeCastle, AgeImperial,
        AgeCastle,
        // 经济
        AgeFeudal, AgeCastle, AgeImperial,
        AgeFeudal, AgeFeudal, AgeCastle,
        AgeFeudal, AgeCastle,
        AgeFeudal, AgeCastle, AgeFeudal, AgeCastle,
        // 铁匠铺
        AgeCastle, AgeImperial, AgeCastle, AgeImperial,
        AgeFeudal, AgeCastle, AgeFeudal, AgeCastle, AgeFeudal, AgeImperial,
        // 大学
        AgeCastle, AgeCastle, AgeImperial, AgeCastle, AgeImperial, AgeCastle, AgeImperial,
        // 修道院
        AgeCastle, AgeCastle, AgeCastle, AgeCastle, AgeImperial, AgeCastle, AgeImperial, AgeImperial, AgeImperial,
        // 攻城武器工厂
        AgeImperial,
        // 塔升级
        AgeFeudal, AgeCastle, AgeImperial,
        // 骑射手升级
        AgeCastle,
        // 文明独特科技
        AgeCastle, AgeImperial, AgeCastle, AgeImperial,
        // 海军升级
        AgeCastle, AgeImperial,
        // 码头经济科技
        AgeCastle, AgeCastle, AgeImperial, AgeImperial,
        // 大学补充科技
        AgeCastle, AgeCastle, AgeCastle,
        // 五文明城堡独特科技
        AgeCastle, AgeCastle, AgeCastle, AgeCastle, AgeCastle,
        // 城堡通用科技
        AgeImperial, AgeCastle, AgeImperial, AgeImperial, AgeCastle,
        // 攻城武器升级
        AgeCastle, AgeImperial, AgeCastle, AgeImperial,
        // 翼骑兵最终阶
        AgeImperial,
        // 市场进贡科技与市场贸易科技
        AgeCastle, AgeImperial, AgeCastle, AgeImperial,
        // 护甲补齐三阶：弓兵环甲帝王，骑兵锁子甲城堡。
        AgeImperial, AgeCastle,
        // 精锐独特单位升级：城堡时代、城堡研究。
        AgeCastle, AgeCastle, AgeCastle, AgeCastle, AgeCastle, AgeCastle,
        // 核心军事科技：血统/育种/步兵操练/追踪封建，拇指环/帕提亚战术城堡，攻城工程师帝王。
        AgeFeudal, AgeFeudal, AgeFeudal, AgeCastle, AgeCastle, AgeImperial, AgeFeudal,
    };

    /// <summary>
    /// 每项科技所属的文明：-1 表示通用科技，任何文明都可研究；否则仅该文明可研究。
    /// 与全局禁用、文明缺科技位图叠加，共同决定 <see cref="IsAvailable"/>。
    /// </summary>
    private static readonly long[] TechRequiredCiv =
    {
        -1, -1, -1,
        -1, -1, -1, -1,
        -1, -1,
        -1, -1,
        -1,
        -1, -1,
        -1,
        // 经济
        -1, -1, -1,
        -1, -1, -1,
        -1, -1,
        -1, -1, -1, -1,
        // 铁匠铺
        -1, -1, -1, -1,
        -1, -1, -1, -1,
        -1, -1,
        // 大学
        -1, -1, -1, -1, -1, -1, -1,
        // 修道院
        -1, -1, -1, -1, -1, -1, -1, -1, -1,
        // 攻城武器工厂
        -1,
        // 塔升级
        -1, -1, -1,
        // 骑射手升级
        -1,
        // 文明独特科技
        CivilizationCatalog.Generic, CivilizationCatalog.Generic,
        CivilizationCatalog.Longbow, CivilizationCatalog.Longbow,
        // 海军升级
        -1, -1,
        // 码头经济科技
        -1, -1, -1, -1,
        // 大学补充科技
        -1, -1, -1,
        // 五文明城堡独特科技
        CivilizationCatalog.Franks, CivilizationCatalog.Goths, CivilizationCatalog.Mongols,
        CivilizationCatalog.Teutons, CivilizationCatalog.Byzantines,
        // 城堡通用科技：任何文明都可研究。
        -1, -1, -1, -1, -1,
        // 攻城武器升级
        -1, -1, -1, -1,
        // 翼骑兵最终阶
        -1,
        // 市场进贡科技与市场贸易科技：通用科技。
        -1, -1, -1, -1,
        // 护甲补齐三阶：通用科技。
        -1, -1,
        // 精锐独特单位升级：仅所属文明可研究。
        CivilizationCatalog.Longbow, CivilizationCatalog.Franks, CivilizationCatalog.Goths,
        CivilizationCatalog.Mongols, CivilizationCatalog.Teutons, CivilizationCatalog.Byzantines,
        // 核心军事科技：通用科技。
        -1, -1, -1, -1, -1, -1, -1,
    };

    /// <summary>每项科技的单一效果属性；升级类科技为 StatNone。</summary>
    private static readonly long[] TechEffectStat =
    {
        StatDamage, StatArmorMelee, StatDamage,
        StatNone, StatNone, StatNone, StatNone,
        StatNone, StatNone,
        StatNone, StatNone,
        StatNone,
        StatNone, StatNone,
        StatNone,
        // 经济
        StatGatherRate, StatGatherRate, StatGatherRate,
        StatFarmFoodAmount, StatFarmFoodAmount, StatFarmFoodAmount,
        StatSpeed, StatSpeed,
        StatGatherRate, StatGatherRate, StatGatherRate, StatGatherRate,
        // 铁匠铺
        StatDamage, StatDamage, StatDamage, StatDamage,
        StatArmorMelee, StatArmorMelee, StatArmorPierce, StatArmorPierce,
        StatArmorMelee, StatArmorMelee,
        // 大学
        StatBallistics, StatMaxHp, StatMaxHp, StatSightRange, StatDamage, StatDamageVsShip, StatNone,
        // 修道院
        StatNone, StatConvertRate, StatMaxHp, StatSpeed, StatConversionResistance,
        StatHealRate, StatConvertRate, StatConvertRate, StatConvertRate,
        // 攻城武器工厂
        StatNone,
        // 塔升级
        StatNone, StatNone, StatNone,
        // 骑射手升级
        StatNone,
        // 文明独特科技
        StatDamage, StatMaxHp, StatRangeMax, StatDamage,
        // 海军升级
        StatNone, StatNone,
        // 码头经济科技
        StatGatherRate, StatArmorMelee, StatSpeed, StatNone,
        // 大学补充科技
        StatSightRange, StatMinRange, StatBuildSpeed,
        // 五文明城堡独特科技
        StatRangeMax, StatDamage, StatDamage, StatArmorMelee, StatDamage,
        // 城堡通用科技
        StatTrainingSpeed, StatBonusVsBuilding, StatBonusVsBuilding, StatMaxHp, StatNone,
        // 攻城武器升级
        StatNone, StatNone, StatNone, StatNone,
        // 翼骑兵最终阶
        StatNone,
        // 市场进贡科技与市场贸易科技
        StatNone, StatNone, StatTradeSpeed, StatTradeGold,
        // 护甲补齐三阶：弓兵环甲加远程护甲，骑兵锁子甲加近战护甲。
        StatArmorPierce, StatArmorMelee,
        // 精锐独特单位升级：纯升级科技，效果由家族等级承载。
        StatNone, StatNone, StatNone, StatNone, StatNone, StatNone,
        // 核心军事科技：加血、按比例加移速、射速、骑射手近战护甲、攻城射程与追加建筑伤害、单位视野。
        StatMaxHp, StatSpeedPercent, StatSpeedPercent, StatCooldown,
        StatArmorMelee, StatRangeMax, StatSightRange,
    };

    /// <summary>每项科技的单一效果作用对象。</summary>
    private static readonly long[] TechEffectTarget =
    {
        TargetMeleeInfantryCavalry, TargetInfantry, TargetArcher,
        TargetAll, TargetAll, TargetAll, TargetAll,
        TargetAll, TargetAll,
        TargetAll, TargetAll,
        TargetAll,
        TargetAll, TargetAll,
        TargetAll,
        // 经济
        TargetVillager, TargetVillager, TargetVillager,
        TargetBuilding, TargetBuilding, TargetBuilding,
        TargetVillager, TargetVillager,
        TargetVillager, TargetVillager, TargetVillager, TargetVillager,
        // 铁匠铺
        TargetInfantry, TargetInfantry, TargetArcher, TargetArcher,
        TargetInfantry, TargetInfantry, TargetArcher, TargetArcher,
        TargetCavalry, TargetCavalry,
        // 大学
        TargetArcher, TargetBuilding, TargetBuilding, TargetBuilding, TargetAll, TargetBuilding, TargetBuilding,
        // 修道院
        TargetMonk, TargetMonk, TargetMonk, TargetMonk, TargetMonk,
        TargetMonk, TargetMonk, TargetMonk, TargetMonk,
        // 攻城武器工厂
        TargetAll,
        // 塔升级
        TargetBuilding, TargetBuilding, TargetBuilding,
        // 骑射手升级
        TargetAll,
        // 文明独特科技
        TargetInfantry, TargetBuilding, TargetArcher, TargetArcher,
        // 海军升级
        TargetAll, TargetAll,
        // 码头经济科技
        TargetFishingShip, TargetShip, TargetShip, TargetShip,
        // 大学补充科技
        TargetBuilding, TargetBuilding, TargetBuilding,
        // 五文明城堡独特科技
        TargetInfantry, TargetInfantry, TargetCavalryArcher, TargetInfantry, TargetCavalry,
        // 城堡通用科技
        TargetAll, TargetInfantry, TargetVillager, TargetCastle, TargetAll,
        // 攻城武器升级
        TargetAll, TargetAll, TargetAll, TargetAll,
        // 翼骑兵最终阶
        TargetAll,
        // 市场进贡科技与市场贸易科技
        TargetAll, TargetAll, TargetAll, TargetAll,
        // 护甲补齐三阶：弓兵环甲作用弓兵，骑兵锁子甲作用骑兵。
        TargetArcher, TargetCavalry,
        // 精锐独特单位升级
        TargetAll, TargetAll, TargetAll, TargetAll, TargetAll, TargetAll,
        // 核心军事科技：血统/育种作用于骑兵，步兵操练作用于步兵，拇指环作用于弓兵，
        // 帕提亚战术作用于骑射手，攻城工程师作用于攻城武器，追踪作用于步兵与骑兵的视野。
        TargetCavalry, TargetCavalry, TargetInfantry, TargetArcher,
        TargetCavalryArcher, TargetSiege, TargetInfantryCavalry,
    };

    /// <summary>每项科技的效果数值；采集速度/移速用定点单位。</summary>
    private static readonly long[] TechEffectAmount =
    {
        1, 1, 1,
        0, 0, 0, 0,
        0, 0,
        0, 0,
        0,
        0, 0,
        0,
        // 经济
        Fixed.FromFloat(0.03), Fixed.FromFloat(0.04), Fixed.FromFloat(0.05),
        BuildingTypes.FarmFoodHorseCollarBonus,
        BuildingTypes.FarmFoodHeavyPlowBonus,
        BuildingTypes.FarmFoodCropRotationBonus,
        Fixed.FromFloat(0.10), Fixed.FromFloat(0.10),
        Fixed.FromFloat(0.05), Fixed.FromFloat(0.06), Fixed.FromFloat(0.05), Fixed.FromFloat(0.06),
        // 铁匠铺
        1, 2, 1, 1,
        1, 1, 1, 1,
        1, 1,
        // 大学
        1, 200, 300, Fixed.FromFloat(4), 1, 2, 1,
        // 修道院
        0, 1, 15, Fixed.FromFloat(0.02), 2, 2, 1, 1, 1,
        // 攻城武器工厂
        0,
        // 塔升级
        0, 0, 0,
        // 骑射手升级
        0,
        // 文明独特科技
        2, 500, 1, 2,
        // 海军升级
        0, 0,
        // 码头经济科技
        Fixed.FromFloat(0.1125), 1, Fixed.FromFloat(0.015), 0,
        // 大学补充科技
        Fixed.FromFloat(4), -1, Fixed.FromFloat(0.2),
        // 五文明城堡独特科技
        1, 1, 1, 2, 2,
        // 城堡通用科技
        Fixed.FromFloat(0.33), 2, 15, 1000, 0,
        // 攻城武器升级
        0, 0, 0, 0,
        // 翼骑兵最终阶
        0,
        // 市场进贡科技与市场贸易科技
        0, 0, Fixed.FromFloat(0.50), Fixed.FromFloat(1.0 / 3.0),
        // 护甲补齐三阶：每阶护甲 +1。
        1, 1,
        // 精锐独特单位升级
        0, 0, 0, 0, 0, 0,
        // 核心军事科技：血统 +20 生命；育种/步兵操练基础移速 +10%；拇指环冷却 -1；
        // 帕提亚战术近战护甲 +1；攻城工程师射程 +1 格；追踪视野 +2 格。
        20, Fixed.FromFloat(0.10), Fixed.FromFloat(0.10), -1,
        1, 1, Fixed.FromFloat(2),
    };

    /// <summary>
    /// 附加效果条目：主表每项科技只承载一条效果，锥形箭这类同时加攻击与射程的科技在这里补第二条。
    /// </summary>
    private readonly struct ExtraEffect
    {
        public readonly long Stat;
        public readonly long Target;
        public readonly long Amount;

        public ExtraEffect(long stat, long target, long amount)
        {
            Stat = stat;
            Target = target;
            Amount = amount;
        }
    }

    private static readonly ExtraEffect[][] TechExtraEffects = BuildExtraEffects();

    private static ExtraEffect[][] BuildExtraEffects()
    {
        var extra = new ExtraEffect[TechCount][];
        extra[TechFletching] = new[] { new ExtraEffect(StatRangeMax, TargetArcher, 1) };
        extra[TechDockCareening] = new[] { new ExtraEffect(StatArmorPierce, TargetShip, 1) };
        extra[TechWheelbarrow] = new[] { new ExtraEffect(StatCarryCapacity, TargetVillager, 3) };
        extra[TechHandCart] = new[] { new ExtraEffect(StatCarryCapacity, TargetVillager, 4) };
        // 拇指环：骑射手射速与弓兵同步提升。
        extra[TechThumbRing] = new[] { new ExtraEffect(StatCooldown, TargetCavalryArcher, -1) };
        // 帕提亚战术：骑射手远程护甲 +2，并对长枪兵家族追加 2 点攻击。
        extra[TechParthianTactics] = new[]
        {
            new ExtraEffect(StatArmorPierce, TargetCavalryArcher, 2),
            new ExtraEffect(StatBonusVsSpear, TargetCavalryArcher, 2),
        };
        // 攻城工程师：对建筑追加 20 点伤害，与主表的射程 +1 共同生效。
        extra[TechSiegeEngineers] = new[] { new ExtraEffect(StatBonusVsBuilding, TargetSiege, 20) };
        return extra;
    }

    /// <summary>
    /// 单个加成贡献：哪项科技贡献多少。用于把「按 stat/target 找加成」从全表扫描降为只遍历真正相关的科技。
    /// </summary>
    private readonly struct 科技加成贡献
    {
        public readonly long 科技编号;
        public readonly long 数值;

        public 科技加成贡献(long 科技编号, long 数值)
        {
            this.科技编号 = 科技编号;
            this.数值 = 数值;
        }
    }

    /// <summary>目标分类全部取值个数：TargetAll..TargetInfantryCavalry 连续编号 0..13。</summary>
    private const int 目标种类数 = 14;

    /// <summary>
    /// 预计算表：下标 = stat * 目标种类数 + target，值 = 命中该 (stat,target) 的 (科技编号,数值) 列表。
    /// 建表时已按 <see cref="TargetMatches"/> 把每项科技展开到它实际作用的全部目标分类，
    /// 因此运行时只需遍历这张小表并按研究位图判断是否已研究，不再扫描 105 项全表。
    /// 纯静态、确定性，不进入校验和与存档。
    /// </summary>
    private static readonly 科技加成贡献[][] 科技加成索引 = 构建科技加成索引();

    private static 科技加成贡献[][] 构建科技加成索引()
    {
        int 槽数 = (int)(StatCount * 目标种类数);
        var 列表 = new System.Collections.Generic.List<科技加成贡献>?[槽数];
        for (long 编号 = 0; 编号 < TechCount; 编号++)
        {
            long 主属性 = EffectStatOf(编号);
            if (主属性 >= 0 && 主属性 < StatCount)
            {
                long 主数值 = EffectAmountOf(编号);
                long 主目标 = EffectTargetOf(编号);
                for (int 请求目标 = 0; 请求目标 < 目标种类数; 请求目标++)
                {
                    if (TargetMatches(主目标, 请求目标))
                    {
                        追加贡献(列表, 主属性, 请求目标, 编号, 主数值);
                    }
                }
            }
            ExtraEffect[]? 附加 = TechExtraEffects[(int)编号];
            if (附加 == null)
            {
                continue;
            }
            foreach (ExtraEffect 效果 in 附加)
            {
                if (效果.Stat < 0 || 效果.Stat >= StatCount)
                {
                    continue;
                }
                for (int 请求目标 = 0; 请求目标 < 目标种类数; 请求目标++)
                {
                    if (TargetMatches(效果.Target, 请求目标))
                    {
                        追加贡献(列表, 效果.Stat, 请求目标, 编号, 效果.Amount);
                    }
                }
            }
        }
        var 索引 = new 科技加成贡献[槽数][];
        for (int 槽 = 0; 槽 < 槽数; 槽++)
        {
            索引[槽] = 列表[槽]?.ToArray() ?? System.Array.Empty<科技加成贡献>();
        }
        return 索引;
    }

    private static void 追加贡献(
        System.Collections.Generic.List<科技加成贡献>?[] 列表,
        long 属性, int 请求目标, long 编号, long 数值)
    {
        int 槽 = (int)(属性 * 目标种类数 + 请求目标);
        (列表[槽] ??= new System.Collections.Generic.List<科技加成贡献>())
            .Add(new 科技加成贡献(编号, 数值));
    }

    private static readonly long[] AgeFoodCost = { 0, 500, 800, 1000 };
    private static readonly long[] AgeGoldCost = { 0, 0, 200, 800 };
    private static readonly long[] AgeResearchTicks = { 0, 180, 240, 300 };

    private static readonly long[] TechFoodCost =
    {
        150, 100, 100,
        100, 150, 300, 450,
        125, 250,
        125, 350,
        230,
        300, 500,
        150,
        // 经济
        100, 150, 300,
        75, 125, 250,
        175, 300,
        100, 200, 100, 200,
        // 铁匠铺
        220, 275, 200, 300,
        100, 200, 100, 150, 150, 250,
        // 大学
        300, 175, 300, 100, 300, 200, 400,
        // 修道院
        200, 150, 150, 150, 250, 150, 200, 200, 250,
        // 攻城武器工厂
        300,
        // 塔升级
        100, 150, 200,
        // 骑射手升级
        200,
        // 文明独特科技
        200, 300, 250, 300,
        // 海军升级
        250, 400,
        // 码头经济科技
        250, 350, 300, 400,
        // 大学补充科技
        300, 200, 300,
        // 五文明城堡独特科技
        250, 250, 250, 300, 300,
        // 城堡通用科技
        300, 150, 250, 200, 100,
        // 攻城武器升级
        300, 500, 400, 800,
        // 翼骑兵最终阶
        400,
        // 市场进贡科技与市场贸易科技
        100, 200, 200, 300,
        // 护甲补齐三阶
        300, 200,
        // 精锐独特单位升级
        600, 600, 600, 600, 600, 600,
        // 核心军事科技
        100, 100, 100, 200, 150, 400, 75,
    };

    private static readonly long[] TechGoldCost =
    {
        0, 0, 50,
        40, 65, 100, 200,
        40, 100,
        75, 200,
        100,
        200, 350,
        100,
        // 经济
        0, 100, 200,
        0, 40, 100,
        0, 100,
        75, 150, 75, 150,
        // 铁匠铺
        120, 225, 100, 200,
        0, 100, 0, 100, 0, 150,
        // 大学
        175, 150, 200, 0, 200, 100, 300,
        // 修道院
        150, 100, 100, 100, 200, 100, 150, 150, 200,
        // 攻城武器工厂
        400,
        // 塔升级
        100, 150, 200,
        // 骑射手升级
        150,
        // 文明独特科技
        100, 200, 150, 250,
        // 海军升级
        150, 300,
        // 码头经济科技
        150, 200, 250, 300,
        // 大学补充科技
        100, 100, 200,
        // 五文明城堡独特科技
        150, 150, 200, 200, 250,
        // 城堡通用科技
        200, 50, 100, 250, 200,
        // 攻城武器升级
        0, 300, 300, 500,
        // 翼骑兵最终阶
        400,
        // 市场进贡科技与市场贸易科技
        100, 200, 200, 300,
        // 护甲补齐三阶
        200, 100,
        // 精锐独特单位升级
        400, 400, 400, 400, 400, 400,
        // 核心军事科技
        50, 0, 0, 100, 200, 300, 0,
    };

    private static readonly long[] TechResearchTicks =
    {
        90, 90, 120,
        100, 130, 160, 180,
        110, 150,
        120, 170,
        140,
        150, 180,
        120,
        // 经济
        60, 70, 80,
        60, 70, 80,
        75, 80,
        60, 75, 60, 75,
        // 铁匠铺
        100, 130, 100, 130,
        80, 100, 80, 100, 80, 110,
        // 大学
        120, 100, 130, 80, 120, 100, 140,
        // 修道院
        100, 90, 90, 90, 120, 90, 110, 110, 120,
        // 攻城武器工厂
        150,
        // 塔升级
        90, 110, 130,
        // 骑射手升级
        150,
        // 文明独特科技
        120, 150, 130, 160,
        // 海军升级
        150, 200,
        // 码头经济科技
        120, 150, 160, 180,
        // 大学补充科技
        100, 60, 100,
        // 五文明城堡独特科技
        130, 130, 140, 150, 150,
        // 城堡通用科技
        150, 100, 140, 160, 120,
        // 攻城武器升级
        150, 160, 160, 200,
        // 翼骑兵最终阶
        170,
        // 市场进贡科技与市场贸易科技
        100, 130, 150, 200,
        // 护甲补齐三阶
        130, 100,
        // 精锐独特单位升级
        120, 120, 120, 120, 120, 120,
        // 核心军事科技
        100, 80, 80, 120, 120, 150, 70,
    };

    private static readonly string[] TechDisplayNames =
    {
        "锻造", "鳞甲", "锥形箭",
        "装甲步兵", "长剑士", "双手剑士", "冠军剑士",
        "长戟兵", "戟兵",
        "弩手", "劲弩手",
        "精锐散兵",
        "重装骑士", "圣骑士",
        "轻骑兵",
        // 经济
        "双刃斧", "弓锯", "二人锯",
        "挽具", "重犁", "作物轮作",
        "手推车", "大粮车",
        "金矿开采", "矿井开采", "石矿开采", "露天石矿",
        // 铁匠铺
        "铸铁", "高炉", "锥头箭", "护腕",
        "锁甲", "板甲", "射手皮甲", "射手锁甲",
        "骑兵鳞甲", "骑兵板甲",
        // 大学
        "弹道学", "石匠", "建筑学", "城镇瞭望", "化学", "加热射击", "炮塔",
        // 修道院
        "救赎", "赎罪", "圣洁", "狂热", "信念", "草药", "神权", "启发", "印刷术",
        // 攻城武器工厂
        "重型弩炮",
        // 塔升级
        "警戒塔", "大型箭塔", "要塞",
        // 骑射手升级
        "重装骑射手",
        // 文明独特科技
        "民兵操练", "城防工事", "自耕农", "狼牙棒",
        // 海军升级
        "船体加固", "龙骨强化",
        // 码头经济科技
        "刺网", "倾覆维修", "干船坞", "造船匠",
        // 大学补充科技
        "城镇巡逻", "射击孔", "踏轮起重机",
        // 五文明城堡独特科技
        "胡须斧", "无政府状态", "操练", "铁壁", "后勤学",
        // 城堡通用科技
        "征兵", "纵火", "工兵", "加固工事", "间谍",
        // 攻城武器升级
        "装甲冲车", "攻城冲车", "中型投石车", "重型投石车",
        // 翼骑兵最终阶
        "翼骑兵",
        // 市场进贡科技与市场贸易科技
        "铸币", "银行", "商队", "行会",
        // 护甲补齐三阶
        "射手环甲", "骑兵锁子甲",
        // 精锐独特单位升级
        "精锐长弓兵", "精锐掷斧兵", "精锐近卫军", "精锐蒙古骑射手", "精锐条顿武士", "精锐甲胄骑兵",
        // 核心军事科技
        "血统", "育种", "步兵操练", "拇指环", "帕提亚战术", "攻城工程师", "追踪",
    };

    private static readonly string[] TechEffectTexts =
    {
        "步兵与近战骑兵近战攻击 +1。",
        "步兵近战护甲 +1。",
        "弓兵攻击 +1、射程 +1。",
        "剑士升级为装甲步兵。",
        "装甲步兵升级为长剑士。",
        "长剑士升级为双手剑士。",
        "双手剑士升级为冠军剑士。",
        "长枪兵升级为长戟兵。",
        "长戟兵升级为戟兵。",
        "弓兵升级为弩手。",
        "弩手升级为劲弩手。",
        "散兵升级为精锐散兵。",
        "骑士升级为重装骑士。",
        "重装骑士升级为圣骑士。",
        "侦察骑兵升级为轻骑兵。",
        // 经济
        "村民木材采集速度提升。",
        "村民木材采集速度进一步提升。",
        "村民木材采集速度大幅提升。",
        "农田食物储量 +75。",
        "农田食物储量 +125。",
        "农田食物储量 +175。",
        "手推车：村民移动速度提升、携带量 +3。",
        "大粮车：村民移动速度进一步提升、携带量 +4。",
        "村民金矿采集速度提升。",
        "村民金矿采集速度进一步提升。",
        "村民石矿采集速度提升。",
        "村民石矿采集速度进一步提升。",
        // 铁匠铺
        "步兵近战攻击 +1。",
        "步兵近战攻击 +2。",
        "弓兵攻击 +1。",
        "弓兵攻击 +1。",
        "步兵近战护甲 +1。",
        "步兵近战护甲 +1。",
        "弓兵远程护甲 +1。",
        "弓兵远程护甲 +1。",
        "骑兵近战护甲 +1。",
        "骑兵近战护甲 +1。",
        // 大学
        "弓兵弹道预判，箭矢飞行更快。",
        "建筑最大生命 +200。",
        "建筑最大生命 +300。",
        "建筑视野 +4。",
        "所有单位攻击 +1。",
        "建筑对船只攻击 +2。",
        "暂不可研究：本项目暂无火炮塔。",
        // 修道院
        "解锁僧侣招降敌方建筑。",
        "僧侣转化速度 +1。",
        "僧侣最大生命 +15。",
        "僧侣移动速度提升。",
        "僧侣转化抗性 +2。",
        "僧侣治疗速度 +2。",
        "僧侣转化速度 +1。",
        "僧侣转化速度 +1。",
        "僧侣转化速度 +1。",
        // 攻城武器工厂
        "弩炮升级为重型弩炮。",
        // 塔升级
        "箭塔升级为警戒塔。",
        "警戒塔升级为大型箭塔。",
        "大型箭塔升级为要塞。",
        // 骑射手升级
        "骑射手升级为重装骑射手。",
        // 文明独特科技
        "步兵近战攻击 +2（通用独特科技）。",
        "建筑最大生命 +500（通用独特科技）。",
        "弓兵射程 +1（不列颠独特科技）。",
        "弓兵攻击 +2（不列颠独特科技）。",
        // 海军升级
        "桨帆船升级为战船，火船升级为快速火船，爆破筏升级为爆破船。",
        "战船升级为盖伦，爆破船升级为重型爆破船。",
        // 码头经济科技
        "渔船捕鱼速度提升。",
        "舰船近战与远程护甲各 +1。",
        "舰船移动速度提升。",
        "船只造价降低。",
        // 大学补充科技
        "建筑视野 +4。",
        "箭塔与城堡可攻击贴身单位。",
        "村民建造速度 +20%。",
        // 五文明城堡独特科技
        "步兵射程 +1（法兰克独特科技）。",
        "步兵近战攻击 +1（哥特独特科技）。",
        "骑射手攻击 +1（蒙古独特科技）。",
        "步兵近战护甲 +2（条顿独特科技）。",
        "骑兵攻击 +2（拜占庭独特科技）。",
        // 城堡通用科技
        "军事单位训练速度大幅提升。",
        "步兵攻击建筑时造成额外伤害。",
        "村民攻击建筑时造成额外伤害。",
        "城堡最大生命 +1000。",
        "持续揭示敌方单位与建筑的位置。",
        // 攻城武器升级
        "冲车升级为装甲冲车。",
        "装甲冲车升级为攻城冲车。",
        "投石车升级为中型投石车。",
        "中型投石车升级为重型投石车。",
        // 翼骑兵最终阶
        "轻骑兵升级为翼骑兵。",
        // 市场进贡科技与市场贸易科技
        "进贡手续费由 30% 降至 20%。",
        "进贡手续费降至 0%。",
        "贸易车与贸易船移动速度 +50%。",
        "贸易到站黄金收益 +33%。",
        // 护甲补齐三阶
        "弓兵远程护甲 +1。",
        "骑兵近战护甲 +1。",
        // 精锐独特单位升级
        "长弓兵升级为精锐长弓兵。",
        "掷斧兵升级为精锐掷斧兵。",
        "近卫军升级为精锐近卫军。",
        "蒙古骑射手升级为精锐蒙古骑射手。",
        "条顿武士升级为精锐条顿武士。",
        "甲胄骑兵升级为精锐甲胄骑兵。",
        // 核心军事科技
        "骑兵最大生命 +20。",
        "骑兵移动速度 +10%。",
        "步兵移动速度 +10%。",
        "弓兵与骑射手射速提升（本作无命中率，仅加快射击）。",
        "骑射手近战护甲 +1、远程护甲 +2，对长枪兵附加伤害 +2。",
        "攻城武器射程 +1，对建筑附加伤害 +20。",
        "步兵与骑兵视野 +2。",
    };

    /// <summary>科技承载建筑：经济科技在对应采集营地/城镇中心，攻防在铁匠铺/马厩，大学与修道院各归其建筑。</summary>
    private static readonly long[] TechRequiredBuilding =
    {
        BuildingTypes.Blacksmith,
        BuildingTypes.Blacksmith,
        BuildingTypes.ArcheryRange,
        BuildingTypes.Barracks,
        BuildingTypes.Barracks,
        BuildingTypes.Barracks,
        BuildingTypes.Barracks,
        BuildingTypes.Barracks,
        BuildingTypes.Barracks,
        BuildingTypes.ArcheryRange,
        BuildingTypes.ArcheryRange,
        BuildingTypes.ArcheryRange,
        BuildingTypes.Stable,
        BuildingTypes.Stable,
        BuildingTypes.Stable,
        // 经济
        BuildingTypes.LumberCamp, BuildingTypes.LumberCamp, BuildingTypes.LumberCamp,
        BuildingTypes.Mill, BuildingTypes.Mill, BuildingTypes.Mill,
        BuildingTypes.TownCenter, BuildingTypes.TownCenter,
        BuildingTypes.MiningCamp, BuildingTypes.MiningCamp,
        BuildingTypes.MiningCamp, BuildingTypes.MiningCamp,
        // 铁匠铺
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        // 大学
        BuildingTypes.University, BuildingTypes.University, BuildingTypes.University,
        BuildingTypes.University, BuildingTypes.University, BuildingTypes.University,
        BuildingTypes.University,
        // 修道院
        BuildingTypes.Monastery, BuildingTypes.Monastery, BuildingTypes.Monastery,
        BuildingTypes.Monastery, BuildingTypes.Monastery, BuildingTypes.Monastery,
        BuildingTypes.Monastery, BuildingTypes.Monastery, BuildingTypes.Monastery,
        // 攻城武器工厂
        BuildingTypes.SiegeWorkshop,
        // 塔升级
        BuildingTypes.University, BuildingTypes.University, BuildingTypes.University,
        // 骑射手升级
        BuildingTypes.ArcheryRange,
        // 文明独特科技：城堡独特科技，承载建筑为城堡。
        BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle,
        // 海军升级：码头承载。
        BuildingTypes.Dock, BuildingTypes.Dock,
        // 码头经济科技：码头承载。
        BuildingTypes.Dock, BuildingTypes.Dock, BuildingTypes.Dock, BuildingTypes.Dock,
        // 大学补充科技：大学承载。
        BuildingTypes.University, BuildingTypes.University, BuildingTypes.University,
        // 五文明城堡独特科技：城堡承载。
        BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle,
        BuildingTypes.Castle, BuildingTypes.Castle,
        // 城堡通用科技：城堡承载。
        BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle,
        BuildingTypes.Castle, BuildingTypes.Castle,
        // 攻城武器升级：攻城武器工厂承载。
        BuildingTypes.SiegeWorkshop, BuildingTypes.SiegeWorkshop,
        BuildingTypes.SiegeWorkshop, BuildingTypes.SiegeWorkshop,
        // 翼骑兵最终阶：马厩承载。
        BuildingTypes.Stable,
        // 市场进贡科技与市场贸易科技：市场承载。
        BuildingTypes.Market, BuildingTypes.Market,
        BuildingTypes.Market, BuildingTypes.Market,
        // 护甲补齐三阶：铁匠铺承载。
        BuildingTypes.Blacksmith, BuildingTypes.Blacksmith,
        // 精锐独特单位升级：城堡承载。
        BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle,
        BuildingTypes.Castle, BuildingTypes.Castle, BuildingTypes.Castle,
        // 核心军事科技：血统/育种在马厩，步兵操练/追踪在兵营，拇指环/帕提亚战术在靶场，攻城工程师在大学。
        BuildingTypes.Stable, BuildingTypes.Stable,
        BuildingTypes.Barracks, BuildingTypes.ArcheryRange, BuildingTypes.ArcheryRange,
        BuildingTypes.University, BuildingTypes.Barracks,
    };

    private static readonly string[] AgeDisplayNames =
    {
        "黑暗时代",
        "封建时代",
        "城堡时代",
        "帝王时代",
    };

    public static bool IsValidAge(long age) => age >= AgeDark && age <= MaxAge;

    public static bool IsValidTech(long techId) => techId >= 0 && techId < TechCount;

    public static string TechName(long techId) =>
        IsValidTech(techId) ? TechDisplayNames[(int)techId] : "";

    public static string TechDescription(long techId) =>
        IsValidTech(techId) ? TechEffectTexts[(int)techId] : "";

    public static string AgeName(long age) => IsValidAge(age) ? AgeDisplayNames[(int)age] : "";

    /// <summary>
    /// 本文明是否可研究该科技：全局合法、不在该文明禁用清单内，且属于该文明（通用科技无归属限制）。
    /// </summary>
    public static bool IsAvailable(long civ, long techId) => CivilizationCatalog.IsTechEnabled(civ, techId);

    /// <summary>该科技所属文明：-1 表示通用科技，否则仅该文明可研究。</summary>
    public static long RequiredCiv(long techId) =>
        IsValidTech(techId) ? TechRequiredCiv[(int)techId] : -1;

    /// <summary>是否为文明独特科技（有明确所属文明）。</summary>
    public static bool IsCivUnique(long techId) => RequiredCiv(techId) >= 0;

    /// <summary>该科技所属文明名称；通用科技返回空串。</summary>
    public static string RequiredCivName(long techId)
    {
        long civ = RequiredCiv(techId);
        return civ >= 0 ? CivilizationCatalog.Name(civ) : "";
    }

    public static long RequiredAge(long techId) => TechRequiredAge[techId];

    public static long RequiredBuilding(long techId) => TechRequiredBuilding[techId];

    /// <summary>建筑在科技结算中的效果对象：城堡用专属对象，其余建筑用 TargetBuilding。</summary>
    public static long BuildingEffectTarget(long buildingType) =>
        buildingType == BuildingTypes.Castle ? TargetCastle : TargetBuilding;

    /// <summary>科技前置科技：塔升级、海军升级、攻城武器升级、进贡科技、护甲三阶与帕提亚战术必须逐级研究，其余科技无前置（返回 -1）。</summary>
    public static long PrerequisiteTech(long techId) => techId switch
    {
        TechLargeTower => TechWatchTower,
        TechKeep => TechLargeTower,
        TechTownPatrol => TechTownWatch,
        TechNavalHullUpgrade2 => TechNavalHullUpgrade1,
        TechSiegeRam => TechCappedRam,
        TechSiegeOnager => TechOnager,
        TechHussar => TechLightCavalry,
        TechBanking => TechCoinage,
        TechLeatherArcherArmor => TechPaddedArcherArmor,
        TechRingArcherArmor => TechLeatherArcherArmor,
        TechChainBardingArmor => TechScaleBardingArmor,
        TechPlateBardingArmor => TechChainBardingArmor,
        TechParthianTactics => TechThumbRing,
        _ => -1,
    };

    /// <summary>是否为塔升级科技：完成时需重写现存箭塔属性。</summary>
    public static bool IsTowerUpgrade(long techId) =>
        techId == TechWatchTower || techId == TechLargeTower || techId == TechKeep;

    /// <summary>按已研发科技位图推导塔等级：无科技为基础箭塔 0，最高为要塞 3。</summary>
    public static long TowerLevelFor(研究位图 researchMask)
    {
        if (IsResearched(researchMask, TechKeep))
        {
            return BuildingTypes.TowerLevelMax;
        }
        if (IsResearched(researchMask, TechLargeTower))
        {
            return 2;
        }
        return IsResearched(researchMask, TechWatchTower) ? 1 : 0;
    }

    /// <summary>读取玩家进度实体上的研究位图推导塔等级；无进度实体时按基础等级。</summary>
    public static long TeamTowerLevel(SimWorld world, long team)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return 0;
        }
        return TowerLevelFor(ReadResearch(world, entity));
    }

    /// <summary>该科技修改的属性；升级类科技返回 StatNone。</summary>
    public static long EffectStatOf(long techId) =>
        IsValidTech(techId) ? TechEffectStat[(int)techId] : StatNone;

    /// <summary>该科技效果作用的对象。</summary>
    public static long EffectTargetOf(long techId) =>
        IsValidTech(techId) ? TechEffectTarget[(int)techId] : TargetAll;

    /// <summary>该科技的效果数值（采集/移速为定点）。</summary>
    public static long EffectAmountOf(long techId) =>
        IsValidTech(techId) ? TechEffectAmount[(int)techId] : 0;

    /// <summary>目标分类的可读名称，供展示层列举文明定向加成。</summary>
    public static string TargetName(long target) => target switch
    {
        TargetAll => "全体",
        TargetInfantry => "步兵",
        TargetArcher => "弓兵",
        TargetCavalry => "骑兵",
        TargetSiege => "攻城武器",
        TargetVillager => "村民",
        TargetBuilding => "建筑",
        TargetMonk => "僧侣",
        TargetCavalryArcher => "骑射手",
        TargetMeleeInfantryCavalry => "近战步兵与骑兵",
        TargetShip => "作战船只",
        TargetFishingShip => "渔船",
        TargetCastle => "城堡",
        _ => "全体",
    };

    /// <summary>兵种对应的效果作用对象：攻城武器按兵种判定，其余按护甲类型。</summary>
    public static long TargetOfUnit(long unitType, long armorClass)
    {
        if (unitType == UnitDefs.BatteringRam
            || unitType == UnitDefs.CappedRam
            || unitType == UnitDefs.SiegeRam
            || unitType == UnitDefs.Mangonel
            || unitType == UnitDefs.Onager
            || unitType == UnitDefs.SiegeOnager
            || unitType == UnitDefs.Trebuchet
            || unitType == UnitDefs.Scorpion
            || unitType == UnitDefs.HeavyScorpion)
        {
            return TargetSiege;
        }
        return armorClass switch
        {
            UnitArmorClass.Archer => TargetArcher,
            UnitArmorClass.Cavalry => TargetCavalry,
            UnitArmorClass.CavalryArcher => TargetCavalryArcher,
            UnitArmorClass.Building => TargetBuilding,
            UnitArmorClass.Ship => TargetShip,
            _ => TargetInfantry,
        };
    }

    /// <summary>升到目标时代所需的上一时代已完成建筑数；黑暗升封建无建筑门槛。</summary>
    public static long RequiredBuildings(long targetAge) => targetAge >= AgeCastle ? 2 : 0;

    public static long AgeFoodCostOf(long targetAge) => AgeFoodCost[targetAge];

    public static long AgeGoldCostOf(long targetAge) => AgeGoldCost[targetAge];

    public static long AgeResearchTicksFor(long targetAge) => AgeResearchTicks[targetAge];

    public static long TechFoodCostOf(long techId) => TechFoodCost[techId];

    public static long TechGoldCostOf(long techId) => TechGoldCost[techId];

    public static long TechResearchTicksFor(long techId) => TechResearchTicks[techId];

    /// <summary>造船匠后船只按原价的此百分比计价；非船只与未研究时保持原价。</summary>
    public const long ShipwrightCostPercent = 80;

    /// <summary>按已研发科技结算某单位某资源造价：仅研究造船匠后的船只打折，其余原价。</summary>
    public static long UnitCostAmount(long unitType, long resourceKind, 研究位图 researchMask)
    {
        long cost = UnitDefs.Cost(unitType).AmountOf(resourceKind);
        if (!UnitDefs.IsWaterUnit(unitType) || !IsResearched(researchMask, TechDockShipwright))
        {
            return cost;
        }
        return cost * ShipwrightCostPercent / 100;
    }

    /// <summary>叠加文明造价折扣后某单位某资源的实际造价；百分比整数运算，禁止 float。</summary>
    public static long UnitCostAmount(
        long civ, long unitType, long resourceKind, 研究位图 researchMask)
    {
        long cost = UnitCostAmount(unitType, resourceKind, researchMask);
        if (cost == 0)
        {
            return 0;
        }
        long percent = CivilizationCatalog.UnitCostPercent(civ, unitType);
        return percent == 100 ? cost : cost * percent / 100;
    }

    public static 研究位图 ResearchBit(long techId) => 研究位图.位(techId);

    /// <summary>
    /// 全局禁用位图：这些科技保留 id 与位序以兼容存档/网络位图，但任何文明都不可研究。
    /// 炮塔无对应建筑与升级路径，禁用后不留下可研究却无玩法的死科技。
    /// </summary>
    public static readonly 研究位图 GloballyDisabledTechMask =
        ResearchBit(TechBombardTower);

    public static bool IsResearched(研究位图 researchMask, long techId) =>
        researchMask.含(techId);

    /// <summary>读取玩家进度实体，判断该队是否已研究某科技；无进度实体视为未研究。</summary>
    public static bool TeamResearched(SimWorld world, long team, long techId)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return false;
        }
        return IsResearched(ReadResearch(world, entity), techId);
    }

    /// <summary>从玩家进度实体读取两段研究位图。</summary>
    public static 研究位图 ReadResearch(SimWorld world, long entity) =>
        new(
            world.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Research),
            world.GetValue(entity, SimComponents.PlayerProgress, SimComponents.ResearchHigh));

    /// <summary>全局科技加成（只统计作用于所有对象的科技）。</summary>
    public static long TechBonus(研究位图 researchMask, long stat) =>
        TechBonus(researchMask, stat, TargetAll);

    /// <summary>该科技的效果条目总数；锥形箭为 2，其余为 1。</summary>
    public static long EffectCountOf(long techId)
    {
        if (!IsValidTech(techId))
        {
            return 0;
        }
        ExtraEffect[]? extra = TechExtraEffects[(int)techId];
        return 1 + (extra?.Length ?? 0);
    }

    /// <summary>按作用对象累计科技加成：TargetAll 的科技对任何对象都生效，组合目标按规则展开。</summary>
    public static long TechBonus(研究位图 researchMask, long stat, long target)
    {
        if (stat < 0 || stat >= StatCount || target < 0 || target >= 目标种类数)
        {
            return 逐项累计科技加成(researchMask, stat, target);
        }
        long bonus = 0;
        科技加成贡献[] 贡献列表 = 科技加成索引[(int)(stat * 目标种类数 + target)];
        for (int 下标 = 0; 下标 < 贡献列表.Length; 下标++)
        {
            科技加成贡献 贡献 = 贡献列表[下标];
            if (IsResearched(researchMask, 贡献.科技编号))
            {
                bonus += 贡献.数值;
            }
        }
        return bonus;
    }

    /// <summary>保留全表扫描作为索引范围外的兜底，语义与索引完全一致；自测用它逐值对拍。</summary>
    internal static long 逐项累计科技加成(研究位图 researchMask, long stat, long target)
    {
        long bonus = 0;
        for (long techId = 0; techId < TechCount; techId++)
        {
            if (!IsResearched(researchMask, techId))
            {
                continue;
            }
            if (EffectStatOf(techId) == stat && TargetMatches(EffectTargetOf(techId), target))
            {
                bonus += EffectAmountOf(techId);
            }
            ExtraEffect[]? extra = TechExtraEffects[(int)techId];
            if (extra == null)
            {
                continue;
            }
            foreach (ExtraEffect effect in extra)
            {
                if (effect.Stat == stat && TargetMatches(effect.Target, target))
                {
                    bonus += effect.Amount;
                }
            }
        }
        return bonus;
    }

    /// <summary>科技/文明目标是否作用于该对象：含全局、组合目标与骑射手按骑兵护甲归类的特例。</summary>
    public static bool TargetMatches(long techTarget, long unitTarget)
    {
        if (techTarget == TargetAll || techTarget == unitTarget)
        {
            return true;
        }
        if (techTarget == TargetCavalry && unitTarget == TargetCavalryArcher)
        {
            return true;
        }
        // 建筑类科技同样作用于城堡；城堡专属科技不反向扩散到其它建筑。
        if (techTarget == TargetBuilding && unitTarget == TargetCastle)
        {
            return true;
        }
        // 船只通用科技（护甲/移速）同样作用于渔船；渔船专属科技不反向扩散到作战舰。
        if (techTarget == TargetShip && unitTarget == TargetFishingShip)
        {
            return true;
        }
        return techTarget == TargetMeleeInfantryCavalry
            && (unitTarget == TargetInfantry || unitTarget == TargetCavalry)
            || techTarget == TargetInfantryCavalry
            && (unitTarget == TargetInfantry
                || unitTarget == TargetCavalry
                || unitTarget == TargetCavalryArcher);
    }

    /// <summary>升时代不提供任何单位属性加成，属性提升只来自具体科技。</summary>
    public static long EffectiveStat(研究位图 researchMask, long stat, long baseValue) =>
        baseValue + TechBonus(researchMask, stat);

    public static long EffectiveStatFor(
        研究位图 researchMask, long stat, long baseValue, long target) =>
        baseValue + TechBonus(researchMask, stat, target);

    /// <summary>不做目标分类时，把文明加成按全局目标（TargetAll）叠加。</summary>
    public static long EffectiveStat(
        long civ, 研究位图 researchMask, long stat, long baseValue) =>
        EffectiveStat(civ, researchMask, stat, baseValue, TargetAll);

    /// <summary>面向指定对象时叠加科技与该文明在同类目标上的加成。</summary>
    public static long EffectiveStat(
        long civ, 研究位图 researchMask, long stat, long baseValue, long target) =>
        EffectiveStatFor(researchMask, stat, baseValue, target)
        + CivilizationCatalog.StatBonus(civ, stat, target);

    /// <summary>只叠加目标科技加成；建筑落成时沿用它，新增建筑科技仍能立即生效。</summary>
    public static long TeamTechStat(
        SimWorld world, long team, long stat, long baseValue, long target)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return baseValue;
        }
        return baseValue + TechBonus(ReadResearch(world, entity), stat, target);
    }

    /// <summary>按玩家进度实体读取科技/文明后计算属性，供无 GameSim 引用的建筑系统使用。</summary>
    public static long TeamEffectiveStat(
        SimWorld world, long team, long stat, long baseValue, long target)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return baseValue;
        }
        long civ = world.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Civ);
        return EffectiveStat(civ, ReadResearch(world, entity), stat, baseValue, target);
    }
}
