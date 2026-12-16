using AoeSim;

namespace AOE2Framework;

/// <summary>
/// 表现层只读目录：实体种类、建筑/城门状态的数字与模型的唯一定义处。
/// GDScript 不再手抄这些常量与 .vox 路径，改经 GameBridge 暴露的接口读取。
/// </summary>
public static class PresentationCatalog
{
    /// <summary>实体种类默认模型：单位/村民/资源点/投放点/野生动物与各特殊兵种各一件，其余种类回退到单位模型。</summary>
    public static string KindModelPath(long kind) => kind switch
    {
        EntityKind.Unit => "res://assets/vox/士兵.vox",
        EntityKind.Villager => "res://assets/vox/村民.vox",
        EntityKind.ResourceNode => "res://assets/vox/树.vox",
        EntityKind.DropSite => "res://assets/vox/城镇中心投放.vox",
        EntityKind.Monk => "res://assets/vox/僧侣.vox",
        EntityKind.HuntingAnimal => "res://assets/vox/羊.vox",
        EntityKind.TradeCart => "res://assets/vox/贸易车.vox",
        EntityKind.TransportShip => "res://assets/vox/运输船.vox",
        EntityKind.TradeShip => "res://assets/vox/贸易船.vox",
        _ => "res://assets/vox/士兵.vox",
    };

    /// <summary>
    /// 每个兵种的专属模型路径。正编号对应 <see cref="UnitDefs"/> 的兵种表；
    /// 负编号是村民、船只等走专用生成入口的特殊单位。未登记的兵种回退长枪兵模型。
    /// </summary>
    public static string UnitModelPath(long unitType) => unitType switch
    {
        UnitDefs.Swordsman => "res://assets/vox/剑士.vox",
        UnitDefs.Spearman => "res://assets/vox/长枪兵.vox",
        UnitDefs.Archer => "res://assets/vox/弓兵.vox",
        UnitDefs.Knight => "res://assets/vox/骑士.vox",
        UnitDefs.Longbowman => "res://assets/vox/长弓兵.vox",
        UnitDefs.ArmoredInfantry => "res://assets/vox/武装步兵.vox",
        UnitDefs.LongSwordsman => "res://assets/vox/长剑士.vox",
        UnitDefs.TwoHandedSwordsman => "res://assets/vox/双手剑士.vox",
        UnitDefs.Champion => "res://assets/vox/冠军剑士.vox",
        UnitDefs.Pikeman => "res://assets/vox/长矛兵.vox",
        UnitDefs.Halberdier => "res://assets/vox/戟兵.vox",
        UnitDefs.Crossbowman => "res://assets/vox/弩兵.vox",
        UnitDefs.Arbalest => "res://assets/vox/强弩兵.vox",
        UnitDefs.Skirmisher => "res://assets/vox/散兵.vox",
        UnitDefs.EliteSkirmisher => "res://assets/vox/精锐散兵.vox",
        UnitDefs.Scout => "res://assets/vox/侦察骑兵.vox",
        UnitDefs.LightCavalry => "res://assets/vox/轻骑兵.vox",
        UnitDefs.Hussar => "res://assets/vox/轻骑兵.vox",
        UnitDefs.Cavalier => "res://assets/vox/骑兵.vox",
        UnitDefs.Paladin => "res://assets/vox/圣骑士.vox",
        UnitDefs.Camel => "res://assets/vox/骆驼兵.vox",
        UnitDefs.HeavyCamel => "res://assets/vox/骆驼兵.vox",
        UnitDefs.BatteringRam => "res://assets/vox/冲车.vox",
        UnitDefs.CappedRam => "res://assets/vox/冲车.vox",
        UnitDefs.SiegeRam => "res://assets/vox/冲车.vox",
        UnitDefs.Mangonel => "res://assets/vox/投石车.vox",
        UnitDefs.Onager => "res://assets/vox/投石车.vox",
        UnitDefs.SiegeOnager => "res://assets/vox/投石车.vox",
        UnitDefs.Trebuchet => "res://assets/vox/投石机.vox",
        UnitDefs.SiegeTower => "res://assets/vox/攻城塔.vox",
        UnitDefs.HandCannoneer => "res://assets/vox/火枪手.vox",
        UnitDefs.BombardCannon => "res://assets/vox/火炮.vox",
        UnitDefs.CannonGalleon => "res://assets/vox/炮船.vox",
        UnitDefs.Scorpion => "res://assets/vox/弩炮.vox",
        UnitDefs.HeavyScorpion => "res://assets/vox/弩炮.vox",
        UnitDefs.CavalryArcher => "res://assets/vox/骑射手.vox",
        UnitDefs.HeavyCavalryArcher => "res://assets/vox/重装骑射手.vox",
        UnitDefs.Villager => "res://assets/vox/村民.vox",
        UnitDefs.TransportShip => "res://assets/vox/运输船.vox",
        UnitDefs.Monk => "res://assets/vox/僧侣.vox",
        UnitDefs.TradeCart => "res://assets/vox/贸易车.vox",
        UnitDefs.FishingShip => "res://assets/vox/渔船.vox",
        UnitDefs.Warship => "res://assets/vox/战舰.vox",
        UnitDefs.TradeShip => "res://assets/vox/贸易船.vox",
        UnitDefs.FireShip => "res://assets/vox/喷火船.vox",
        UnitDefs.DemolitionShip => "res://assets/vox/爆破船.vox",
        UnitDefs.WarGalley => "res://assets/vox/战舰.vox",
        UnitDefs.Galleon => "res://assets/vox/战舰.vox",
        UnitDefs.FastFireShip => "res://assets/vox/喷火船.vox",
        UnitDefs.DemolitionShipUpgraded => "res://assets/vox/爆破船.vox",
        UnitDefs.HeavyDemolitionShip => "res://assets/vox/爆破船.vox",
        UnitDefs.ThrowingAxeman => "res://assets/vox/弓兵.vox",
        UnitDefs.Huskarl => "res://assets/vox/剑士.vox",
        UnitDefs.Mangudai => "res://assets/vox/骑射手.vox",
        UnitDefs.TeutonicKnight => "res://assets/vox/冠军剑士.vox",
        UnitDefs.Cataphract => "res://assets/vox/骑士.vox",
        UnitDefs.EliteLongbowman => "res://assets/vox/长弓兵.vox",
        UnitDefs.EliteThrowingAxeman => "res://assets/vox/弓兵.vox",
        UnitDefs.EliteHuskarl => "res://assets/vox/剑士.vox",
        UnitDefs.EliteMangudai => "res://assets/vox/骑射手.vox",
        UnitDefs.EliteTeutonicKnight => "res://assets/vox/冠军剑士.vox",
        UnitDefs.EliteCataphract => "res://assets/vox/骑士.vox",
        _ => "res://assets/vox/长枪兵.vox",
    };

