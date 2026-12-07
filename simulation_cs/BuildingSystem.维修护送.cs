using System.Collections.Generic;

namespace AoeSim;

public static partial class BuildingSystem
{
    internal static void Approach(
        SimWorld world,
        NavGrid grid,
        TerrainGrid terrain,
        long workerId,
        int workerX,
        int workerY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight)
    {
        var l = new BuildingLayout(world);
        if (!l.移动.组件.Has(workerId))
        {
            return;
        }
        // 施工者按自身通行域找相邻空格：村民在陆地、渔船在水面，互不越界。
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, workerX, workerY, originX, originY, sizeWidth, sizeHeight,
            Traversal.DomainOf(world, workerId));
        if (approachX < 0)
        {
            return;
        }
        l.移动.组件.Set(workerId, l.移动.TargetX, approachX);
        l.移动.组件.Set(workerId, l.移动.TargetY, approachY);
        l.移动.组件.Set(workerId, l.移动.Active, 1);
    }

    /// <summary>
    /// 水面贸易船靠泊：在目标建筑占地环内挑最近的通水域邻格，写入移动目标。
    /// 与陆地接近逻辑同构，只是可站立判定换成水面域，保证贸易船不越到陆地。
    /// </summary>
    internal static void ApproachWater(
        SimWorld world,
        NavGrid grid,
        TerrainGrid terrain,
        long shipId,
        int shipX,
        int shipY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight)
    {
        var l = new BuildingLayout(world);
        if (!l.移动.组件.Has(shipId))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, shipX, shipY, originX, originY, sizeWidth, sizeHeight, MovementDomain.Water);
        if (approachX < 0)
        {
            return;
        }
        l.移动.组件.Set(shipId, l.移动.TargetX, approachX);
        l.移动.组件.Set(shipId, l.移动.TargetY, approachY);
        l.移动.组件.Set(shipId, l.移动.Active, 1);
    }

    private static (int, int) ApproachCellInDomain(
        NavGrid grid,
        TerrainGrid terrain,
        int shipX,
        int shipY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight,
        long domain)
    {
        int bestX = -1;
        int bestY = -1;
        int bestDistance = 0;
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (Inside(cellX, cellY, originX, originY, sizeWidth, sizeHeight))
                {
                    continue;
                }
                if (!Traversal.CellPassable(grid, terrain, cellX, cellY, domain))
                {
                    continue;
                }
                int distance = System.Math.Abs(cellX - shipX) + System.Math.Abs(cellY - shipY);
                bool better = bestX < 0
                    || distance < bestDistance
                    || (distance == bestDistance
                        && (cellX < bestX || (cellX == bestX && cellY < bestY)));
                if (better)
                {
                    bestX = cellX;
                    bestY = cellY;
                    bestDistance = distance;
                }
            }
        }
        return (bestX, bestY);
    }

    private static bool Inside(
        int cellX, int cellY, int originX, int originY, int sizeWidth, int sizeHeight) =>
        cellX >= originX && cellX < originX + sizeWidth
        && cellY >= originY && cellY < originY + sizeHeight;

    internal static void StopWorker(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        l.移动.组件.Set(id, l.移动.Active, 0);
        l.速度.组件.Set(id, l.速度.X, 0);
        l.速度.组件.Set(id, l.速度.Y, 0);
    }

    /// <summary>村民修理受损友方建筑或可修理单位：校验归属与目标状态后挂载 Repair 组件。</summary>
    public static bool IssueRepair(SimWorld world, long villager, long target, long player)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(villager) || !l.采集.组件.Has(villager))
        {
            return false;
        }
        if (l.阵营.组件.Get(villager, l.阵营.TeamId) != player)
        {
            return false;
        }
        if (!RepairSystem.CanRepair(world, villager, target))
        {
            return false;
        }
        l.采集.组件.Set(villager, l.采集.GatherState, GatherSystem.GatherStateIdle);
        l.采集.组件.Set(villager, l.采集.NodeEntity, -1);
        l.采集.组件.Set(villager, l.采集.Progress, 0);
        l.施工.组件.Detach(villager);
        l.修理.组件.Attach(villager);
        l.修理.组件.Set(villager, l.修理.TargetBase, target);
        l.修理.组件.Set(villager, l.修理.State, RepairSystem.StateActive);
        return true;
    }

}
