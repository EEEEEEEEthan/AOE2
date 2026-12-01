namespace AoeSim;

/// <summary>
/// 表现层只读目录：实体种类、建筑/城门状态的数字与模型的唯一定义处。
/// GDScript 不再手抄这些常量与 .vox 路径，改经 GameBridge 暴露的接口读取。
/// </summary>
public static class PresentationCatalog
{
    /// <summary>实体种类默认模型：单位/村民/资源点/投放点各一件，其余种类回退到单位模型。</summary>
    public static string KindModelPath(long kind) => kind switch
    {
        EntityKind.Unit => "res://assets/vox/soldier.vox",
        EntityKind.Villager => "res://assets/vox/villager.vox",
        EntityKind.ResourceNode => "res://assets/vox/tree.vox",
        EntityKind.DropSite => "res://assets/vox/town_center.vox",
        _ => "res://assets/vox/soldier.vox",
    };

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
        BuildingTypes.PalisadeWall => "res://assets/vox/palisade_wall.vox",
        BuildingTypes.Gate => "res://assets/vox/gate.vox",
        BuildingTypes.FortifiedWall => "res://assets/vox/fortified_wall.vox",
        BuildingTypes.Wonder => "res://assets/vox/wonder.vox",
        _ => "",
    };

    /// <summary>建筑是否有专属模型；无模型时表现层用带类型名的占位块，而不是灰方块。</summary>
    public static bool HasBuildingModel(long buildingType) => BuildingModelPath(buildingType).Length > 0;
}
