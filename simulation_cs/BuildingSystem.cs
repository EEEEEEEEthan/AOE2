using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑一期：放置校验、多格占地写入寻路层、村民施工推进、摧毁转废墟并释放占地。
/// 训练/人口/科技/驻军/视野只预留组件与指令接口，由后续任务各自实现。
/// </summary>
public static class BuildingSystem
{
    public const long StateFoundation = 0;
    public const long StateComplete = 1;
    public const long StateRuins = 2;

    public const long ConstructActive = 0;
    public const long ConstructDone = 1;

    /// <summary>城门状态：关闭阻挡通行、开启放行、锁定为关闭的强化语义，均纳入快照与校验和。</summary>
    public const long GateClosed = 0;
    public const long GateOpen = 1;
    public const long GateLocked = 2;

    public static bool CanPlace(NavGrid grid, TerrainGrid terrain, long type, int originX, int originY)
    {
        if (!BuildingTypes.IsKnown(type))
        {
            return false;
        }
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        int footprintMinHeight = int.MaxValue;
        int footprintMaxHeight = int.MinValue;
        bool waterAdjacent = false;
        for (int cellY = originY; cellY < originY + sizeHeight; cellY++)
        {
            for (int cellX = originX; cellX < originX + sizeWidth; cellX++)
            {
                if (!grid.InBounds(cellX, cellY))
                {
                    return false;
                }
                if (grid.IsTerrainBlocked(cellX, cellY) || grid.IsBuildingBlocked(cellX, cellY))
                {
                    return false;
                }
                if (!IsBuildableGround(terrain, cellX, cellY))
                {
                    return false;
                }
                footprintMinHeight = System.Math.Min(footprintMinHeight, terrain.CellMinHeight(cellX, cellY));
                footprintMaxHeight = System.Math.Max(footprintMaxHeight, terrain.CellMaxHeight(cellX, cellY));
                if (!waterAdjacent && HasAdjacentWater(terrain, cellX, cellY))
                {
                    waterAdjacent = true;
                }
            }
        }
        if (type == BuildingTypes.Dock && !waterAdjacent)
        {
            return false;
        }
        return footprintMaxHeight - footprintMinHeight <= TerrainGrid.MaxWalkableSlope;
    }

    /// <summary>码头必须临水：四邻中至少一格是水面。</summary>
    private static bool HasAdjacentWater(TerrainGrid terrain, int cellX, int cellY) =>
        terrain.IsWater(cellX + 1, cellY)
        || terrain.IsWater(cellX - 1, cellY)
        || terrain.IsWater(cellX, cellY + 1)
        || terrain.IsWater(cellX, cellY - 1);

    private static bool IsBuildableGround(TerrainGrid terrain, int cellX, int cellY)
    {
        if (!terrain.InBounds(cellX, cellY))
        {
            return false;
        }
        byte type = terrain.TypeAt(cellX, cellY);
        return type != TerrainGrid.TypeWater
            && type != TerrainGrid.TypeCliff
            && !terrain.IsSteep(cellX, cellY);
    }

