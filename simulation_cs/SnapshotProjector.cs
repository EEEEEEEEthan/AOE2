namespace AOE2Framework;

/// <summary>
/// 快照投影：把 <see cref="AoeSim.SnapshotFrame"/> 转成表现层消费的字典/列数组。
/// 持有批量列缓存的复用状态，同一 tick 不重复打包。
/// </summary>
internal sealed class SnapshotProjector
{
    private readonly Godot.Collections.Dictionary _batch = new();
    private long _batchTick = long.MinValue;

    private long[] _实体编号 = System.Array.Empty<long>();
    private float[] _横坐标 = System.Array.Empty<float>();
    private float[] _纵坐标 = System.Array.Empty<float>();
    private int[] _阵营 = System.Array.Empty<int>();
    private int[] _类别 = System.Array.Empty<int>();
    private int[] _生命值 = System.Array.Empty<int>();
    private int[] _生命上限 = System.Array.Empty<int>();
    private int[] _兵种类 = System.Array.Empty<int>();
    private int[] _资源类型 = System.Array.Empty<int>();
    private int[] _资源子类 = System.Array.Empty<int>();
    private int[] _资源剩余 = System.Array.Empty<int>();
    private int[] _建筑类型 = System.Array.Empty<int>();
    private int[] _占地宽 = System.Array.Empty<int>();
    private int[] _占地高 = System.Array.Empty<int>();
    private int[] _建筑状态 = System.Array.Empty<int>();
    private float[] _建造进度 = System.Array.Empty<float>();
    private float[] _建造总进度 = System.Array.Empty<float>();
    private int[] _驻军数量 = System.Array.Empty<int>();
    private int[] _驻军容量 = System.Array.Empty<int>();
    private int[] _维修状态 = System.Array.Empty<int>();
    private int[] _维修目标 = System.Array.Empty<int>();
    private int[] _城门状态 = System.Array.Empty<int>();
    private long[] _生产兵种 = System.Array.Empty<long>();
    private long[] _生产剩余刻 = System.Array.Empty<long>();
    private long[] _生产总刻 = System.Array.Empty<long>();
    private long[] _生产队列 = System.Array.Empty<long>();
    private long[] _生产循环 = System.Array.Empty<long>();
    private int[] _运输数量 = System.Array.Empty<int>();
    private int[] _运输容量 = System.Array.Empty<int>();
    private int[] _投石机状态 = System.Array.Empty<int>();
    private int[] _攻击力 = System.Array.Empty<int>();
    private int[] _近战护甲 = System.Array.Empty<int>();
    private int[] _穿刺护甲 = System.Array.Empty<int>();
    private int[] _攻城护甲 = System.Array.Empty<int>();
    private int[] _最小射程 = System.Array.Empty<int>();
    private int[] _最大射程 = System.Array.Empty<int>();
    private int[] _冷却 = System.Array.Empty<int>();
    private float[] _移速 = System.Array.Empty<float>();

    /// <summary>列缓冲累计重建次数，供测试断言连续快照不再按实体数重复分配。</summary>
    public long 分配次数 { get; private set; }

