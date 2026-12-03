using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 每 tick 差分清可见层，再按实体 id 升序用各自视距揭示圆形范围。
/// 视野网格仍按玩家持有；同队玩家共享揭示结果，各自保留独立的已探索记录。
/// 候选实体取「有队伍」组件的实体集合（单位/建筑/哨塔），跳过资源、弹道、尸体等。
/// 视距按实体区分：作战单位读取 <see cref="UnitDefs"/> 的兵种视野，建筑以基础视野叠加科技，
/// 村民/贸易/运输等非战斗单位沿用基础视野，僧侣单独给定。
/// </summary>
public static class VisionSystem
{
    public static void Step(
        SimWorld world, IReadOnlyList<VisionGrid> grids, long buildingRadius,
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

        int combatComponentId = world.ComponentId(SimComponents.Combat);
        ComponentAccess combatAccess = default;
        int unitTypeColumn = -1;
        if (combatComponentId >= 0)
        {
            combatAccess = world.Access(combatComponentId);
            unitTypeColumn = combatAccess.Column(SimComponents.UnitType);
        }
        bool hasMonk = world.ComponentId(SimComponents.Monk) >= 0;
        long villagerRadius = Fixed.FromFloat(UnitDefs.VillagerSightTiles);
        long monkRadius = Fixed.FromFloat(UnitDefs.MonkSightTiles);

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
            long entityRadius;
            if (world.HasComponent(id, SimComponents.Building))
            {
                entityRadius = TechCatalog.TeamTechStat(
                    world, team, TechCatalog.StatSightRange, buildingRadius, TechCatalog.TargetBuilding);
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
