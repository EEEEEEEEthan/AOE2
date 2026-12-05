using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 增量视野：只为「本 tick 位置/队伍/视距变化」的实体更新视野贡献，静止实体沿用上一 tick 的结果。
/// 每个实体缓存自己揭示过的格子列表，移动时先把旧贡献从同队各玩家网格撤销，再写入新贡献；
/// 同一格由多个实体覆盖时用每格覆盖计数区分，避免撤销一个实体的贡献时误熄仍被他人覆盖的格子。
/// 视野网格仍按玩家持有；研究制图学后同队玩家共享揭示结果（各自保留独立的已探索记录），
/// 未研究前仅揭示自己网格。
/// 候选实体取「有队伍」组件的实体集合（单位/建筑/哨塔），跳过资源、弹道、尸体等。
/// 视距按实体区分：作战单位读取 <see cref="UnitDefs"/> 的兵种视野，建筑以基础视野叠加科技，
/// 村民/贸易/运输等非战斗单位沿用基础视野，僧侣单独给定。
/// </summary>
public sealed class VisionSystem
{
    /// <summary>单个实体的视野缓存：上次揭示的位置、视距、所属队伍与格子列表。</summary>
    private sealed class EntityVision
    {
        public long X;
        public long Y;
        public long Radius;
        public long Team;
        public long OwnerPlayer;
        public int[] Cells = System.Array.Empty<int>();
        public int CellCount;
        public int Generation;

        /// <summary>因「间谍」科技而额外看到该实体的队伍位掩码（不含其本队）。</summary>
        public long SpyMask;

        /// <summary>披露给间谍队伍的单格下标；-1 表示无需披露。</summary>
        public int SpyCell = -1;
    }

    private readonly int[] _spyCellBuffer = new int[1];

    private readonly Dictionary<long, EntityVision> _cache = new();
    private readonly List<long> _stale = new();

    /// <summary>本 tick 各队伍的研究位图快照，避免逐实体重复读取玩家进度实体。</summary>
    private readonly Dictionary<long, 研究位图> _teamResearch = new();
    private long[] _gridTeams = System.Array.Empty<long>();
    private int _generation;
    private bool _initialized;
    private long _relationVersion = -1;

    /// <summary>
    /// 本 tick 每名玩家所属队伍是否已研究制图学。研究进度按玩家存储，制图学是队伍级门槛，
    /// 队伍内任一成员研究后全队共享；变化时整表失效重建，保证静止实体的增量贡献同步扩大。
    /// </summary>
    private bool[] _cartographySnapshot = System.Array.Empty<bool>();

    /// <summary>最近一次 <see cref="Step"/> 中实际重新揭示的实体数，供增量维护的回归测试断言。</summary>
    public int LastRevealedEntities { get; private set; }

    /// <summary>
    /// 实体的最终视野半径（Fixed 定点，含科技加成）。建筑按类型取基础视野（哨站远高于普通建筑）
    /// 再叠加建筑视野科技；作战单位取兵种视野并叠加对应对象的追踪类科技；僧侣、村民/贸易/运输取固定基础值。
    /// <see cref="Step"/> 与快照构建共用此方法，保证选择面板显示与真实揭示半径同源、不漂移。
    /// </summary>
    public static long SightRadius(
        SimWorld world,
        long entityTeam,
        bool isBuilding,
        long buildingType,
        bool isCombat,
        long unitType,
        long armorClass,
        bool isMonk)
    {
        return 按研究计算视距(
            读取队伍研究位图(world, entityTeam),
            isBuilding, buildingType, isCombat, unitType, armorClass, isMonk);
    }

