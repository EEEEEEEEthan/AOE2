using System.Linq;

namespace AoeSim;

/// <summary>
/// 实体快照字段契约的唯一来源：字段读取、构建器写入、线上增量掩码位、投影键与定点标记都集中于此。
/// 编码、解码与投影都遍历这里；线上序列由本表按掩码位排序派生，新增字段只改本表与结构声明。
/// </summary>
internal static class 实体快照列
{
    internal const int 字段数 = 55;

    internal delegate long 读取器(in EntitySnapshot 快照);

    internal delegate void 写入器(ref 实体快照构建器 构建器, long 值);

    /// <summary>投影到表现层时的取值口径：整数直取，定点先转浮点。</summary>
    internal enum 投影类型
    {
        整数,
        定点,
    }

    internal readonly struct 列定义
    {
        public readonly int 掩码位;
        public readonly int 构造序;
        public readonly string 投影键;
        public readonly 投影类型 投影类型;
        public readonly bool 参与投影;
        public readonly 读取器 读取;
        public readonly 写入器 写入;

        public 列定义(
            int 掩码位,
            int 构造序,
            string 投影键,
            投影类型 投影类型,
            bool 参与投影,
            读取器 读取,
            写入器 写入)
        {
            this.掩码位 = 掩码位;
            this.构造序 = 构造序;
            this.投影键 = 投影键;
            this.投影类型 = 投影类型;
            this.参与投影 = 参与投影;
            this.读取 = 读取;
            this.写入 = 写入;
        }
    }

