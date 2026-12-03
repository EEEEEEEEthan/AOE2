using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 增量视野：只为「本 tick 位置/队伍/视距变化」的实体更新视野贡献，静止实体沿用上一 tick 的结果。
/// 每个实体缓存自己揭示过的格子列表，移动时先把旧贡献从同队各玩家网格撤销，再写入新贡献；
/// 同一格由多个实体覆盖时用每格覆盖计数区分，避免撤销一个实体的贡献时误熄仍被他人覆盖的格子。
/// 视野网格仍按玩家持有；同队玩家共享揭示结果，各自保留独立的已探索记录。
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
        public int[] Cells = System.Array.Empty<int>();
        public int CellCount;
        public int Generation;
    }

    private readonly Dictionary<long, EntityVision> _cache = new();
    private readonly List<long> _stale = new();
    private long[] _gridTeams = System.Array.Empty<long>();
    private int _generation;
    private bool _initialized;

    /// <summary>最近一次 <see cref="Step"/> 中实际重新揭示的实体数，供增量维护的回归测试断言。</summary>
    public int LastRevealedEntities { get; private set; }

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
        if (combatComponentId >= 0)
        {
            combatAccess = world.Access(combatComponentId);
            unitTypeColumn = combatAccess.Column(SimComponents.UnitType);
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
        long villagerRadius = Fixed.FromFloat(UnitDefs.VillagerSightTiles);
        long monkRadius = Fixed.FromFloat(UnitDefs.MonkSightTiles);

        TeamAlliance teams = world.Teams;
        if (_gridTeams.Length != grids.Count)
        {
            _gridTeams = new long[grids.Count];
        }
        for (int player = 0; player < grids.Count; player++)
        {
            _gridTeams[player] = teams.TeamOf(player);
        }

        // 首帧（含读档后第一帧）网格里可能残留上一局/存档的可见层，先整体清空再由实体重建。
        if (!_initialized)
        {
            for (int player = 0; player < grids.Count; player++)
            {
                grids[player].ClearVisible();
            }
            _initialized = true;
        }

        _generation += 1;
        LastRevealedEntities = 0;
        foreach (long id in teamAccess.Store.ActiveIds())
        {
            if (!world.IsAlive(id) || !positionAccess.Has(id))
            {
                continue;
            }
            long entityTeam = teams.TeamOf(teamAccess.Get(id, teamIdColumn));
            if (entityTeam < 0)
            {
                continue;
            }
            long positionX = positionAccess.Get(id, xColumn);
            long positionY = positionAccess.Get(id, yColumn);
            long entityRadius;
            if (world.HasComponent(id, SimComponents.Building))
            {
                // 建筑按类型取基础视野（哨站远高于普通建筑），再叠加科技视野加成。
                long buildingType = buildingTypeColumn >= 0
                    ? buildingAccess.Get(id, buildingTypeColumn)
                    : BuildingTypes.None;
                long baseRadius = Fixed.FromFloat(BuildingTypes.SightTiles(buildingType));
                entityRadius = TechCatalog.TeamTechStat(
                    world, entityTeam, TechCatalog.StatSightRange, baseRadius, TechCatalog.TargetBuilding);
            }
            else if (combatComponentId >= 0 && combatAccess.Has(id))
            {
                long unitType = combatAccess.Get(id, unitTypeColumn);
                entityRadius = Fixed.FromFloat(UnitDefs.Get(unitType).SightTiles);
            }
            else if (hasMonk && world.HasComponent(id, SimComponents.Monk))
            {
                entityRadius = monkRadius;
            }
            else
            {
                entityRadius = villagerRadius;
            }

            if (!_cache.TryGetValue(id, out EntityVision? entry))
            {
                entry = new EntityVision();
                _cache.Add(id, entry);
            }
            else if (entry.X == positionX && entry.Y == positionY
                && entry.Radius == entityRadius && entry.Team == entityTeam)
            {
                // 静止且参数未变：整 tick 零开销，直接沿用上一帧贡献。
                entry.Generation = _generation;
                continue;
            }

            // 先撤销旧贡献，再按新参数重算并写入；同一实体旧新圆重叠的格子净变化为 0。
            if (entry.CellCount > 0)
            {
                ClearOnTeamGrids(grids, entry.Team, entry.Cells, entry.CellCount);
            }
            entry.CellCount = grids[0].CollectCircleCells(
                positionX, positionY, entityRadius, ref entry.Cells);
            entry.X = positionX;
            entry.Y = positionY;
            entry.Radius = entityRadius;
            entry.Team = entityTeam;
            entry.Generation = _generation;
            RevealOnTeamGrids(grids, entityTeam, entry.Cells, entry.CellCount);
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
                ClearOnTeamGrids(grids, entry.Team, entry.Cells, entry.CellCount);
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

    /// <summary>把一组格子的覆盖加到与该实体同队的每个玩家网格。</summary>
    private void RevealOnTeamGrids(IReadOnlyList<VisionGrid> grids, long team, int[] cells, int count)
    {
        for (int player = 0; player < grids.Count; player++)
        {
            if (_gridTeams[player] == team)
            {
                grids[player].AddCoverage(cells, count);
            }
        }
    }

    /// <summary>把一组格子的覆盖从与该实体同队的每个玩家网格撤销。</summary>
    private void ClearOnTeamGrids(IReadOnlyList<VisionGrid> grids, long team, int[] cells, int count)
    {
        for (int player = 0; player < grids.Count; player++)
        {
            if (_gridTeams[player] == team)
            {
                grids[player].RemoveCoverage(cells, count);
            }
        }
    }
}
