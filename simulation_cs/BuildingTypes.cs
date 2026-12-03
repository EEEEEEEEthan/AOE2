namespace AoeSim;

/// <summary>一期建筑类型表：占地、血量与施工耗时全部走固定整数，保证跨端一致。</summary>
public static class BuildingTypes
{
    public const long None = 0;
    public const long TownCenter = 1;
    public const long House = 2;
    public const long Barracks = 3;
    public const long Wall = 4;
    public const long Tower = 5;
    public const long Market = 6;
    public const long Farm = 7;
    public const long Dock = 8;
    public const long LumberCamp = 9;
    public const long Mill = 10;
    public const long MiningCamp = 11;
    public const long PalisadeWall = 12;
    public const long Gate = 13;
    public const long FortifiedWall = 14;
    public const long ArcheryRange = 15;
    public const long Stable = 16;
    public const long Blacksmith = 17;
    public const long Monastery = 18;
    public const long University = 19;
    public const long Castle = 20;
    public const long SiegeWorkshop = 21;
    public const long Wonder = 22;
    public const long FishTrap = 23;
    public const long Outpost = 24;

    /// <summary>已知建筑类型的上界，供放置菜单按区间枚举。</summary>
    public const long MaxKnown = Outpost;

    /// <summary>敌方核心建筑周边的禁建半径（格），表现层与模拟层共用此口径。</summary>
    public const int EnemyExclusionRadius = 8;

    /// <summary>会投射敌方禁建区的核心建筑：城镇中心与城堡。</summary>
    public static bool ProjectsEnemyExclusionZone(long type) =>
        type == TownCenter || type == Castle;

    /// <summary>
    /// 一块农田的基础食物节点总量（未研究农田科技时），对齐原作约 175；耗尽后需重播。
    /// 挽具/重犁/作物轮作在农田建成或重播时按科技叠加，见 <see cref="TechCatalog.StatFarmFoodAmount"/>。
    /// </summary>
    public const long FarmFoodAmount = 175;

    /// <summary>挽具对农田食物储量的加成，与其它农田科技叠加。</summary>
    public const long FarmFoodHorseCollarBonus = 75;

    /// <summary>重犁对农田食物储量的加成，与其它农田科技叠加。</summary>
    public const long FarmFoodHeavyPlowBonus = 125;

    /// <summary>作物轮作对农田食物储量的加成，与其它农田科技叠加。</summary>
    public const long FarmFoodCropRotationBonus = 175;

    /// <summary>一张捕鱼陷阱完工后挂载的食物节点总量，耗尽后需重新放置。</summary>
    public const long FishTrapFoodAmount = 250;

    /// <summary>空田手动重播消耗的木材。</summary>
    public const long FarmReseedCost = 60;

    /// <summary>修道院圣物槽每次产金的数量。</summary>
    public const long MonasteryGoldRate = 1;

    /// <summary>修道院圣物槽产金周期（tick）；每周期按存放圣物数量结算。</summary>
    public const long MonasteryGoldPeriod = 150;

    public static bool IsKnown(long type) => type >= TownCenter && type <= MaxKnown;

    /// <summary>军事建筑：小地图「军事建筑」定位按此分类循环。</summary>
    public static bool IsMilitary(long type) =>
        type == Barracks || type == Tower || type == ArcheryRange ||
        type == Stable || type == Castle || type == SiegeWorkshop;

    /// <summary>经济建筑：小地图「经济」视图高亮资源与经济建筑。</summary>
    public static bool IsEconomic(long type) =>
        type == TownCenter || type == House || type == Market || type == Farm ||
        type == Dock || type == LumberCamp || type == Mill || type == MiningCamp ||
        type == Blacksmith || type == Monastery || type == University
        || type == FishTrap || type == Outpost;

