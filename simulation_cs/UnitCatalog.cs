namespace AoeSim;

/// <summary>
/// 生产目录：补充 <see cref="UnitDefs"/> 未覆盖的生产端参数——耗时、队列上限与可造建筑。
/// 造价、人口与文明可用性直接复用 <see cref="UnitDefs"/>，不重复建模。
/// 训练入口只接受家族基础兵；升级等级在出生结算时按玩家当前研究位图解析。
/// </summary>
public static class UnitCatalog
{
    public const int QueueDepth = 5;

    public const long Villager = UnitDefs.Villager;
    public const long Swordsman = UnitDefs.Swordsman;
    public const long Spearman = UnitDefs.Spearman;
    public const long Archer = UnitDefs.Archer;
    public const long Knight = UnitDefs.Knight;
    public const long TransportShip = UnitDefs.TransportShip;
    public const long BatteringRam = UnitDefs.BatteringRam;
    public const long CappedRam = UnitDefs.CappedRam;
    public const long SiegeRam = UnitDefs.SiegeRam;
    public const long Mangonel = UnitDefs.Mangonel;
    public const long Onager = UnitDefs.Onager;
    public const long SiegeOnager = UnitDefs.SiegeOnager;
    public const long Trebuchet = UnitDefs.Trebuchet;
    public const long HandCannoneer = UnitDefs.HandCannoneer;
    public const long BombardCannon = UnitDefs.BombardCannon;
    public const long CannonGalleon = UnitDefs.CannonGalleon;
    public const long Scorpion = UnitDefs.Scorpion;
    public const long HeavyScorpion = UnitDefs.HeavyScorpion;
    public const long CavalryArcher = UnitDefs.CavalryArcher;
    public const long HeavyCavalryArcher = UnitDefs.HeavyCavalryArcher;
    public const long Monk = UnitDefs.Monk;
    public const long TradeCart = UnitDefs.TradeCart;
    public const long FishingShip = UnitDefs.FishingShip;
    public const long Warship = UnitDefs.Warship;
    public const long FireShip = UnitDefs.FireShip;
    public const long DemolitionShip = UnitDefs.DemolitionShip;
    public const long Petard = UnitDefs.Petard;
    public const long SiegeTower = UnitDefs.SiegeTower;
    public const long TradeShip = UnitDefs.TradeShip;

    public static bool 是否可训练(GameSim sim, long team, long buildingType, long unitType)
    {
        if (unitType == UnitDefs.Villager)
        {
            return buildingType == BuildingTypes.TownCenter;
        }
        if (unitType == UnitDefs.TransportShip
            || unitType == UnitDefs.FishingShip
            || unitType == UnitDefs.Warship
            || unitType == UnitDefs.FireShip
            || unitType == UnitDefs.DemolitionShip
            || unitType == UnitDefs.TradeShip
            || unitType == UnitDefs.CannonGalleon)
        {
            return buildingType == BuildingTypes.Dock
                && (!RequiresChemistry(unitType)
                    || sim.IsResearched(team, TechCatalog.TechChemistry));
        }
        if (unitType == UnitDefs.Monk)
        {
            return buildingType == BuildingTypes.Monastery;
        }
        if (unitType == UnitDefs.TradeCart)
        {
            return buildingType == BuildingTypes.Market;
        }
        long civ = sim.Civ(team);
        if (!UnitDefs.IsUnitAvailable(civ, unitType) || !UnitFamilies.IsTrainableBase(unitType))
        {
            return false;
        }
        if (RequiresChemistry(unitType) && !sim.IsResearched(team, TechCatalog.TechChemistry))
        {
            return false;
        }
        return buildingType switch
        {
            BuildingTypes.Barracks =>
                unitType == UnitDefs.Swordsman
                || unitType == UnitDefs.Spearman
                || (unitType == UnitDefs.Huskarl
                    && sim.IsResearched(team, TechCatalog.TechCivGothsAnarchy)),
            BuildingTypes.ArcheryRange =>
                unitType == UnitDefs.Archer
                || unitType == UnitDefs.Skirmisher
                || unitType == UnitDefs.CavalryArcher
                || unitType == UnitDefs.HandCannoneer,
            BuildingTypes.Stable =>
                unitType == UnitDefs.Knight
                || unitType == UnitDefs.Scout
                || unitType == UnitDefs.Camel,
            BuildingTypes.SiegeWorkshop =>
                unitType == UnitDefs.BatteringRam
                || unitType == UnitDefs.Mangonel
                || unitType == UnitDefs.Scorpion
                || unitType == UnitDefs.BombardCannon
                || unitType == UnitDefs.SiegeTower,
            BuildingTypes.Castle =>
                unitType == UnitDefs.Trebuchet
                || unitType == UnitDefs.Petard
                || unitType == CivilizationCatalog.UniqueUnit(civ),
            _ => false,
        };
    }

    /// <summary>火药兵种：研发化学后解锁，化学同时保留其既有属性加成。</summary>
    public static bool RequiresChemistry(long unitType) =>
        unitType == UnitDefs.HandCannoneer
        || unitType == UnitDefs.BombardCannon
        || unitType == UnitDefs.CannonGalleon;