    public static long Place(SimWorld world, NavGrid grid, TerrainGrid terrain, long type, int originX, int originY, long team)
    {
        if (!CanPlace(grid, terrain, type, originX, originY))
        {
            return -1;
        }
        long id = world.Spawn();
        world.Attach(id, SimComponents.Position);
        world.Attach(id, SimComponents.Health);
        world.Attach(id, SimComponents.Team);
        world.Attach(id, SimComponents.Building);
        world.Attach(id, SimComponents.Footprint);
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        world.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(originX), Fixed.Half));
        world.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(originY), Fixed.Half));
        long maxHp = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatMaxHp, BuildingTypes.MaxHp(type), TechCatalog.TargetBuilding);
        world.SetValue(id, SimComponents.Health, SimComponents.Hp, maxHp);
        world.SetValue(id, SimComponents.Health, SimComponents.MaxHp, maxHp);
        world.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        world.SetValue(id, SimComponents.Building, SimComponents.BuildingType, type);
        world.SetValue(id, SimComponents.Building, SimComponents.SizeWidth, sizeWidth);
        world.SetValue(id, SimComponents.Building, SimComponents.SizeHeight, sizeHeight);
        world.SetValue(id, SimComponents.Building, SimComponents.Progress, 0);
        world.SetValue(id, SimComponents.Building, SimComponents.MaxProgress, BuildingTypes.BuildTicks(type));
        world.SetValue(id, SimComponents.Building, SimComponents.State, StateFoundation);
        if (BuildingTypes.IsGate(type))
        {
            world.SetValue(id, SimComponents.Building, SimComponents.GateState, GateClosed);
        }
        if (type == BuildingTypes.Wonder)
        {
            // 奇观在落地时即挂载进度组件，完工后才把 Complete 置 1 开始胜利倒计时。
            world.Attach(id, SimComponents.Wonder);
            world.SetValue(id, SimComponents.Wonder, SimComponents.Complete, 0);
        }
        world.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, sizeWidth);
        world.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, sizeHeight);
        SetBlock(world, grid, id, true);
        return id;
    }

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain)
    {
        ComponentStore constructStore = world.Store(SimComponents.Construct);
        if (constructStore.Count == 0)
        {
            return;
        }
        foreach (long id in constructStore.ActiveIds())
        {
            StepWorker(world, grid, terrain, id);
        }
    }

    /// <summary>施工完工结算：写满进度、转完成态并一次性发放该建筑的人口上限。</summary>
    public static void Complete(SimWorld world, long id)
    {
        if (!world.HasComponent(id, SimComponents.Building))
        {
            return;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.State) == StateComplete)
        {
            return;
        }
        long maxProgress = world.GetValue(id, SimComponents.Building, SimComponents.MaxProgress);
        world.SetValue(id, SimComponents.Building, SimComponents.Progress, maxProgress);
        world.SetValue(id, SimComponents.Building, SimComponents.State, StateComplete);
        AddPopulationCap(world, id);
        AttachDropSite(world, id);
        GarrisonSystem.EnsureBuildingCombat(world, id);
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        if (type == BuildingTypes.Wonder && world.HasComponent(id, SimComponents.Wonder))
        {
            world.SetValue(id, SimComponents.Wonder, SimComponents.Complete, 1);
        }
    }

    /// <summary>
    /// 切换已完工城门状态：开启时把占地标记为可通行，关闭/锁定时恢复阻挡。
    /// 状态写入 Building 组件，随校验和与快照同步；调用方负责重算流场。
    /// </summary>
    public static bool SetGateState(SimWorld world, NavGrid grid, long id, long state)
    {
        if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        if (!BuildingTypes.IsGate(type))
        {
            return false;
        }
        if (state < GateClosed || state > GateLocked)
        {
            return false;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.State) != StateComplete)
        {
            return false;
        }
        world.SetValue(id, SimComponents.Building, SimComponents.GateState, state);
        int originX = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));
        int originY = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.Y));
        int sizeWidth = (int)world.GetValue(id, SimComponents.Building, SimComponents.SizeWidth);
        int sizeHeight = (int)world.GetValue(id, SimComponents.Building, SimComponents.SizeHeight);
        grid.SetStructurePassableRect(
            originX, originY, sizeWidth, sizeHeight, state == GateOpen);
        return true;
    }

    public static void Ruin(SimWorld world, NavGrid grid, long id)
    {
        if (!world.HasComponent(id, SimComponents.Building))
        {
            return;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.State) == StateRuins)
        {
            return;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.State) == StateComplete)
        {
            AddPopulationCap(world, id, -1);
        }
        world.SetValue(id, SimComponents.Building, SimComponents.State, StateRuins);
        world.SetValue(id, SimComponents.Health, SimComponents.Hp, 0);
        world.Detach(id, SimComponents.Health);
        world.Detach(id, SimComponents.Footprint);
        world.Detach(id, SimComponents.ResourceNode);
        world.Detach(id, SimComponents.DropSite);
        world.Detach(id, SimComponents.Combat);
        world.Detach(id, SimComponents.Garrison);
        // 建筑被摧毁时生产队列随之丢失。
        world.Detach(id, SimComponents.Production);
        if (world.HasComponent(id, SimComponents.Wonder))
        {
            // 奇观被摧毁则胜利倒计时清零，残存的废墟不计入奇观胜利。
            world.SetValue(id, SimComponents.Wonder, SimComponents.Complete, 0);
        }
        SetBlock(world, grid, id, false);
    }

    /// <summary>
    /// 删除己方建筑（地基或完工）：派驻军先落位，地基按剩余进度退还造价并解除施工村民，
    /// 完工建筑扣回人口上限；随后释放占地、失效流场并销毁实体，不转废墟。
    /// 归属校验由 <see cref="GameSim.IsCommandAllowed"/> 负责。
    /// </summary>
    public static bool Delete(GameSim sim, long id)
    {
        SimWorld world = sim.World;
        if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        GarrisonSystem.ReleaseAll(world, sim.Grid, sim.Terrain, id);
        if (state == StateComplete)
        {
            AddPopulationCap(world, id, -1);
        }
        else if (state == StateFoundation)
        {
            RefundFoundationCost(sim, id, type);
        }
        DetachBuilders(world, id);
        ResearchSystem.RefundBeforeRemoval(sim, id);
        SetBlock(world, sim.Grid, id, false);
        world.Despawn(id);
        sim.InvalidateFields();
        return true;
    }

    /// <summary>取消地基按未完成比例退还造价；整数向下取整，进度越少退得越多。</summary>
    private static void RefundFoundationCost(GameSim sim, long id, long type)
    {
        SimWorld world = sim.World;
        long maxProgress = world.GetValue(id, SimComponents.Building, SimComponents.MaxProgress);
        long progress = world.GetValue(id, SimComponents.Building, SimComponents.Progress);
        long remaining = maxProgress > progress ? maxProgress - progress : 0;
        long team = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            long amount = cost.AmountOf(resourceKind);
            if (amount <= 0)
            {
                continue;
            }
            long refund = maxProgress <= 0 ? amount : amount * remaining / maxProgress;
            if (refund > 0)
            {
                sim.AddResource(team, resourceKind, refund);
            }
        }
    }

    /// <summary>解绑所有正在施工这座地基的村民，避免他们继续对着已删除的目标推进。</summary>
    private static void DetachBuilders(SimWorld world, long buildingId)
    {
        ComponentStore store = world.Store(SimComponents.Construct);
        if (store.Count == 0)
        {
            return;
        }
        var builders = new List<long>();
        foreach (long worker in store.ActiveIds())
        {
            if (world.GetValue(worker, SimComponents.Construct, SimComponents.TargetBase) == buildingId)
            {
                builders.Add(worker);
            }
        }
        foreach (long worker in builders)
        {
            world.Detach(worker, SimComponents.Construct);
        }
    }

    /// <summary>完工后按建筑类型挂载投放能力；未完工的施工现场不提供投放点。</summary>
    private static void AttachDropSite(SimWorld world, long id)
    {
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        long mask = BuildingTypes.DropMask(type);
        if (mask == 0)
        {
            return;
        }
        if (!world.HasComponent(id, SimComponents.DropSite))
        {
            world.Attach(id, SimComponents.DropSite);
        }
        world.SetValue(id, SimComponents.DropSite, SimComponents.AcceptMask, mask);
    }

    /// <summary>
    /// 空田重播：只对已完工且已耗尽的农田生效，重置食物节点剩余量。
    /// 扣费与归属校验放在 <see cref="GameSim.IssueReseedFarm"/>。
    /// </summary>
    public static bool ReseedFarm(SimWorld world, long id)
    {
        if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != BuildingTypes.Farm)
        {
            return false;
        }
        if (world.GetValue(id, SimComponents.Building, SimComponents.State) != StateComplete)
        {
            return false;
        }
        if (world.HasComponent(id, SimComponents.ResourceNode)
            && world.GetValue(id, SimComponents.ResourceNode, SimComponents.Remaining) > 0)
        {
            return false;
        }
        AttachFoodNode(world, id);
        return true;
    }

    private static void AttachFoodNode(SimWorld world, long id)
    {
        if (world.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != BuildingTypes.Farm)
        {
            return;
        }
        if (!world.HasComponent(id, SimComponents.ResourceNode))
        {
            world.Attach(id, SimComponents.ResourceNode);
        }
        world.SetValue(id, SimComponents.ResourceNode, SimComponents.NodeType, GameSim.ResourceFood);
        world.SetValue(
            id, SimComponents.ResourceNode, SimComponents.Remaining, BuildingTypes.FarmFoodAmount);
    }

    private static void StepWorker(SimWorld world, NavGrid grid, TerrainGrid terrain, long id)
    {
        long buildingId = world.GetValue(id, SimComponents.Construct, SimComponents.TargetBase);
        if (!IsConstructable(world, buildingId))
        {
            world.Detach(id, SimComponents.Construct);
            return;
        }
        if (!world.HasComponent(id, SimComponents.Position))
        {
            return;
        }
        int originX = (int)Fixed.ToInt(
            world.GetValue(buildingId, SimComponents.Position, SimComponents.X));
        int originY = (int)Fixed.ToInt(
            world.GetValue(buildingId, SimComponents.Position, SimComponents.Y));
        int sizeWidth = (int)world.GetValue(buildingId, SimComponents.Building, SimComponents.SizeWidth);
        int sizeHeight = (int)world.GetValue(buildingId, SimComponents.Building, SimComponents.SizeHeight);
        int workerX = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));
        int workerY = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.Y));
        if (IsAdjacent(workerX, workerY, originX, originY, sizeWidth, sizeHeight))
        {
            StopWorker(world, id);
            AdvanceProgress(world, id, buildingId);
            return;
        }
        Approach(world, grid, terrain, id, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
    }

    private static bool IsConstructable(SimWorld world, long buildingId)
    {
        if (!world.IsAlive(buildingId) || !world.HasComponent(buildingId, SimComponents.Building))
        {
            return false;
        }
        return world.GetValue(buildingId, SimComponents.Building, SimComponents.State) == StateFoundation;
    }

    internal static bool IsAdjacent(
        int workerX, int workerY, int originX, int originY, int sizeWidth, int sizeHeight)
    {
        int nearX = System.Math.Clamp(workerX, originX, originX + sizeWidth - 1);
        int nearY = System.Math.Clamp(workerY, originY, originY + sizeHeight - 1);
        int distanceX = System.Math.Abs(workerX - nearX);
        int distanceY = System.Math.Abs(workerY - nearY);
        if (distanceX == 0 && distanceY == 0)
        {
            return false;
        }
        return distanceX <= 1 && distanceY <= 1;
    }

    private static void AdvanceProgress(SimWorld world, long workerId, long buildingId)
    {
        long progress = world.GetValue(buildingId, SimComponents.Building, SimComponents.Progress) + 1;
        long maxProgress = world.GetValue(buildingId, SimComponents.Building, SimComponents.MaxProgress);
        if (progress >= maxProgress)
        {
            Complete(world, buildingId);
            world.Detach(workerId, SimComponents.Construct);
            AttachFoodNode(world, buildingId);
            return;
        }
        world.SetValue(buildingId, SimComponents.Building, SimComponents.Progress, progress);
    }

    private static void AddPopulationCap(SimWorld world, long id, long sign = 1)
    {
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        long cap = BuildingTypes.PopulationCap(type);
        if (cap == 0)
        {
            return;
        }
        long team = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
        PopulationSystem.AddCap(world, team, cap * sign);
    }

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
        if (!world.HasComponent(workerId, SimComponents.Move))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCell(
            grid, terrain, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
        if (approachX < 0)
        {
            return;
        }
        world.SetValue(workerId, SimComponents.Move, SimComponents.TargetX, approachX);
        world.SetValue(workerId, SimComponents.Move, SimComponents.TargetY, approachY);
        world.SetValue(workerId, SimComponents.Move, SimComponents.Active, 1);
    }

    private static (int, int) ApproachCell(
        NavGrid grid,
        TerrainGrid terrain,
        int workerX,
        int workerY,
        int originX,
        int originY,
        int sizeWidth,
        int sizeHeight)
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
                if (!grid.InBounds(cellX, cellY) || grid.IsBlocked(cellX, cellY))
                {
                    continue;
                }
                if (!IsBuildableGround(terrain, cellX, cellY))
                {
                    continue;
                }
                int distance = System.Math.Abs(cellX - workerX) + System.Math.Abs(cellY - workerY);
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
        if (!world.HasComponent(shipId, SimComponents.Move))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, shipX, shipY, originX, originY, sizeWidth, sizeHeight, MovementDomain.Water);
        if (approachX < 0)
        {
            return;
        }
        world.SetValue(shipId, SimComponents.Move, SimComponents.TargetX, approachX);
        world.SetValue(shipId, SimComponents.Move, SimComponents.TargetY, approachY);
        world.SetValue(shipId, SimComponents.Move, SimComponents.Active, 1);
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
        world.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        world.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        world.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
    }

    /// <summary>
    /// 放置指令落地：校验已知类型、玩家库存与造价后写入占地，扣费并按占地失效流场。
    /// 锁步入口只做玩家合法性转发，真正的校验与状态改写在这里。
    /// </summary>
    public static long IssuePlace(GameSim sim, long type, int cellX, int cellY, long player)
    {
        SimWorld world = sim.World;
        if (!BuildingTypes.IsKnown(type))
        {
            return -1;
        }
        if (!sim.HasInventory(player))
        {
            return -1;
        }
        // 奇观按原作要求限城堡时代起建，其余建筑的时代限制仍由 HUD 按钮控制。
        if (type == BuildingTypes.Wonder
            && sim.PlayerAge(player) < BuildingTypes.AgeOf(type))
        {
            return -1;
        }
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            if (sim.Resource(player, resourceKind) < cost.AmountOf(resourceKind))
            {
                return -1;
            }
        }
        long id = Place(world, sim.Grid, sim.Terrain, type, cellX, cellY, player);
        if (id < 0)
        {
            return -1;
        }
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(player, resourceKind, -cost.AmountOf(resourceKind));
        }
        sim.InvalidateFieldsForBlockedRect(
            cellX, cellY, BuildingTypes.SizeWidth(type), BuildingTypes.SizeHeight(type));
        return id;
    }

    /// <summary>
    /// 按段拖拽放置城墙体系：起止两格经 <see cref="WallSegment.Rasterize"/> 展开为整段，
    /// 单回合内原子落位——任一格非法或总造价不足则整段拒绝、不扣费、不落地。
    /// </summary>
    public static long[] IssuePlaceWallSegment(
        GameSim sim, long type, int startX, int startY, int endX, int endY, long player)
    {
        SimWorld world = sim.World;
        if (!BuildingTypes.IsWallLike(type))
        {
            return System.Array.Empty<long>();
        }
        if (!sim.HasInventory(player))
        {
            return System.Array.Empty<long>();
        }
        List<(int X, int Y)> cells = WallSegment.Rasterize(startX, startY, endX, endY);
        foreach ((int cellX, int cellY) in cells)
        {
            if (!CanPlace(sim.Grid, sim.Terrain, type, cellX, cellY))
            {
                return System.Array.Empty<long>();
            }
        }
        ResourceCost unitCost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            if (sim.Resource(player, resourceKind) < unitCost.AmountOf(resourceKind) * cells.Count)
            {
                return System.Array.Empty<long>();
            }
        }
        var ids = new long[cells.Count];
        for (int index = 0; index < cells.Count; index++)
        {
            ids[index] = Place(
                world, sim.Grid, sim.Terrain, type, cells[index].X, cells[index].Y, player);
        }
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(player, resourceKind, -unitCost.AmountOf(resourceKind) * cells.Count);
        }
        foreach ((int cellX, int cellY) in cells)
        {
            sim.InvalidateFieldsForBlockedRect(cellX, cellY, 1, 1);
        }
        return ids;
    }

    /// <summary>
    /// 城门开合/锁定：只允许本方已完工城门，targetState 取 0 关 / 1 开 / 2 锁定；
    /// 成功后重建流场，让寻路立刻按新通行性生效。
    /// </summary>
    public static bool IssueToggleGate(GameSim sim, long gate, long player, long targetState)
    {
        SimWorld world = sim.World;
        if (!world.IsAlive(gate) || !world.HasComponent(gate, SimComponents.Building))
        {
            return false;
        }
        if (world.GetValue(gate, SimComponents.Team, SimComponents.TeamId) != player)
        {
            return false;
        }
        if (!SetGateState(world, sim.Grid, gate, targetState))
        {
            return false;
        }
        if (targetState == GateOpen)
        {
            // 开城门是解除阻挡，任何地方都可能因此出现新捷径，只能全表失效。
            sim.InvalidateFields();
        }
        else
        {
            int gateX = (int)Fixed.ToInt(world.GetValue(gate, SimComponents.Position, SimComponents.X));
            int gateY = (int)Fixed.ToInt(world.GetValue(gate, SimComponents.Position, SimComponents.Y));
            int gateWidth = (int)world.GetValue(gate, SimComponents.Building, SimComponents.SizeWidth);
            int gateHeight = (int)world.GetValue(gate, SimComponents.Building, SimComponents.SizeHeight);
            sim.InvalidateFieldsForBlockedRect(gateX, gateY, gateWidth, gateHeight);
        }
        return true;
    }

    /// <summary>空田手动重播：仅本方已完工且耗尽的农田可用，扣木材后重填食物节点。</summary>
    public static bool IssueReseedFarm(GameSim sim, long building, long player)
    {
        SimWorld world = sim.World;
        if (!world.IsAlive(building) || !world.HasComponent(building, SimComponents.Building))
        {
            return false;
        }
        if (world.GetValue(building, SimComponents.Building, SimComponents.BuildingType)
            != BuildingTypes.Farm)
        {
            return false;
        }
        if (world.GetValue(building, SimComponents.Building, SimComponents.State) != StateComplete)
        {
            return false;
        }
        if (world.GetValue(building, SimComponents.Team, SimComponents.TeamId) != player)
        {
            return false;
        }
        if (!world.HasComponent(building, SimComponents.ResourceNode))
        {
            return false;
        }
        if (world.GetValue(building, SimComponents.ResourceNode, SimComponents.Remaining) > 0)
        {
            return false;
        }
        if (sim.Resource(player, GameSim.ResourceWood) < BuildingTypes.FarmReseedCost)
        {
            return false;
        }
        if (!ReseedFarm(world, building))
        {
            return false;
        }
        sim.AddResource(player, GameSim.ResourceWood, -BuildingTypes.FarmReseedCost);
        return true;
    }

    /// <summary>村民开工：把已落位的地基交给 Construct 组件，清空采集状态并卸下修理。</summary>
    public static void IssueConstruct(SimWorld world, long villager, long building)
    {
        if (!world.IsAlive(villager) || !world.HasComponent(villager, SimComponents.Move))
        {
            return;
        }
        if (!world.IsAlive(building) || !world.HasComponent(building, SimComponents.Building))
        {
            return;
        }
        if (world.GetValue(building, SimComponents.Building, SimComponents.State) != StateFoundation)
        {
            return;
        }
        if (world.HasComponent(villager, SimComponents.Gather))
        {
            world.SetValue(villager, SimComponents.Gather, SimComponents.GatherState, GatherSystem.GatherStateIdle);
            world.SetValue(villager, SimComponents.Gather, SimComponents.NodeEntity, -1);
            world.SetValue(villager, SimComponents.Gather, SimComponents.Progress, 0);
        }
        world.Attach(villager, SimComponents.Construct);
        world.SetValue(villager, SimComponents.Construct, SimComponents.TargetBase, building);
        world.SetValue(villager, SimComponents.Construct, SimComponents.State, ConstructActive);
        world.Detach(villager, SimComponents.Repair);
    }

    /// <summary>村民修理受损友方建筑：校验归属与目标状态后挂载 Repair 组件。</summary>
    public static bool IssueRepair(SimWorld world, long villager, long building, long player)
    {
        if (!world.IsAlive(villager) || !world.HasComponent(villager, SimComponents.Gather))
        {
            return false;
        }
        if (world.GetValue(villager, SimComponents.Team, SimComponents.TeamId) != player)
        {
            return false;
        }
        if (!RepairSystem.CanRepair(world, villager, building))
        {
            return false;
        }
        world.SetValue(villager, SimComponents.Gather, SimComponents.GatherState, GatherSystem.GatherStateIdle);
        world.SetValue(villager, SimComponents.Gather, SimComponents.NodeEntity, -1);
        world.SetValue(villager, SimComponents.Gather, SimComponents.Progress, 0);
        world.Detach(villager, SimComponents.Construct);
        world.Attach(villager, SimComponents.Repair);
        world.SetValue(villager, SimComponents.Repair, SimComponents.TargetBase, building);
        world.SetValue(villager, SimComponents.Repair, SimComponents.State, RepairSystem.StateActive);
        return true;
    }

    private static void SetBlock(SimWorld world, NavGrid grid, long id, bool value)
    {
        int originX = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));
        int originY = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.Y));
        int sizeWidth = (int)world.GetValue(id, SimComponents.Building, SimComponents.SizeWidth);
        int sizeHeight = (int)world.GetValue(id, SimComponents.Building, SimComponents.SizeHeight);
        grid.SetBuildingBlockedRect(originX, originY, sizeWidth, sizeHeight, value);
        if (!value)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, false);
        }
    }
}
