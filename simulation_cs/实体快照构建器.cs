namespace AoeSim;

/// <summary>
/// 实体快照的具名构建器：解码与快照生成都按字段名写入，避免 55 个位置参数在调用处错位。
/// 构建器是可变结构体，随调用栈分配，不进入堆。
/// </summary>
internal struct 实体快照构建器
{
    public long X;
    public long Y;
    public long Team;
    public long Kind;
    public long Hp;
    public long NodeType;
    public long NodeSubtype;
    public long NodeRemaining;
    public long GatherState;
    public long CarryType;
    public long CarryAmount;
    public long CarryCapacity;
    public long BuildingType;
    public long Width;
    public long Height;
    public long BuildingState;
    public long BuildingProgress;
    public long BuildingMaxProgress;
    public long GarrisonCount;
    public long GarrisonCapacity;
    public long RepairState;
    public long RepairTarget;
    public long GateState;
    public long UnitType;
    public long MaxHp;
    public long ProdUnitType;
    public long ProdTicksLeft;
    public long ProdTicksTotal;
    public long ProdQueueCount;
    public long ProdRepeat;
    public long TransportCount;
    public long TransportCapacity;
    public long TrebuchetState;
    public long Damage;
    public long ArmorMelee;
    public long ArmorPierce;
    public long ArmorSiege;
    public long RangeMin;
    public long RangeMax;
    public long Cooldown;
    public long Speed;
    public long ResearchKind;
    public long ResearchTarget;
    public long ResearchProgress;
    public long ResearchMaxProgress;
    public long TowerLevel;
    public long Moving;
    public long Constructing;
    public long RallyX;
    public long RallyY;
    public long RallyTarget;
    public long Idle;
    public long Sight;
    public long Stance;
    public long IsKing;

    public readonly EntitySnapshot 构建(long 编号) =>
        new(
            编号,
            X,
            Y,
            Team,
            Kind,
            Hp,
            NodeType,
            NodeSubtype,
            NodeRemaining,
            GatherState,
            CarryType,
            CarryAmount,
            CarryCapacity,
            BuildingType,
            Width,
            Height,
            BuildingState,
            BuildingProgress,
            BuildingMaxProgress,
            GarrisonCount,
            GarrisonCapacity,
            RepairState,
            RepairTarget,
            GateState,
            UnitType,
            MaxHp,
            ProdUnitType,
            ProdTicksLeft,
            ProdTicksTotal,
            ProdQueueCount,
            ProdRepeat,
            TransportCount,
            TransportCapacity,
            TrebuchetState,
            Damage,
            ArmorMelee,
            ArmorPierce,
            ArmorSiege,
            RangeMin,
            RangeMax,
            Cooldown,
            Speed,
            ResearchKind,
            ResearchTarget,
            ResearchProgress,
            ResearchMaxProgress,
            TowerLevel,
            Moving,
            Constructing,
            RallyX,
            RallyY,
            RallyTarget,
            Idle,
            Sight,
            Stance,
            IsKing);
}