    /// <summary>建筑中文名，供科技树等只读界面展示分组；未知类型返回空串。</summary>
    public static string DisplayName(long type) => type switch
    {
        TownCenter => "城镇中心",
        House => "房屋",
        Barracks => "兵营",
        Wall => "石墙",
        Tower => "箭塔",
        Market => "市场",
        Farm => "农田",
        Dock => "码头",
        LumberCamp => "伐木场",
        Mill => "磨坊",
        MiningCamp => "采矿营",
        PalisadeWall => "木栅栏",
        Gate => "城门",
        FortifiedWall => "加固墙",
        ArcheryRange => "靶场",
        Stable => "马厩",
        Blacksmith => "铁匠铺",
        Monastery => "修道院",
        University => "大学",
        Castle => "城堡",
        SiegeWorkshop => "攻城武器工厂",
        Wonder => "奇观",
        FishTrap => "捕鱼陷阱",
        Outpost => "哨站",
        _ => "",
    };

    /// <summary>是否属于城墙体系（木栅栏/石墙/城门/加固墙），共享 1×1 占地与封闭语义。</summary>
    public static bool IsWallLike(long type) =>
        type == Wall || type == PalisadeWall || type == Gate || type == FortifiedWall;

    public static bool IsGate(long type) => type == Gate;

    /// <summary>建筑所属时代：升城堡/帝国时统计上一时代的已完成建筑数量。</summary>
    public static long AgeOf(long type) => type switch
    {
        TownCenter => TechCatalog.AgeDark,
        House => TechCatalog.AgeDark,
        Barracks => TechCatalog.AgeDark,
        Wall => TechCatalog.AgeFeudal,
        Tower => TechCatalog.AgeFeudal,
        Market => TechCatalog.AgeFeudal,
        Farm => TechCatalog.AgeDark,
        Dock => TechCatalog.AgeDark,
        LumberCamp => TechCatalog.AgeDark,
        Mill => TechCatalog.AgeDark,
        MiningCamp => TechCatalog.AgeDark,
        PalisadeWall => TechCatalog.AgeDark,
        Gate => TechCatalog.AgeFeudal,
        FortifiedWall => TechCatalog.AgeCastle,
        ArcheryRange => TechCatalog.AgeFeudal,
        Stable => TechCatalog.AgeFeudal,
        Blacksmith => TechCatalog.AgeFeudal,
        Monastery => TechCatalog.AgeCastle,
        University => TechCatalog.AgeCastle,
        Castle => TechCatalog.AgeCastle,
        SiegeWorkshop => TechCatalog.AgeCastle,
        Wonder => TechCatalog.AgeCastle,
        FishTrap => TechCatalog.AgeFeudal,
        Outpost => TechCatalog.AgeDark,
        _ => TechCatalog.AgeDark,
    };

    public static int SizeWidth(long type) => type switch
    {
        TownCenter => 4,
        House => 2,
        Barracks => 3,
        Wall => 1,
        Tower => 1,
        Market => 4,
        Farm => 3,
        Dock => 3,
        LumberCamp => 2,
        Mill => 2,
        MiningCamp => 2,
        PalisadeWall => 1,
        Gate => 1,
        FortifiedWall => 1,
        ArcheryRange => 3,
        Stable => 3,
        Blacksmith => 3,
        Monastery => 4,
        University => 4,
        Castle => 5,
        SiegeWorkshop => 3,
        Wonder => 5,
        FishTrap => 1,
        Outpost => 1,
        _ => 0,
    };

    public static int SizeHeight(long type) => type switch
    {
        TownCenter => 4,
        House => 2,
        Barracks => 3,
        Wall => 1,
        Tower => 1,
        Market => 3,
        Farm => 3,
        Dock => 3,
        LumberCamp => 2,
        Mill => 2,
        MiningCamp => 2,
        PalisadeWall => 1,
        Gate => 1,
        FortifiedWall => 1,
        ArcheryRange => 3,
        Stable => 3,
        Blacksmith => 3,
        Monastery => 4,
        University => 4,
        Castle => 5,
        SiegeWorkshop => 3,
        Wonder => 5,
        FishTrap => 1,
        Outpost => 1,
        _ => 0,
    };

