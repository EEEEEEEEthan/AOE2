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

    /// <summary>是否为国王：1 表示该实体是弑君模式的国王，非国王为 0。</summary>
    public readonly long IsKing;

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
        long stance,
        long isKing)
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
        IsKing = isKing;
    }

    /// <summary>逐字段比较：增量编码以它为「本实体是否需要下发」的判据。</summary>
    public bool 相同于(in EntitySnapshot 其他) => !尝试差异(其他, out _);

    /// <summary>
    /// 一次遍历同时判断是否变化并产出字段掩码，避免增量编码对每实体先比较再重扫一遍。
    /// Id 不属于掩码（线上恒写），但 Id 不同同样视为变化。
    /// </summary>
    public bool 尝试差异(in EntitySnapshot 其他, out ulong 掩码)
    {
        掩码 = 0;
        bool 已变化 = Id != 其他.Id;
        // 增量差异是每 tick 对全量实体的热路径，保持直接字段比较，避免逐字段委托的间接调用开销。
        if (X != 其他.X) { 掩码 |= 1ul; 已变化 = true; }
        if (Y != 其他.Y) { 掩码 |= 1ul << 1; 已变化 = true; }
        if (Team != 其他.Team) { 掩码 |= 1ul << 2; 已变化 = true; }
        if (Kind != 其他.Kind) { 掩码 |= 1ul << 3; 已变化 = true; }
        if (Hp != 其他.Hp) { 掩码 |= 1ul << 4; 已变化 = true; }
        if (NodeType != 其他.NodeType) { 掩码 |= 1ul << 5; 已变化 = true; }
        if (NodeSubtype != 其他.NodeSubtype) { 掩码 |= 1ul << 6; 已变化 = true; }
        if (NodeRemaining != 其他.NodeRemaining) { 掩码 |= 1ul << 7; 已变化 = true; }
        if (GatherState != 其他.GatherState) { 掩码 |= 1ul << 8; 已变化 = true; }
        if (CarryType != 其他.CarryType) { 掩码 |= 1ul << 9; 已变化 = true; }
        if (CarryAmount != 其他.CarryAmount) { 掩码 |= 1ul << 10; 已变化 = true; }
        if (BuildingType != 其他.BuildingType) { 掩码 |= 1ul << 11; 已变化 = true; }
        if (Width != 其他.Width) { 掩码 |= 1ul << 12; 已变化 = true; }
        if (Height != 其他.Height) { 掩码 |= 1ul << 13; 已变化 = true; }
        if (BuildingState != 其他.BuildingState) { 掩码 |= 1ul << 14; 已变化 = true; }
        if (BuildingProgress != 其他.BuildingProgress) { 掩码 |= 1ul << 15; 已变化 = true; }
        if (BuildingMaxProgress != 其他.BuildingMaxProgress) { 掩码 |= 1ul << 16; 已变化 = true; }
        if (GarrisonCount != 其他.GarrisonCount) { 掩码 |= 1ul << 17; 已变化 = true; }
        if (GarrisonCapacity != 其他.GarrisonCapacity) { 掩码 |= 1ul << 18; 已变化 = true; }
        if (RepairState != 其他.RepairState) { 掩码 |= 1ul << 19; 已变化 = true; }
        if (RepairTarget != 其他.RepairTarget) { 掩码 |= 1ul << 20; 已变化 = true; }
        if (GateState != 其他.GateState) { 掩码 |= 1ul << 21; 已变化 = true; }
        if (UnitType != 其他.UnitType) { 掩码 |= 1ul << 22; 已变化 = true; }
        if (MaxHp != 其他.MaxHp) { 掩码 |= 1ul << 23; 已变化 = true; }
        if (ProdUnitType != 其他.ProdUnitType) { 掩码 |= 1ul << 24; 已变化 = true; }
        if (ProdTicksLeft != 其他.ProdTicksLeft) { 掩码 |= 1ul << 25; 已变化 = true; }
        if (ProdTicksTotal != 其他.ProdTicksTotal) { 掩码 |= 1ul << 26; 已变化 = true; }
        if (ProdQueueCount != 其他.ProdQueueCount) { 掩码 |= 1ul << 27; 已变化 = true; }
        if (ProdRepeat != 其他.ProdRepeat) { 掩码 |= 1ul << 28; 已变化 = true; }
        if (TransportCount != 其他.TransportCount) { 掩码 |= 1ul << 29; 已变化 = true; }
        if (TransportCapacity != 其他.TransportCapacity) { 掩码 |= 1ul << 30; 已变化 = true; }
        if (TrebuchetState != 其他.TrebuchetState) { 掩码 |= 1ul << 31; 已变化 = true; }
        if (Damage != 其他.Damage) { 掩码 |= 1ul << 32; 已变化 = true; }
        if (ArmorMelee != 其他.ArmorMelee) { 掩码 |= 1ul << 33; 已变化 = true; }
        if (ArmorPierce != 其他.ArmorPierce) { 掩码 |= 1ul << 34; 已变化 = true; }
        if (ArmorSiege != 其他.ArmorSiege) { 掩码 |= 1ul << 35; 已变化 = true; }
        if (RangeMin != 其他.RangeMin) { 掩码 |= 1ul << 36; 已变化 = true; }
        if (RangeMax != 其他.RangeMax) { 掩码 |= 1ul << 37; 已变化 = true; }
        if (Cooldown != 其他.Cooldown) { 掩码 |= 1ul << 38; 已变化 = true; }
        if (Speed != 其他.Speed) { 掩码 |= 1ul << 39; 已变化 = true; }
        if (ResearchKind != 其他.ResearchKind) { 掩码 |= 1ul << 40; 已变化 = true; }
        if (ResearchTarget != 其他.ResearchTarget) { 掩码 |= 1ul << 41; 已变化 = true; }
        if (ResearchProgress != 其他.ResearchProgress) { 掩码 |= 1ul << 42; 已变化 = true; }
        if (ResearchMaxProgress != 其他.ResearchMaxProgress) { 掩码 |= 1ul << 43; 已变化 = true; }
        if (TowerLevel != 其他.TowerLevel) { 掩码 |= 1ul << 44; 已变化 = true; }
        if (Moving != 其他.Moving) { 掩码 |= 1ul << 45; 已变化 = true; }
        if (Constructing != 其他.Constructing) { 掩码 |= 1ul << 46; 已变化 = true; }
        if (RallyX != 其他.RallyX) { 掩码 |= 1ul << 47; 已变化 = true; }
        if (RallyY != 其他.RallyY) { 掩码 |= 1ul << 48; 已变化 = true; }
        if (RallyTarget != 其他.RallyTarget) { 掩码 |= 1ul << 49; 已变化 = true; }
        if (Idle != 其他.Idle) { 掩码 |= 1ul << 50; 已变化 = true; }
        if (Sight != 其他.Sight) { 掩码 |= 1ul << 51; 已变化 = true; }
        if (Stance != 其他.Stance) { 掩码 |= 1ul << 52; 已变化 = true; }
        if (CarryCapacity != 其他.CarryCapacity) { 掩码 |= 1ul << 53; 已变化 = true; }
        if (IsKing != 其他.IsKing) { 掩码 |= 1ul << 54; 已变化 = true; }
        return 已变化;
    }
}
