using System;

namespace AoeSim;

public static class GatherSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct GatherLayout
    {
        public readonly 建筑列 建筑;
        public readonly 投放点列 投放点;
        public readonly 采集列 采集;
        public readonly 移动列 移动;
        public readonly 位置列 位置;
        public readonly 修理列 修理;
        public readonly 资源列 资源;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 速度列 速度;

        public GatherLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            投放点 = new 投放点列(world);
            采集 = new 采集列(world);
            移动 = new 移动列(world);
            位置 = new 位置列(world);
            修理 = new 修理列(world);
            资源 = new 资源列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
        }
    }

    public const long GatherStateIdle = 0;
    public const long GatherStateGathering = 1;
    public const long GatherStateReturning = 2;

    public const long GatherRangeSq = 147456;

    public static void Step(
        SimWorld world,
        Func<long, long> inventoryProvider,
        NavGrid grid,
        TerrainGrid? terrain = null,
        MatchState? match = null)
    {
        var l = new GatherLayout(world);
        ComponentStore gatherStore = l.采集.组件.Store;
        if (gatherStore.Count == 0)
        {
            return;
        }
        foreach (long id in gatherStore.ActiveIds())
        {
            long domain = Traversal.DomainOf(world, id);
            long state = l.采集.组件.Get(id, l.采集.GatherState);
            if (state == GatherStateGathering)
            {
                StepGathering(world, l, id, grid, terrain, domain);
            }
            else if (state == GatherStateReturning)
            {
                StepReturning(world, l, id, inventoryProvider, grid, terrain, domain, match);
            }
        }
    }

    private static void StepGathering(SimWorld world, in GatherLayout l, long id, NavGrid grid, TerrainGrid? terrain, long domain)
    {
        long node = l.采集.组件.Get(id, l.采集.NodeEntity);
        long remaining = 0;
        if (IsResourceNode(world, l, node))
        {
            remaining = l.资源节点.组件.Get(node, l.资源节点.Remaining);
        }
        if (remaining <= 0)
        {
            LeaveGathering(world, l, id);
            return;
        }
        if (!InRange(world, l, id, node))
        {
            MoveToCell(world, l, id, node, grid, terrain, domain);
            return;
        }
        Stop(world, l, id);
        long carryAmount = l.采集.组件.Get(id, l.采集.CarryAmount);
        long carryCapacity = l.采集.组件.Get(id, l.采集.CarryCapacity);
        if (carryAmount == 0)
        {
            l.采集.组件.Set(id, l.采集.CarryType, l.资源节点.组件.Get(node, l.资源节点.NodeType));
        }
        long subtype = l.资源节点.组件.Get(node, l.资源节点.Subtype);
        long progress = l.采集.组件.Get(id, l.采集.Progress)
            + ResourceSubtype.GatherRate(l.采集.组件.Get(id, l.采集.Rate), subtype);
        while (progress >= Fixed.Scale && carryAmount < carryCapacity && remaining > 0)
        {
            progress -= Fixed.Scale;
            carryAmount += 1;
            remaining -= 1;
        }
        l.采集.组件.Set(id, l.采集.Progress, progress);
        l.采集.组件.Set(id, l.采集.CarryAmount, carryAmount);
        l.资源节点.组件.Set(node, l.资源节点.Remaining, remaining);
        if (carryAmount >= carryCapacity || remaining <= 0)
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateReturning);
        }
    }

    private static void StepReturning(
        SimWorld world, in GatherLayout l,
        long id,
        Func<long, long> inventoryProvider,
        NavGrid grid,
        TerrainGrid? terrain,
        long domain,
        MatchState? match)
    {
        long drop = l.采集.组件.Get(id, l.采集.DropEntity);
        if (!IsDropSite(world, l, drop))
        {
            drop = ReselectDropSite(world, l, id);
            if (drop < 0)
            {
                l.采集.组件.Set(id, l.采集.GatherState, GatherStateIdle);
                return;
            }
            l.采集.组件.Set(id, l.采集.DropEntity, drop);
        }
        if (!InRange(world, l, id, drop))
        {
            MoveToCell(world, l, id, drop, grid, terrain, domain);
            return;
        }
        Stop(world, l, id);
        long carryType = l.采集.组件.Get(id, l.采集.CarryType);
        long acceptMask = l.投放点.组件.Get(drop, l.投放点.AcceptMask);
        if ((acceptMask & (1L << (int)carryType)) == 0)
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateIdle);
            return;
        }
        long carryAmount = l.采集.组件.Get(id, l.采集.CarryAmount);
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        long inventory = inventoryProvider(team);
        if (inventory < 0)
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateIdle);
            return;
        }
        ColumnSlot column = l.资源.ResourceColumns[(int)carryType];
        long stored = l.资源.组件.Get(inventory, column);
        l.资源.组件.Set(inventory, column, stored + carryAmount);
        match?.RecordGathered(team, carryAmount);
        l.采集.组件.Set(id, l.采集.CarryAmount, 0);
        l.采集.组件.Set(id, l.采集.Progress, 0);
        long node = l.采集.组件.Get(id, l.采集.NodeEntity);
        if (IsResourceNode(world, l, node)
            && l.资源节点.组件.Get(node, l.资源节点.Remaining) > 0)
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateGathering);
        }
        else
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateIdle);
        }
    }

    private static void LeaveGathering(SimWorld world, in GatherLayout l, long id)
    {
        long carryAmount = l.采集.组件.Get(id, l.采集.CarryAmount);
        long nextState = carryAmount > 0 ? GatherStateReturning : GatherStateIdle;
        l.采集.组件.Set(id, l.采集.GatherState, nextState);
    }

    private static bool IsResourceNode(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && l.资源节点.组件.Has(id);

    private static bool IsDropSite(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && l.投放点.组件.Has(id) && IsUsableDropSite(world, l, id);

    /// <summary>建筑投放点须已完工；独立投放点没有 Building 组件，恒可用。</summary>
    private static bool IsUsableDropSite(SimWorld world, in GatherLayout l, long id) =>
        !l.建筑.组件.Has(id)
        || l.建筑.组件.Get(id, l.建筑.State) == BuildingSystem.StateComplete;

    /// <summary>投放点失效后按携带资源改投最近可用建筑，找不到则返回 -1。</summary>
    private static long ReselectDropSite(SimWorld world, in GatherLayout l, long id)
    {
        long resourceKind = l.采集.组件.Get(id, l.采集.CarryType);
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        long x = Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        long y = Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        return NearestDropSite(world, team, resourceKind, x, y);
    }

    public static void IssueGather(SimWorld world, long villager, long node, long drop)
    {
        var l = new GatherLayout(world);
        if (!world.IsAlive(villager) || !l.采集.组件.Has(villager))
        {
            return;
        }
        if (drop < 0)
        {
            drop = ResolveNearestDropSite(world, l, villager, node);
        }
        l.修理.组件.Detach(villager);
        l.采集.组件.Set(villager, l.采集.GatherState, GatherStateGathering);
        l.采集.组件.Set(villager, l.采集.NodeEntity, node);
        l.采集.组件.Set(villager, l.采集.DropEntity, drop);
        l.采集.组件.Set(villager, l.采集.CarryAmount, 0);
        l.采集.组件.Set(villager, l.采集.Progress, 0);
    }

    /// <summary>未指定投放点时，按目标资源种类在己方已完工投放建筑中就近选取。</summary>
    private static long ResolveNearestDropSite(SimWorld world, in GatherLayout l, long villager, long node)
    {
        if (!l.资源节点.组件.Has(node))
        {
            return -1;
        }
        long resourceKind = l.资源节点.组件.Get(node, l.资源节点.NodeType);
        long team = l.阵营.组件.Get(villager, l.阵营.TeamId);
        long x = Fixed.ToInt(l.位置.组件.Get(villager, l.位置.X));
        long y = Fixed.ToInt(l.位置.组件.Get(villager, l.位置.Y));
        return NearestDropSite(world, team, resourceKind, x, y);
    }

    /// <summary>
    /// 在己方已完工、且接收该资源的建筑中就近选点：按 footprint 最近格曼哈顿距离，
    /// 平手取实体 id 较小者，保证确定性与跨端一致。
    /// </summary>
    public static long NearestDropSite(SimWorld world, long team, long resourceKind, long fromX, long fromY)
    {
        var l = new GatherLayout(world);
        long bit = 1L << (int)resourceKind;
        long bestId = -1;
        long bestDistance = long.MaxValue;
        ComponentStore drops = l.投放点.组件.Store;
        foreach (long id in drops.ActiveIds())
        {
            if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
            {
                continue;
            }
            if (!IsUsableDropSite(world, l, id))
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            if ((l.投放点.组件.Get(id, l.投放点.AcceptMask) & bit) == 0)
            {
                continue;
            }
            long distance = FootprintDistance(world, l, id, fromX, fromY);
            if (distance < bestDistance || (distance == bestDistance && (bestId < 0 || id < bestId)))
            {
                bestDistance = distance;
                bestId = id;
            }
        }
        return bestId;
    }

    private static long FootprintDistance(SimWorld world, in GatherLayout l, long building, long fromX, long fromY)
    {
        long originX = Fixed.ToInt(l.位置.组件.Get(building, l.位置.X));
        long originY = Fixed.ToInt(l.位置.组件.Get(building, l.位置.Y));
        long sizeWidth = l.建筑.组件.Get(building, l.建筑.SizeWidth);
        long sizeHeight = l.建筑.组件.Get(building, l.建筑.SizeHeight);
        long distanceX = System.Math.Max(0, System.Math.Max(originX - fromX, fromX - (originX + sizeWidth - 1)));
        long distanceY = System.Math.Max(0, System.Math.Max(originY - fromY, fromY - (originY + sizeHeight - 1)));
        return distanceX + distanceY;
    }

    private static bool InRange(SimWorld world, in GatherLayout l, long first, long second)
    {
        long firstX = l.位置.组件.Get(first, l.位置.X);
        long firstY = l.位置.组件.Get(first, l.位置.Y);
        if (l.建筑.组件.Has(second))
        {
            return InRangeOfFootprint(world, l, firstX, firstY, second);
        }
        long secondX = l.位置.组件.Get(second, l.位置.X);
        long secondY = l.位置.组件.Get(second, l.位置.Y);
        long deltaX = Fixed.Sub(secondX, firstX);
        long deltaY = Fixed.Sub(secondY, firstY);
        long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
        return distanceSq <= GatherRangeSq;
    }

    /// <summary>农田等建筑节点：以 footprint 边缘判定，村民站在相邻格即可采集。</summary>
    private static bool InRangeOfFootprint(SimWorld world, in GatherLayout l, long firstX, long firstY, long building)
    {
        long originX = Fixed.ToInt(l.位置.组件.Get(building, l.位置.X));
        long originY = Fixed.ToInt(l.位置.组件.Get(building, l.位置.Y));
        long sizeWidth = l.建筑.组件.Get(building, l.建筑.SizeWidth);
        long sizeHeight = l.建筑.组件.Get(building, l.建筑.SizeHeight);
        long cellX = Fixed.ToInt(firstX);
        long cellY = Fixed.ToInt(firstY);
        long distanceX = System.Math.Max(0, System.Math.Max(originX - cellX, cellX - (originX + sizeWidth - 1)));
        long distanceY = System.Math.Max(0, System.Math.Max(originY - cellY, cellY - (originY + sizeHeight - 1)));
        return distanceX <= 1 && distanceY <= 1;
    }

    private static void MoveToCell(SimWorld world, in GatherLayout l, long id, long target, NavGrid grid, TerrainGrid? terrain, long domain)
    {
        long targetX;
        long targetY;
        if (l.建筑.组件.Has(target))
        {
            long workerX = Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            long workerY = Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            (long approachX, long approachY) = BuildingApproachCell(world, l, grid, terrain, domain, target, workerX, workerY);
            if (approachX < 0)
            {
                return;
            }
            targetX = approachX;
            targetY = approachY;
        }
        else
        {
            targetX = Fixed.ToInt(l.位置.组件.Get(target, l.位置.X));
            targetY = Fixed.ToInt(l.位置.组件.Get(target, l.位置.Y));
        }
        l.移动.组件.Set(id, l.移动.TargetX, targetX);
        l.移动.组件.Set(id, l.移动.TargetY, targetY);
        l.移动.组件.Set(id, l.移动.Active, 1);
    }

    private static (long, long) BuildingApproachCell(
        SimWorld world, in GatherLayout l, NavGrid grid, TerrainGrid? terrain, long domain, long building, long workerX, long workerY)
    {
        long originX = Fixed.ToInt(l.位置.组件.Get(building, l.位置.X));
        long originY = Fixed.ToInt(l.位置.组件.Get(building, l.位置.Y));
        long sizeWidth = l.建筑.组件.Get(building, l.建筑.SizeWidth);
        long sizeHeight = l.建筑.组件.Get(building, l.建筑.SizeHeight);
        long bestX = -1;
        long bestY = -1;
        long bestDistance = 0;
        for (long cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (long cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                bool inside = cellX >= originX && cellX < originX + sizeWidth
                    && cellY >= originY && cellY < originY + sizeHeight;
                if (inside)
                {
                    continue;
                }
                if (!Traversal.CellPassable(grid, terrain, (int)cellX, (int)cellY, domain))
                {
                    continue;
                }
                long distance = System.Math.Abs(cellX - workerX) + System.Math.Abs(cellY - workerY);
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

    private static void Stop(SimWorld world, in GatherLayout l, long id)
    {
        l.移动.组件.Set(id, l.移动.Active, 0);
        l.速度.组件.Set(id, l.速度.X, 0);
        l.速度.组件.Set(id, l.速度.Y, 0);
    }
}