    public static long MaxHp(long type) => type switch
    {
        TownCenter => 2400,
        House => 550,
        Barracks => 1200,
        Wall => 500,
        Tower => 1000,
        Market => 1500,
        Farm => 480,
        Dock => 1500,
        LumberCamp => 600,
        Mill => 600,
        MiningCamp => 600,
        PalisadeWall => 250,
        Gate => 800,
        FortifiedWall => 1200,
        ArcheryRange => 1500,
        Stable => 1500,
        Blacksmith => 1500,
        Monastery => 2100,
        University => 2100,
        Castle => 4800,
        SiegeWorkshop => 1500,
        Wonder => 4800,
        FishTrap => 250,
        Outpost => 500,
        _ => 0,
    };

    public static long BuildTicks(long type) => type switch
    {
        TownCenter => 240,
        House => 60,
        Barracks => 150,
        Wall => 24,
        Tower => 120,
        Market => 180,
        Farm => 90,
        Dock => 120,
        LumberCamp => 60,
        Mill => 60,
        MiningCamp => 60,
        PalisadeWall => 16,
        Gate => 48,
        FortifiedWall => 36,
        ArcheryRange => 150,
        Stable => 150,
        Blacksmith => 150,
        Monastery => 180,
        University => 180,
        Castle => 300,
        SiegeWorkshop => 150,
        Wonder => 600,
        FishTrap => 60,
        Outpost => 60,
        _ => 0,
    };

    /// <summary>完工后提供的人口上限：城镇中心与房屋提供，其余建筑不占人口额度。</summary>
    public static long PopulationCap(long type) => type switch
    {
        TownCenter => 5,
        House => 5,
        _ => 0,
    };

    /// <summary>按资源种类给出造价：城镇中心与塔含石料，城墙按石料计价。</summary>
    public static ResourceCost Cost(long type) => type switch
    {
        TownCenter => new ResourceCost(wood: 275, food: 0, gold: 0, stone: 100),
        House => new ResourceCost(wood: 25, food: 0, gold: 0, stone: 0),
        Barracks => new ResourceCost(wood: 175, food: 0, gold: 0, stone: 0),
        Wall => new ResourceCost(wood: 0, food: 0, gold: 0, stone: 5),
        Tower => new ResourceCost(wood: 25, food: 0, gold: 0, stone: 125),
        Market => new ResourceCost(wood: 175, food: 0, gold: 0, stone: 0),
        Farm => new ResourceCost(wood: 60, food: 0, gold: 0, stone: 0),
        Dock => new ResourceCost(wood: 150, food: 0, gold: 0, stone: 0),
        LumberCamp => new ResourceCost(wood: 100, food: 0, gold: 0, stone: 0),
        Mill => new ResourceCost(wood: 100, food: 0, gold: 0, stone: 0),
        MiningCamp => new ResourceCost(wood: 100, food: 0, gold: 0, stone: 0),
        PalisadeWall => new ResourceCost(wood: 3, food: 0, gold: 0, stone: 0),
        Gate => new ResourceCost(wood: 0, food: 0, gold: 0, stone: 30),
        FortifiedWall => new ResourceCost(wood: 0, food: 0, gold: 0, stone: 8),
        ArcheryRange => new ResourceCost(wood: 175, food: 0, gold: 0, stone: 0),
        Stable => new ResourceCost(wood: 175, food: 0, gold: 0, stone: 0),
        Blacksmith => new ResourceCost(wood: 150, food: 0, gold: 0, stone: 0),
        Monastery => new ResourceCost(wood: 175, food: 0, gold: 0, stone: 0),
        University => new ResourceCost(wood: 200, food: 0, gold: 0, stone: 0),
        Castle => new ResourceCost(wood: 0, food: 0, gold: 0, stone: 650),
        SiegeWorkshop => new ResourceCost(wood: 200, food: 0, gold: 0, stone: 0),
        Wonder => new ResourceCost(wood: 1000, food: 0, gold: 1000, stone: 1000),
        FishTrap => new ResourceCost(wood: 100, food: 0, gold: 0, stone: 0),
        Outpost => new ResourceCost(wood: 25, food: 0, gold: 0, stone: 5),
        _ => default,
    };

    /// <summary>
    /// 建筑自身的基础视野半径（格）：哨站作为早期预警建筑显著高于普通建筑，
    /// 其余建筑沿用 <see cref="GameSim.DefaultSightTiles"/>，科技加成在其上叠加。
    /// </summary>
    public static double SightTiles(long type) =>
        type == Outpost ? 10.0 : GameSim.DefaultSightTiles;

