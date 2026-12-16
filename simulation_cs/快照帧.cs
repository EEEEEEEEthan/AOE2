using System.Collections.Generic;
using System.IO;

namespace AoeSim;

/// <summary>快照里的一条战役目标状态：编号、文案、种类、进度与目标值。</summary>
public struct 战役目标快照
{
    public string 编号;
    public string 文案;
    public long 种类;
    public long 进度;
    public long 目标值;
    public long 已完成;
}

public sealed partial class SnapshotFrame
{
    public long Tick;
    public long Turn;
    public long Phase = -1;
    public long WinnerTeam = -1;
    public long Reason = AoeSim.VictoryReason.None;
    public long EndTick = -1;

    /// <summary>本局启用的胜利规则位掩码，供目标面板展示胜利条件。</summary>
    public long RuleMask;
    public long WonderHoldTicks;
    public long RelicHoldTicks;
    public long ScoreTickLimit;

    /// <summary>本局是否开启全科技，供客户端科技界面按同一规则显示可研究项。</summary>
    public bool 全科技;
    /// <summary>战役任务编号与名称；非战役局为空字符串。</summary>
    public string 战役任务编号 = "";
    public string 战役名称 = "";
    /// <summary>最近一次触发事件给出的关卡提示，未触发时为空。</summary>
    public string 战役提示 = "";
    public 战役目标快照[] 战役目标列表 = System.Array.Empty<战役目标快照>();
    public long[] 战役触发已发生 = System.Array.Empty<long>();

    public long 视野宽度;
    public long 视野高度;
    public bool 包含视野;

    private byte[] _视野状态 = System.Array.Empty<byte>();

    /// <summary>
    /// 视野位图按需生成：构建时只记下来源与版本，真正需要编码或读取时才逐格物化，
    /// 避免每个观察者每帧无差别分配整张位图。
    /// </summary>
    public byte[] 视野状态
    {
        get
        {
            if (_视野状态.Length == 0 && 包含视野 && 视野来源 != null)
            {
                _视野状态 = 视野来源.缓存状态位图();
            }
            return _视野状态;
        }
        set => _视野状态 = value;
    }

    /// <summary>视野版本标识：随观察者视野变化递增且跨观察者唯一，表现层据此跳过未变化位图的拷贝与扫描。</summary>
    public long 视野版本 => 当前视野版本;

    /// <summary>快照是否已经物化过视野位图，供自测断言构建阶段保持懒加载。</summary>
    internal bool 视野位图已物化 => _视野状态.Length != 0;

    internal VisionGrid? 视野来源;
    internal long 当前视野版本;

    public PlayerSnapshot[] Players = System.Array.Empty<PlayerSnapshot>();

    /// <summary>玩家到队伍的映射（下标=玩家 id，值=队伍 id），供表现层显示同盟与队伍配色。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();

    /// <summary>玩家对玩家的外交关系矩阵（行优先），供外交面板与关系判定读取。</summary>
    public long[] PlayerRelations = System.Array.Empty<long>();

    public EntitySnapshot[] Entities = System.Array.Empty<EntitySnapshot>();

    /// <summary>为 true 时 Entities 只含新增/变化实体，RemovedEntities 含本帧消失的实体 id。</summary>
    public bool Delta;
    /// <summary>与 <see cref="Entities"/> 一一对应的字段掩码：仅这些字段被编码，其余沿用客户端上一帧的值。</summary>
    public ulong[] EntityMasks = System.Array.Empty<ulong>();
    public long[] RemovedEntities = System.Array.Empty<long>();

    /// <summary>分数曲线样本（与 Players 同队伍顺序），仅在变化或关键帧下发；分类分数与总分同序。</summary>
    public bool HasHistory;
    public long[] HistoryTicks = System.Array.Empty<long>();
    public long[][] HistoryScores = System.Array.Empty<long[]>();
    public long[][] 军事分数历史 = System.Array.Empty<long[]>();
    public long[][] 经济分数历史 = System.Array.Empty<long[]>();
    public long[][] 科技分数历史 = System.Array.Empty<long[]>();

    [System.ThreadStatic] private static List<EntitySnapshot>? _实体缓冲;
    [System.ThreadStatic] private static List<EntityVisibility>? _可见性缓冲;
    [System.ThreadStatic] private static Dictionary<long, long>? _物品栏缓冲;
    [System.ThreadStatic] private static MemoryStream? _编码流;
    [System.ThreadStatic] private static EntitySnapshot[]? _基座实体数组;
    [System.ThreadStatic] private static EntityVisibility[]? _基座可见性数组;
    [System.ThreadStatic] private static Dictionary<long, EntitySnapshot[]>? _队伍实体数组缓冲;
    [System.ThreadStatic] private static EntitySnapshot[]? _单观察者实体数组;

    /// <summary>
    /// 单次 tick 内与观察者无关部分的共享基座：全量实体投影、物品栏映射、玩家/队伍/关系、
    /// 历史曲线与比赛元信息只构建一次，供同 tick 的多个观察者按各自视野裁剪复用。
    /// </summary>
    public sealed class SnapshotBase
    {
        internal long Tick;
        internal long Turn;
        internal SnapshotLayout Layout;
        internal EntitySnapshot[] Entities = System.Array.Empty<EntitySnapshot>();
        internal EntityVisibility[] Visibility = System.Array.Empty<EntityVisibility>();
        internal long[] PlayerTeams = System.Array.Empty<long>();
        internal long[] PlayerRelations = System.Array.Empty<long>();
        internal PlayerSnapshot[] Players = System.Array.Empty<PlayerSnapshot>();
        internal bool HasMatch;
        internal long Phase = -1;
        internal long WinnerTeam = -1;
        internal long Reason = AoeSim.VictoryReason.None;
        internal long EndTick = -1;
        internal long RuleMask;
        internal long WonderHoldTicks;
        internal long RelicHoldTicks;
        internal long ScoreTickLimit;
        internal string 战役任务编号 = "";
        internal string 战役名称 = "";
        internal string 战役提示 = "";
        internal 战役目标快照[] 战役目标列表 = System.Array.Empty<战役目标快照>();
        internal long[] 战役触发已发生 = System.Array.Empty<long>();
        internal bool 全科技;
        internal bool HasHistory;
        internal long[] HistoryTicks = System.Array.Empty<long>();
        internal long[][] HistoryScores = System.Array.Empty<long[]>();
        internal long[][] 军事分数历史 = System.Array.Empty<long[]>();
        internal long[][] 经济分数历史 = System.Array.Empty<long[]>();
        internal long[][] 科技分数历史 = System.Array.Empty<long[]>();
    }

