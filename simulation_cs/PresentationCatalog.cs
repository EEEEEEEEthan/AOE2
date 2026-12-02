namespace AoeSim;

/// <summary>
/// 表现层只读目录：实体种类、建筑/城门状态的数字与模型的唯一定义处。
/// GDScript 不再手抄这些常量与 .vox 路径，改经 GameBridge 暴露的接口读取。
/// </summary>
public static class PresentationCatalog
{
    /// <summary>实体种类默认模型：单位/村民/资源点/投放点与各特殊兵种各一件，其余种类回退到单位模型。</summary>
    public static string KindModelPath(long kind) => kind switch
    {
        EntityKind.Unit => "res://assets/vox/soldier.vox",
        EntityKind.Villager => "res://assets/vox/villager.vox",
        EntityKind.ResourceNode => "res://assets/vox/tree.vox",
        EntityKind.DropSite => "res://assets/vox/town_center.vox",
        EntityKind.Monk => "res://assets/vox/monk.vox",
        EntityKind.TradeCart => "res://assets/vox/trade_cart.vox",
        EntityKind.TransportShip => "res://assets/vox/transport_ship.vox",
        EntityKind.TradeShip => "res://assets/vox/trade_ship.vox",
        _ => "res://assets/vox/soldier.vox",
    };

    /// <summary>
    /// 每个兵种的专属模型路径。正编号对应 <see cref="UnitDefs"/> 的兵种表；
    /// 负编号是村民、船只等走专用生成入口的特殊单位。未登记的兵种回退长枪兵模型。
    /// </summary>
    public static string UnitModelPath(long unitType) => unitType switch
    {
        UnitDefs.Swordsman => "res://assets/vox/swordsman.vox",
        UnitDefs.Spearman => "res://assets/vox/spearman.vox",
        UnitDefs.Archer => "res://assets/vox/archer.vox",
        UnitDefs.Knight => "res://assets/vox/knight.vox",
        UnitDefs.Longbowman => "res://assets/vox/longbowman.vox",
        UnitDefs.ArmoredInfantry => "res://assets/vox/armored_infantry.vox",
        UnitDefs.LongSwordsman => "res://assets/vox/long_swordsman.vox",
        UnitDefs.TwoHandedSwordsman => "res://assets/vox/two_handed_swordsman.vox",
        UnitDefs.Champion => "res://assets/vox/champion.vox",
        UnitDefs.Pikeman => "res://assets/vox/pikeman.vox",
        UnitDefs.Halberdier => "res://assets/vox/halberdier.vox",
        UnitDefs.Crossbowman => "res://assets/vox/crossbowman.vox",
        UnitDefs.Arbalest => "res://assets/vox/arbalest.vox",
        UnitDefs.Skirmisher => "res://assets/vox/skirmisher.vox",
        UnitDefs.EliteSkirmisher => "res://assets/vox/elite_skirmisher.vox",
        UnitDefs.Scout => "res://assets/vox/scout.vox",
        UnitDefs.LightCavalry => "res://assets/vox/light_cavalry.vox",
        UnitDefs.Cavalier => "res://assets/vox/cavalier.vox",
        UnitDefs.Paladin => "res://assets/vox/paladin.vox",
        UnitDefs.Camel => "res://assets/vox/camel.vox",
        UnitDefs.BatteringRam => "res://assets/vox/battering_ram.vox",
        UnitDefs.Mangonel => "res://assets/vox/mangonel.vox",
        UnitDefs.Trebuchet => "res://assets/vox/trebuchet.vox",
        UnitDefs.HandCannoneer => "res://assets/vox/hand_cannoneer.vox",
        UnitDefs.BombardCannon => "res://assets/vox/bombard_cannon.vox",
        UnitDefs.CannonGalleon => "res://assets/vox/cannon_galleon.vox",
        UnitDefs.Scorpion => "res://assets/vox/scorpion.vox",
        UnitDefs.HeavyScorpion => "res://assets/vox/heavy_scorpion.vox",
        UnitDefs.CavalryArcher => "res://assets/vox/scout.vox",
        UnitDefs.HeavyCavalryArcher => "res://assets/vox/light_cavalry.vox",
        UnitDefs.Villager => "res://assets/vox/villager.vox",
        UnitDefs.TransportShip => "res://assets/vox/transport_ship.vox",
        UnitDefs.Monk => "res://assets/vox/monk.vox",
        UnitDefs.TradeCart => "res://assets/vox/trade_cart.vox",
        UnitDefs.FishingShip => "res://assets/vox/fishing_ship.vox",
        UnitDefs.Warship => "res://assets/vox/warship.vox",
        UnitDefs.TradeShip => "res://assets/vox/trade_ship.vox",
        UnitDefs.FireShip => "res://assets/vox/fire_ship.vox",
        UnitDefs.DemolitionShip => "res://assets/vox/demolition_ship.vox",
        _ => "res://assets/vox/spearman.vox",
    };

