using System;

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
    public const long PalisadeGate = 25;
    public const long BombardTower = 26;

    /// <summary>已知建筑类型的上界，供放置菜单按区间枚举。</summary>
    public const long MaxKnown = BombardTower;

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

    /// <summary>内嵌数据表载入的建筑记录，按编号索引；编号 0 为空占位。</summary>
    private static readonly 建筑记录?[] 记录表 = 载入记录();

    private static 建筑记录?[] 载入记录()
    {
        建筑记录[] 记录 = 目录数据.读取建筑表();
        var 表 = new 建筑记录?[MaxKnown + 1];
        foreach (建筑记录 条目 in 记录)
        {
            if (条目.编号 < TownCenter || 条目.编号 > MaxKnown)
            {
                throw new InvalidOperationException($"建筑编号越界：{条目.编号}");
            }
            if (表[条目.编号] != null)
            {
                throw new InvalidOperationException($"建筑编号重复：{条目.编号}");
            }
            if (条目.宽 <= 0 || 条目.高 <= 0 || 条目.最大生命 <= 0 || 条目.建造耗时 <= 0)
            {
                throw new InvalidOperationException($"建筑 {条目.编号} 的占地/血量/耗时不合法");
            }
            if (条目.木材 < 0 || 条目.食物 < 0 || 条目.黄金 < 0 || 条目.石料 < 0)
            {
                throw new InvalidOperationException($"建筑 {条目.编号} 造价为负");
            }
            if (条目.近战护甲 < 0 || 条目.远程护甲 < 0 || 条目.攻城护甲 < 0)
            {
                throw new InvalidOperationException($"建筑 {条目.编号} 护甲为负");
            }
            if (条目.时代 < 0 || 条目.时代 > TechCatalog.MaxAge || 条目.名称.Length == 0)
            {
                throw new InvalidOperationException($"建筑 {条目.编号} 的时代或名称不合法");
            }
            if (条目.攻击射程 > 0 && 条目.视野 < 条目.攻击射程)
            {
                throw new InvalidOperationException($"建筑 {条目.编号} 的视野小于攻击射程");
            }
            表[条目.编号] = 条目;
        }
        for (long 编号 = TownCenter; 编号 <= MaxKnown; 编号++)
        {
            if (表[编号] == null)
            {
                throw new InvalidOperationException($"建筑编号缺失：{编号}");
            }
        }
        return 表;
    }

    private static 建筑记录? 查询(long type) =>
        type >= TownCenter && type <= MaxKnown ? 记录表[type] : null;

    public static bool IsKnown(long type) => type >= TownCenter && type <= MaxKnown;

    /// <summary>军事建筑：小地图「军事建筑」定位按此分类循环。</summary>
    public static bool IsMilitary(long type) =>
        type == Barracks || type == Tower || type == BombardTower || type == ArcheryRange ||
        type == Stable || type == Castle || type == SiegeWorkshop;

    /// <summary>经济建筑：小地图「经济」视图高亮资源与经济建筑。</summary>
    public static bool IsEconomic(long type) =>
        type == TownCenter || type == House || type == Market || type == Farm ||
        type == Dock || type == LumberCamp || type == Mill || type == MiningCamp ||
        type == Blacksmith || type == Monastery || type == University
        || type == FishTrap || type == Outpost;

    /// <summary>建筑中文名，供科技树等只读界面展示分组；未知类型返回空串。</summary>
    public static string DisplayName(long type) => 查询(type)?.名称 ?? "";

    /// <summary>是否属于城墙体系（木栅栏/石墙/城门/木栅栏门/加固墙），共享 1×1 占地与封闭语义。</summary>
    public static bool IsWallLike(long type) =>
        type == Wall || type == PalisadeWall || type == Gate
        || type == PalisadeGate || type == FortifiedWall;

    /// <summary>是否为可开关的城门：石制城门与木栅栏城门共用同一套三态逻辑。</summary>
    public static bool IsGate(long type) => type == Gate || type == PalisadeGate;

    /// <summary>建筑所属时代：升封建/城堡/帝国时统计上一时代的已完成建筑数量。</summary>
    public static long AgeOf(long type) => 查询(type)?.时代 ?? TechCatalog.AgeDark;

    /// <summary>
    /// 是否计入升时代所需的上一时代建筑数，与原作一致：城镇中心、房屋、农田与城墙体系不计，
    /// 其余功能建筑（兵营、磨坊、伐木场、采矿营、码头等）各计一座，避免靠围城墙凑数。
    /// </summary>
    public static bool 是否计入升时代建筑(long type) =>
        IsKnown(type) && type != TownCenter && type != House && type != Farm
        && !IsWallLike(type);

    public static int SizeWidth(long type) => 查询(type)?.宽 ?? 0;

    public static int SizeHeight(long type) => 查询(type)?.高 ?? 0;

    public static long MaxHp(long type) => 查询(type)?.最大生命 ?? 0;

    public static long BuildTicks(long type) => 查询(type)?.建造耗时 ?? 0;

    /// <summary>完工后提供的人口上限：城镇中心与房屋提供，其余建筑不占人口额度。</summary>
    public static long PopulationCap(long type) => 查询(type)?.人口上限 ?? 0;

    /// <summary>按资源种类给出造价：城镇中心与塔含石料，城墙按石料计价。</summary>
    public static ResourceCost Cost(long type)
    {
        建筑记录? 条目 = 查询(type);
        return 条目 == null
            ? default
            : new ResourceCost(条目.木材, 条目.食物, 条目.黄金, 条目.石料);
    }

    /// <summary>
    /// 建筑自身的基础视野半径（格）：防御建筑覆盖其射程，经济与军事建筑按类型区分，
    /// 哨站作为早期预警建筑最高；未知类型沿用 <see cref="GameSim.DefaultSightTiles"/>，科技加成在其上叠加。
    /// </summary>
    public static double SightTiles(long type) => 查询(type)?.视野 ?? GameSim.DefaultSightTiles;

    /// <summary>
    /// 完工后挂载的投放能力位掩码：城镇中心收全部资源，伐木场只收木材，磨坊只收食物，
    /// 采矿营收金、石。0 表示该建筑不提供投放点。
    /// </summary>
    public static long DropMask(long type) => 查询(type)?.投放掩码 ?? 0;

    public static bool ProvidesDropSite(long type) => DropMask(type) != 0;

    /// <summary>只有城镇中心、塔楼、火炮塔与城堡可驻军，后者也承担城镇警钟的召集目标。</summary>
    public static bool IsGarrisonable(long type) =>
        type == TownCenter || type == Tower || type == BombardTower || type == Castle;

    /// <summary>火炮塔对船只的额外伤害（整数），在护甲与兵种克制之外单独叠加。</summary>
    public const long BombardTowerBonusVsShip = 40;

    /// <summary>
    /// 建筑解锁所需科技：火炮塔需先研究大学科技「炮塔」，其余建筑无科技门槛（返回 -1）。
    /// </summary>
    public static long RequiresTech(long type) =>
        type == BombardTower ? TechCatalog.TechBombardTower : -1;

    /// <summary>该队是否已满足建筑的科技解锁条件；无科技门槛直接放行。</summary>
    public static bool TechUnlocked(SimWorld world, long team, long type)
    {
        long requiredTech = RequiresTech(type);
        return requiredTech < 0 || TechCatalog.TeamResearched(world, team, requiredTech);
    }

    /// <summary>驻军是否按人数追加齐射箭矢：火炮塔按原作只提供驻军庇护，不追加箭矢。</summary>
    public static bool 驻军追加箭矢(long type) => type != BombardTower;

    /// <summary>驻军容量：城镇中心 15、塔楼 5、城堡 20，与占地的规模一致。</summary>
    public static long GarrisonCapacity(long type) => 查询(type)?.驻军容量 ?? 0;

    /// <summary>无驻军时的基础攻击射程（格）：城镇中心 6、塔楼 8、城堡 8。</summary>
    public static long AttackRange(long type) => 查询(type)?.攻击射程 ?? 0;

    public static long AttackDamage(long type) => 查询(type)?.攻击力 ?? 0;

    public static long AttackCooldown(long type) => 查询(type)?.攻击冷却 ?? 0;

    /// <summary>
    /// 建筑护甲：按攻击类型取对应列。建筑没有 Combat 组件，统一从建筑物表读取；
    /// 近战 <see cref="CombatSystem"/> 与远程 <see cref="ProjectileSystem"/> 共用此入口，
    /// 避免两处各自对建筑判零。
    /// </summary>
    public static long Armor(long type, long attackClass) => attackClass switch
    {
        UnitAttackClass.Pierce => 查询(type)?.远程护甲 ?? 0,
        UnitAttackClass.Siege => 查询(type)?.攻城护甲 ?? 0,
        _ => 查询(type)?.近战护甲 ?? 0,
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