    /// <summary>兵种是否有专属模型，供表现层回退判断与测试遍历。</summary>
    public static bool HasUnitModel(long unitType) => UnitModelPath(unitType).Length > 0;

    /// <summary>已知兵种编号上界，供表现层遍历校验模型覆盖。</summary>
    public static long UnitTypeMaxKnown => UnitDefs.Count - 1;

    /// <summary>
    /// 野生动物按物种取专属模型。羊/鹿/野猪/狼外观差异明显，表现层用 node_subtype 选择；
    /// 未登记物种回退羊模型，避免落到士兵/长枪兵。
    /// </summary>
    public static string AnimalModelPath(long species) => species switch
    {
        AnimalSpecies.Sheep => "res://assets/vox/羊.vox",
        AnimalSpecies.Deer => "res://assets/vox/鹿.vox",
        AnimalSpecies.Boar => "res://assets/vox/野猪.vox",
        AnimalSpecies.Wolf => "res://assets/vox/狼.vox",
        _ => "res://assets/vox/羊.vox",
    };

    /// <summary>已知野生物种编号上界，供表现层遍历校验模型覆盖。</summary>
    public static long AnimalSpeciesMaxKnown => AnimalSpecies.Wolf;

    /// <summary>物种是否有专属模型，供表现层回退判断与测试遍历。</summary>
    public static bool HasAnimalModel(long species) => AnimalModelPath(species).Length > 0;

    /// <summary>城门打开时的专属模型：按城门类型区分，石制与木栅栏门外观不同。</summary>
    public static string GateOpenModelPath(long buildingType) => buildingType switch
    {
        BuildingTypes.Gate => "res://assets/vox/城门开启.vox",
        BuildingTypes.PalisadeGate => "res://assets/vox/木栅栏城门开启.vox",
        _ => "",
    };

    /// <summary>
    /// 建筑类型对应的完工模型路径。未建模返回空串，由表现层走带建筑名的统一占位；
    /// 不允许把缺失类型复用成别的建筑模型（旧代码曾把 SiegeWorkshop 画成兵营）。
    /// </summary>
    public static string BuildingModelPath(long buildingType) => buildingType switch
    {
        BuildingTypes.TownCenter => "res://assets/vox/城镇中心.vox",
        BuildingTypes.House => "res://assets/vox/房屋.vox",
        BuildingTypes.Barracks => "res://assets/vox/兵营.vox",
        BuildingTypes.Wall => "res://assets/vox/石墙.vox",
        BuildingTypes.Tower => "res://assets/vox/箭塔.vox",
        BuildingTypes.Market => "res://assets/vox/市场.vox",
        BuildingTypes.Farm => "res://assets/vox/农田.vox",
        BuildingTypes.Dock => "res://assets/vox/码头.vox",
        BuildingTypes.LumberCamp => "res://assets/vox/伐木场.vox",
        BuildingTypes.Mill => "res://assets/vox/磨坊.vox",
        BuildingTypes.MiningCamp => "res://assets/vox/采矿营.vox",
        BuildingTypes.ArcheryRange => "res://assets/vox/靶场.vox",
        BuildingTypes.Stable => "res://assets/vox/马厩.vox",
        BuildingTypes.Blacksmith => "res://assets/vox/铁匠铺.vox",
        BuildingTypes.Monastery => "res://assets/vox/修道院.vox",
        BuildingTypes.University => "res://assets/vox/大学.vox",
        BuildingTypes.Castle => "res://assets/vox/城堡.vox",
        BuildingTypes.SiegeWorkshop => "res://assets/vox/攻城武器工厂.vox",
        BuildingTypes.PalisadeWall => "res://assets/vox/木栅栏.vox",
        BuildingTypes.PalisadeGate => "res://assets/vox/木栅栏.vox",
        BuildingTypes.Gate => "res://assets/vox/城门.vox",
        BuildingTypes.FortifiedWall => "res://assets/vox/加固墙.vox",
        BuildingTypes.Wonder => "res://assets/vox/奇观.vox",
        _ => "",
    };

    /// <summary>建筑是否有专属模型；无模型时表现层用带类型名的占位块，而不是灰方块。</summary>
    public static bool HasBuildingModel(long buildingType) => BuildingModelPath(buildingType).Length > 0;
}
