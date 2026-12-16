using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 模拟门面：只保留核心状态、构造与本局玩家文明等编排入口。
/// 生成、经济、指令、循环与流场分别落在同名 partial 文件，新功能应落到对应职责文件或既有 System。
/// </summary>
public sealed partial class GameSim
{
    public const long ResourceWood = 0;
    public const long ResourceFood = 1;
    public const long ResourceGold = 2;
    public const long ResourceStone = 3;

    /// <summary>中立野生动物队伍：不与任何玩家开战，也不会被自动索敌。</summary>
    public const long GaiaTeam = -1;

    public const double DefaultSightTiles = 4.0;

    /// <summary>流场缓存容量的请求上限；实际容量再按地图面积与内存预算收敛，见 FlowFieldCache.计算容量。</summary>
    public const int DefaultFieldCacheCapacity = 128;

    /// <summary>
    /// 流场缓存常驻内存预算。流场是派生数据、可淘汰可重建，把总常驻内存约束在预算内，
    /// 避免固定 128 容量在最大 256×256 地图下膨胀到约百 MB。
    /// </summary>
    public const long DefaultFieldCacheMemoryBudget = 16L * 1024 * 1024;

    public SimWorld World { get; }
    public NavGrid Grid { get; }
    public TerrainGrid Terrain { get; }
    public SpatialHash Spatial { get; }
    public OccupancyMap Occupancy { get; }
    public Lockstep Lockstep { get; }
    public MatchState? Match { get; internal set; }

    /// <summary>本局是否开启全科技；无对局配置时按关闭处理。</summary>
    public bool 全科技 => Match?.Config.全科技 ?? false;

    public TutorialScenario? Tutorial { get; set; }
    public 战役剧本? 战役 { get; set; }
    public List<VisionGrid> Vision { get; } = new();

    /// <summary>玩家到队伍的映射；默认每位玩家自成一支队伍。</summary>
    public TeamAlliance Teams => World.Teams;

    /// <summary>建筑与单位视野均由类型/兵种自身的 SightTiles 决定，科技视野加成在建筑上叠加。</summary>
    private readonly FlowFieldCache _fieldCache;
    private readonly 通行性缓存 _通行性缓存 = new();
    private readonly PlayerEntityIndex _inventoryIndex = new();
    private readonly PlayerEntityIndex _progressIndex = new();
    private readonly VisionSystem _visionSystem = new();
    private bool _spatialReady;

    /// <summary>当前流场缓存中的条目数，供性能测试与监控断言。</summary>
    public int FieldCacheCount => _fieldCache.Count;

    public int FieldCacheCapacity => _fieldCache.Capacity;

    /// <summary>当前流场缓存占用的常驻字节估算，供内存上界回归测试断言。</summary>
    public long FieldCacheEstimatedBytes => _fieldCache.估计常驻字节;

    /// <summary>累计按目标格取流场次数，供命中率统计。</summary>
    public long FieldCacheLookupsTotal => _fieldCache.LookupsTotal;

    /// <summary>累计直接命中的取流场次数。</summary>
    public long FieldCacheHitsTotal => _fieldCache.HitsTotal;

    public double FieldCacheHitRate => _fieldCache.HitRate;

    /// <summary>本 tick 新建的流场数；每次 SimulateTick 开始时清零，不进校验和。</summary>
    public int FieldsCreatedThisTick => _fieldCache.CreatedThisTick;

    public long FieldsCreatedTotal => _fieldCache.CreatedTotal;

    /// <summary>累计实际计算通行性的次数（缓存未命中的 <see cref="Traversal.CellPassable"/> 调用），供性能回归断言缓存复用效果。</summary>
    public long 通行性判定次数 => _通行性缓存.判定次数;

    /// <summary>本 tick 视野系统实际重新揭示的实体数，供增量视野的回归测试断言。</summary>
    public int VisionRevealsThisTick => _visionSystem.LastRevealedEntities;

    /// <summary>本 tick 视野系统处理的候选实体数；静止 tick 应为 0，供增量视野的回归测试断言。</summary>
    public int 每帧视野处理实体数 => _visionSystem.最近处理实体数;

