using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 每 tick 差分清可见层，再按实体 id 升序用各玩家的视距半径揭示圆形范围。
/// 视野网格仍按玩家持有；同队玩家共享揭示结果，各自保留独立的已探索记录。
/// 候选实体取「有队伍」组件的实体集合（单位/建筑/哨塔），跳过资源、弹道、尸体等。
/// 视距按实体区分：单位沿用统一基础视距，建筑在其上叠加科技提供的建筑视野加成。
/// </summary>
public static class VisionSystem
{
    public static void Step(
        SimWorld world, IReadOnlyList<VisionGrid> grids, long radius,
        VisionMode visibility = VisionMode.Normal)
    {
        foreach (VisionGrid grid in grids)
        {
            grid.ClearVisible();
        }
        int teamComponentId = world.ComponentId(SimComponents.Team);
        int positionComponentId = world.ComponentId(SimComponents.Position);
        if (teamComponentId < 0 || positionComponentId < 0)
        {
            return;
        }
        ComponentAccess teamAccess = world.Access(teamComponentId);
        ComponentAccess positionAccess = world.Access(positionComponentId);
        int teamIdColumn = teamAccess.Column(SimComponents.TeamId);
        int xColumn = positionAccess.Column(SimComponents.X);
        int yColumn = positionAccess.Column(SimComponents.Y);
        TeamAlliance teams = world.Teams;
        var gridTeams = new long[grids.Count];
        for (int player = 0; player < grids.Count; player++)
        {
            gridTeams[player] = teams.TeamOf(player);
        }
        foreach (long id in teamAccess.Store.ActiveIds())
        {
            if (!world.IsAlive(id) || !positionAccess.Has(id))
            {
                continue;
            }
            long team = teams.TeamOf(teamAccess.Get(id, teamIdColumn));
            if (team < 0)
            {
                continue;
            }
            long x = positionAccess.Get(id, xColumn);
            long y = positionAccess.Get(id, yColumn);
            long entityRadius = world.HasComponent(id, SimComponents.Building)
                ? TechCatalog.TeamTechStat(
                    world, team, TechCatalog.StatSightRange, radius, TechCatalog.TargetBuilding)
                : radius;
            for (int player = 0; player < grids.Count; player++)
            {
                if (gridTeams[player] == team)
                {
                    grids[player].RevealCircle(x, y, entityRadius);
                }
            }
        }
        // 「显示地图」档位只影响可视性网格本身：已探索补全地形信息，全图再补全当前可见。
        if (visibility == VisionMode.Full)
        {
            foreach (VisionGrid grid in grids)
            {
                grid.RevealAll();
            }
        }
        else if (visibility == VisionMode.Explored)
        {
            foreach (VisionGrid grid in grids)
            {
                grid.ExploreAll();
            }
        }
    }
}
