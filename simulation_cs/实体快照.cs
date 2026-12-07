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
    public bool SameAs(in EntitySnapshot other) => !TryDiff(other, out _);

    /// <summary>
    /// 一次遍历同时判断是否变化并产出字段掩码，避免增量编码对每实体先比较再重扫一遍。
    /// Id 不属于掩码（线上恒写），但 Id 不同同样视为变化。
    /// </summary>
    public bool TryDiff(in EntitySnapshot other, out ulong mask)
    {
        mask = 0;
        bool changed = Id != other.Id;
        if (X != other.X) { mask |= 1ul; changed = true; }
        if (Y != other.Y) { mask |= 1ul << 1; changed = true; }
        if (Team != other.Team) { mask |= 1ul << 2; changed = true; }
        if (Kind != other.Kind) { mask |= 1ul << 3; changed = true; }
        if (Hp != other.Hp) { mask |= 1ul << 4; changed = true; }
        if (NodeType != other.NodeType) { mask |= 1ul << 5; changed = true; }
        if (NodeSubtype != other.NodeSubtype) { mask |= 1ul << 6; changed = true; }
        if (NodeRemaining != other.NodeRemaining) { mask |= 1ul << 7; changed = true; }
        if (GatherState != other.GatherState) { mask |= 1ul << 8; changed = true; }
        if (CarryType != other.CarryType) { mask |= 1ul << 9; changed = true; }
        if (CarryAmount != other.CarryAmount) { mask |= 1ul << 10; changed = true; }
        if (BuildingType != other.BuildingType) { mask |= 1ul << 11; changed = true; }
        if (Width != other.Width) { mask |= 1ul << 12; changed = true; }
        if (Height != other.Height) { mask |= 1ul << 13; changed = true; }
        if (BuildingState != other.BuildingState) { mask |= 1ul << 14; changed = true; }
        if (BuildingProgress != other.BuildingProgress) { mask |= 1ul << 15; changed = true; }
        if (BuildingMaxProgress != other.BuildingMaxProgress) { mask |= 1ul << 16; changed = true; }
        if (GarrisonCount != other.GarrisonCount) { mask |= 1ul << 17; changed = true; }
        if (GarrisonCapacity != other.GarrisonCapacity) { mask |= 1ul << 18; changed = true; }
        if (RepairState != other.RepairState) { mask |= 1ul << 19; changed = true; }
        if (RepairTarget != other.RepairTarget) { mask |= 1ul << 20; changed = true; }
        if (GateState != other.GateState) { mask |= 1ul << 21; changed = true; }
        if (UnitType != other.UnitType) { mask |= 1ul << 22; changed = true; }
        if (MaxHp != other.MaxHp) { mask |= 1ul << 23; changed = true; }
        if (ProdUnitType != other.ProdUnitType) { mask |= 1ul << 24; changed = true; }
        if (ProdTicksLeft != other.ProdTicksLeft) { mask |= 1ul << 25; changed = true; }
        if (ProdTicksTotal != other.ProdTicksTotal) { mask |= 1ul << 26; changed = true; }
        if (ProdQueueCount != other.ProdQueueCount) { mask |= 1ul << 27; changed = true; }
        if (ProdRepeat != other.ProdRepeat) { mask |= 1ul << 28; changed = true; }
        if (TransportCount != other.TransportCount) { mask |= 1ul << 29; changed = true; }
        if (TransportCapacity != other.TransportCapacity) { mask |= 1ul << 30; changed = true; }
        if (TrebuchetState != other.TrebuchetState) { mask |= 1ul << 31; changed = true; }
        if (Damage != other.Damage) { mask |= 1ul << 32; changed = true; }
        if (ArmorMelee != other.ArmorMelee) { mask |= 1ul << 33; changed = true; }
        if (ArmorPierce != other.ArmorPierce) { mask |= 1ul << 34; changed = true; }
        if (ArmorSiege != other.ArmorSiege) { mask |= 1ul << 35; changed = true; }
        if (RangeMin != other.RangeMin) { mask |= 1ul << 36; changed = true; }
        if (RangeMax != other.RangeMax) { mask |= 1ul << 37; changed = true; }
        if (Cooldown != other.Cooldown) { mask |= 1ul << 38; changed = true; }
        if (Speed != other.Speed) { mask |= 1ul << 39; changed = true; }
        if (ResearchKind != other.ResearchKind) { mask |= 1ul << 40; changed = true; }
        if (ResearchTarget != other.ResearchTarget) { mask |= 1ul << 41; changed = true; }
        if (ResearchProgress != other.ResearchProgress) { mask |= 1ul << 42; changed = true; }
        if (ResearchMaxProgress != other.ResearchMaxProgress) { mask |= 1ul << 43; changed = true; }
        if (TowerLevel != other.TowerLevel) { mask |= 1ul << 44; changed = true; }
        if (Moving != other.Moving) { mask |= 1ul << 45; changed = true; }
        if (Constructing != other.Constructing) { mask |= 1ul << 46; changed = true; }
        if (RallyX != other.RallyX) { mask |= 1ul << 47; changed = true; }
        if (RallyY != other.RallyY) { mask |= 1ul << 48; changed = true; }
        if (RallyTarget != other.RallyTarget) { mask |= 1ul << 49; changed = true; }
        if (Idle != other.Idle) { mask |= 1ul << 50; changed = true; }
        if (Sight != other.Sight) { mask |= 1ul << 51; changed = true; }
        if (Stance != other.Stance) { mask |= 1ul << 52; changed = true; }
        if (CarryCapacity != other.CarryCapacity) { mask |= 1ul << 53; changed = true; }
        return changed;
    }
}
