using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 每 tick 清可见层，再按实体 id 升序用各玩家的视距半径揭示圆形范围。
/// 视野网格仍按玩家持有；同队玩家共享揭示结果，各自保留独立的已探索记录。
/// </summary>
public static class VisionSystem
{
    public static void Step(SimWorld world, IReadOnlyList<VisionGrid> grids, long radius)
    {
        foreach (VisionGrid grid in grids)
        {
            grid.ClearVisible();
        }
        TeamAlliance teams = world.Teams;
        foreach (long id in world.Entities())
        {
            if (!world.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (!world.HasComponent(id, SimComponents.Position))
            {
                continue;
            }
            long owner = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            long team = teams.TeamOf(owner);
            if (team < 0)
            {
                continue;
            }
            long x = world.GetValue(id, SimComponents.Position, SimComponents.X);
            long y = world.GetValue(id, SimComponents.Position, SimComponents.Y);
            for (int player = 0; player < grids.Count; player++)
            {
                if (teams.TeamOf(player) == team)
                {
                    grids[player].RevealCircle(x, y, radius);
                }
            }
        }
    }
}