    /// <summary>该队是否已满足该兵种的解锁前置。</summary>
    public static bool IsUnlocked(GameSim sim, long team, long unitType) =>
        !RequiresChemistry(unitType) || sim.IsResearched(team, TechCatalog.TechChemistry);

    /// <summary>
    /// 某类生产建筑在本文明下可训练的单位列表，顺序即界面按钮顺序。
    /// 与 <see cref="是否可训练"/> 同源，供表现层动态生成训练栏。
    /// </summary>
    public static long[] 建筑可训练单位(long buildingType, long civ) =>
        建筑可训练单位(buildingType, civ, 研究位图.空);

    /// <summary>按当前研究位图给出可训练列表：哥特研究无政府状态后兵营追加近卫军。</summary>
    public static long[] 建筑可训练单位(long buildingType, long civ, 研究位图 研究状态) =>
        buildingType switch
        {
            BuildingTypes.TownCenter => new[] { UnitDefs.Villager },
            BuildingTypes.Barracks => 兵营可训练单位(civ, 研究状态),
            BuildingTypes.ArcheryRange => new[]
            {
            UnitDefs.Archer, UnitDefs.Skirmisher, UnitDefs.CavalryArcher,
            UnitDefs.HandCannoneer,
        },
            BuildingTypes.Stable => new[] { UnitDefs.Scout, UnitDefs.Knight, UnitDefs.Camel },
            BuildingTypes.SiegeWorkshop => new[]
            {
            UnitDefs.BatteringRam, UnitDefs.Mangonel,
            UnitDefs.Scorpion, UnitDefs.BombardCannon,
            UnitDefs.SiegeTower,
        },
            BuildingTypes.Monastery => new[] { UnitDefs.Monk },
            BuildingTypes.Market => new[] { UnitDefs.TradeCart },
            BuildingTypes.Dock => new[]
            {
            UnitDefs.FishingShip, UnitDefs.Warship, UnitDefs.FireShip,
            UnitDefs.DemolitionShip, UnitDefs.TransportShip, UnitDefs.TradeShip,
            UnitDefs.CannonGalleon,
        },
            BuildingTypes.Castle => CastleUnitList(civ),
            _ => System.Array.Empty<long>(),
        };

    /// <summary>兵营列表：哥特研究无政府状态后追加近卫军，与 是否可训练 同源。</summary>
    private static long[] 兵营可训练单位(long civ, 研究位图 研究状态) =>
        civ == CivilizationCatalog.Goths
        && TechCatalog.IsResearched(研究状态, TechCatalog.TechCivGothsAnarchy)
            ? new[] { UnitDefs.Swordsman, UnitDefs.Spearman, UnitDefs.Huskarl }
            : new[] { UnitDefs.Swordsman, UnitDefs.Spearman };

    /// <summary>城堡可训练列表：投石机、破坏者与独特单位并存；通用文明无独特单位时省略该项。</summary>
    private static long[] CastleUnitList(long civ)
    {
        long unique = CivilizationCatalog.UniqueUnit(civ);
        return unique >= 0
            ? new[] { unique, UnitDefs.Trebuchet, UnitDefs.Petard }
            : new[] { UnitDefs.Trebuchet, UnitDefs.Petard };
    }

    public static long Ticks(long unitType) => unitType switch
    {
        UnitDefs.Villager => 25,
        UnitDefs.TransportShip => 40,
        UnitDefs.Swordsman => 21,
        UnitDefs.Spearman => 22,
        UnitDefs.Archer => 35,
        UnitDefs.Knight => 30,
        UnitDefs.Skirmisher => 34,
        UnitDefs.Scout => 28,
        UnitDefs.Hussar => 28,
        UnitDefs.Camel or UnitDefs.HeavyCamel => 32,
        UnitDefs.BatteringRam or UnitDefs.CappedRam or UnitDefs.SiegeRam => 36,
        UnitDefs.Mangonel or UnitDefs.Onager or UnitDefs.SiegeOnager => 40,
        UnitDefs.Trebuchet => 50,
        UnitDefs.Scorpion => 32,
        UnitDefs.HeavyScorpion => 32,
        UnitDefs.CavalryArcher => 34,
        UnitDefs.HeavyCavalryArcher => 34,
        UnitDefs.HandCannoneer => 34,
        UnitDefs.BombardCannon => 56,
        UnitDefs.CannonGalleon => 60,
        UnitDefs.Monk => 51,
        UnitDefs.TradeCart => 51,
        UnitDefs.FishingShip => 45,
        UnitDefs.Warship => 60,
        UnitDefs.FireShip => 45,
        UnitDefs.DemolitionShip => 45,
        UnitDefs.TradeShip => 50,
        UnitDefs.ThrowingAxeman => 36,
        UnitDefs.Huskarl => 34,
        UnitDefs.Mangudai => 38,
        UnitDefs.TeutonicKnight => 42,
        UnitDefs.Cataphract => 40,
        UnitDefs.Petard => 40,
        UnitDefs.SiegeTower => 40,
        _ => 35,
    };

    public static long Population(long unitType) => UnitDefs.PopulationCost(unitType);
}
