using System;

namespace AoeSim;

public static class GatherSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct GatherLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess DropSite;
        public readonly ComponentAccess Gather;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess Resource;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Velocity;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot DropSite_AcceptMask;
        public readonly ColumnSlot Gather_CarryAmount;
        public readonly ColumnSlot Gather_CarryCapacity;
        public readonly ColumnSlot Gather_CarryType;
        public readonly ColumnSlot Gather_DropEntity;
        public readonly ColumnSlot Gather_GatherState;
        public readonly ColumnSlot Gather_NodeEntity;
        public readonly ColumnSlot Gather_Progress;
        public readonly ColumnSlot Gather_Rate;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot ResourceNode_NodeType;
        public readonly ColumnSlot ResourceNode_Remaining;
        public readonly ColumnSlot ResourceNode_Subtype;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;

        public readonly ColumnSlot[] Resource_ResourceColumns;

        public GatherLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            DropSite = world.Access(SimComponents.DropSite);
            Gather = world.Access(SimComponents.Gather);
            Move = world.Access(SimComponents.Move);
            Position = world.Access(SimComponents.Position);
            Repair = world.Access(SimComponents.Repair);
            Resource = world.Access(SimComponents.Resource);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            Team = world.Access(SimComponents.Team);
            Velocity = world.Access(SimComponents.Velocity);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            DropSite_AcceptMask = DropSite.Slot(SimComponents.AcceptMask);
            Gather_CarryAmount = Gather.Slot(SimComponents.CarryAmount);
            Gather_CarryCapacity = Gather.Slot(SimComponents.CarryCapacity);
            Gather_CarryType = Gather.Slot(SimComponents.CarryType);
            Gather_DropEntity = Gather.Slot(SimComponents.DropEntity);
            Gather_GatherState = Gather.Slot(SimComponents.GatherState);
            Gather_NodeEntity = Gather.Slot(SimComponents.NodeEntity);
            Gather_Progress = Gather.Slot(SimComponents.Progress);
            Gather_Rate = Gather.Slot(SimComponents.Rate);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            ResourceNode_NodeType = ResourceNode.Slot(SimComponents.NodeType);
            ResourceNode_Remaining = ResourceNode.Slot(SimComponents.Remaining);
            ResourceNode_Subtype = ResourceNode.Slot(SimComponents.Subtype);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
                    Resource_ResourceColumns = new[] { Resource.Slot(SimComponents.Wood), Resource.Slot(SimComponents.Food), Resource.Slot(SimComponents.Gold), Resource.Slot(SimComponents.Stone) };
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
        ComponentStore gatherStore = l.Gather.Store;
        if (gatherStore.Count == 0)
        {
            return;
        }
        foreach (long id in gatherStore.ActiveIds())
        {
            long domain = Traversal.DomainOf(world, id);
            long state = l.Gather.Get(id, l.Gather_GatherState);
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
        long node = l.Gather.Get(id, l.Gather_NodeEntity);
        long remaining = 0;
        if (IsResourceNode(world, l, node))
        {
            remaining = l.ResourceNode.Get(node, l.ResourceNode_Remaining);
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
        long carryAmount = l.Gather.Get(id, l.Gather_CarryAmount);
        long carryCapacity = l.Gather.Get(id, l.Gather_CarryCapacity);
        if (carryAmount == 0)
        {
            l.Gather.Set(id, l.Gather_CarryType, l.ResourceNode.Get(node, l.ResourceNode_NodeType));
        }
        long subtype = l.ResourceNode.Get(node, l.ResourceNode_Subtype);
        long progress = l.Gather.Get(id, l.Gather_Progress)
            + ResourceSubtype.GatherRate(l.Gather.Get(id, l.Gather_Rate), subtype);
        while (progress >= Fixed.Scale && carryAmount < carryCapacity && remaining > 0)
        {
            progress -= Fixed.Scale;
            carryAmount += 1;
            remaining -= 1;
        }
        l.Gather.Set(id, l.Gather_Progress, progress);
        l.Gather.Set(id, l.Gather_CarryAmount, carryAmount);
        l.ResourceNode.Set(node, l.ResourceNode_Remaining, remaining);
        if (carryAmount >= carryCapacity || remaining <= 0)
        {
            l.Gather.Set(id, l.Gather_GatherState, GatherStateReturning);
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
        long drop = l.Gather.Get(id, l.Gather_DropEntity);
        if (!IsDropSite(world, l, drop))
        {
            drop = ReselectDropSite(world, l, id);
            if (drop < 0)
            {
                l.Gather.Set(id, l.Gather_GatherState, GatherStateIdle);
                return;
            }
            l.Gather.Set(id, l.Gather_DropEntity, drop);
        }
        if (!InRange(world, l, id, drop))
        {
            MoveToCell(world, l, id, drop, grid, terrain, domain);
            return;
        }
        Stop(world, l, id);
        long carryType = l.Gather.Get(id, l.Gather_CarryType);
        long acceptMask = l.DropSite.Get(drop, l.DropSite_AcceptMask);
        if ((acceptMask & (1L << (int)carryType)) == 0)
        {
            l.Gather.Set(id, l.Gather_GatherState, GatherStateIdle);
            return;
        }
        long carryAmount = l.Gather.Get(id, l.Gather_CarryAmount);
        long team = l.Team.Get(id, l.Team_TeamId);
        long inventory = inventoryProvider(team);
        if (inventory < 0)
        {
            l.Gather.Set(id, l.Gather_GatherState, GatherStateIdle);
            return;
        }
        ColumnSlot column = l.Resource_ResourceColumns[(int)carryType];
        long stored = l.Resource.Get(inventory, column);
        l.Resource.Set(inventory, column, stored + carryAmount);
        match?.RecordGathered(team, carryAmount);
        l.Gather.Set(id, l.Gather_CarryAmount, 0);
        l.Gather.Set(id, l.Gather_Progress, 0);
        long node = l.Gather.Get(id, l.Gather_NodeEntity);
        if (IsResourceNode(world, l, node)
            && l.ResourceNode.Get(node, l.ResourceNode_Remaining) > 0)
        {
            l.Gather.Set(id, l.Gather_GatherState, GatherStateGathering);
        }
        else
        {
            l.Gather.Set(id, l.Gather_GatherState, GatherStateIdle);
        }
    }

    private static void LeaveGathering(SimWorld world, in GatherLayout l, long id)
    {
        long carryAmount = l.Gather.Get(id, l.Gather_CarryAmount);
        long nextState = carryAmount > 0 ? GatherStateReturning : GatherStateIdle;
        l.Gather.Set(id, l.Gather_GatherState, nextState);
    }

    private static bool IsResourceNode(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && l.ResourceNode.Has(id);

    private static bool IsDropSite(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && l.DropSite.Has(id) && IsUsableDropSite(world, l, id);

    /// <summary>建筑投放点须已完工；独立投放点没有 Building 组件，恒可用。</summary>
    private static bool IsUsableDropSite(SimWorld world, in GatherLayout l, long id) =>
        !l.Building.Has(id)
        || l.Building.Get(id, l.Building_State) == BuildingSystem.StateComplete;

    /// <summary>投放点失效后按携带资源改投最近可用建筑，找不到则返回 -1。</summary>
    private static long ReselectDropSite(SimWorld world, in GatherLayout l, long id)
    {
        long resourceKind = l.Gather.Get(id, l.Gather_CarryType);
        long team = l.Team.Get(id, l.Team_TeamId);
        long x = Fixed.ToInt(l.Position.Get(id, l.Position_X));
        long y = Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        return NearestDropSite(world, team, resourceKind, x, y);
    }

    public static void IssueGather(SimWorld world, long villager, long node, long drop)
    {
        var l = new GatherLayout(world);
        if (!world.IsAlive(villager) || !l.Gather.Has(villager))
        {
            return;
        }
        if (drop < 0)
        {
            drop = ResolveNearestDropSite(world, l, villager, node);
        }
        l.Repair.Detach(villager);
        l.Gather.Set(villager, l.Gather_GatherState, GatherStateGathering);
        l.Gather.Set(villager, l.Gather_NodeEntity, node);
        l.Gather.Set(villager, l.Gather_DropEntity, drop);
        l.Gather.Set(villager, l.Gather_CarryAmount, 0);
        l.Gather.Set(villager, l.Gather_Progress, 0);
    }

    /// <summary>未指定投放点时，按目标资源种类在己方已完工投放建筑中就近选取。</summary>
    private static long ResolveNearestDropSite(SimWorld world, in GatherLayout l, long villager, long node)
    {
        if (!l.ResourceNode.Has(node))
        {
            return -1;
        }
        long resourceKind = l.ResourceNode.Get(node, l.ResourceNode_NodeType);
        long team = l.Team.Get(villager, l.Team_TeamId);
        long x = Fixed.ToInt(l.Position.Get(villager, l.Position_X));
        long y = Fixed.ToInt(l.Position.Get(villager, l.Position_Y));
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
        ComponentStore drops = l.DropSite.Store;
        foreach (long id in drops.ActiveIds())
        {
            if (!world.IsAlive(id) || !l.Building.Has(id))
            {
                continue;
            }
            if (!IsUsableDropSite(world, l, id))
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) != team)
            {
                continue;
            }
            if ((l.DropSite.Get(id, l.DropSite_AcceptMask) & bit) == 0)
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
        long originX = Fixed.ToInt(l.Position.Get(building, l.Position_X));
        long originY = Fixed.ToInt(l.Position.Get(building, l.Position_Y));
        long sizeWidth = l.Building.Get(building, l.Building_SizeWidth);
        long sizeHeight = l.Building.Get(building, l.Building_SizeHeight);
        long distanceX = System.Math.Max(0, System.Math.Max(originX - fromX, fromX - (originX + sizeWidth - 1)));
        long distanceY = System.Math.Max(0, System.Math.Max(originY - fromY, fromY - (originY + sizeHeight - 1)));
        return distanceX + distanceY;
    }

    private static bool InRange(SimWorld world, in GatherLayout l, long first, long second)
    {
        long firstX = l.Position.Get(first, l.Position_X);
        long firstY = l.Position.Get(first, l.Position_Y);
        if (l.Building.Has(second))
        {
            return InRangeOfFootprint(world, l, firstX, firstY, second);
        }
        long secondX = l.Position.Get(second, l.Position_X);
        long secondY = l.Position.Get(second, l.Position_Y);
        long deltaX = Fixed.Sub(secondX, firstX);
        long deltaY = Fixed.Sub(secondY, firstY);
        long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
        return distanceSq <= GatherRangeSq;
    }

    /// <summary>农田等建筑节点：以 footprint 边缘判定，村民站在相邻格即可采集。</summary>
    private static bool InRangeOfFootprint(SimWorld world, in GatherLayout l, long firstX, long firstY, long building)
    {
        long originX = Fixed.ToInt(l.Position.Get(building, l.Position_X));
        long originY = Fixed.ToInt(l.Position.Get(building, l.Position_Y));
        long sizeWidth = l.Building.Get(building, l.Building_SizeWidth);
        long sizeHeight = l.Building.Get(building, l.Building_SizeHeight);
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
        if (l.Building.Has(target))
        {
            long workerX = Fixed.ToInt(l.Position.Get(id, l.Position_X));
            long workerY = Fixed.ToInt(l.Position.Get(id, l.Position_Y));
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
            targetX = Fixed.ToInt(l.Position.Get(target, l.Position_X));
            targetY = Fixed.ToInt(l.Position.Get(target, l.Position_Y));
        }
        l.Move.Set(id, l.Move_TargetX, targetX);
        l.Move.Set(id, l.Move_TargetY, targetY);
        l.Move.Set(id, l.Move_Active, 1);
    }

    private static (long, long) BuildingApproachCell(
        SimWorld world, in GatherLayout l, NavGrid grid, TerrainGrid? terrain, long domain, long building, long workerX, long workerY)
    {
        long originX = Fixed.ToInt(l.Position.Get(building, l.Position_X));
        long originY = Fixed.ToInt(l.Position.Get(building, l.Position_Y));
        long sizeWidth = l.Building.Get(building, l.Building_SizeWidth);
        long sizeHeight = l.Building.Get(building, l.Building_SizeHeight);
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
        l.Move.Set(id, l.Move_Active, 0);
        l.Velocity.Set(id, l.Velocity_X, 0);
        l.Velocity.Set(id, l.Velocity_Y, 0);
    }
}