    /// <summary>读取某队伍的研究位图；无进度实体视为未研究任何科技。</summary>
    private static 研究位图 读取队伍研究位图(SimWorld world, long entityTeam)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, entityTeam, out long entity))
        {
            return 研究位图.空;
        }
        return TechCatalog.ReadResearch(world, entity);
    }

    /// <summary>本 tick 内某队伍研究位图的缓存读取：首次读取后同一 tick 内复用。</summary>
    private 研究位图 队伍研究快照(SimWorld world, long entityTeam)
    {
        if (_teamResearch.TryGetValue(entityTeam, out 研究位图 mask))
        {
            return mask;
        }
        mask = 读取队伍研究位图(world, entityTeam);
        _teamResearch[entityTeam] = mask;
        return mask;
    }

    /// <summary>
    /// 刷新每名玩家所属队伍的制图学研究状态；返回本 tick 是否发生队伍可见范围变化。
    /// 首次调用会填充快照，与外交关系首帧重建同路径清空缓存。
    /// </summary>
    private bool RefreshCartographySnapshot(SimWorld world, TeamAlliance teams)
    {
        int count = teams.PlayerCount;
        if (_cartographySnapshot.Length != count)
        {
            _cartographySnapshot = new bool[count];
        }
        bool changed = false;
        for (int player = 0; player < count; player++)
        {
            bool has = TechCatalog.AnyTeamMemberResearched(
                world, teams, teams.TeamOf(player), TechCatalog.TechCartography);
            if (_cartographySnapshot[player] != has)
            {
                _cartographySnapshot[player] = has;
                changed = true;
            }
        }
        return changed;
    }

    /// <summary>某玩家所属队伍是否已研究制图学；越界视为未研究。</summary>
    private bool CartographyFor(long player) =>
        player >= 0 && player < _cartographySnapshot.Length
        && _cartographySnapshot[(int)player];

    /// <summary>按已读出的研究位图计算最终视野半径，供 <see cref="Step"/> 用队伍快照复用。</summary>
    private static long 按研究计算视距(
        研究位图 research,
        bool isBuilding,
        long buildingType,
        bool isCombat,
        long unitType,
        long armorClass,
        bool isMonk)
    {
        if (isBuilding)
        {
            long baseRadius = Fixed.FromFloat(BuildingTypes.SightTiles(buildingType));
            return baseRadius + TechCatalog.TechBonus(
                research, TechCatalog.StatSightRange, TechCatalog.TargetBuilding);
        }
        if (isCombat)
        {
            long baseRadius = Fixed.FromFloat(UnitDefs.Get(unitType).SightTiles);
            return baseRadius + TechCatalog.TechBonus(
                research, TechCatalog.StatSightRange,
                TechCatalog.TargetOfUnit(unitType, armorClass));
        }
        if (isMonk)
        {
            return Fixed.FromFloat(UnitDefs.MonkSightTiles);
        }
        return Fixed.FromFloat(UnitDefs.VillagerSightTiles);
    }

    public void Step(
        SimWorld world, IReadOnlyList<VisionGrid> grids,
        VisionMode visibility = VisionMode.Normal)
    {
        int teamComponentId = world.ComponentId(SimComponents.Team);
        int positionComponentId = world.ComponentId(SimComponents.Position);
        if (teamComponentId < 0 || positionComponentId < 0 || grids.Count == 0)
        {
            return;
        }
        ComponentAccess teamAccess = world.Access(teamComponentId);
        ComponentAccess positionAccess = world.Access(positionComponentId);
        int teamIdColumn = teamAccess.Column(SimComponents.TeamId);
        int xColumn = positionAccess.Column(SimComponents.X);
        int yColumn = positionAccess.Column(SimComponents.Y);

        int combatComponentId = world.ComponentId(SimComponents.Combat);
        ComponentAccess combatAccess = default;
        int unitTypeColumn = -1;
        int armorClassColumn = -1;
        if (combatComponentId >= 0)
        {
            combatAccess = world.Access(combatComponentId);
            unitTypeColumn = combatAccess.Column(SimComponents.UnitType);
            armorClassColumn = combatAccess.Column(SimComponents.ArmorClass);
        }
        int buildingComponentId = world.ComponentId(SimComponents.Building);
        ComponentAccess buildingAccess = default;
        int buildingTypeColumn = -1;
        if (buildingComponentId >= 0)
        {
            buildingAccess = world.Access(buildingComponentId);
            buildingTypeColumn = buildingAccess.Column(SimComponents.BuildingType);
        }
        bool hasMonk = world.ComponentId(SimComponents.Monk) >= 0;

        TeamAlliance teams = world.Teams;
        if (_gridTeams.Length != grids.Count)
        {
            _gridTeams = new long[grids.Count];
        }
        for (int player = 0; player < grids.Count; player++)
        {
            _gridTeams[player] = teams.TeamOf(player);
        }

        bool cartographyChanged = RefreshCartographySnapshot(world, teams);
        // 首帧（含读档后第一帧）、外交关系变动或制图学研究状态变动时，网格里的可见贡献按旧规则展开，
        // 需整体清空重建。
        if (!_initialized || teams.Version != _relationVersion || cartographyChanged)
        {
            for (int player = 0; player < grids.Count; player++)
            {
                grids[player].ClearVisible();
            }
            _cache.Clear();
            _relationVersion = teams.Version;
            _initialized = true;
        }

        _generation += 1;
        LastRevealedEntities = 0;
        _teamResearch.Clear();
        long spyTeamMask = SpyTeamMask(world);
        foreach (long id in teamAccess.Store.ActiveIds())
        {
            if (!world.IsAlive(id) || !positionAccess.Has(id))
            {
                continue;
            }
            long ownerPlayer = teamAccess.Get(id, teamIdColumn);
            long entityTeam = teams.TeamOf(ownerPlayer);
            if (entityTeam < 0 || ownerPlayer < 0)
            {
                continue;
            }
            long positionX = positionAccess.Get(id, xColumn);
            long positionY = positionAccess.Get(id, yColumn);
            bool isBuilding = world.HasComponent(id, SimComponents.Building);
            bool isCombat = combatComponentId >= 0 && combatAccess.Has(id);
            bool isMonk = hasMonk && world.HasComponent(id, SimComponents.Monk);
            long buildingType = isBuilding && buildingTypeColumn >= 0
                ? buildingAccess.Get(id, buildingTypeColumn)
                : BuildingTypes.None;
            long unitType = isCombat ? combatAccess.Get(id, unitTypeColumn) : 0;
            long armorClass = isCombat && armorClassColumn >= 0
                ? combatAccess.Get(id, armorClassColumn)
                : UnitArmorClass.Infantry;
            long entityRadius = 按研究计算视距(
                队伍研究快照(world, entityTeam),
                isBuilding, buildingType, isCombat, unitType, armorClass, isMonk);

            long spyMask = EntitySpyMask(world, spyTeamMask, entityTeam);
            int spyCell = -1;
            if (spyMask != 0)
            {
                int tileX = (int)Fixed.ToInt(positionX);
                int tileY = (int)Fixed.ToInt(positionY);
                if (grids[0].InBounds(tileX, tileY))
                {
                    spyCell = grids[0].Index(tileX, tileY);
                }
                else
                {
                    spyMask = 0;
                }
            }

            if (!_cache.TryGetValue(id, out EntityVision? entry))
            {
                entry = new EntityVision();
                _cache.Add(id, entry);
            }
            else if (entry.X == positionX && entry.Y == positionY
                && entry.Radius == entityRadius && entry.Team == entityTeam
                && entry.OwnerPlayer == ownerPlayer
                && entry.SpyMask == spyMask && entry.SpyCell == spyCell)
            {
                // 静止且参数未变：整 tick 零开销，直接沿用上一帧贡献。
                entry.Generation = _generation;
                continue;
            }

            // 先撤销旧贡献，再按新参数重算并写入；同一实体旧新圆重叠的格子净变化为 0。
            if (entry.CellCount > 0)
            {
                ClearOnFriendlyGrids(grids, teams, entry.OwnerPlayer, entry.Cells, entry.CellCount, CartographyFor(entry.OwnerPlayer));
            }
            if (entry.SpyMask != 0 && entry.SpyCell >= 0)
            {
                ClearSpyCellOnTeams(grids, entry.SpyMask, entry.SpyCell);
            }
            entry.CellCount = grids[0].CollectCircleCells(
                positionX, positionY, entityRadius, ref entry.Cells);
            entry.X = positionX;
            entry.Y = positionY;
            entry.Radius = entityRadius;
            entry.Team = entityTeam;
            entry.OwnerPlayer = ownerPlayer;
            entry.SpyMask = spyMask;
            entry.SpyCell = spyCell;
            entry.Generation = _generation;
            RevealOnFriendlyGrids(grids, teams, ownerPlayer, entry.Cells, entry.CellCount, CartographyFor(ownerPlayer));
            if (spyMask != 0)
            {
                RevealSpyCellOnTeams(grids, spyMask, spyCell);
            }
            LastRevealedEntities += 1;
        }

        // 本 tick 未再出现的缓存（死亡、移除队伍、被移出视野候选）要把它的旧贡献撤掉。
        _stale.Clear();
        foreach (KeyValuePair<long, EntityVision> pair in _cache)
        {
            if (pair.Value.Generation != _generation)
            {
                _stale.Add(pair.Key);
            }
        }
        for (int index = 0; index < _stale.Count; index++)
        {
            long id = _stale[index];
            EntityVision entry = _cache[id];
            if (entry.CellCount > 0)
            {
                ClearOnFriendlyGrids(grids, teams, entry.OwnerPlayer, entry.Cells, entry.CellCount, CartographyFor(entry.OwnerPlayer));
            }
            if (entry.SpyMask != 0 && entry.SpyCell >= 0)
            {
                ClearSpyCellOnTeams(grids, entry.SpyMask, entry.SpyCell);
            }
            _cache.Remove(id);
        }

        // 「显示地图」档位只影响可视性网格本身：已探索补全地形信息，全图再补全当前可见。
        if (visibility == VisionMode.Full)
        {
            for (int player = 0; player < grids.Count; player++)
            {
                grids[player].RevealAll();
            }
        }
        else if (visibility == VisionMode.Explored)
        {
            for (int player = 0; player < grids.Count; player++)
            {
                grids[player].ExploreAll();
            }
        }
    }

    /// <summary>本 tick 研究完成间谍的队伍位掩码；队伍编号用于位下标。</summary>
    private long SpyTeamMask(SimWorld world)
    {
        long mask = 0;
        for (int player = 0; player < _gridTeams.Length; player++)
        {
            long team = _gridTeams[player];
            if (team < 0 || team >= 63)
            {
                continue;
            }
            long bit = 1L << (int)team;
            if ((mask & bit) != 0)
            {
                continue;
            }
            if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
            {
                continue;
            }
            if (TechCatalog.IsResearched(
                TechCatalog.ReadResearch(world, entity), TechCatalog.TechSpies))
            {
                mask |= bit;
            }
        }
        return mask;
    }

    /// <summary>某实体应额外披露给哪些间谍队伍：排除本队与同队盟友。</summary>
    private long EntitySpyMask(SimWorld world, long spyTeamMask, long entityTeam)
    {
        long result = 0;
        long remaining = spyTeamMask;
        while (remaining != 0)
        {
            int team = System.Numerics.BitOperations.TrailingZeroCount(remaining);
            remaining &= remaining - 1;
            if (team == entityTeam || world.Teams.SameTeam(team, entityTeam))
            {
                continue;
            }
            result |= 1L << team;
        }
        return result;
    }

    /// <summary>把单格披露加到持有间谍科技的各玩家网格。</summary>
    private void RevealSpyCellOnTeams(IReadOnlyList<VisionGrid> grids, long spyMask, int cell)
    {
        _spyCellBuffer[0] = cell;
        for (int player = 0; player < grids.Count; player++)
        {
            long team = _gridTeams[player];
            if (team >= 0 && team < 63 && ((spyMask >> (int)team) & 1L) != 0)
            {
                grids[player].AddCoverage(_spyCellBuffer, 1);
            }
        }
    }

    /// <summary>撤销单格披露覆盖；已探索记录保留。</summary>
    private void ClearSpyCellOnTeams(IReadOnlyList<VisionGrid> grids, long spyMask, int cell)
    {
        _spyCellBuffer[0] = cell;
        for (int player = 0; player < grids.Count; player++)
        {
            long team = _gridTeams[player];
            if (team >= 0 && team < 63 && ((spyMask >> (int)team) & 1L) != 0)
            {
                grids[player].RemoveCoverage(_spyCellBuffer, 1);
            }
        }
    }

    /// <summary>
    /// 把一组格子的覆盖加到该实体揭示到的玩家网格：自己永远可见；同队队友仅在本队已研究
    /// 制图学时共享（且仍须彼此友好，避免同队内战仍共享视野）。异队盟友即使外交结盟也不共享。
    /// </summary>
    private void RevealOnFriendlyGrids(
        IReadOnlyList<VisionGrid> grids, TeamAlliance teams, long ownerPlayer,
        int[] cells, int count, bool cartography)
    {
        for (int player = 0; player < grids.Count; player++)
        {
            if (SharesVision(teams, ownerPlayer, player, cartography))
            {
                grids[player].AddCoverage(cells, count);
            }
        }
    }

    /// <summary>撤销 <see cref="RevealOnFriendlyGrids"/> 写入的覆盖，判定条件保持一致。</summary>
    private void ClearOnFriendlyGrids(
        IReadOnlyList<VisionGrid> grids, TeamAlliance teams, long ownerPlayer,
        int[] cells, int count, bool cartography)
    {
        for (int player = 0; player < grids.Count; player++)
        {
            if (SharesVision(teams, ownerPlayer, player, cartography))
            {
                grids[player].RemoveCoverage(cells, count);
            }
        }
    }

    /// <summary>某实体是否把视野披露给指定玩家：自己始终可见，同队共享需已研究制图学。</summary>
    private static bool SharesVision(
        TeamAlliance teams, long ownerPlayer, int viewerPlayer, bool cartography) =>
        viewerPlayer == ownerPlayer
        || (cartography && teams.SameTeam(ownerPlayer, viewerPlayer)
            && teams.IsFriendly(ownerPlayer, viewerPlayer));
}