    internal static readonly 列定义[] 全部 =
    {
        new(掩码位: 0, 构造序: 0, 投影键: "x", 投影类型: 投影类型.定点, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.X,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.X = 值),
        new(掩码位: 1, 构造序: 1, 投影键: "y", 投影类型: 投影类型.定点, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Y,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Y = 值),
        new(掩码位: 2, 构造序: 2, 投影键: "team", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Team,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Team = 值),
        new(掩码位: 3, 构造序: 3, 投影键: "kind", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Kind,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Kind = 值),
        new(掩码位: 4, 构造序: 4, 投影键: "hp", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Hp,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Hp = 值),
        new(掩码位: 5, 构造序: 5, 投影键: "node_type", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.NodeType,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.NodeType = 值),
        new(掩码位: 6, 构造序: 6, 投影键: "node_subtype", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.NodeSubtype,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.NodeSubtype = 值),
        new(掩码位: 7, 构造序: 7, 投影键: "node_remaining", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.NodeRemaining,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.NodeRemaining = 值),
        new(掩码位: 8, 构造序: 8, 投影键: "gather_state", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.GatherState,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.GatherState = 值),
        new(掩码位: 9, 构造序: 9, 投影键: "carry_type", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.CarryType,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.CarryType = 值),
        new(掩码位: 10, 构造序: 10, 投影键: "carry_amount", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.CarryAmount,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.CarryAmount = 值),
        new(掩码位: 53, 构造序: 11, 投影键: "carry_capacity", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.CarryCapacity,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.CarryCapacity = 值),
        new(掩码位: 11, 构造序: 12, 投影键: "building_type", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.BuildingType,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.BuildingType = 值),
        new(掩码位: 12, 构造序: 13, 投影键: "width", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Width,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Width = 值),
        new(掩码位: 13, 构造序: 14, 投影键: "height", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Height,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Height = 值),
        new(掩码位: 14, 构造序: 15, 投影键: "building_state", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.BuildingState,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.BuildingState = 值),
        new(掩码位: 15, 构造序: 16, 投影键: "building_progress", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.BuildingProgress,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.BuildingProgress = 值),
        new(掩码位: 16, 构造序: 17, 投影键: "building_max_progress", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.BuildingMaxProgress,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.BuildingMaxProgress = 值),
        new(掩码位: 17, 构造序: 18, 投影键: "garrison_count", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.GarrisonCount,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.GarrisonCount = 值),
        new(掩码位: 18, 构造序: 19, 投影键: "garrison_capacity", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.GarrisonCapacity,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.GarrisonCapacity = 值),
        new(掩码位: 19, 构造序: 20, 投影键: "repair_state", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RepairState,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RepairState = 值),
        new(掩码位: 20, 构造序: 21, 投影键: "repair_target", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RepairTarget,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RepairTarget = 值),
        new(掩码位: 21, 构造序: 22, 投影键: "gate_state", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.GateState,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.GateState = 值),
        new(掩码位: 22, 构造序: 23, 投影键: "unit_type", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.UnitType,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.UnitType = 值),
        new(掩码位: 23, 构造序: 24, 投影键: "max_hp", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.MaxHp,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.MaxHp = 值),
        new(掩码位: 24, 构造序: 25, 投影键: "prod_unit", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ProdUnitType,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ProdUnitType = 值),
        new(掩码位: 25, 构造序: 26, 投影键: "prod_ticks_left", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ProdTicksLeft,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ProdTicksLeft = 值),
        new(掩码位: 26, 构造序: 27, 投影键: "prod_ticks_total", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ProdTicksTotal,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ProdTicksTotal = 值),
        new(掩码位: 27, 构造序: 28, 投影键: "prod_queue", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ProdQueueCount,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ProdQueueCount = 值),
        new(掩码位: 28, 构造序: 29, 投影键: "prod_repeat", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ProdRepeat,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ProdRepeat = 值),
        new(掩码位: 29, 构造序: 30, 投影键: "transport_count", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.TransportCount,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.TransportCount = 值),
        new(掩码位: 30, 构造序: 31, 投影键: "transport_capacity", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.TransportCapacity,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.TransportCapacity = 值),
        new(掩码位: 31, 构造序: 32, 投影键: "trebuchet_state", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.TrebuchetState,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.TrebuchetState = 值),
        new(掩码位: 32, 构造序: 33, 投影键: "damage", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Damage,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Damage = 值),
        new(掩码位: 33, 构造序: 34, 投影键: "armor_melee", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ArmorMelee,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ArmorMelee = 值),
        new(掩码位: 34, 构造序: 35, 投影键: "armor_pierce", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ArmorPierce,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ArmorPierce = 值),
        new(掩码位: 35, 构造序: 36, 投影键: "armor_siege", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ArmorSiege,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ArmorSiege = 值),
        new(掩码位: 36, 构造序: 37, 投影键: "range_min", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RangeMin,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RangeMin = 值),
        new(掩码位: 37, 构造序: 38, 投影键: "range_max", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RangeMax,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RangeMax = 值),
        new(掩码位: 38, 构造序: 39, 投影键: "cooldown", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Cooldown,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Cooldown = 值),
        new(掩码位: 39, 构造序: 40, 投影键: "speed", 投影类型: 投影类型.定点, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Speed,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Speed = 值),
        new(掩码位: 40, 构造序: 41, 投影键: "research_kind", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ResearchKind,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ResearchKind = 值),
        new(掩码位: 41, 构造序: 42, 投影键: "research_target", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ResearchTarget,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ResearchTarget = 值),
        new(掩码位: 42, 构造序: 43, 投影键: "research_progress", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ResearchProgress,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ResearchProgress = 值),
        new(掩码位: 43, 构造序: 44, 投影键: "research_max_progress", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.ResearchMaxProgress,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.ResearchMaxProgress = 值),
        new(掩码位: 44, 构造序: 45, 投影键: "tower_level", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.TowerLevel,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.TowerLevel = 值),
        new(掩码位: 45, 构造序: 46, 投影键: "moving", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Moving,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Moving = 值),
        new(掩码位: 46, 构造序: 47, 投影键: "constructing", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Constructing,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Constructing = 值),
        new(掩码位: 47, 构造序: 48, 投影键: "rally_x", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RallyX,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RallyX = 值),
        new(掩码位: 48, 构造序: 49, 投影键: "rally_y", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RallyY,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RallyY = 值),
        new(掩码位: 49, 构造序: 50, 投影键: "rally_target", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.RallyTarget,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.RallyTarget = 值),
        new(掩码位: 50, 构造序: 51, 投影键: "idle", 投影类型: 投影类型.整数, 参与投影: false,
            读取: static (in EntitySnapshot 快照) => 快照.Idle,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Idle = 值),
        new(掩码位: 51, 构造序: 52, 投影键: "sight", 投影类型: 投影类型.定点, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Sight,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Sight = 值),
        new(掩码位: 52, 构造序: 53, 投影键: "stance", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.Stance,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.Stance = 值),
        new(掩码位: 54, 构造序: 54, 投影键: "is_king", 投影类型: 投影类型.整数, 参与投影: true,
            读取: static (in EntitySnapshot 快照) => 快照.IsKing,
            写入: static (ref 实体快照构建器 构建器, long 值) => 构建器.IsKing = 值),
    };

    /// <summary>线上序列按掩码位升序派生，保证编码/解码读取顺序与原手写顺序一致，不再维护第二份清单。</summary>
    internal static readonly 列定义[] 线上序列 = 全部.OrderBy(列 => 列.掩码位).ToArray();
}
