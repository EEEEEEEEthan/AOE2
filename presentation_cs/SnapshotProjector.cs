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
    private int[] _采集状态 = System.Array.Empty<int>();
    private int[] _携带类型 = System.Array.Empty<int>();
    private int[] _携带量 = System.Array.Empty<int>();
    private int[] _携带上限 = System.Array.Empty<int>();
    private int[] _建筑类型 = System.Array.Empty<int>();
    private int[] _占地宽 = System.Array.Empty<int>();
    private int[] _占地高 = System.Array.Empty<int>();
    private int[] _建筑状态 = System.Array.Empty<int>();
    private int[] _塔等级 = System.Array.Empty<int>();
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
    private float[] _视距 = System.Array.Empty<float>();
    private int[] _移动中 = System.Array.Empty<int>();
    private int[] _施工中 = System.Array.Empty<int>();
    private long[] _研究类别 = System.Array.Empty<long>();
    private long[] _研究目标 = System.Array.Empty<long>();
    private long[] _研究进度 = System.Array.Empty<long>();
    private long[] _研究总进度 = System.Array.Empty<long>();
    private long[] _集结X = System.Array.Empty<long>();
    private long[] _集结Y = System.Array.Empty<long>();
    private long[] _集结目标 = System.Array.Empty<long>();
    private int[] _姿态 = System.Array.Empty<int>();

    // 整批列都要重新转换（首次、Reset 或容量重建后）。
    private bool _全部转换 = true;

    /// <summary>列缓冲累计重建次数，供测试断言连续快照不再按实体数重复分配。</summary>
    public long 分配次数 { get; private set; }

    /// <summary>累计把 C# 数组转换成 Godot Packed 数组的列数，供基准测算每 tick 原生分配。</summary>
    public long 列转换次数 { get; private set; }

    /// <summary>累计生成的快照帧数（不含同 tick 缓存命中的复用返回）。</summary>
    public long 快照次数 { get; private set; }

    public void Reset()
    {
        _batch.Clear();
        _batchTick = long.MinValue;
        _全部转换 = true;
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
                { "carry_capacity", entity.CarryCapacity },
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
                { "sight", AoeSim.Fixed.ToFloat(entity.Sight) },
                { "moving", entity.Moving },
                { "constructing", entity.Constructing },
                { "research_kind", entity.ResearchKind },
                { "research_target", entity.ResearchTarget },
                { "research_progress", entity.ResearchProgress },
                { "research_max_progress", entity.ResearchMaxProgress },
                { "rally_x", entity.RallyX },
                { "rally_y", entity.RallyY },
                { "rally_target", entity.RallyTarget },
                { "stance", entity.Stance },
            });
        }
        return result;
    }

    /// <summary>
    /// 批量快照：复用常驻列数组，只原地改写列值；只有值真正变化的列才重新赋给字典，
    /// 让 Godot 只把变化列转换成 Packed 数组，稳定态下大幅减少每 tick 的原生整段拷贝。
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
            _采集状态 = new int[容量];
            _携带类型 = new int[容量];
            _携带量 = new int[容量];
            _携带上限 = new int[容量];
            _建筑类型 = new int[容量];
            _占地宽 = new int[容量];
            _占地高 = new int[容量];
            _建筑状态 = new int[容量];
            _塔等级 = new int[容量];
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
            _视距 = new float[容量];
            _移动中 = new int[容量];
            _施工中 = new int[容量];
            _研究类别 = new long[容量];
            _研究目标 = new long[容量];
            _研究进度 = new long[容量];
            _研究总进度 = new long[容量];
            _集结X = new long[容量];
            _集结Y = new long[容量];
            _集结目标 = new long[容量];
            _姿态 = new int[容量];
            分配次数++;
            _全部转换 = true;
        }
        bool 编号脏 = _全部转换;
        bool 横脏 = _全部转换;
        bool 纵脏 = _全部转换;
        bool 阵营脏 = _全部转换;
        bool 类别脏 = _全部转换;
        bool 生命脏 = _全部转换;
        bool 生命上限脏 = _全部转换;
        bool 兵种脏 = _全部转换;
        bool 资源类型脏 = _全部转换;
        bool 资源子类脏 = _全部转换;
        bool 资源剩余脏 = _全部转换;
        bool 采集状态脏 = _全部转换;
        bool 携带类型脏 = _全部转换;
        bool 携带量脏 = _全部转换;
        bool 携带上限脏 = _全部转换;
        bool 建筑类型脏 = _全部转换;
        bool 占地宽脏 = _全部转换;
        bool 占地高脏 = _全部转换;
        bool 建筑状态脏 = _全部转换;
        bool 塔等级脏 = _全部转换;
        bool 建造进度脏 = _全部转换;
        bool 建造总进度脏 = _全部转换;
        bool 驻军数量脏 = _全部转换;
        bool 驻军容量脏 = _全部转换;
        bool 维修状态脏 = _全部转换;
        bool 维修目标脏 = _全部转换;
        bool 城门状态脏 = _全部转换;
        bool 生产兵种脏 = _全部转换;
        bool 生产剩余脏 = _全部转换;
        bool 生产总脏 = _全部转换;
        bool 生产队列脏 = _全部转换;
        bool 生产循环脏 = _全部转换;
        bool 运输数量脏 = _全部转换;
        bool 运输容量脏 = _全部转换;
        bool 投石机脏 = _全部转换;
        bool 攻击脏 = _全部转换;
        bool 近战甲脏 = _全部转换;
        bool 穿刺甲脏 = _全部转换;
        bool 攻城甲脏 = _全部转换;
        bool 最小射程脏 = _全部转换;
        bool 最大射程脏 = _全部转换;
        bool 冷却脏 = _全部转换;
        bool 移速脏 = _全部转换;
        bool 视距脏 = _全部转换;
        bool 移动中脏 = _全部转换;
        bool 施工中脏 = _全部转换;
        bool 研究类别脏 = _全部转换;
        bool 研究目标脏 = _全部转换;
        bool 研究进度脏 = _全部转换;
        bool 研究总进度脏 = _全部转换;
        bool 集结X脏 = _全部转换;
        bool 集结Y脏 = _全部转换;
        bool 集结目标脏 = _全部转换;
        bool 姿态脏 = _全部转换;
        // 原地写入列值，同时按「与上一 tick 的值是否相同」标记脏列。
        for (int 下标 = 0; 下标 < 数量; 下标++)
        {
            AoeSim.EntitySnapshot 项 = 实体[下标];

            long 编号 = 项.Id;
            编号脏 |= _实体编号[下标] != 编号;
            _实体编号[下标] = 编号;

            float 横 = (float)AoeSim.Fixed.ToFloat(项.X);
            横脏 |= _横坐标[下标] != 横;
            _横坐标[下标] = 横;

            float 纵 = (float)AoeSim.Fixed.ToFloat(项.Y);
            纵脏 |= _纵坐标[下标] != 纵;
            _纵坐标[下标] = 纵;

            int 阵营 = (int)项.Team;
            阵营脏 |= _阵营[下标] != 阵营;
            _阵营[下标] = 阵营;

            int 类别 = (int)项.Kind;
            类别脏 |= _类别[下标] != 类别;
            _类别[下标] = 类别;

            int 生命 = (int)项.Hp;
            生命脏 |= _生命值[下标] != 生命;
            _生命值[下标] = 生命;

            int 生命上限 = (int)项.MaxHp;
            生命上限脏 |= _生命上限[下标] != 生命上限;
            _生命上限[下标] = 生命上限;

            int 兵种 = (int)项.UnitType;
            兵种脏 |= _兵种类[下标] != 兵种;
            _兵种类[下标] = 兵种;

            int 资源类型 = (int)项.NodeType;
            资源类型脏 |= _资源类型[下标] != 资源类型;
            _资源类型[下标] = 资源类型;

            int 资源子类 = (int)项.NodeSubtype;
            资源子类脏 |= _资源子类[下标] != 资源子类;
            _资源子类[下标] = 资源子类;

            int 资源剩余 = (int)项.NodeRemaining;
            资源剩余脏 |= _资源剩余[下标] != 资源剩余;
            _资源剩余[下标] = 资源剩余;

            int 采集状态 = (int)项.GatherState;
            采集状态脏 |= _采集状态[下标] != 采集状态;
            _采集状态[下标] = 采集状态;

            int 携带类型 = (int)项.CarryType;
            携带类型脏 |= _携带类型[下标] != 携带类型;
            _携带类型[下标] = 携带类型;

            int 携带量 = (int)项.CarryAmount;
            携带量脏 |= _携带量[下标] != 携带量;
            _携带量[下标] = 携带量;

            int 携带上限 = (int)项.CarryCapacity;
            携带上限脏 |= _携带上限[下标] != 携带上限;
            _携带上限[下标] = 携带上限;

            int 建筑类型 = (int)项.BuildingType;
            建筑类型脏 |= _建筑类型[下标] != 建筑类型;
            _建筑类型[下标] = 建筑类型;

            int 占地宽 = (int)项.Width;
            占地宽脏 |= _占地宽[下标] != 占地宽;
            _占地宽[下标] = 占地宽;

            int 占地高 = (int)项.Height;
            占地高脏 |= _占地高[下标] != 占地高;
            _占地高[下标] = 占地高;

            int 建筑状态 = (int)项.BuildingState;
            建筑状态脏 |= _建筑状态[下标] != 建筑状态;
            _建筑状态[下标] = 建筑状态;

            int 塔等级 = (int)项.TowerLevel;
            塔等级脏 |= _塔等级[下标] != 塔等级;
            _塔等级[下标] = 塔等级;

            float 建造进度 = (float)AoeSim.Fixed.ToFloat(项.BuildingProgress);
            建造进度脏 |= _建造进度[下标] != 建造进度;
            _建造进度[下标] = 建造进度;

            float 建造总进度 = (float)AoeSim.Fixed.ToFloat(项.BuildingMaxProgress);
            建造总进度脏 |= _建造总进度[下标] != 建造总进度;
            _建造总进度[下标] = 建造总进度;

            int 驻军数量 = (int)项.GarrisonCount;
            驻军数量脏 |= _驻军数量[下标] != 驻军数量;
            _驻军数量[下标] = 驻军数量;

            int 驻军容量 = (int)项.GarrisonCapacity;
            驻军容量脏 |= _驻军容量[下标] != 驻军容量;
            _驻军容量[下标] = 驻军容量;

            int 维修状态 = (int)项.RepairState;
            维修状态脏 |= _维修状态[下标] != 维修状态;
            _维修状态[下标] = 维修状态;

            int 维修目标 = (int)项.RepairTarget;
            维修目标脏 |= _维修目标[下标] != 维修目标;
            _维修目标[下标] = 维修目标;

            int 城门状态 = (int)项.GateState;
            城门状态脏 |= _城门状态[下标] != 城门状态;
            _城门状态[下标] = 城门状态;

            long 生产兵种 = 项.ProdUnitType;
            生产兵种脏 |= _生产兵种[下标] != 生产兵种;
            _生产兵种[下标] = 生产兵种;

            long 生产剩余 = 项.ProdTicksLeft;
            生产剩余脏 |= _生产剩余刻[下标] != 生产剩余;
            _生产剩余刻[下标] = 生产剩余;

            long 生产总 = 项.ProdTicksTotal;
            生产总脏 |= _生产总刻[下标] != 生产总;
            _生产总刻[下标] = 生产总;

            long 生产队列 = 项.ProdQueueCount;
            生产队列脏 |= _生产队列[下标] != 生产队列;
            _生产队列[下标] = 生产队列;

            long 生产循环 = 项.ProdRepeat;
            生产循环脏 |= _生产循环[下标] != 生产循环;
            _生产循环[下标] = 生产循环;

            int 运输数量 = (int)项.TransportCount;
            运输数量脏 |= _运输数量[下标] != 运输数量;
            _运输数量[下标] = 运输数量;

            int 运输容量 = (int)项.TransportCapacity;
            运输容量脏 |= _运输容量[下标] != 运输容量;
            _运输容量[下标] = 运输容量;

            int 投石机 = (int)项.TrebuchetState;
            投石机脏 |= _投石机状态[下标] != 投石机;
            _投石机状态[下标] = 投石机;

            int 攻击 = (int)项.Damage;
            攻击脏 |= _攻击力[下标] != 攻击;
            _攻击力[下标] = 攻击;

            int 近战甲 = (int)项.ArmorMelee;
            近战甲脏 |= _近战护甲[下标] != 近战甲;
            _近战护甲[下标] = 近战甲;

            int 穿刺甲 = (int)项.ArmorPierce;
            穿刺甲脏 |= _穿刺护甲[下标] != 穿刺甲;
            _穿刺护甲[下标] = 穿刺甲;

            int 攻城甲 = (int)项.ArmorSiege;
            攻城甲脏 |= _攻城护甲[下标] != 攻城甲;
            _攻城护甲[下标] = 攻城甲;

            int 最小射程 = (int)项.RangeMin;
            最小射程脏 |= _最小射程[下标] != 最小射程;
            _最小射程[下标] = 最小射程;

            int 最大射程 = (int)项.RangeMax;
            最大射程脏 |= _最大射程[下标] != 最大射程;
            _最大射程[下标] = 最大射程;

            int 冷却 = (int)项.Cooldown;
            冷却脏 |= _冷却[下标] != 冷却;
            _冷却[下标] = 冷却;

            float 移速 = (float)AoeSim.Fixed.ToFloat(项.Speed);
            移速脏 |= _移速[下标] != 移速;
            _移速[下标] = 移速;

            float 视距 = (float)AoeSim.Fixed.ToFloat(项.Sight);
            视距脏 |= _视距[下标] != 视距;
            _视距[下标] = 视距;

            int 移动中 = (int)项.Moving;
            移动中脏 |= _移动中[下标] != 移动中;
            _移动中[下标] = 移动中;

            int 施工中 = (int)项.Constructing;
            施工中脏 |= _施工中[下标] != 施工中;
            _施工中[下标] = 施工中;

            long 研究类别 = 项.ResearchKind;
            研究类别脏 |= _研究类别[下标] != 研究类别;
            _研究类别[下标] = 研究类别;

            long 研究目标 = 项.ResearchTarget;
            研究目标脏 |= _研究目标[下标] != 研究目标;
            _研究目标[下标] = 研究目标;

            long 研究进度 = 项.ResearchProgress;
            研究进度脏 |= _研究进度[下标] != 研究进度;
            _研究进度[下标] = 研究进度;

            long 研究总进度 = 项.ResearchMaxProgress;
            研究总进度脏 |= _研究总进度[下标] != 研究总进度;
            _研究总进度[下标] = 研究总进度;

            long 集结X = 项.RallyX;
            集结X脏 |= _集结X[下标] != 集结X;
            _集结X[下标] = 集结X;

            long 集结Y = 项.RallyY;
            集结Y脏 |= _集结Y[下标] != 集结Y;
            _集结Y[下标] = 集结Y;

            long 集结目标 = 项.RallyTarget;
            集结目标脏 |= _集结目标[下标] != 集结目标;
            _集结目标[下标] = 集结目标;

            int 姿态 = (int)项.Stance;
            姿态脏 |= _姿态[下标] != 姿态;
            _姿态[下标] = 姿态;
        }
        _batch["tick"] = frame.Tick;
        _batch["count"] = 数量;
        // 只重新转换真正变化的列；其余键沿用上一帧已转换好的 Packed 数组，避免每 tick 全量整段拷贝。
        if (编号脏) { _batch["ids"] = _实体编号; 列转换次数++; }
        if (横脏) { _batch["x"] = _横坐标; 列转换次数++; }
        if (纵脏) { _batch["y"] = _纵坐标; 列转换次数++; }
        if (阵营脏) { _batch["team"] = _阵营; 列转换次数++; }
        if (类别脏) { _batch["kind"] = _类别; 列转换次数++; }
        if (生命脏) { _batch["hp"] = _生命值; 列转换次数++; }
        if (生命上限脏) { _batch["max_hp"] = _生命上限; 列转换次数++; }
        if (兵种脏) { _batch["unit_type"] = _兵种类; 列转换次数++; }
        if (资源类型脏) { _batch["node_type"] = _资源类型; 列转换次数++; }
        if (资源子类脏) { _batch["node_subtype"] = _资源子类; 列转换次数++; }
        if (资源剩余脏) { _batch["node_remaining"] = _资源剩余; 列转换次数++; }
        if (采集状态脏) { _batch["gather_state"] = _采集状态; 列转换次数++; }
        if (携带类型脏) { _batch["carry_type"] = _携带类型; 列转换次数++; }
        if (携带量脏) { _batch["carry_amount"] = _携带量; 列转换次数++; }
        if (携带上限脏) { _batch["carry_capacity"] = _携带上限; 列转换次数++; }
        if (建筑类型脏) { _batch["building_type"] = _建筑类型; 列转换次数++; }
        if (占地宽脏) { _batch["width"] = _占地宽; 列转换次数++; }
        if (占地高脏) { _batch["height"] = _占地高; 列转换次数++; }
        if (建筑状态脏) { _batch["building_state"] = _建筑状态; 列转换次数++; }
        if (塔等级脏) { _batch["tower_level"] = _塔等级; 列转换次数++; }
        if (建造进度脏) { _batch["building_progress"] = _建造进度; 列转换次数++; }
        if (建造总进度脏) { _batch["building_max_progress"] = _建造总进度; 列转换次数++; }
        if (驻军数量脏) { _batch["garrison_count"] = _驻军数量; 列转换次数++; }
        if (驻军容量脏) { _batch["garrison_capacity"] = _驻军容量; 列转换次数++; }
        if (维修状态脏) { _batch["repair_state"] = _维修状态; 列转换次数++; }
        if (维修目标脏) { _batch["repair_target"] = _维修目标; 列转换次数++; }
        if (城门状态脏) { _batch["gate_state"] = _城门状态; 列转换次数++; }
        if (生产兵种脏) { _batch["prod_unit"] = _生产兵种; 列转换次数++; }
        if (生产剩余脏) { _batch["prod_ticks_left"] = _生产剩余刻; 列转换次数++; }
        if (生产总脏) { _batch["prod_ticks_total"] = _生产总刻; 列转换次数++; }
        if (生产队列脏) { _batch["prod_queue"] = _生产队列; 列转换次数++; }
        if (生产循环脏) { _batch["prod_repeat"] = _生产循环; 列转换次数++; }
        if (运输数量脏) { _batch["transport_count"] = _运输数量; 列转换次数++; }
        if (运输容量脏) { _batch["transport_capacity"] = _运输容量; 列转换次数++; }
        if (投石机脏) { _batch["trebuchet_state"] = _投石机状态; 列转换次数++; }
        if (攻击脏) { _batch["damage"] = _攻击力; 列转换次数++; }
        if (近战甲脏) { _batch["armor_melee"] = _近战护甲; 列转换次数++; }
        if (穿刺甲脏) { _batch["armor_pierce"] = _穿刺护甲; 列转换次数++; }
        if (攻城甲脏) { _batch["armor_siege"] = _攻城护甲; 列转换次数++; }
        if (最小射程脏) { _batch["range_min"] = _最小射程; 列转换次数++; }
        if (最大射程脏) { _batch["range_max"] = _最大射程; 列转换次数++; }
        if (冷却脏) { _batch["cooldown"] = _冷却; 列转换次数++; }
        if (移速脏) { _batch["speed"] = _移速; 列转换次数++; }
        if (视距脏) { _batch["sight"] = _视距; 列转换次数++; }
        if (移动中脏) { _batch["moving"] = _移动中; 列转换次数++; }
        if (施工中脏) { _batch["constructing"] = _施工中; 列转换次数++; }
        if (研究类别脏) { _batch["research_kind"] = _研究类别; 列转换次数++; }
        if (研究目标脏) { _batch["research_target"] = _研究目标; 列转换次数++; }
        if (研究进度脏) { _batch["research_progress"] = _研究进度; 列转换次数++; }
        if (研究总进度脏) { _batch["research_max_progress"] = _研究总进度; 列转换次数++; }
        if (集结X脏) { _batch["rally_x"] = _集结X; 列转换次数++; }
        if (集结Y脏) { _batch["rally_y"] = _集结Y; 列转换次数++; }
        if (集结目标脏) { _batch["rally_target"] = _集结目标; 列转换次数++; }
        if (姿态脏) { _batch["stance"] = _姿态; 列转换次数++; }
        _全部转换 = false;
        _batchTick = frame.Tick;
        快照次数++;
        return _batch;
    }
}