    /// <summary>兵种是否有专属模型，供表现层回退判断与测试遍历。</summary>
    public static bool HasUnitModel(long unitType) => UnitModelPath(unitType).Length > 0;

    /// <summary>已知兵种编号上界，供表现层遍历校验模型覆盖。</summary>
    public static long UnitTypeMaxKnown => UnitDefs.Count - 1;

    /// <summary>城门打开时的专属模型。</summary>
    public const string GateOpenModelPath = "res://assets/vox/gate_open.vox";

    /// <summary>
    /// 建筑类型对应的完工模型路径。未建模返回空串，由表现层走带建筑名的统一占位；
    /// 不允许把缺失类型复用成别的建筑模型（旧代码曾把 SiegeWorkshop 画成兵营）。
    /// </summary>
    public static string BuildingModelPath(long buildingType) => buildingType switch
    {
        BuildingTypes.TownCenter => "res://assets/vox/town_center_hall.vox",
        BuildingTypes.House => "res://assets/vox/house.vox",
        BuildingTypes.Barracks => "res://assets/vox/barracks.vox",
        BuildingTypes.Wall => "res://assets/vox/wall.vox",
        BuildingTypes.Tower => "res://assets/vox/tower.vox",
        BuildingTypes.Market => "res://assets/vox/market.vox",
        BuildingTypes.Farm => "res://assets/vox/farm.vox",
        BuildingTypes.Dock => "res://assets/vox/dock.vox",
        BuildingTypes.LumberCamp => "res://assets/vox/lumber_camp.vox",
        BuildingTypes.Mill => "res://assets/vox/mill.vox",
        BuildingTypes.MiningCamp => "res://assets/vox/mining_camp.vox",
        BuildingTypes.ArcheryRange => "res://assets/vox/archery_range.vox",
        BuildingTypes.Stable => "res://assets/vox/stable.vox",
        BuildingTypes.Blacksmith => "res://assets/vox/blacksmith.vox",
        BuildingTypes.Monastery => "res://assets/vox/monastery.vox",
        BuildingTypes.University => "res://assets/vox/university.vox",
        BuildingTypes.Castle => "res://assets/vox/castle.vox",
        BuildingTypes.SiegeWorkshop => "res://assets/vox/siege_workshop.vox",
        BuildingTypes.PalisadeWall => "res://assets/vox/palisade_wall.vox",
        BuildingTypes.Gate => "res://assets/vox/gate.vox",
        BuildingTypes.FortifiedWall => "res://assets/vox/fortified_wall.vox",
        BuildingTypes.Wonder => "res://assets/vox/wonder.vox",
        _ => "",
    };

    /// <summary>建筑是否有专属模型；无模型时表现层用带类型名的占位块，而不是灰方块。</summary>
    public static bool HasBuildingModel(long buildingType) => BuildingModelPath(buildingType).Length > 0;
}