    /// <summary>裁剪实体所需的观察者无关分类（是否有队伍、队伍 id、是否为静态建筑），避免按视野筛选时再读组件列。</summary>
    internal readonly struct EntityVisibility
    {
        public readonly long Team;
        public readonly bool HasTeam;
        public readonly bool IsStructure;

        public EntityVisibility(long team, bool hasTeam, bool isStructure)
        {
            Team = team;
            HasTeam = hasTeam;
            IsStructure = isStructure;
        }
    }

    /// <summary>组合共享组件列组，只声明快照投影用到的子集。</summary>
    internal readonly struct SnapshotLayout
    {
        public readonly 资源列 资源;
        public readonly 阵营列 阵营;
        public readonly 位置列 位置;
        public readonly 移动列 移动;
        public readonly 生命列 生命;
        public readonly 战斗列 战斗;
        public readonly 资源节点列 资源节点;
        public readonly 猎物列 猎物;
        public readonly 采集列 采集;
        public readonly 修理列 修理;
        public readonly 施工列 施工;
        public readonly 建筑列 建筑;
        public readonly 驻军列 驻军;
        public readonly 玩家进度列 玩家进度;
        public readonly 奇观列 奇观;
        public readonly 国王列 国王;
        public readonly 圣物槽列 圣物槽;
        public readonly 投放点列 投放点;
        public readonly 僧侣列 僧侣;
        public readonly 圣物列 圣物;
        public readonly 贸易列 贸易;
        public readonly 运输列 运输;
        public readonly 生产列 生产;
        public readonly 投石机列 投石机;
        public readonly 研究槽列 研究槽;
        public readonly 领域列 领域;
        public readonly 集结点列 集结点;
        public readonly 指令列 指令;
        public readonly 攻击目标列 攻击目标;
        public readonly 交战列 交战;

        public SnapshotLayout(SimWorld world)
        {
            资源 = new 资源列(world);
            阵营 = new 阵营列(world);
            位置 = new 位置列(world);
            移动 = new 移动列(world);
            生命 = new 生命列(world);
            战斗 = new 战斗列(world);
            资源节点 = new 资源节点列(world);
            猎物 = new 猎物列(world);
            采集 = new 采集列(world);
            修理 = new 修理列(world);
            施工 = new 施工列(world);
            建筑 = new 建筑列(world);
            驻军 = new 驻军列(world);
            玩家进度 = new 玩家进度列(world);
            奇观 = new 奇观列(world);
            国王 = new 国王列(world);
            圣物槽 = new 圣物槽列(world);
            投放点 = new 投放点列(world);
            僧侣 = new 僧侣列(world);
            圣物 = new 圣物列(world);
            贸易 = new 贸易列(world);
            运输 = new 运输列(world);
            生产 = new 生产列(world);
            投石机 = new 投石机列(world);
            研究槽 = new 研究槽列(world);
            领域 = new 领域列(world);
            集结点 = new 集结点列(world);
            指令 = new 指令列(world);
            攻击目标 = new 攻击目标列(world);
            交战 = new 交战列(world);
        }
    }

    public static SnapshotFrame Build(
        SimWorld world,
        long turn,
        MatchState? match = null,
        VisionGrid? vision = null,
        long viewerTeam = -1) =>
        构建快照(world, turn, match, vision, viewerTeam, 复用实体缓冲: false);

    /// <summary>
    /// 单机/本地热路径：投影逻辑与 <see cref="Build"/> 完全一致，但把结果复制进本线程专用的
    /// 单观察者实体数组，稳态下不再每帧新建全量实体数组。仅适用于同一时刻只持有一份快照的
    /// 本地对局与回放；同一线程不得同时持有两份返回值（下一帧会原地覆盖数组）。
    /// </summary>
    internal static SnapshotFrame BuildReused(
        SimWorld world,
        long turn,
        MatchState? match = null,
        VisionGrid? vision = null,
        long viewerTeam = -1) =>
        构建快照(world, turn, match, vision, viewerTeam, 复用实体缓冲: true);