    public GameSim(
        NavGrid grid,
        long seed = 1,
        int playerCount = 2,
        int ticksPerTurn = 6,
        MatchConfig? matchConfig = null,
        TerrainGrid? terrain = null,
        int fieldCacheCapacity = DefaultFieldCacheCapacity,
        long[]? civIds = null,
        long[]? playerTeams = null)
    {
        Grid = grid;
        Terrain = terrain ?? TerrainGrid.Flat(grid.Width, grid.Height);
        if (Terrain.Width != grid.Width || Terrain.Height != grid.Height)
        {
            throw new System.ArgumentException("terrain dimensions must match nav grid");
        }
        _fieldCache = new FlowFieldCache(Grid, Terrain, fieldCacheCapacity, _通行性缓存);
        World = new SimWorld(seed);
        World.Teams = new TeamAlliance(playerCount, playerTeams);
        World.PopulationCapMax = PopulationSystem.NormalizeCapMax(
            matchConfig?.PopulationCapMax ?? PopulationSystem.DefaultCapMax);
        Spatial = new SpatialHash(4);
        Occupancy = new OccupancyMap(grid.Width, grid.Height);
        Lockstep = new Lockstep(playerCount, ticksPerTurn);
        for (int player = 0; player < playerCount; player++)
        {
            Vision.Add(new VisionGrid(grid.Width, grid.Height));
        }
        if (matchConfig != null)
        {
            Match = MatchState.Create(World, Lockstep.PlayerCount, matchConfig);
        }
        if (civIds != null && civIds.Length > 0)
        {
            for (int player = 0; player < Lockstep.PlayerCount; player++)
            {
                long civ = player < civIds.Length ? civIds[player] : CivilizationCatalog.Generic;
                Progress(player).Civ = CivilizationCatalog.IsValid(civ)
                    ? civ
                    : CivilizationCatalog.Generic;
            }
        }
    }

    /// <summary>
    /// 读档专用：组件数据已恢复后，重建不落盘的派生索引（玩家库存 / 进度实体索引）。
    /// 空间哈希、占用图与流场由第一次 <see cref="SimulateTick"/> 从脏集合全量重建。
    /// </summary>
    internal void RestoreDerivedIndexes()
    {
        int resourceId = World.ComponentId(SimComponents.Resource);
        int progressId = World.ComponentId(SimComponents.PlayerProgress);
        foreach (long id in World.Entities())
        {
            if (!World.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            long team = World.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            if (resourceId >= 0 && World.HasComponent(id, resourceId)
                && !_inventoryIndex.Contains(team))
            {
                _inventoryIndex.Set(team, id);
            }
            if (progressId >= 0 && World.HasComponent(id, progressId))
            {
                _progressIndex.Set(team, id);
                World.RegisterPlayerEntity(SimComponents.PlayerProgress, team, id);
            }
            if (World.HasComponent(id, SimComponents.MarketState)
                && !World.TryGetPlayerEntity(SimComponents.MarketState, team, out _))
            {
                World.RegisterPlayerEntity(SimComponents.MarketState, team, id);
            }
            if (World.HasComponent(id, SimComponents.Population)
                && !World.TryGetPlayerEntity(SimComponents.Population, team, out _))
            {
                World.RegisterPlayerEntity(SimComponents.Population, team, id);
            }
        }
        建筑系统.重建城门层(World, Grid);
    }

    /// <summary>某玩家本局所选文明，以进度实体为唯一来源；越界或未初始化返回通用文明。</summary>
    public long Civ(long team)
    {
        if (team < 0 || team >= Lockstep.PlayerCount)
        {
            return CivilizationCatalog.Generic;
        }
        long entity = PlayerProgress.FindEntity(World, team);
        if (entity < 0)
        {
            return CivilizationCatalog.Generic;
        }
        long civ = World.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Civ);
        return CivilizationCatalog.IsValid(civ) ? civ : CivilizationCatalog.Generic;
    }
}