    /// <summary>
    /// 完工后挂载的投放能力位掩码：城镇中心收全部资源，伐木场只收木材，磨坊只收食物，
    /// 采矿营收金、石。0 表示该建筑不提供投放点。
    /// </summary>
    public static long DropMask(long type) => type switch
    {
        TownCenter => 0b1111,
        Dock => 0b1111,
        LumberCamp => 1L << (int)GameSim.ResourceWood,
        Mill => 1L << (int)GameSim.ResourceFood,
        MiningCamp => (1L << (int)GameSim.ResourceGold) | (1L << (int)GameSim.ResourceStone),
        _ => 0,
    };

    public static bool ProvidesDropSite(long type) => DropMask(type) != 0;

    /// <summary>只有城镇中心、塔楼与城堡可驻军，后者也承担城镇警钟的召集目标。</summary>
    public static bool IsGarrisonable(long type) =>
        type == TownCenter || type == Tower || type == Castle;

    /// <summary>驻军容量：城镇中心 15、塔楼 5、城堡 20，与占地的规模一致。</summary>
    public static long GarrisonCapacity(long type) => type switch
    {
        TownCenter => 15,
        Tower => 5,
        Castle => 20,
        _ => 0,
    };

    /// <summary>无驻军时的基础攻击射程（格）：城镇中心 6、塔楼 8、城堡 8。</summary>
    public static long AttackRange(long type) => type switch
    {
        TownCenter => 6,
        Tower => 8,
        Castle => 8,
        _ => 0,
    };

    public static long AttackDamage(long type) => type switch
    {
        TownCenter => 3,
        Tower => 5,
        Castle => 11,
        _ => 0,
    };

    public static long AttackCooldown(long type) => type switch
    {
        TownCenter => 12,
        Tower => 8,
        Castle => 8,
        _ => 0,
    };

    /// <summary>塔等级上限：0 箭塔 → 1 警戒塔 → 2 大型箭塔 → 3 要塞。</summary>
    public const long TowerLevelMax = 3;

    /// <summary>塔等级对应的显示名；超界按最高等级返回。</summary>
    public static string TowerDisplayName(long level) => level switch
    {
        <= 0 => "箭塔",
        1 => "警戒塔",
        2 => "大型箭塔",
        _ => "要塞",
    };

    /// <summary>塔在某等级下的基础血量；等级越高越耐打。</summary>
    public static long TowerMaxHp(long level) => level switch
    {
        <= 0 => 1000,
        1 => 1500,
        2 => 2000,
        _ => 2500,
    };

    /// <summary>塔在某等级下的基础攻击力。</summary>
    public static long TowerAttackDamage(long level) => level switch
    {
        <= 0 => 5,
        1 => 6,
        2 => 7,
        _ => 8,
    };

    /// <summary>塔在某等级下的基础射程（格）。</summary>
    public static long TowerAttackRange(long level) => level switch
    {
        <= 0 => 8,
        1 => 8,
        2 => 9,
        _ => 10,
    };

    /// <summary>塔在某等级下的基础攻击冷却。</summary>
    public static long TowerAttackCooldown(long level) => 8;

    /// <summary>塔在某等级下的驻军容量；要塞可多驻 1 人。</summary>
    public static long TowerGarrisonCapacity(long level) => level >= TowerLevelMax ? 6 : 5;
}

/// <summary>一项建筑造价，按资源种类分列；数量为 0 表示不消耗该资源。</summary>
public readonly struct ResourceCost
{
    public ResourceCost(long wood, long food, long gold, long stone)
    {
        Wood = wood;
        Food = food;
        Gold = gold;
        Stone = stone;
    }

    public long Wood { get; }
    public long Food { get; }
    public long Gold { get; }
    public long Stone { get; }

    public long AmountOf(long resourceKind) => resourceKind switch
    {
        GameSim.ResourceWood => Wood,
        GameSim.ResourceFood => Food,
        GameSim.ResourceGold => Gold,
        GameSim.ResourceStone => Stone,
        _ => 0,
    };
}