    private static SnapshotFrame 构建快照(
        SimWorld world,
        long turn,
        MatchState? match,
        VisionGrid? vision,
        long viewerTeam,
        bool 复用实体缓冲)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> entities = _实体缓冲 ??= new List<EntitySnapshot>();
        entities.Clear();
        Dictionary<long, long> inventories = _物品栏缓冲 ??= new Dictionary<long, long>();
        inventories.Clear();
        bool[] kingsAlive = match != null ? new bool[match.PlayerCount] : System.Array.Empty<bool>();
        foreach (long id in world.Entities())
        {
            if (layout.资源.组件.Has(id) && layout.阵营.组件.Has(id))
            {
                inventories[layout.阵营.组件.Get(id, layout.阵营.TeamId)] = id;
            }
            if (!layout.位置.组件.Has(id))
            {
                continue;
            }
            RecordKing(id, layout, kingsAlive);
            if (vision != null && viewerTeam >= 0 && !ShouldInclude(id, vision, viewerTeam, layout))
            {
                continue;
            }
            entities.Add(ProjectEntity(id, world, layout));
        }
        var frame = new SnapshotFrame
        {
            Tick = world.Tick,
            Turn = turn,
            Entities = 复用实体缓冲 ? 复制到单观察者实体数组(entities) : entities.ToArray(),
        };
        frame.PlayerTeams = world.Teams.Snapshot();
        frame.PlayerRelations = world.Teams.SnapshotRelations();
        if (vision != null)
        {
            附加视野(frame, vision);
        }
        if (match != null)
        {
            FillMatch(frame, world, match, layout, inventories, kingsAlive);
        }
        return frame;
    }

    /// <summary>
    /// 统计拥有位置组件、且经视野裁剪后对指定观察者仍可见的实体数。
    /// 供表现层自检复用，替代此前直接借用内部投影布局的写法，避免把内部类型暴露给表现层程序集。
    /// </summary>
    public static int 统计可见实体数(SimWorld world, VisionGrid? vision, long viewerTeam)
    {
        var 布局 = new SnapshotLayout(world);
        int 计数 = 0;
        foreach (long id in world.Entities())
        {
            if (!布局.位置.组件.Has(id))
            {
                continue;
            }
            if (vision != null && viewerTeam >= 0
                && !ShouldInclude(id, vision, viewerTeam, 布局))
            {
                continue;
            }
            计数 += 1;
        }
        return 计数;
    }

    /// <summary>
    /// 构建一个 tick 的共享基座：与观察者无关的全量实体投影、物品栏、玩家/队伍/关系与历史曲线
    /// 只遍历一次世界，随后 <see cref="FromBase"/> 可按各队伍视野裁剪而不重扫世界。
    /// </summary>
    internal static SnapshotBase BuildBase(SimWorld world, long turn, MatchState? match)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> entities = _实体缓冲 ??= new List<EntitySnapshot>();
        entities.Clear();
        List<EntityVisibility> visibility = _可见性缓冲 ??= new List<EntityVisibility>();
        visibility.Clear();
        Dictionary<long, long> inventories = _物品栏缓冲 ??= new Dictionary<long, long>();
        inventories.Clear();
        bool[] kingsAlive = match != null ? new bool[match.PlayerCount] : System.Array.Empty<bool>();
        foreach (long id in world.Entities())
        {
            bool hasTeam = layout.阵营.组件.Has(id);
            if (layout.资源.组件.Has(id) && hasTeam)
            {
                inventories[layout.阵营.组件.Get(id, layout.阵营.TeamId)] = id;
            }
            if (!layout.位置.组件.Has(id))
            {
                continue;
            }
            RecordKing(id, layout, kingsAlive);
            long team = layout.阵营.组件.Get(id, layout.阵营.TeamId);
            bool structure = layout.建筑.组件.Has(id)
                || layout.奇观.组件.Has(id)
                || layout.圣物槽.组件.Has(id);
            entities.Add(ProjectEntity(id, world, layout));
            visibility.Add(new EntityVisibility(team, hasTeam, structure));
        }
        var 共享基座 = new SnapshotBase
        {
            Tick = world.Tick,
            Turn = turn,
            Layout = layout,
            Entities = 复制到复用数组(entities, ref _基座实体数组),
            Visibility = 复制到复用数组(visibility, ref _基座可见性数组),
        };
        共享基座.PlayerTeams = world.Teams.Snapshot();
        共享基座.PlayerRelations = world.Teams.SnapshotRelations();
        if (match != null)
        {
            FillMatch(共享基座, world, match, layout, inventories, kingsAlive);
        }
        return 共享基座;
    }

    /// <summary>
    /// 从共享基座产出一个观察者的快照：只按视野过滤已投影好的实体并附上该观察者的视野位图，
    /// 队伍/关系/玩家/历史等共享数组直接复用（只读，不修改）。
    /// </summary>
    internal static SnapshotFrame FromBase(SnapshotBase shared, VisionGrid? vision, long viewerTeam)
    {
        List<EntitySnapshot> 实体列表 = _实体缓冲 ??= new List<EntitySnapshot>();
        实体列表.Clear();
        EntitySnapshot[] 全部实体 = shared.Entities;
        EntityVisibility[] 全部可见性 = shared.Visibility;
        for (int 索引 = 0; 索引 < 全部实体.Length; 索引++)
        {
            if (vision != null && viewerTeam >= 0 && !ShouldInclude(全部可见性[索引], 全部实体[索引], vision, viewerTeam))
            {
                continue;
            }
            实体列表.Add(全部实体[索引]);
        }
        var frame = new SnapshotFrame
        {
            Tick = shared.Tick,
            Turn = shared.Turn,
            Entities = 复制到队伍数组缓冲(viewerTeam, 实体列表),
        };
        frame.PlayerTeams = shared.PlayerTeams;
        frame.PlayerRelations = shared.PlayerRelations;
        if (vision != null)
        {
            附加视野(frame, vision);
        }
        if (shared.HasMatch)
        {
            frame.Phase = shared.Phase;
            frame.WinnerTeam = shared.WinnerTeam;
            frame.Reason = shared.Reason;
            frame.EndTick = shared.EndTick;
            frame.RuleMask = shared.RuleMask;
            frame.WonderHoldTicks = shared.WonderHoldTicks;
            frame.RelicHoldTicks = shared.RelicHoldTicks;
            frame.ScoreTickLimit = shared.ScoreTickLimit;
            frame.战役任务编号 = shared.战役任务编号;
            frame.战役名称 = shared.战役名称;
            frame.战役提示 = shared.战役提示;
            frame.战役目标列表 = shared.战役目标列表;
            frame.战役触发已发生 = shared.战役触发已发生;
            frame.全科技 = shared.全科技;
            frame.Players = shared.Players;
            frame.HasHistory = shared.HasHistory;
            frame.HistoryTicks = shared.HistoryTicks;
            frame.HistoryScores = shared.HistoryScores;
            frame.军事分数历史 = shared.军事分数历史;
            frame.经济分数历史 = shared.经济分数历史;
            frame.科技分数历史 = shared.科技分数历史;
        }
        return frame;
    }

    /// <summary>快照只记录视野来源与版本，位图留到真正读取/编码时按版本懒物化。</summary>
    private static void 附加视野(SnapshotFrame frame, VisionGrid vision)
    {
        frame.视野宽度 = vision.Width;
        frame.视野高度 = vision.Height;
        frame.视野来源 = vision;
        frame.当前视野版本 = vision.快照版本;
        frame.包含视野 = true;
    }

    private static T[] 复制到复用数组<T>(List<T> 来源, ref T[]? 缓存)
    {
        if (缓存 == null || 缓存.Length != 来源.Count)
        {
            缓存 = new T[来源.Count];
        }
        来源.CopyTo(缓存);
        return 缓存;
    }

    /// <summary>单观察者/单机热路径专用的实体数组缓冲：稳态长度不变时直接原地覆盖，不再新建全量数组。</summary>
    private static EntitySnapshot[] 复制到单观察者实体数组(List<EntitySnapshot> 来源)
    {
        if (_单观察者实体数组 == null || _单观察者实体数组.Length != 来源.Count)
        {
            _单观察者实体数组 = new EntitySnapshot[来源.Count];
        }
        来源.CopyTo(_单观察者实体数组);
        return _单观察者实体数组;
    }

    /// <summary>每个观察者保留一份实体数组缓冲：同一连接下一帧直接覆盖，避免逐帧新建全量数组。</summary>
    private static EntitySnapshot[] 复制到队伍数组缓冲(long viewerTeam, List<EntitySnapshot> 来源)
    {
        _队伍实体数组缓冲 ??= new Dictionary<long, EntitySnapshot[]>();
        if (!_队伍实体数组缓冲.TryGetValue(viewerTeam, out EntitySnapshot[]? 缓存)
            || 缓存.Length != 来源.Count)
        {
            缓存 = new EntitySnapshot[来源.Count];
            _队伍实体数组缓冲[viewerTeam] = 缓存;
        }
        来源.CopyTo(缓存);
        return 缓存;
    }

    private static void RecordKing(long id, in SnapshotLayout layout, bool[] kingsAlive)
    {
        if (kingsAlive.Length > 0 && layout.国王.组件.Has(id) && layout.阵营.组件.Has(id))
        {
            long kingOwner = layout.阵营.组件.Get(id, layout.阵营.TeamId);
            if (kingOwner >= 0 && kingOwner < kingsAlive.Length)
            {
                kingsAlive[kingOwner] = true;
            }
        }
    }

    private static EntitySnapshot ProjectEntity(long id, SimWorld world, in SnapshotLayout layout)
    {
        long kind = ClassifyEntity(id, layout);
        long team = layout.阵营.组件.Get(id, layout.阵营.TeamId);
        long hp = layout.生命.组件.Get(id, layout.生命.Hp);
        long maxHp = layout.生命.组件.Has(id)
            ? layout.生命.组件.Get(id, layout.生命.MaxHp)
            : hp;
        long unitType = ResolveUnitType(id, layout);
        // 战斗与移动属性取实体上的生效值（已叠加文明/时代/科技加成），与模拟层结算一致。
        long damage = 0;
        long armorMelee = 0;
        long armorPierce = 0;
        long armorSiege = 0;
        long rangeMin = 0;
        long rangeMax = 0;
        long cooldown = 0;
        if (layout.战斗.组件.Has(id))
        {
            damage = layout.战斗.组件.Get(id, layout.战斗.Damage);
            armorMelee = layout.战斗.组件.Get(id, layout.战斗.ArmorMelee);
            armorPierce = layout.战斗.组件.Get(id, layout.战斗.ArmorPierce);
            armorSiege = layout.战斗.组件.Get(id, layout.战斗.ArmorSiege);
            rangeMin = layout.战斗.组件.Get(id, layout.战斗.RangeMin);
            rangeMax = layout.战斗.组件.Get(id, layout.战斗.RangeMax);
            cooldown = layout.战斗.组件.Get(id, layout.战斗.Cooldown);
        }
        long speed = layout.移动.组件.Has(id)
            ? layout.移动.组件.Get(id, layout.移动.Speed)
            : 0;
        long nodeType = 0;
        long nodeSubtype = 0;
        long nodeRemaining = 0;
        if (layout.资源节点.组件.Has(id))
        {
            nodeType = layout.资源节点.组件.Get(id, layout.资源节点.NodeType);
            nodeSubtype = layout.资源节点.组件.Get(id, layout.资源节点.Subtype);
            nodeRemaining = layout.资源节点.组件.Get(id, layout.资源节点.Remaining);
        }
        else if (layout.猎物.组件.Has(id))
        {
            nodeSubtype = layout.猎物.组件.Get(id, layout.猎物.Species);
        }
        long gatherState = 0;
        long carryType = 0;
        long carryAmount = 0;
        long carryCapacity = 0;
        if (kind == EntityKind.Villager)
        {
            gatherState = layout.采集.组件.Get(id, layout.采集.GatherState);
            carryType = layout.采集.组件.Get(id, layout.采集.CarryType);
            carryAmount = layout.采集.组件.Get(id, layout.采集.CarryAmount);
            carryCapacity = layout.采集.组件.Get(id, layout.采集.CarryCapacity);
        }
        long buildingType = 0;
        long width = 0;
        long height = 0;
        long buildingState = 0;
        long buildingProgress = 0;
        long buildingMaxProgress = 0;
        long garrisonCount = 0;
        long garrisonCapacity = 0;
        long repairState = 0;
        long repairTarget = -1;
        long gateState = 建筑系统.GateClosed;
        long prodUnitType = ProductionSystem.None;
        long prodTicksLeft = 0;
        long prodTicksTotal = 0;
        long prodQueueCount = 0;
        long prodRepeat = 0;
        long transportCount = 0;
        long transportCapacity = 0;
        long trebuchetState = 0;
        long researchKind = ResearchSystem.KindNone;
        long researchTarget = 0;
        long researchProgress = 0;
        long researchMaxProgress = 0;
        long towerLevel = 0;
        long rallyX = -1;
        long rallyY = -1;
        long rallyTarget = -1;
        long moving = layout.移动.组件.Has(id)
            ? layout.移动.组件.Get(id, layout.移动.Active)
            : 0;
        long constructing = layout.施工.组件.Has(id) ? 1 : 0;
        long idle = 0;
        if (kind == EntityKind.Unit
            && moving == 0
            && constructing == 0
            && !layout.攻击目标.组件.Has(id)
            && !layout.交战.组件.Has(id)
            && (!layout.指令.组件.Has(id)
                || layout.指令.组件.Get(id, layout.指令.OrderType) == OrderSystem.TypeNone))
        {
            idle = 1;
        }
        if (layout.投石机.组件.Has(id))
        {
            trebuchetState = layout.投石机.组件.Get(id, layout.投石机.State);
        }
        if (kind == EntityKind.Villager && layout.修理.组件.Has(id))
        {
            repairState = layout.修理.组件.Get(id, layout.修理.State);
            repairTarget = layout.修理.组件.Get(id, layout.修理.TargetBase);
        }
        if (kind == EntityKind.Building)
        {
            buildingType = layout.建筑.组件.Get(id, layout.建筑.BuildingType);
            width = layout.建筑.组件.Get(id, layout.建筑.SizeWidth);
            height = layout.建筑.组件.Get(id, layout.建筑.SizeHeight);
            buildingState = layout.建筑.组件.Get(id, layout.建筑.State);
            buildingProgress = layout.建筑.组件.Get(id, layout.建筑.Progress);
            buildingMaxProgress = layout.建筑.组件.Get(id, layout.建筑.MaxProgress);
            if (BuildingTypes.IsGate(buildingType))
            {
                gateState = layout.建筑.组件.Get(id, layout.建筑.GateState);
            }
            if (buildingType == BuildingTypes.Tower)
            {
                towerLevel = layout.建筑.组件.Get(id, layout.建筑.TowerLevel);
            }
            if (layout.生产.组件.Has(id))
            {
                prodUnitType = layout.生产.组件.Get(id, layout.生产.ProdCurrent);
                prodTicksLeft = layout.生产.组件.Get(id, layout.生产.ProdTicksLeft);
                prodTicksTotal = layout.生产.组件.Get(id, layout.生产.ProdTicksTotal);
                prodQueueCount = layout.生产.组件.Get(id, layout.生产.ProdQueueCount);
                prodRepeat = layout.生产.组件.Get(id, layout.生产.ProdRepeat);
            }
            // 每建筑研究进度随实体快照下发，客户端可据此并行展示各建筑研究。
            if (layout.研究槽.组件.Has(id))
            {
                researchKind = layout.研究槽.组件.Get(id, layout.研究槽.ResearchKind);
                researchTarget = layout.研究槽.组件.Get(id, layout.研究槽.ResearchTarget);
                researchProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchProgress);
                researchMaxProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchMaxProgress);
            }
        }
        // 驻军账本既用于可驻军建筑，也用于可搭载步兵的冲车，统一按存在与否下发人数与容量。
        if (layout.驻军.组件.Has(id))
        {
            garrisonCount = layout.驻军.组件.Get(id, layout.驻军.Count);
            garrisonCapacity = layout.驻军.组件.Get(id, layout.驻军.Capacity);
        }
        if (layout.集结点.组件.Has(id))
        {
            long storedTarget = layout.集结点.组件.Get(id, layout.集结点.RallyTarget);
            // 目标实体已消失时不再下发集结点：表现层据此清除失效旗帜。
            if (storedTarget < 0 || world.IsAlive(storedTarget))
            {
                rallyX = layout.集结点.组件.Get(id, layout.集结点.RallyX);
                rallyY = layout.集结点.组件.Get(id, layout.集结点.RallyY);
                rallyTarget = storedTarget;
            }
        }
        if (layout.运输.组件.Has(id))
        {
            transportCount = layout.运输.组件.Get(id, layout.运输.Count);
            transportCapacity = layout.运输.组件.Get(id, layout.运输.Capacity);
        }
        // 最终视野半径与 VisionSystem 共用同源计算，含科技加成；无队伍实体（资源/弹道/尸体等）不下发。
        long sight = 0;
        if (layout.阵营.组件.Has(id))
        {
            bool isBuildingEntity = layout.建筑.组件.Has(id);
            bool isCombatEntity = layout.战斗.组件.Has(id);
            bool isMonkEntity = layout.僧侣.组件.Has(id);
            long armorClass = isCombatEntity
                ? layout.战斗.组件.Get(id, layout.战斗.ArmorClass)
                : UnitArmorClass.Infantry;
            sight = VisionSystem.SightRadius(
                world, team, isBuildingEntity, buildingType, isCombatEntity, unitType, armorClass, isMonkEntity);
        }
        long stance = layout.战斗.组件.Has(id)
            ? layout.战斗.组件.Get(id, layout.战斗.Stance)
            : CombatStance.Aggressive;
        long isKing = layout.国王.组件.Has(id) ? 1 : 0;
        return new 实体快照构建器
        {
            X = layout.位置.组件.Get(id, layout.位置.X),
            Y = layout.位置.组件.Get(id, layout.位置.Y),
            Team = team,
            Kind = kind,
            Hp = hp,
            NodeType = nodeType,
            NodeSubtype = nodeSubtype,
            NodeRemaining = nodeRemaining,
            GatherState = gatherState,
            CarryType = carryType,
            CarryAmount = carryAmount,
            CarryCapacity = carryCapacity,
            BuildingType = buildingType,
            Width = width,
            Height = height,
            BuildingState = buildingState,
            BuildingProgress = buildingProgress,
            BuildingMaxProgress = buildingMaxProgress,
            GarrisonCount = garrisonCount,
            GarrisonCapacity = garrisonCapacity,
            RepairState = repairState,
            RepairTarget = repairTarget,
            GateState = gateState,
            UnitType = unitType,
            MaxHp = maxHp,
            ProdUnitType = prodUnitType,
            ProdTicksLeft = prodTicksLeft,
            ProdTicksTotal = prodTicksTotal,
            ProdQueueCount = prodQueueCount,
            ProdRepeat = prodRepeat,
            TransportCount = transportCount,
            TransportCapacity = transportCapacity,
            TrebuchetState = trebuchetState,
            Damage = damage,
            ArmorMelee = armorMelee,
            ArmorPierce = armorPierce,
            ArmorSiege = armorSiege,
            RangeMin = rangeMin,
            RangeMax = rangeMax,
            Cooldown = cooldown,
            Speed = speed,
            ResearchKind = researchKind,
            ResearchTarget = researchTarget,
            ResearchProgress = researchProgress,
            ResearchMaxProgress = researchMaxProgress,
            TowerLevel = towerLevel,
            Moving = moving,
            Constructing = constructing,
            RallyX = rallyX,
            RallyY = rallyY,
            RallyTarget = rallyTarget,
            Idle = idle,
            Sight = sight,
            Stance = stance,
            IsKing = isKing,
        }.构建(id);
    }

    private static void FillMatch(
        SnapshotFrame frame,
        SimWorld world,
        MatchState match,
        in SnapshotLayout layout,
        Dictionary<long, long> inventories,
        bool[] kingsAlive)
    {
        比赛快照字段 数据 = 构建比赛字段(world, match, layout, inventories, kingsAlive);
        frame.Phase = 数据.Phase;
        frame.WinnerTeam = 数据.WinnerTeam;
        frame.Reason = 数据.Reason;
        frame.EndTick = 数据.EndTick;
        frame.RuleMask = 数据.RuleMask;
        frame.WonderHoldTicks = 数据.WonderHoldTicks;
        frame.RelicHoldTicks = 数据.RelicHoldTicks;
        frame.ScoreTickLimit = 数据.ScoreTickLimit;
        战役快照数据 战役 = 战役剧本.读取快照(world, match);
        frame.战役任务编号 = 战役.任务编号;
        frame.战役名称 = 战役.名称;
        frame.战役提示 = 战役.提示;
        frame.战役目标列表 = 战役.目标;
        frame.战役触发已发生 = 战役.触发已发生;
        frame.全科技 = 数据.全科技;
        frame.Players = 数据.Players;
        frame.HasHistory = 数据.HasHistory;
        frame.HistoryTicks = 数据.HistoryTicks;
        frame.HistoryScores = 数据.HistoryScores;
        frame.军事分数历史 = 数据.军事分数历史;
        frame.经济分数历史 = 数据.经济分数历史;
        frame.科技分数历史 = 数据.科技分数历史;
    }

    private static void FillMatch(
        SnapshotBase shared,
        SimWorld world,
        MatchState match,
        in SnapshotLayout layout,
        Dictionary<long, long> inventories,
        bool[] kingsAlive)
    {
        比赛快照字段 数据 = 构建比赛字段(world, match, layout, inventories, kingsAlive);
        shared.HasMatch = true;
        shared.Phase = 数据.Phase;
        shared.WinnerTeam = 数据.WinnerTeam;
        shared.Reason = 数据.Reason;
        shared.EndTick = 数据.EndTick;
        shared.RuleMask = 数据.RuleMask;
        shared.WonderHoldTicks = 数据.WonderHoldTicks;
        shared.RelicHoldTicks = 数据.RelicHoldTicks;
        shared.ScoreTickLimit = 数据.ScoreTickLimit;
        战役快照数据 战役 = 战役剧本.读取快照(world, match);
        shared.战役任务编号 = 战役.任务编号;
        shared.战役名称 = 战役.名称;
        shared.战役提示 = 战役.提示;
        shared.战役目标列表 = 战役.目标;
        shared.战役触发已发生 = 战役.触发已发生;
        shared.全科技 = 数据.全科技;
        shared.Players = 数据.Players;
        shared.HasHistory = 数据.HasHistory;
        shared.HistoryTicks = 数据.HistoryTicks;
        shared.HistoryScores = 数据.HistoryScores;
        shared.军事分数历史 = 数据.军事分数历史;
        shared.经济分数历史 = 数据.经济分数历史;
        shared.科技分数历史 = 数据.科技分数历史;
    }

    /// <summary>比赛元信息与历史曲线的计算产物，供 SnapshotFrame / SnapshotBase 两条填充路径共用，避免重复实现。</summary>
    private readonly struct 比赛快照字段
    {
        public readonly long Phase;
        public readonly long WinnerTeam;
        public readonly long Reason;
        public readonly long EndTick;
        public readonly long RuleMask;
        public readonly long WonderHoldTicks;
        public readonly long RelicHoldTicks;
        public readonly long ScoreTickLimit;
        public readonly bool 全科技;
        public readonly PlayerSnapshot[] Players;
        public readonly bool HasHistory;
        public readonly long[] HistoryTicks;
        public readonly long[][] HistoryScores;
        public readonly long[][] 军事分数历史;
        public readonly long[][] 经济分数历史;
        public readonly long[][] 科技分数历史;

        public 比赛快照字段(
            long phase,
            long winnerTeam,
            long reason,
            long endTick,
            long ruleMask,
            long wonderHoldTicks,
            long relicHoldTicks,
            long scoreTickLimit,
            bool 全科技,
            PlayerSnapshot[] players,
            bool hasHistory,
            long[] historyTicks,
            long[][] historyScores,
            long[][] 军事历史,
            long[][] 经济历史,
            long[][] 科技历史)
        {
            Phase = phase;
            WinnerTeam = winnerTeam;
            Reason = reason;
            EndTick = endTick;
            RuleMask = ruleMask;
            WonderHoldTicks = wonderHoldTicks;
            RelicHoldTicks = relicHoldTicks;
            ScoreTickLimit = scoreTickLimit;
            this.全科技 = 全科技;
            Players = players;
            HasHistory = hasHistory;
            HistoryTicks = historyTicks;
            HistoryScores = historyScores;
            军事分数历史 = 军事历史;
            经济分数历史 = 经济历史;
            科技分数历史 = 科技历史;
        }
    }

    private static 比赛快照字段 构建比赛字段(
        SimWorld world,
        MatchState match,
        in SnapshotLayout layout,
        Dictionary<long, long> inventories,
        bool[] kingsAlive) =>
        new(
            phase: match.Phase,
            winnerTeam: match.WinnerTeam,
            reason: match.Reason,
            endTick: match.EndTick,
            ruleMask: (long)match.Config.Rules,
            wonderHoldTicks: match.Config.WonderHoldTicks,
            relicHoldTicks: match.Config.RelicHoldTicks,
            scoreTickLimit: match.Config.ScoreTickLimit,
            全科技: match.Config.全科技,
            players: BuildPlayers(world, match, layout, inventories, kingsAlive),
            hasHistory: match.HistoryTicks.Count > 0,
            historyTicks: match.HistoryTicks.ToArray(),
            historyScores: match.HistoryScores.ToArray(),
            军事历史: match.军事分数历史.ToArray(),
            经济历史: match.经济分数历史.ToArray(),
            科技历史: match.科技分数历史.ToArray());

    private static PlayerSnapshot[] BuildPlayers(
        SimWorld world,
        MatchState match,
        in SnapshotLayout layout,
        Dictionary<long, long> inventories,
        bool[] kingsAlive)
    {
        var players = new PlayerSnapshot[match.PlayerCount];
        int 玩家数 = match.PlayerCount;
        long[] 采集村民数 = new long[玩家数 * 4];
        long[] 采集速率 = new long[玩家数 * 4];
        AccumulateGatherers(world, layout, 玩家数, 采集村民数, 采集速率);
        for (long team = 0; team < match.PlayerCount; team++)
        {
            PlayerState player = match.Player(team);
            long progressEntity = PlayerProgress.FindEntity(world, team);
            long age = progressEntity >= 0
                ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Age)
                : TechCatalog.AgeDark;
            long research = progressEntity >= 0
                ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Research)
                : 0;
            long researchHigh = progressEntity >= 0
                ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.ResearchHigh)
                : 0;
            long autoReseed = progressEntity >= 0
                ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.AutoReseed)
                : 0;
            // 玩家级研究态取该玩家第一项进行中的研究，供旧 HUD 单槽展示；每建筑细节见实体快照。
            ResearchSystem.TryGetActive(
                world,
                team,
                out long researchKind,
                out long researchTarget,
                out long researchProgress,
                out long researchMaxProgress);
            long wood = 0;
            long food = 0;
            long gold = 0;
            long stone = 0;
            if (inventories.TryGetValue(team, out long inventory))
            {
                wood = layout.资源.组件.Get(inventory, layout.资源.Wood);
                food = layout.资源.组件.Get(inventory, layout.资源.Food);
                gold = layout.资源.组件.Get(inventory, layout.资源.Gold);
                stone = layout.资源.组件.Get(inventory, layout.资源.Stone);
            }
            players[team] = new PlayerSnapshot
            {
                Team = team,
                Defeated = player.Defeated ? 1 : 0,
                Winner = player.Winner ? 1 : 0,
                Score = player.Score,
                Participants = player.Participants,
                Age = age,
                Research = research,
                ResearchHigh = researchHigh,
                ResearchKind = researchKind,
                ResearchTarget = researchTarget,
                ResearchProgress = researchProgress,
                ResearchMaxProgress = researchMaxProgress,
                Wood = wood,
                Food = food,
                Gold = gold,
                Stone = stone,
                MarketWood = MarketSystem.Rate(world, team, GameSim.ResourceWood),
                MarketFood = MarketSystem.Rate(world, team, GameSim.ResourceFood),
                MarketGold = MarketSystem.Rate(world, team, GameSim.ResourceGold),
                MarketStone = MarketSystem.Rate(world, team, GameSim.ResourceStone),
                PopulationUsed = PopulationSystem.Used(world, team),
                PopulationCap = PopulationSystem.Cap(world, team),
                Kills = match.Kills[team],
                Losses = match.Losses[team],
                Gathered = match.Gathered[team],
                ScoreMilitary = match.MilitaryScore[team],
                ScoreEconomy = match.EconomyScore[team],
                ScoreTech = match.TechScore[team],
                WonderHold = player.WonderHold,
                RelicHold = player.RelicHold,
                KingAlive = kingsAlive.Length > 0 && kingsAlive[team] ? 1 : 0,
                HadKing = player.HadKing ? 1 : 0,
                AutoReseed = autoReseed != 0 ? 1 : 0,
                PopulationCapMax = match.Config.PopulationCapMax,
                WoodGatherers = 采集村民数[team * 4 + GameSim.ResourceWood],
                FoodGatherers = 采集村民数[team * 4 + GameSim.ResourceFood],
                GoldGatherers = 采集村民数[team * 4 + GameSim.ResourceGold],
                StoneGatherers = 采集村民数[team * 4 + GameSim.ResourceStone],
                WoodGatherRate = 每秒速率(采集速率[team * 4 + GameSim.ResourceWood]),
                FoodGatherRate = 每秒速率(采集速率[team * 4 + GameSim.ResourceFood]),
                GoldGatherRate = 每秒速率(采集速率[team * 4 + GameSim.ResourceGold]),
                StoneGatherRate = 每秒速率(采集速率[team * 4 + GameSim.ResourceStone]),
            };
        }
        return players;
    }

    /// <summary>
    /// 按己方村民当前的携带资源种类归并采集统计：采集与返程两种状态都计入产出，
    /// 闲置/建造/修理中的村民不计入；速率叠加资源子类型倍率（浆果 1.5、尸体 2）。
    /// </summary>
    private static void AccumulateGatherers(
        SimWorld world,
        in SnapshotLayout layout,
        int 玩家数,
        long[] 村民数,
        long[] 速率)
    {
        foreach (long id in layout.采集.组件.Store.ActiveIds())
        {
            if (!world.IsAlive(id) || !layout.阵营.组件.Has(id))
            {
                continue;
            }
            long state = layout.采集.组件.Get(id, layout.采集.GatherState);
            if (state != GatherSystem.GatherStateGathering && state != GatherSystem.GatherStateReturning)
            {
                continue;
            }
            long team = layout.阵营.组件.Get(id, layout.阵营.TeamId);
            if (team < 0 || team >= 玩家数)
            {
                continue;
            }
            long node = layout.采集.组件.Get(id, layout.采集.NodeEntity);
            long kind = layout.采集.组件.Get(id, layout.采集.CarryType);
            if (state == GatherSystem.GatherStateGathering
                && layout.采集.组件.Get(id, layout.采集.CarryAmount) == 0)
            {
                kind = 目标资源种类(layout, node, kind);
            }
            if (kind < 0 || kind > 3)
            {
                continue;
            }
            long subtype = node >= 0 && layout.资源节点.组件.Has(node)
                ? layout.资源节点.组件.Get(node, layout.资源节点.Subtype)
                : ResourceSubtype.None;
            int slot = (int)(team * 4 + kind);
            村民数[slot] += 1;
            long 单次采集速率 = layout.采集.组件.Get(id, layout.采集.Rate)
                + layout.采集.组件.Get(id, layout.采集.采集速率加成列[(int)kind]);
            速率[slot] += ResourceSubtype.GatherRate(单次采集速率, subtype);
        }
    }

    /// <summary>未携带资源时按采集目标判定资源种类；活体猎物与旧数据按食物处理。</summary>
    private static long 目标资源种类(in SnapshotLayout layout, long node, long 兜底)
    {
        if (node >= 0 && layout.资源节点.组件.Has(node))
        {
            return layout.资源节点.组件.Get(node, layout.资源节点.NodeType);
        }
        if (node >= 0 && layout.猎物.组件.Has(node))
        {
            return GameSim.ResourceFood;
        }
        return 兜底;
    }

    /// <summary>tick 速率（定点）换算为每秒 0.1 资源单位的整数，30 tick = 1 秒。</summary>
    private static long 每秒速率(long 定点速率) => 定点速率 * 30 * 10 / Fixed.Scale;

    /// <summary>
    /// 快照里的兵种编号：战斗单位取战斗列；不带战斗的采集单位按通行域区分，
    /// 水面采集者标记为渔船，其余（村民）沿用村民编号。
    /// </summary>
    private static long ResolveUnitType(long id, in SnapshotLayout layout)
    {
        if (layout.战斗.组件.Has(id))
        {
            return layout.战斗.组件.Get(id, layout.战斗.UnitType);
        }
        if (!layout.采集.组件.Has(id))
        {
            return -1;
        }
        bool isWaterGatherer = layout.领域.组件.Has(id)
            && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water;
        return isWaterGatherer ? UnitDefs.FishingShip : UnitDefs.Villager;
    }

    private static long ClassifyEntity(long id, in SnapshotLayout layout)
    {
        // 农田同时持有 Building 与 ResourceNode：先判建筑，否则会被当成普通资源点丢掉建筑字段。
        if (layout.建筑.组件.Has(id))
        {
            return EntityKind.Building;
        }
        if (layout.资源节点.组件.Has(id))
        {
            return EntityKind.ResourceNode;
        }
        if (layout.猎物.组件.Has(id))
        {
            return EntityKind.HuntingAnimal;
        }
        if (layout.投放点.组件.Has(id))
        {
            return EntityKind.DropSite;
        }
        if (layout.采集.组件.Has(id))
        {
            return EntityKind.Villager;
        }
        if (layout.僧侣.组件.Has(id))
        {
            return EntityKind.Monk;
        }
        if (layout.圣物.组件.Has(id))
        {
            return EntityKind.Relic;
        }
        if (layout.圣物槽.组件.Has(id))
        {
            return EntityKind.RelicSlot;
        }
        if (layout.贸易.组件.Has(id))
        {
            return layout.领域.组件.Has(id)
                && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water
                ? EntityKind.TradeShip
                : EntityKind.TradeCart;
        }
        if (layout.运输.组件.Has(id))
        {
            return EntityKind.TransportShip;
        }
        if (layout.战斗.组件.Has(id))
        {
            return EntityKind.Unit;
        }
        return EntityKind.Inventory;
    }

    /// <summary>按观察者玩家裁剪快照：己方恒可见，中立与静态建筑按已探索，敌方单位仅当前可见。</summary>
    public static bool ShouldInclude(SimWorld world, long id, VisionGrid vision, long viewerTeam) =>
        ShouldInclude(id, vision, viewerTeam, new SnapshotLayout(world));

    /// <summary>单次调用场景建一套 layout；批量循环请先 <see cref="CreateLayout"/> 再复用重载。</summary>
    internal static SnapshotLayout CreateLayout(SimWorld world) => new(world);

    internal static bool ShouldInclude(long id, VisionGrid vision, long viewerTeam, in SnapshotLayout layout)
    {
        int tileX = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.X));
        int tileY = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.Y));
        bool hasTeam = layout.阵营.组件.Has(id);
        if (hasTeam && layout.阵营.组件.Get(id, layout.阵营.TeamId) == viewerTeam)
        {
            return true;
        }
        if (!hasTeam)
        {
            return vision.IsExplored(tileX, tileY);
        }
        bool structure = layout.建筑.组件.Has(id)
            || layout.奇观.组件.Has(id)
            || layout.圣物槽.组件.Has(id);
        if (structure)
        {
            return vision.IsExplored(tileX, tileY);
        }
        return vision.VisibleAt(tileX, tileY);
    }

    /// <summary>用共享基座里预存的分类裁剪实体，避免再读组件列。</summary>
    internal static bool ShouldInclude(in EntityVisibility visibility, in EntitySnapshot entity, VisionGrid vision, long viewerTeam)
    {
        int tileX = (int)Fixed.ToInt(entity.X);
        int tileY = (int)Fixed.ToInt(entity.Y);
        if (visibility.HasTeam && visibility.Team == viewerTeam)
        {
            return true;
        }
        if (!visibility.HasTeam)
        {
            return vision.IsExplored(tileX, tileY);
        }
        if (visibility.IsStructure)
        {
            return vision.IsExplored(tileX, tileY);
        }
        return vision.VisibleAt(tileX, tileY);
    }
}