    public void Reset()
    {
        _batch.Clear();
        _batchTick = long.MinValue;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> Project(AoeSim.SnapshotFrame? frame)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (frame == null)
        {
            return result;
        }
        foreach (AoeSim.EntitySnapshot entity in frame.Entities)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", entity.Id },
                { "x", AoeSim.Fixed.ToFloat(entity.X) },
                { "y", AoeSim.Fixed.ToFloat(entity.Y) },
                { "team", entity.Team },
                { "kind", entity.Kind },
                { "hp", entity.Hp },
                { "max_hp", entity.MaxHp },
                { "unit_type", entity.UnitType },
                { "node_type", entity.NodeType },
                { "node_subtype", entity.NodeSubtype },
                { "node_remaining", entity.NodeRemaining },
                { "gather_state", entity.GatherState },
                { "carry_type", entity.CarryType },
                { "carry_amount", entity.CarryAmount },
                { "building_type", entity.BuildingType },
                { "width", entity.Width },
                { "height", entity.Height },
                { "building_state", entity.BuildingState },
                { "building_progress", entity.BuildingProgress },
                { "building_max_progress", entity.BuildingMaxProgress },
                { "garrison_count", entity.GarrisonCount },
                { "garrison_capacity", entity.GarrisonCapacity },
                { "repair_state", entity.RepairState },
                { "repair_target", entity.RepairTarget },
                { "gate_state", entity.GateState },
                { "prod_unit", entity.ProdUnitType },
                { "prod_ticks_left", entity.ProdTicksLeft },
                { "prod_ticks_total", entity.ProdTicksTotal },
                { "prod_queue", entity.ProdQueueCount },
                { "prod_repeat", entity.ProdRepeat },
                { "transport_count", entity.TransportCount },
                { "transport_capacity", entity.TransportCapacity },
                { "trebuchet_state", entity.TrebuchetState },
                { "damage", entity.Damage },
                { "armor_melee", entity.ArmorMelee },
                { "armor_pierce", entity.ArmorPierce },
                { "armor_siege", entity.ArmorSiege },
                { "range_min", entity.RangeMin },
                { "range_max", entity.RangeMax },
                { "cooldown", entity.Cooldown },
                { "speed", AoeSim.Fixed.ToFloat(entity.Speed) },
            });
        }
        return result;
    }

    /// <summary>
    /// 批量快照：复用常驻列数组，只在实体数超出一倍容量或回落到不足一半时重建，
    /// 其余 tick 原地写入，避免每个快照整批分配；同一 tick 复用上次结果。
    /// </summary>
    public Godot.Collections.Dictionary ProjectBatch(AoeSim.SnapshotFrame? frame)
    {
        if (frame == null)
        {
            return new Godot.Collections.Dictionary();
        }
        if (_batchTick == frame.Tick)
        {
            return _batch;
        }
        AoeSim.EntitySnapshot[] 实体 = frame.Entities;
        int 数量 = 实体.Length;
        // 容量在 [数量, 2×数量) 内保持：超过容量时按 2 倍扩容，回落到不足一半时收紧，
        // 既避免每 tick 重新分配，也避免把远大于数量的残留容量整段拷进打包数组。
        if (数量 > _实体编号.Length || 数量 * 2 < _实体编号.Length)
        {
            int 容量 = 数量 > _实体编号.Length ? System.Math.Max(数量, _实体编号.Length * 2) : 数量;
            _实体编号 = new long[容量];
            _横坐标 = new float[容量];
            _纵坐标 = new float[容量];
            _阵营 = new int[容量];
            _类别 = new int[容量];
            _生命值 = new int[容量];
            _生命上限 = new int[容量];
            _兵种类 = new int[容量];
            _资源类型 = new int[容量];
            _资源子类 = new int[容量];
            _资源剩余 = new int[容量];
            _建筑类型 = new int[容量];
            _占地宽 = new int[容量];
            _占地高 = new int[容量];
            _建筑状态 = new int[容量];
            _建造进度 = new float[容量];
            _建造总进度 = new float[容量];
            _驻军数量 = new int[容量];
            _驻军容量 = new int[容量];
            _维修状态 = new int[容量];
            _维修目标 = new int[容量];
            _城门状态 = new int[容量];
            _生产兵种 = new long[容量];
            _生产剩余刻 = new long[容量];
            _生产总刻 = new long[容量];
            _生产队列 = new long[容量];
            _生产循环 = new long[容量];
            _运输数量 = new int[容量];
            _运输容量 = new int[容量];
            _投石机状态 = new int[容量];
            _攻击力 = new int[容量];
            _近战护甲 = new int[容量];
            _穿刺护甲 = new int[容量];
            _攻城护甲 = new int[容量];
            _最小射程 = new int[容量];
            _最大射程 = new int[容量];
            _冷却 = new int[容量];
            _移速 = new float[容量];
            分配次数++;
        }
        // 先清空上一轮的列引用，再原地写入列值。
        _batch.Clear();
        for (int 下标 = 0; 下标 < 数量; 下标++)
        {
            AoeSim.EntitySnapshot 项 = 实体[下标];
            _实体编号[下标] = 项.Id;
            _横坐标[下标] = (float)AoeSim.Fixed.ToFloat(项.X);
            _纵坐标[下标] = (float)AoeSim.Fixed.ToFloat(项.Y);
            _阵营[下标] = (int)项.Team;
            _类别[下标] = (int)项.Kind;
            _生命值[下标] = (int)项.Hp;
            _生命上限[下标] = (int)项.MaxHp;
            _兵种类[下标] = (int)项.UnitType;
            _资源类型[下标] = (int)项.NodeType;
            _资源子类[下标] = (int)项.NodeSubtype;
            _资源剩余[下标] = (int)项.NodeRemaining;
            _建筑类型[下标] = (int)项.BuildingType;
            _占地宽[下标] = (int)项.Width;
            _占地高[下标] = (int)项.Height;
            _建筑状态[下标] = (int)项.BuildingState;
            _建造进度[下标] = (float)AoeSim.Fixed.ToFloat(项.BuildingProgress);
            _建造总进度[下标] = (float)AoeSim.Fixed.ToFloat(项.BuildingMaxProgress);
            _驻军数量[下标] = (int)项.GarrisonCount;
            _驻军容量[下标] = (int)项.GarrisonCapacity;
            _维修状态[下标] = (int)项.RepairState;
            _维修目标[下标] = (int)项.RepairTarget;
            _城门状态[下标] = (int)项.GateState;
            _生产兵种[下标] = 项.ProdUnitType;
            _生产剩余刻[下标] = 项.ProdTicksLeft;
            _生产总刻[下标] = 项.ProdTicksTotal;
            _生产队列[下标] = 项.ProdQueueCount;
            _生产循环[下标] = 项.ProdRepeat;
            _运输数量[下标] = (int)项.TransportCount;
            _运输容量[下标] = (int)项.TransportCapacity;
            _投石机状态[下标] = (int)项.TrebuchetState;
            _攻击力[下标] = (int)项.Damage;
            _近战护甲[下标] = (int)项.ArmorMelee;
            _穿刺护甲[下标] = (int)项.ArmorPierce;
            _攻城护甲[下标] = (int)项.ArmorSiege;
            _最小射程[下标] = (int)项.RangeMin;
            _最大射程[下标] = (int)项.RangeMax;
            _冷却[下标] = (int)项.Cooldown;
            _移速[下标] = (float)AoeSim.Fixed.ToFloat(项.Speed);
        }
        _batch["tick"] = frame.Tick;
        _batch["count"] = 数量;
        _batch["ids"] = _实体编号;
        _batch["x"] = _横坐标;
        _batch["y"] = _纵坐标;
        _batch["team"] = _阵营;
        _batch["kind"] = _类别;
        _batch["hp"] = _生命值;
        _batch["max_hp"] = _生命上限;
        _batch["unit_type"] = _兵种类;
        _batch["node_type"] = _资源类型;
        _batch["node_subtype"] = _资源子类;
        _batch["node_remaining"] = _资源剩余;
        _batch["building_type"] = _建筑类型;
        _batch["width"] = _占地宽;
        _batch["height"] = _占地高;
        _batch["building_state"] = _建筑状态;
        _batch["building_progress"] = _建造进度;
        _batch["building_max_progress"] = _建造总进度;
        _batch["garrison_count"] = _驻军数量;
        _batch["garrison_capacity"] = _驻军容量;
        _batch["repair_state"] = _维修状态;
        _batch["repair_target"] = _维修目标;
        _batch["gate_state"] = _城门状态;
        _batch["prod_unit"] = _生产兵种;
        _batch["prod_ticks_left"] = _生产剩余刻;
        _batch["prod_ticks_total"] = _生产总刻;
        _batch["prod_queue"] = _生产队列;
        _batch["prod_repeat"] = _生产循环;
        _batch["transport_count"] = _运输数量;
        _batch["transport_capacity"] = _运输容量;
        _batch["trebuchet_state"] = _投石机状态;
        _batch["damage"] = _攻击力;
        _batch["armor_melee"] = _近战护甲;
        _batch["armor_pierce"] = _穿刺护甲;
        _batch["armor_siege"] = _攻城护甲;
        _batch["range_min"] = _最小射程;
        _batch["range_max"] = _最大射程;
        _batch["cooldown"] = _冷却;
        _batch["speed"] = _移速;
        _batchTick = frame.Tick;
        return _batch;
    }
}
