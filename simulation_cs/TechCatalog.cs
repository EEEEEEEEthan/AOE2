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
    // 58/59 原为通用文明的虚构独特科技，已保留编号占位并加入全局禁用位图（AOE-412），
    // 任何文明都不可研究、也不出现在界面；不列颠为「自耕农」「狼牙棒」两门原作城堡科技。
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

    // 五文明独特科技（AOE-220）：法兰克/哥特/蒙古/条顿/拜占庭各一门，
    // 承载建筑为城堡，RequiredCiv 指向所属文明。法兰克/哥特为城堡时代，蒙古/条顿/拜占庭为帝王时代。
    // 追加在末尾，不改旧 id。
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

    // 精锐独特单位（AOE-252）：各文明在城堡把基础独特单位升为精锐形态，仅所属文明可研究。
    // 帝王时代方可研究（与原作一致）。追加在末尾、不改旧 id。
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

    // 骆驼兵线（AOE-318）：骆驼兵升级为重装骆驼，帝王时代由马厩研究。追加在末尾、不改旧 id。
    public const long TechHeavyCamel = 105;

    // 修道院反制科技（AOE-319）：异端邪说让己方被招降单位当场死亡而非易主，建筑不受影响。
    // 追加在末尾、不改旧 id。
    public const long TechHeresy = 106;

    // 市场科技「制图学」（AOE-320）：封建时代由市场研究，研究后同队玩家共享视野。
    // 无属性效果，仅作为视野系统判定的研究标记；追加在末尾、不改旧 id。
    public const long TechCartography = 107;

    // 城镇中心经济科技「织布机」（AOE-190）：黑暗时代、由城镇中心研究，村民 +最大生命、
    // +1 近战护甲、+1 远程护甲；主效果承载生命，两条护甲走附加效果。追加在末尾、不改旧 id。
    public const long 科技织布机 = 108;

    // 五文明第二门城堡独特科技（AOE-408）：法兰克/哥特/蒙古/条顿/拜占庭各补一门原作科技，
    // 承载建筑为城堡，RequiredCiv 指向所属文明。希腊火为城堡时代，其余为帝王时代。
    // 追加在末尾，不改旧 id。
    public const long 科技法兰克骑士精神 = 109;
    public const long 科技哥特灌注 = 110;
    public const long 科技蒙古游牧 = 111;
    public const long 科技条顿城垛 = 112;
    public const long 科技拜占庭希腊火 = 113;

    public const long TechCount = 114;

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
    // 对步兵附加伤害（整数），后勤学供甲胄骑兵追加克制。
    public const long 属性对步兵额外伤害 = 25;
    // 僧侣招降射程加成（定点格数），独立于治疗与圣物交互的 RangeSq。
    public const long 属性招降射程 = 26;
    // 训练速度百分比加成（定点比例，+100% 即耗时减半），按生产建筑分类作用于训练耗时。
    public const long 属性训练速度百分比 = 27;
    public const long StatCount = 28;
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
    // 城堡单独归类：加固工事只作用于城堡，不扩散到其它建筑；建筑类科技仍经 科技目标匹配 作用到城堡。
    public const long TargetCastle = 12;
    // 步兵与骑兵（含骑射手）的组合目标，供追踪这类不加弓兵/攻城/建筑的视野科技使用。
    public const long TargetInfantryCavalry = 13;
    // 箭塔单独归类：自耕农的箭塔攻击只作用箭塔，建筑通用科技仍经科技目标匹配生效。
    public const long 目标箭塔 = 14;
    // 掷斧兵家族单独归类：胡须斧只给掷斧兵与精锐掷斧兵加射程，不扩散到其它步兵。
    public const long 目标掷斧兵 = 15;
    // 甲胄骑兵家族单独归类：后勤学只作用于甲胄骑兵与精锐甲胄骑兵。
    public const long 目标甲胄骑兵 = 16;
    // 火船家族单独归类：希腊火只强化火船与快速火船，不扩散到其它作战舰。
    public const long 目标火船 = 17;
    // 生产建筑训练目标：按承载训练的建筑区分速度加成，马厩与兵营各占一类。
    public const long 目标马厩训练 = 18;
    public const long 目标兵营训练 = 19;
    // 弓兵与骑射手（含散兵）的组合目标，供锥形箭的射程效果使用，不扩散到建筑。
    public const long 目标弓兵与骑射手 = 20;
    // 弓兵、骑射手与防御建筑的组合目标，供箭术攻击科技（锥形箭/锥头箭/护腕）使用。
    public const long 目标弓兵与骑射手及建筑 = 21;
    // 火药兵种附加标签：化学仅强化火枪手、火炮、炮船，兵种主归类保持不变。
    public const long 目标火药 = 22;
    // 靶场训练目标：不列颠团队加成按靶场工作速度作用于靶场训练。
    public const long 目标靶场训练 = 23;
    // 目标分类全部取值个数：TargetAll..目标靶场训练 连续编号 0..23。
    public const long 效果目标总数 = 24;

    /// <summary>内嵌科技表，按科技 id 索引；数据在 数据/科技表.json，代码只保留规则方法。</summary>
    private static readonly 科技记录[] 科技记录表 = 载入科技记录();

    private static 科技记录[] 载入科技记录()
    {
        科技记录[] 记录 = 目录数据.读取科技表();
        if (记录.Length != TechCount)
        {
            throw new System.InvalidOperationException(
                $"科技条数 {记录.Length} 与 TechCount {TechCount} 不一致");
        }
        for (int 下标 = 0; 下标 < 记录.Length; 下标++)
        {
            科技记录 条目 = 记录[下标];
            if (条目.编号 != 下标)
            {
                throw new System.InvalidOperationException($"科技编号错位：{条目.编号} != {下标}");
            }
            if (条目.时代 < AgeDark || 条目.时代 > MaxAge)
            {
                throw new System.InvalidOperationException($"科技 {下标} 时代越界");
            }
            if (条目.承载建筑 < BuildingTypes.TownCenter || 条目.承载建筑 > BuildingTypes.MaxKnown)
            {
                throw new System.InvalidOperationException($"科技 {下标} 承载建筑未知");
            }
            if (条目.文明 < -1 || 条目.文明 >= CivilizationCatalog.Count)
            {
                throw new System.InvalidOperationException($"科技 {下标} 文明越界");
            }
            if (条目.食物 < 0 || 条目.黄金 < 0 || 条目.研究耗时 <= 0)
            {
                throw new System.InvalidOperationException($"科技 {下标} 造价或耗时不合法");
            }
            if (条目.效果属性 < StatNone || 条目.效果属性 >= StatCount)
            {
                throw new System.InvalidOperationException($"科技 {下标} 效果属性越界");
            }
            if (条目.效果对象 < TargetAll || 条目.效果对象 >= 效果目标总数)
            {
                throw new System.InvalidOperationException($"科技 {下标} 效果对象越界");
            }
            if (条目.名称.Length == 0 || 条目.说明.Length == 0)
            {
                throw new System.InvalidOperationException($"科技 {下标} 缺少名称或说明");
            }
            foreach (科技效果记录 附加 in 条目.效果条目)
            {
                if (附加.效果属性 < 0 || 附加.效果属性 >= StatCount
                    || 附加.效果对象 < TargetAll || 附加.效果对象 >= 效果目标总数)
                {
                    throw new System.InvalidOperationException($"科技 {下标} 附加效果越界");
                }
            }
        }
        return 记录;
    }

    /// <summary>
    /// 附加效果条目：主表每项科技只承载一条效果，锥形箭这类同时加攻击与射程的科技在这里补第二条。
    /// </summary>
    internal readonly struct ExtraEffect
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

    internal static readonly ExtraEffect[][] TechExtraEffects = 构建附加效果();

    private static ExtraEffect[][] 构建附加效果()
    {
        var 表 = new ExtraEffect[TechCount][];
        for (int 下标 = 0; 下标 < TechCount; 下标++)
        {
            科技效果记录[] 条目 = 科技记录表[下标].效果条目;
            var 效果 = new ExtraEffect[条目.Length];
            for (int 序 = 0; 序 < 条目.Length; 序++)
            {
                效果[序] = new ExtraEffect(条目[序].效果属性, 条目[序].效果对象, 条目[序].效果数值);
            }
            表[下标] = 效果;
        }
        return 表;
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

    /// <summary>目标分类全部取值个数：TargetAll..目标靶场训练 连续编号 0..23。</summary>
    private const int 目标种类数 = (int)效果目标总数;

    /// <summary>
    /// 预计算表：下标 = stat * 目标种类数 + target，值 = 命中该 (stat,target) 的 (科技编号,数值) 列表。
    /// 建表时已按 <see cref="科技目标匹配"/> 把每项科技展开到它实际作用的全部目标分类，
    /// 因此运行时只需遍历这张小表并按研究位图判断是否已研究，不再扫描 106 项全表。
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
                    if (科技目标匹配(主目标, 请求目标))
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
                    if (科技目标匹配(效果.Target, 请求目标))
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

    /// <summary>
    /// 专属对象索引：只收「效果对象恰为该目标」的科技，不含 TargetAll 与组合目标等放宽匹配，
    /// 供火药附加标签这类必须精确命中的查询使用，避免与主归类重复累计全局科技。
    /// </summary>
    private static readonly 科技加成贡献[][] 科技专属对象索引 = 构建科技专属对象索引();

    private static 科技加成贡献[][] 构建科技专属对象索引()
    {
        int 槽数 = (int)(StatCount * 目标种类数);
        var 列表 = new System.Collections.Generic.List<科技加成贡献>?[槽数];
        for (long 编号 = 0; 编号 < TechCount; 编号++)
        {
            long 主属性 = EffectStatOf(编号);
            long 主目标 = EffectTargetOf(编号);
            if (主属性 >= 0 && 主属性 < StatCount && 主目标 >= 0 && 主目标 < 目标种类数)
            {
                追加贡献(列表, 主属性, (int)主目标, 编号, EffectAmountOf(编号));
            }
            ExtraEffect[]? 附加 = TechExtraEffects[(int)编号];
            if (附加 == null)
            {
                continue;
            }
            foreach (ExtraEffect 效果 in 附加)
            {
                if (效果.Stat >= 0 && 效果.Stat < StatCount
                    && 效果.Target >= 0 && 效果.Target < 目标种类数)
                {
                    追加贡献(列表, 效果.Stat, (int)效果.Target, 编号, 效果.Amount);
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

    private static readonly long[] AgeFoodCost = { 0, 500, 800, 1000 };
    private static readonly long[] AgeGoldCost = { 0, 0, 200, 800 };
    private static readonly long[] AgeResearchTicks = { 0, 180, 240, 300 };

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
        IsValidTech(techId) ? 科技记录表[(int)techId].名称 : "";

    public static string TechDescription(long techId) =>
        IsValidTech(techId) ? 科技记录表[(int)techId].说明 : "";

    public static string AgeName(long age) => IsValidAge(age) ? AgeDisplayNames[(int)age] : "";

    /// <summary>
    /// 本文明是否可研究该科技：全局合法、不在该文明禁用清单内，且属于该文明（通用科技无归属限制）。
    /// </summary>
    public static bool IsAvailable(long civ, long techId, bool 全科技 = false) =>
        CivilizationCatalog.IsTechEnabled(civ, techId, 全科技);

    /// <summary>该科技所属文明：-1 表示通用科技，否则仅该文明可研究。</summary>
    public static long RequiredCiv(long techId) =>
        IsValidTech(techId) ? 科技记录表[(int)techId].文明 : -1;

    /// <summary>是否为文明独特科技（有明确所属文明）。</summary>
    public static bool IsCivUnique(long techId) => RequiredCiv(techId) >= 0;

    /// <summary>该科技所属文明名称；通用科技返回空串。</summary>
    public static string RequiredCivName(long techId)
    {
        long civ = RequiredCiv(techId);
        return civ >= 0 ? CivilizationCatalog.Name(civ) : "";
    }

    public static long RequiredAge(long techId) => 科技记录表[(int)techId].时代;

    public static long RequiredBuilding(long techId) => 科技记录表[(int)techId].承载建筑;

    /// <summary>建筑在科技结算中的效果对象：箭塔、城堡用专属对象，其余建筑归为通用建筑。</summary>
    public static long 建筑效果对象(long 建筑类型) => 建筑类型 switch
    {
        BuildingTypes.Castle => TargetCastle,
        BuildingTypes.Tower => 目标箭塔,
        _ => TargetBuilding,
    };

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
        IsValidTech(techId) ? 科技记录表[(int)techId].效果属性 : StatNone;

    /// <summary>该科技效果作用的对象。</summary>
    public static long EffectTargetOf(long techId) =>
        IsValidTech(techId) ? 科技记录表[(int)techId].效果对象 : TargetAll;

    /// <summary>该科技的效果数值（采集/移速为定点）。</summary>
    public static long EffectAmountOf(long techId) =>
        IsValidTech(techId) ? 科技记录表[(int)techId].效果数值 : 0;

    /// <summary>所有采集速度类科技：木/食/金/石各自独立结算，不再共用单一速率。</summary>
    private static readonly long[] 采集科技列表 =
    {
        TechDoubleBitAxe,
        TechBowSaw,
        TechTwoManSaw,
        TechGoldMining,
        TechGoldShaftMining,
        TechStoneMining,
        TechStoneShaftMining,
        TechDockGillnets,
    };

    /// <summary>采集科技作用的资源种类（0..3），未知返回 -1。</summary>
    public static long 采集科技资源种类(long 科技编号) => 科技编号 switch
    {
        TechDoubleBitAxe or TechBowSaw or TechTwoManSaw => GameSim.ResourceWood,
        TechGoldMining or TechGoldShaftMining => GameSim.ResourceGold,
        TechStoneMining or TechStoneShaftMining => GameSim.ResourceStone,
        TechDockGillnets => GameSim.ResourceFood,
        _ => -1,
    };

    /// <summary>按资源种类累计采集速度科技加成（定点），只统计作用于该资源且匹配目标的科技。</summary>
    public static long 科技采集速率加成(研究位图 研究进度位图, long 资源种类, long 作用对象)
    {
        if (资源种类 < 0 || 资源种类 > 3)
        {
            return 0;
        }
        long 加成 = 0;
        for (int 下标 = 0; 下标 < 采集科技列表.Length; 下标++)
        {
            long 科技编号 = 采集科技列表[下标];
            if (!IsResearched(研究进度位图, 科技编号) || 采集科技资源种类(科技编号) != 资源种类)
            {
                continue;
            }
            if (EffectStatOf(科技编号) == StatGatherRate
                && 科技目标匹配(EffectTargetOf(科技编号), 作用对象))
            {
                加成 += EffectAmountOf(科技编号);
            }
            ExtraEffect[]? 附加效果 = TechExtraEffects[(int)科技编号];
            if (附加效果 == null)
            {
                continue;
            }
            foreach (ExtraEffect 附加项 in 附加效果)
            {
                if (附加项.Stat == StatGatherRate && 科技目标匹配(附加项.Target, 作用对象))
                {
                    加成 += 附加项.Amount;
                }
            }
        }
        return 加成;
    }

    /// <summary>叠加文明加成后的分资源采集速度加成；文明加成无资源区分，视为对四种资源同时生效。</summary>
    public static long 有效采集速率加成(
        long 文明, 研究位图 研究进度位图, long 资源种类, long 作用对象) =>
        科技采集速率加成(研究进度位图, 资源种类, 作用对象)
        + CivilizationCatalog.StatBonus(文明, StatGatherRate, 作用对象);

    /// <summary>目标分类的可读名称，供展示层列举文明定向加成。</summary>
    public static string 效果对象名称(long 对象) => 对象 switch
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
        目标箭塔 => "箭塔",
        目标掷斧兵 => "掷斧兵",
        目标甲胄骑兵 => "甲胄骑兵",
        目标火船 => "火船",
        目标马厩训练 => "马厩训练",
        目标兵营训练 => "兵营训练",
        目标靶场训练 => "靶场训练",
        目标弓兵与骑射手 => "弓兵与骑射手",
        目标弓兵与骑射手及建筑 => "弓兵、骑射手与建筑",
        目标火药 => "火药单位",
        _ => "全体",
    };

    /// <summary>生产建筑对应的训练速度目标分类；非军事生产建筑返回 -1。</summary>
    public static long 训练建筑目标(long 建筑类型) => 建筑类型 switch
    {
        BuildingTypes.Stable => 目标马厩训练,
        BuildingTypes.Barracks => 目标兵营训练,
        BuildingTypes.ArcheryRange => 目标靶场训练,
        _ => -1,
    };

    /// <summary>火药兵种名单：化学仅强化这三类兵种，不复用也不覆盖它们原本的护甲/攻城归类。</summary>
    public static bool 是否火药兵种(long 兵种) =>
        兵种 == UnitDefs.HandCannoneer
        || 兵种 == UnitDefs.BombardCannon
        || 兵种 == UnitDefs.CannonGalleon;

    /// <summary>兵种对应的效果作用对象：攻城武器按兵种判定，特殊家族单独归类，其余按护甲类型。</summary>
    public static long 兵种效果对象(long 兵种, long 护甲类型)
    {
        if (兵种 == UnitDefs.HandCannoneer)
        {
            return TargetArcher;
        }
        if (兵种 == UnitDefs.BombardCannon)
        {
            return TargetSiege;
        }
        if (兵种 == UnitDefs.CannonGalleon)
        {
            return TargetShip;
        }
        if (兵种 == UnitDefs.BatteringRam
            || 兵种 == UnitDefs.CappedRam
            || 兵种 == UnitDefs.SiegeRam
            || 兵种 == UnitDefs.Mangonel
            || 兵种 == UnitDefs.Onager
            || 兵种 == UnitDefs.SiegeOnager
            || 兵种 == UnitDefs.Trebuchet
            || 兵种 == UnitDefs.Scorpion
            || 兵种 == UnitDefs.HeavyScorpion
            || 兵种 == UnitDefs.SiegeTower)
        {
            return TargetSiege;
        }
        if (兵种 == UnitDefs.FireShip || 兵种 == UnitDefs.FastFireShip)
        {
            return 目标火船;
        }
        long 家族 = UnitFamilies.FamilyOf(兵种);
        if (家族 == UnitFamilies.UniqueThrowingAxeman)
        {
            return 目标掷斧兵;
        }
        if (家族 == UnitFamilies.UniqueCataphract)
        {
            return 目标甲胄骑兵;
        }
        return 护甲类型 switch
        {
            UnitArmorClass.Archer => TargetArcher,
            UnitArmorClass.Cavalry => TargetCavalry,
            UnitArmorClass.CavalryArcher => TargetCavalryArcher,
            UnitArmorClass.Building => TargetBuilding,
            UnitArmorClass.Ship => TargetShip,
            _ => TargetInfantry,
        };
    }

    /// <summary>升到目标时代所需的上一时代已完成建筑数：封建及以后各需 2 座上一时代建筑。</summary>
    public static long 升时代所需建筑数(long targetAge) => targetAge >= AgeFeudal ? 2 : 0;

    public static long AgeFoodCostOf(long targetAge) => AgeFoodCost[targetAge];

    public static long AgeGoldCostOf(long targetAge) => AgeGoldCost[targetAge];

    public static long AgeResearchTicksFor(long targetAge) => AgeResearchTicks[targetAge];

    public static long TechFoodCostOf(long techId) => 科技记录表[(int)techId].食物;

    public static long TechGoldCostOf(long techId) => 科技记录表[(int)techId].黄金;

    public static long TechResearchTicksFor(long techId) => 科技记录表[(int)techId].研究耗时;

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
    /// 炮塔无对应建筑与升级路径，禁用后不留下可研究却无玩法的死科技；
    /// 58/59 为已移除的通用文明虚构独特科技，占位保留但全局禁用（AOE-412）。
    /// </summary>
    public static readonly 研究位图 GloballyDisabledTechMask =
        ResearchBit(TechBombardTower)
        | ResearchBit(TechCivGenericMilitiaDrill)
        | ResearchBit(TechCivGenericFortifiedVillage);

    /// <summary>该科技是否被全局禁用（所有文明均不可研究，界面隐藏）。</summary>
    public static bool 是否全局禁用(long techId) => GloballyDisabledTechMask.含(techId);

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

    /// <summary>
    /// 队伍内是否已有任一成员研究该科技。研究进度按玩家存储，制图学这类队伍共享科技
    /// 需要跨队员聚合，不能只看单个玩家。
    /// </summary>
    public static bool AnyTeamMemberResearched(
        SimWorld world, TeamAlliance teams, long team, long techId)
    {
        if (team < 0)
        {
            return false;
        }
        for (int player = 0; player < teams.PlayerCount; player++)
        {
            if (teams.TeamOf(player) != team)
            {
                continue;
            }
            if (world.TryGetPlayerEntity(SimComponents.PlayerProgress, player, out long entity)
                && IsResearched(ReadResearch(world, entity), techId))
            {
                return true;
            }
        }
        return false;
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
            if (EffectStatOf(techId) == stat && 科技目标匹配(EffectTargetOf(techId), target))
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
                if (effect.Stat == stat && 科技目标匹配(effect.Target, target))
                {
                    bonus += effect.Amount;
                }
            }
        }
        return bonus;
    }

    /// <summary>科技/文明目标是否作用于该对象：含全局、组合目标与骑射手按骑兵护甲归类的特例。</summary>
    public static bool 科技目标匹配(long 科技对象, long 兵种对象)
    {
        if (科技对象 == TargetAll || 科技对象 == 兵种对象)
        {
            return true;
        }
        if (科技对象 == TargetCavalry
            && (兵种对象 == TargetCavalryArcher || 兵种对象 == 目标甲胄骑兵))
        {
            return true;
        }
        // 步兵通用科技同样作用于掷斧兵；掷斧兵专属科技不反向扩散到其它步兵。
        if (科技对象 == TargetInfantry && 兵种对象 == 目标掷斧兵)
        {
            return true;
        }
        // 建筑类科技同样作用于箭塔与城堡；箭塔/城堡专属科技不反向扩散到其它建筑。
        if (科技对象 == TargetBuilding
            && (兵种对象 == TargetCastle || 兵种对象 == 目标箭塔))
        {
            return true;
        }
        // 船只通用科技（护甲/移速）同样作用于渔船与火船；专属科技不反向扩散到其它舰船。
        if (科技对象 == TargetShip
            && (兵种对象 == TargetFishingShip || 兵种对象 == 目标火船))
        {
            return true;
        }
        if (科技对象 == 目标弓兵与骑射手)
        {
            return 兵种对象 == TargetArcher || 兵种对象 == TargetCavalryArcher;
        }
        if (科技对象 == 目标弓兵与骑射手及建筑)
        {
            return 兵种对象 == TargetArcher
                || 兵种对象 == TargetCavalryArcher
                || 兵种对象 == TargetBuilding
                || 兵种对象 == TargetCastle
                || 兵种对象 == 目标箭塔;
        }
        return 科技对象 == TargetMeleeInfantryCavalry
            && (兵种对象 == TargetInfantry
                || 兵种对象 == TargetCavalry
                || 兵种对象 == 目标掷斧兵
                || 兵种对象 == 目标甲胄骑兵)
            || 科技对象 == TargetInfantryCavalry
            && (兵种对象 == TargetInfantry
                || 兵种对象 == TargetCavalry
                || 兵种对象 == TargetCavalryArcher
                || 兵种对象 == 目标掷斧兵
                || 兵种对象 == 目标甲胄骑兵);
    }

    /// <summary>
    /// 仅累计效果对象恰为该目标的科技（不走 TargetAll 扩散）；
    /// 火药附加标签必须用它，否则会与主归类里的全体科技重复叠加。
    /// </summary>
    public static long 专属对象科技加成(研究位图 researchMask, long stat, long target)
    {
        if (stat < 0 || stat >= StatCount || target < 0 || target >= 目标种类数)
        {
            return 逐项专属对象科技加成(researchMask, stat, target);
        }
        long bonus = 0;
        科技加成贡献[] 贡献列表 = 科技专属对象索引[(int)(stat * 目标种类数 + target)];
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

    private static long 逐项专属对象科技加成(研究位图 researchMask, long stat, long target)
    {
        long bonus = 0;
        for (long techId = 0; techId < TechCount; techId++)
        {
            if (!IsResearched(researchMask, techId))
            {
                continue;
            }
            if (EffectStatOf(techId) == stat && EffectTargetOf(techId) == target)
            {
                bonus += EffectAmountOf(techId);
            }
            ExtraEffect[]? 附加 = TechExtraEffects[(int)techId];
            if (附加 == null)
            {
                continue;
            }
            foreach (ExtraEffect 效果 in 附加)
            {
                if (效果.Stat == stat && 效果.Target == target)
                {
                    bonus += 效果.Amount;
                }
            }
        }
        return bonus;
    }

    /// <summary>按兵种口径累计科技加成：主归类之外，火药兵种额外叠加火药标签科技。</summary>
    public static long 兵种科技加成(研究位图 researchMask, long stat, long 兵种, long 护甲类型) =>
        兵种科技加成ForTarget(researchMask, stat, 兵种效果对象(兵种, 护甲类型), 兵种);

    /// <summary>已知兵种主归类时累计科技加成：主归类 + 火药附加标签。</summary>
    public static long 兵种科技加成ForTarget(
        研究位图 researchMask, long stat, long target, long 兵种)
    {
        long bonus = TechBonus(researchMask, stat, target);
        if (是否火药兵种(兵种))
        {
            bonus += 专属对象科技加成(researchMask, stat, 目标火药);
        }
        return bonus;
    }

    /// <summary>
    /// 兵种属性 = 基础 + 主归类的科技/文明加成 + 火药标签的科技加成；
    /// 火枪手仍吃弓兵科技，火炮仍吃攻城武器科技，化学只通过火药标签追加。
    /// </summary>
    public static long 兵种属性(
        long civ, 研究位图 researchMask, long stat, long baseValue, long 兵种, long 护甲类型) =>
        兵种属性ForTarget(
            civ, researchMask, stat, baseValue, 兵种效果对象(兵种, 护甲类型), 兵种);

    /// <summary>已知兵种主归类时计算兵种属性。</summary>
    public static long 兵种属性ForTarget(
        long civ, 研究位图 researchMask, long stat, long baseValue, long target, long 兵种) =>
        EffectiveStat(civ, researchMask, stat, baseValue, target)
        + (是否火药兵种(兵种) ? 专属对象科技加成(researchMask, stat, 目标火药) : 0);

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

    /// <summary>按兵种口径读取队伍科技加成，供战斗/生产/视野等无 GameSim 引用处使用。</summary>
    public static long TeamTechStatForUnit(
        SimWorld world, long team, long stat, long baseValue, long 兵种, long 护甲类型)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return baseValue;
        }
        return baseValue + 兵种科技加成(ReadResearch(world, entity), stat, 兵种, 护甲类型);
    }

    /// <summary>按兵种口径读取科技与文明加成后的属性。</summary>
    public static long TeamEffectiveStatForUnit(
        SimWorld world, long team, long stat, long baseValue, long 兵种, long 护甲类型)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return baseValue;
        }
        long civ = world.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Civ);
        return 兵种属性(civ, ReadResearch(world, entity), stat, baseValue, 兵种, 护甲类型);
    }
}
