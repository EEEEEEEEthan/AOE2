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
        public readonly 猎物列 猎物;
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
            猎物 = new 猎物列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
        }
    }

    public const long GatherStateIdle = 0;
    public const long GatherStateGathering = 1;
    public const long GatherStateReturning = 2;

    public const long GatherRangeSq = 147456;

    /// <summary>节点耗尽后自动转采同类的搜索半径（格）。</summary>
    public const long TransferRangeCells = 12;

    public const long TransferRangeSq = TransferRangeCells * TransferRangeCells;

    public static void Step(
        SimWorld world,
        Func<long, long> inventoryProvider,
        NavGrid grid,
        TerrainGrid? terrain = null,
        MatchState? match = null,
        Action? onPassabilityChanged = null)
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
                StepGathering(world, l, id, grid, terrain, domain, onPassabilityChanged);
            }
            else if (state == GatherStateReturning)
            {
                StepReturning(world, l, id, inventoryProvider, grid, terrain, domain, match);
            }
        }
    }

    private static void StepGathering(
        SimWorld world, in GatherLayout l, long id, NavGrid grid, TerrainGrid? terrain, long domain,
        Action? onPassabilityChanged)
    {
        long node = l.采集.组件.Get(id, l.采集.NodeEntity);
        if (!IsGatherable(world, l, node))
        {
            DepletedStep(world, l, id, node);
            return;
        }
        long remaining = NodeRemaining(l, node);
        if (remaining <= 0)
        {
            DepletedStep(world, l, id, node);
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
        long resourceKind = NodeResourceKind(l, node);
        if (carryAmount == 0)
        {
            l.采集.组件.Set(id, l.采集.CarryType, resourceKind);
        }
        long subtype = NodeSubtype(l, node);
        long rate = l.采集.组件.Get(id, l.采集.Rate)
            + l.采集.组件.Get(id, l.采集.GatherBonusColumns[(int)resourceKind]);
        long progress = l.采集.组件.Get(id, l.采集.Progress)
            + ResourceSubtype.GatherRate(rate, subtype);
        while (progress >= Fixed.Scale && carryAmount < carryCapacity && remaining > 0)
        {
            progress -= Fixed.Scale;
            carryAmount += 1;
            remaining -= 1;
        }
        l.采集.组件.Set(id, l.采集.Progress, progress);
        l.采集.组件.Set(id, l.采集.CarryAmount, carryAmount);
        SetNodeRemaining(world, l, grid, node, remaining, onPassabilityChanged);
        if (remaining <= 0 && l.猎物.组件.Has(node))
        {
            // 活体猎物被采集干净：按 0 肉量转尸体，交由腐烂步骤移除。
            HuntingSystem.Slaughter(world, node);
        }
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
        if (IsGatherable(world, l, node) && NodeRemaining(l, node) > 0)
        {
            l.采集.组件.Set(id, l.采集.GatherState, GatherStateGathering);
        }
        else
        {
            if (!TryRetarget(world, l, id, node))
            {
                l.采集.组件.Set(id, l.采集.GatherState, GatherStateIdle);
            }
        }
    }

    /// <summary>采集途中节点失效或耗尽：空手则就近转采同类，否则先回运再转采。</summary>
    private static void DepletedStep(SimWorld world, in GatherLayout l, long id, long node)
    {
        if (!TryRetarget(world, l, id, node))
        {
            LeaveGathering(world, l, id);
        }
    }

    /// <summary>空手时在附近寻找同类可采集节点续采；找到则更新节点与状态并返回 true。</summary>
    private static bool TryRetarget(SimWorld world, in GatherLayout l, long id, long node)
    {
        if (l.采集.组件.Get(id, l.采集.CarryAmount) > 0)
        {
            return false;
        }
        long replacement = FindReplacementNode(world, l, id, node);
        if (replacement < 0)
        {
            return false;
        }
        l.采集.组件.Set(id, l.采集.NodeEntity, replacement);
        l.采集.组件.Set(id, l.采集.GatherState, GatherStateGathering);
        l.采集.组件.Set(id, l.采集.Progress, 0);
        return true;
    }

    /// <summary>
    /// 在 <see cref="TransferRangeCells"/> 格内按资源种类、格距离平方、实体 id 确定性
    /// 选取最近的可采集同类节点；搜索中心优先取原节点位置，使村民回到原资源成片处续采。
    /// </summary>
    private static long FindReplacementNode(SimWorld world, in GatherLayout l, long villager, long exhaustedNode)
    {
        long kind = NodeKindForTransfer(l, exhaustedNode, villager);
        (long originX, long originY) = SearchOrigin(l, villager, exhaustedNode);
        long bestId = -1;
        long bestDistance = long.MaxValue;
        foreach (long id in l.资源节点.组件.Store.ActiveIds())
        {
            ConsiderReplacement(world, l, id, kind, originX, originY, exhaustedNode, ref bestId, ref bestDistance);
        }
        foreach (long id in l.猎物.组件.Store.ActiveIds())
        {
            ConsiderReplacement(world, l, id, kind, originX, originY, exhaustedNode, ref bestId, ref bestDistance);
        }
        return bestId;
    }

    private static void ConsiderReplacement(
        SimWorld world,
        in GatherLayout l,
        long id,
        long kind,
        long originX,
        long originY,
        long exclude,
        ref long bestId,
        ref long bestDistance)
    {
        if (id == exclude || !IsGatherable(world, l, id) || NodeRemaining(l, id) <= 0)
        {
            return;
        }
        if (NodeKindForTransfer(l, id, -1) != kind)
        {
            return;
        }
        long x = Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        long y = Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        long deltaX = x - originX;
        long deltaY = y - originY;
        long distance = deltaX * deltaX + deltaY * deltaY;
        if (distance > TransferRangeSq)
        {
            return;
        }
        if (distance < bestDistance || (distance == bestDistance && (bestId < 0 || id < bestId)))
        {
            bestDistance = distance;
            bestId = id;
        }
    }

    /// <summary>转采口径按资源种类对齐：静态节点取 NodeType，活体猎物归食物。</summary>
    private static long NodeKindForTransfer(in GatherLayout l, long node, long villager)
    {
        if (l.资源节点.组件.Has(node))
        {
            return l.资源节点.组件.Get(node, l.资源节点.NodeType);
        }
        if (l.猎物.组件.Has(node))
        {
            return GameSim.ResourceFood;
        }
        if (villager >= 0 && l.采集.组件.Has(villager))
        {
            return l.采集.组件.Get(villager, l.采集.CarryType);
        }
        return GameSim.ResourceFood;
    }

    private static (long, long) SearchOrigin(in GatherLayout l, long villager, long exhaustedNode)
    {
        long reference = l.位置.组件.Has(exhaustedNode) ? exhaustedNode : villager;
        return (Fixed.ToInt(l.位置.组件.Get(reference, l.位置.X)),
                Fixed.ToInt(l.位置.组件.Get(reference, l.位置.Y)));
    }

    private static void LeaveGathering(SimWorld world, in GatherLayout l, long id)
    {
        long carryAmount = l.采集.组件.Get(id, l.采集.CarryAmount);
        long nextState = carryAmount > 0 ? GatherStateReturning : GatherStateIdle;
        l.采集.组件.Set(id, l.采集.GatherState, nextState);
    }

    /// <summary>可采集节点：静态资源点，或尚未被击杀的活体猎物（羊/鹿/野猪）。</summary>
    private static bool IsGatherable(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && (l.资源节点.组件.Has(id) || l.猎物.组件.Has(id));

    /// <summary>对外判定某实体是否可被采集，供集结点等其它系统复用同一口径。</summary>
    public static bool IsGatherable(SimWorld world, long id)
    {
        var l = new GatherLayout(world);
        return IsGatherable(world, l, id);
    }

    /// <summary>对外判定某单位是否具备采集能力（村民等带采集组件的单位）。</summary>
    public static bool IsGatherer(SimWorld world, long id)
    {
        var l = new GatherLayout(world);
        return world.IsAlive(id) && l.采集.组件.Has(id);
    }

    private static long NodeRemaining(in GatherLayout l, long node) =>
        l.资源节点.组件.Has(node)
            ? l.资源节点.组件.Get(node, l.资源节点.Remaining)
            : l.猎物.组件.Get(node, l.猎物.Meat);

    private static long NodeResourceKind(in GatherLayout l, long node) =>
        l.资源节点.组件.Has(node)
            ? l.资源节点.组件.Get(node, l.资源节点.NodeType)
            : GameSim.ResourceFood;

    /// <summary>活体猎物按尸体同档采集速度（更快）处理，与原地尸体体验一致。</summary>
    private static long NodeSubtype(in GatherLayout l, long node) =>
        l.资源节点.组件.Has(node)
            ? l.资源节点.组件.Get(node, l.资源节点.Subtype)
            : ResourceSubtype.Corpse;

    private static void SetNodeRemaining(
        SimWorld world, in GatherLayout l, NavGrid grid, long node, long remaining,
        Action? onPassabilityChanged)
    {
        if (l.资源节点.组件.Has(node))
        {
            l.资源节点.组件.Set(node, l.资源节点.Remaining, remaining);
            ReleaseResourceBlockWhenEmpty(l, grid, node, remaining, onPassabilityChanged);
        }
        else
        {
            l.猎物.组件.Set(node, l.猎物.Meat, remaining);
        }
    }

    /// <summary>
    /// 陆地静态资源采空后解除其格子阻挡：只处理独立资源点，农田等依托建筑的节点不使用资源阻挡层
    /// （其占地由建筑层记录且本身可通行），不重复解除；解除后通知调用方作废流场，让新通道立即生效。
    /// </summary>
    private static void ReleaseResourceBlockWhenEmpty(
        in GatherLayout l, NavGrid grid, long node, long remaining, Action? onPassabilityChanged)
    {
        if (remaining > 0 || l.建筑.组件.Has(node))
        {
            return;
        }
        int cellX = (int)Fixed.ToInt(l.位置.组件.Get(node, l.位置.X));
        int cellY = (int)Fixed.ToInt(l.位置.组件.Get(node, l.位置.Y));
        if (!grid.IsResourceBlocked(cellX, cellY))
        {
            return;
        }
        grid.SetResourceBlocked(cellX, cellY, false);
        onPassabilityChanged?.Invoke();
    }

    private static bool IsDropSite(SimWorld world, in GatherLayout l, long id) =>
        world.IsAlive(id) && l.投放点.组件.Has(id) && IsUsableDropSite(world, l, id);

    /// <summary>建筑投放点须已完工；独立投放点没有 Building 组件，恒可用。</summary>
    private static bool IsUsableDropSite(SimWorld world, in GatherLayout l, long id) =>
        !l.建筑.组件.Has(id)
        || l.建筑.组件.Get(id, l.建筑.State) == 建筑系统.StateComplete;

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
        if (!IsGatherable(world, l, node))
        {
            return -1;
        }
        long resourceKind = NodeResourceKind(l, node);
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
