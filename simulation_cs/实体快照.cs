namespace AoeSim;

public readonly struct EntitySnapshot
{
    public readonly long Id;
    public readonly long X;
    public readonly long Y;
    public readonly long Team;
    public readonly long Kind;
    public readonly long Hp;
    public readonly long NodeType;
    public readonly long NodeSubtype;
    public readonly long NodeRemaining;
    public readonly long GatherState;
    public readonly long CarryType;
    public readonly long CarryAmount;
    /// <summary>村民携带上限（随车轮/手推车科技提升）；非采集实体为 0。</summary>
    public readonly long CarryCapacity;
    public readonly long BuildingType;
    public readonly long Width;
    public readonly long Height;
    public readonly long BuildingState;
    public readonly long BuildingProgress;
    public readonly long BuildingMaxProgress;
    public readonly long GarrisonCount;
    public readonly long GarrisonCapacity;
    public readonly long RepairState;
    public readonly long RepairTarget;
    public readonly long GateState;
    public readonly long UnitType;
    public readonly long MaxHp;
    public readonly long ProdUnitType;
    public readonly long ProdTicksLeft;
    public readonly long ProdTicksTotal;
    public readonly long ProdQueueCount;
    public readonly long ProdRepeat;
    public readonly long TransportCount;
    public readonly long TransportCapacity;
    public readonly long TrebuchetState;
    public readonly long Damage;
    public readonly long ArmorMelee;
    public readonly long ArmorPierce;
    public readonly long ArmorSiege;
    public readonly long RangeMin;
    public readonly long RangeMax;
    public readonly long Cooldown;
    public readonly long Speed;
    public readonly long ResearchKind;
    public readonly long ResearchTarget;
    public readonly long ResearchProgress;
    public readonly long ResearchMaxProgress;
    public readonly long TowerLevel;
    public readonly long Moving;
    public readonly long Constructing;
    /// <summary>集结点格坐标；-1 表示该实体没有集结点。</summary>
    public readonly long RallyX;
    public readonly long RallyY;
    /// <summary>集结点目标实体编号；-1 表示只集结到地面坐标。</summary>
    public readonly long RallyTarget;
    /// <summary>军事单位是否闲置：含战斗组件且无指令、无攻击/交战目标、未移动、未施工。非战斗实体恒为 0。</summary>
    public readonly long Idle;

    /// <summary>实体当前最终视野半径（Fixed 定点，含科技加成）；无队伍实体（资源/弹道/尸体等）为 0。</summary>
    public readonly long Sight;

    /// <summary>战斗单位当前交战姿态（见 <see cref="CombatStance"/>）；无战斗组件实体为 0。</summary>
    public readonly long Stance;

    public EntitySnapshot(
        long id,
        long x,
        long y,
        long team,
        long kind,
        long hp,
        long nodeType,
        long nodeSubtype,
        long nodeRemaining,
        long gatherState,
        long carryType,
        long carryAmount,
        long carryCapacity,
        long buildingType,
        long width,
        long height,
        long buildingState,
        long buildingProgress,
        long buildingMaxProgress,
        long garrisonCount,
        long garrisonCapacity,
        long repairState,
        long repairTarget,
        long gateState,
        long unitType,
        long maxHp,
        long prodUnitType,
        long prodTicksLeft,
        long prodTicksTotal,
        long prodQueueCount,
        long prodRepeat,
        long transportCount,
        long transportCapacity,
        long trebuchetState,
        long damage,
        long armorMelee,
        long armorPierce,
        long armorSiege,
        long rangeMin,
        long rangeMax,
        long cooldown,
        long speed,
        long researchKind,
        long researchTarget,
        long researchProgress,
        long researchMaxProgress,
        long towerLevel,
        long moving,
        long constructing,
        long rallyX,
        long rallyY,
        long rallyTarget,
        long idle,
        long sight,
        long stance)
    {
        Id = id;
        X = x;
        Y = y;
        Team = team;
        Kind = kind;
        Hp = hp;
        NodeType = nodeType;
        NodeSubtype = nodeSubtype;
        NodeRemaining = nodeRemaining;
        GatherState = gatherState;
        CarryType = carryType;
        CarryAmount = carryAmount;
        CarryCapacity = carryCapacity;
        BuildingType = buildingType;
        Width = width;
        Height = height;
        BuildingState = buildingState;
        BuildingProgress = buildingProgress;
        BuildingMaxProgress = buildingMaxProgress;
        GarrisonCount = garrisonCount;
        GarrisonCapacity = garrisonCapacity;
        RepairState = repairState;
        RepairTarget = repairTarget;
        GateState = gateState;
        UnitType = unitType;
        MaxHp = maxHp;
        ProdUnitType = prodUnitType;
        ProdTicksLeft = prodTicksLeft;
        ProdTicksTotal = prodTicksTotal;
        ProdQueueCount = prodQueueCount;
        ProdRepeat = prodRepeat;
        TransportCount = transportCount;
        TransportCapacity = transportCapacity;
        TrebuchetState = trebuchetState;
        Damage = damage;
        ArmorMelee = armorMelee;
        ArmorPierce = armorPierce;
        ArmorSiege = armorSiege;
        RangeMin = rangeMin;
        RangeMax = rangeMax;
        Cooldown = cooldown;
        Speed = speed;
        ResearchKind = researchKind;
        ResearchTarget = researchTarget;
        ResearchProgress = researchProgress;
        ResearchMaxProgress = researchMaxProgress;
        TowerLevel = towerLevel;
        Moving = moving;
        Constructing = constructing;
        RallyX = rallyX;
        RallyY = rallyY;
        RallyTarget = rallyTarget;
        Idle = idle;
        Sight = sight;
        Stance = stance;
    }

    /// <summary>逐字段比较：增量编码以它为「本实体是否需要下发」的判据。</summary>
    public bool SameAs(in EntitySnapshot other) =>
        Id == other.Id
        && X == other.X
        && Y == other.Y
        && Team == other.Team
        && Kind == other.Kind
        && Hp == other.Hp
        && NodeType == other.NodeType
        && NodeSubtype == other.NodeSubtype
        && NodeRemaining == other.NodeRemaining
        && GatherState == other.GatherState
        && CarryType == other.CarryType
        && CarryAmount == other.CarryAmount
        && CarryCapacity == other.CarryCapacity
        && BuildingType == other.BuildingType
        && Width == other.Width
        && Height == other.Height
        && BuildingState == other.BuildingState
        && BuildingProgress == other.BuildingProgress
        && BuildingMaxProgress == other.BuildingMaxProgress
        && GarrisonCount == other.GarrisonCount
        && GarrisonCapacity == other.GarrisonCapacity
        && RepairState == other.RepairState
        && RepairTarget == other.RepairTarget
        && GateState == other.GateState
        && UnitType == other.UnitType
        && MaxHp == other.MaxHp
        && ProdUnitType == other.ProdUnitType
        && ProdTicksLeft == other.ProdTicksLeft
        && ProdTicksTotal == other.ProdTicksTotal
        && ProdQueueCount == other.ProdQueueCount
        && ProdRepeat == other.ProdRepeat
        && TransportCount == other.TransportCount
        && TransportCapacity == other.TransportCapacity
        && TrebuchetState == other.TrebuchetState
        && Damage == other.Damage
        && ArmorMelee == other.ArmorMelee
        && ArmorPierce == other.ArmorPierce
        && ArmorSiege == other.ArmorSiege
        && RangeMin == other.RangeMin
        && RangeMax == other.RangeMax
        && Cooldown == other.Cooldown
        && Speed == other.Speed
        && ResearchKind == other.ResearchKind
        && ResearchTarget == other.ResearchTarget
        && ResearchProgress == other.ResearchProgress
        && ResearchMaxProgress == other.ResearchMaxProgress
        && TowerLevel == other.TowerLevel
        && Moving == other.Moving
        && Constructing == other.Constructing
        && RallyX == other.RallyX
        && RallyY == other.RallyY
        && RallyTarget == other.RallyTarget
        && Idle == other.Idle
        && Sight == other.Sight
        && Stance == other.Stance;
}
