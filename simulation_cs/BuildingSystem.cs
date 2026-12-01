using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑一期：放置校验、多格占地写入寻路层、村民施工推进、摧毁转废墟并释放占地。
/// 训练/人口/科技/驻军/视野只预留组件与指令接口，由后续任务各自实现。
/// </summary>
public static class BuildingSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct BuildingLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess Construct;
        public readonly ComponentAccess DropSite;
        public readonly ComponentAccess Footprint;
        public readonly ComponentAccess Garrison;
        public readonly ComponentAccess Gather;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Production;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Velocity;
        public readonly ComponentAccess Wonder;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_GateState;
        public readonly ColumnSlot Building_MaxProgress;
        public readonly ColumnSlot Building_Progress;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Construct_State;
        public readonly ColumnSlot Construct_TargetBase;
        public readonly ColumnSlot DropSite_AcceptMask;
        public readonly ColumnSlot Footprint_FootprintHeight;
        public readonly ColumnSlot Footprint_FootprintWidth;
        public readonly ColumnSlot Gather_GatherState;
        public readonly ColumnSlot Gather_NodeEntity;
        public readonly ColumnSlot Gather_Progress;
        public readonly ColumnSlot Health_Hp;
        public readonly ColumnSlot Health_MaxHp;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Repair_State;
        public readonly ColumnSlot Repair_TargetBase;
        public readonly ColumnSlot ResourceNode_NodeType;
        public readonly ColumnSlot ResourceNode_Remaining;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;
        public readonly ColumnSlot Wonder_Complete;

        public BuildingLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            Combat = world.Access(SimComponents.Combat);
            Construct = world.Access(SimComponents.Construct);
            DropSite = world.Access(SimComponents.DropSite);
            Footprint = world.Access(SimComponents.Footprint);
            Garrison = world.Access(SimComponents.Garrison);
            Gather = world.Access(SimComponents.Gather);
            Health = world.Access(SimComponents.Health);
            Move = world.Access(SimComponents.Move);
            Position = world.Access(SimComponents.Position);
            Production = world.Access(SimComponents.Production);
            Repair = world.Access(SimComponents.Repair);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            Team = world.Access(SimComponents.Team);
            Velocity = world.Access(SimComponents.Velocity);
            Wonder = world.Access(SimComponents.Wonder);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_GateState = Building.Slot(SimComponents.GateState);
            Building_MaxProgress = Building.Slot(SimComponents.MaxProgress);
            Building_Progress = Building.Slot(SimComponents.Progress);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Construct_State = Construct.Slot(SimComponents.State);
            Construct_TargetBase = Construct.Slot(SimComponents.TargetBase);
            DropSite_AcceptMask = DropSite.Slot(SimComponents.AcceptMask);
            Footprint_FootprintHeight = Footprint.Slot(SimComponents.FootprintHeight);
            Footprint_FootprintWidth = Footprint.Slot(SimComponents.FootprintWidth);
            Gather_GatherState = Gather.Slot(SimComponents.GatherState);
            Gather_NodeEntity = Gather.Slot(SimComponents.NodeEntity);
            Gather_Progress = Gather.Slot(SimComponents.Progress);
            Health_Hp = Health.Slot(SimComponents.Hp);
            Health_MaxHp = Health.Slot(SimComponents.MaxHp);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Repair_State = Repair.Slot(SimComponents.State);
            Repair_TargetBase = Repair.Slot(SimComponents.TargetBase);
            ResourceNode_NodeType = ResourceNode.Slot(SimComponents.NodeType);
            ResourceNode_Remaining = ResourceNode.Slot(SimComponents.Remaining);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
            Wonder_Complete = Wonder.Slot(SimComponents.Complete);
        }
    }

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
        var l = new BuildingLayout(world);
        if (!CanPlace(grid, terrain, type, originX, originY))
        {
            return -1;
        }
        long id = world.Spawn();
        l.Position.Attach(id);
        l.Health.Attach(id);
        l.Team.Attach(id);
        l.Building.Attach(id);
        l.Footprint.Attach(id);
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        l.Position.Set(id, l.Position_X, Fixed.Add(Fixed.FromInt(originX), Fixed.Half));
        l.Position.Set(id, l.Position_Y, Fixed.Add(Fixed.FromInt(originY), Fixed.Half));
        long maxHp = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatMaxHp, BuildingTypes.MaxHp(type), TechCatalog.TargetBuilding);
        l.Health.Set(id, l.Health_Hp, maxHp);
        l.Health.Set(id, l.Health_MaxHp, maxHp);
        l.Team.Set(id, l.Team_TeamId, team);
        l.Building.Set(id, l.Building_BuildingType, type);
        l.Building.Set(id, l.Building_SizeWidth, sizeWidth);
        l.Building.Set(id, l.Building_SizeHeight, sizeHeight);
        l.Building.Set(id, l.Building_Progress, 0);
        l.Building.Set(id, l.Building_MaxProgress, BuildingTypes.BuildTicks(type));
        l.Building.Set(id, l.Building_State, StateFoundation);
        if (BuildingTypes.IsGate(type))
        {
            l.Building.Set(id, l.Building_GateState, GateClosed);
        }
        if (type == BuildingTypes.Wonder)
        {
            // 奇观在落地时即挂载进度组件，完工后才把 Complete 置 1 开始胜利倒计时。
            l.Wonder.Attach(id);
            l.Wonder.Set(id, l.Wonder_Complete, 0);
        }
        l.Footprint.Set(id, l.Footprint_FootprintWidth, sizeWidth);
        l.Footprint.Set(id, l.Footprint_FootprintHeight, sizeHeight);
        SetBlock(world, l, grid, id, true);
        return id;
    }

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain)
    {
        var l = new BuildingLayout(world);
        ComponentStore constructStore = l.Construct.Store;
        if (constructStore.Count == 0)
        {
            return;
        }
        foreach (long id in constructStore.ActiveIds())
        {
            StepWorker(world, l, grid, terrain, id);
        }
    }

    /// <summary>施工完工结算：写满进度、转完成态并一次性发放该建筑的人口上限。</summary>
    public static void Complete(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        if (!l.Building.Has(id))
        {
            return;
        }
        if (l.Building.Get(id, l.Building_State) == StateComplete)
        {
            return;
        }
        long maxProgress = l.Building.Get(id, l.Building_MaxProgress);
        l.Building.Set(id, l.Building_Progress, maxProgress);
        l.Building.Set(id, l.Building_State, StateComplete);
        AddPopulationCap(world, l, id);
        AttachDropSite(world, l, id);
        GarrisonSystem.EnsureBuildingCombat(world, id);
        long type = l.Building.Get(id, l.Building_BuildingType);
        if (type == BuildingTypes.Wonder && l.Wonder.Has(id))
        {
            l.Wonder.Set(id, l.Wonder_Complete, 1);
        }
    }

    /// <summary>
    /// 切换已完工城门状态：开启时把占地标记为可通行，关闭/锁定时恢复阻挡。
    /// 状态写入 Building 组件，随校验和与快照同步；调用方负责重算流场。
    /// </summary>
    public static bool SetGateState(SimWorld world, NavGrid grid, long id, long state)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.Building.Has(id))
        {
            return false;
        }
        long type = l.Building.Get(id, l.Building_BuildingType);
        if (!BuildingTypes.IsGate(type))
        {
            return false;
        }
        if (state < GateClosed || state > GateLocked)
        {
            return false;
        }
        if (l.Building.Get(id, l.Building_State) != StateComplete)
        {
            return false;
        }
        l.Building.Set(id, l.Building_GateState, state);
        int originX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        int originY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(id, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(id, l.Building_SizeHeight);
        grid.SetStructurePassableRect(
            originX, originY, sizeWidth, sizeHeight, state == GateOpen);
        return true;
    }

    public static void Ruin(SimWorld world, NavGrid grid, long id)
    {
        var l = new BuildingLayout(world);
        if (!l.Building.Has(id))
        {
            return;
        }
        if (l.Building.Get(id, l.Building_State) == StateRuins)
        {
            return;
        }
        if (l.Building.Get(id, l.Building_State) == StateComplete)
        {
            AddPopulationCap(world, l, id, -1);
        }
        l.Building.Set(id, l.Building_State, StateRuins);
        l.Health.Set(id, l.Health_Hp, 0);
        l.Health.Detach(id);
        l.Footprint.Detach(id);
        l.ResourceNode.Detach(id);
        l.DropSite.Detach(id);
        l.Combat.Detach(id);
        l.Garrison.Detach(id);
        // 建筑被摧毁时生产队列随之丢失。
        l.Production.Detach(id);
        if (l.Wonder.Has(id))
        {
            // 奇观被摧毁则胜利倒计时清零，残存的废墟不计入奇观胜利。
            l.Wonder.Set(id, l.Wonder_Complete, 0);
        }
        SetBlock(world, l, grid, id, false);
    }

    /// <summary>
    /// 删除己方建筑（地基或完工）：派驻军先落位，地基按剩余进度退还造价并解除施工村民，
    /// 完工建筑扣回人口上限；随后释放占地、失效流场并销毁实体，不转废墟。
    /// 归属校验由 <see cref="GameSim.IsCommandAllowed"/> 负责。
    /// </summary>
    public static bool Delete(GameSim sim, long id)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.Building.Has(id))
        {
            return false;
        }
        long state = l.Building.Get(id, l.Building_State);
        long type = l.Building.Get(id, l.Building_BuildingType);
        GarrisonSystem.ReleaseAll(world, sim.Grid, sim.Terrain, id);
        if (state == StateComplete)
        {
            AddPopulationCap(world, l, id, -1);
        }
        else if (state == StateFoundation)
        {
            RefundFoundationCost(sim, id, type);
        }
        DetachBuilders(world, l, id);
        ResearchSystem.RefundBeforeRemoval(sim, id);
        SetBlock(world, l, sim.Grid, id, false);
        world.Despawn(id);
        sim.InvalidateFields();
        return true;
    }

    /// <summary>取消地基按未完成比例退还造价；整数向下取整，进度越少退得越多。</summary>
    private static void RefundFoundationCost(GameSim sim, long id, long type)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        long maxProgress = l.Building.Get(id, l.Building_MaxProgress);
        long progress = l.Building.Get(id, l.Building_Progress);
        long remaining = maxProgress > progress ? maxProgress - progress : 0;
        long team = l.Team.Get(id, l.Team_TeamId);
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
    private static void DetachBuilders(SimWorld world, in BuildingLayout l, long buildingId)
    {
        ComponentStore store = l.Construct.Store;
        if (store.Count == 0)
        {
            return;
        }
        var builders = new List<long>();
        foreach (long worker in store.ActiveIds())
        {
            if (l.Construct.Get(worker, l.Construct_TargetBase) == buildingId)
            {
                builders.Add(worker);
            }
        }
        foreach (long worker in builders)
        {
            l.Construct.Detach(worker);
        }
    }

    /// <summary>完工后按建筑类型挂载投放能力；未完工的施工现场不提供投放点。</summary>
    private static void AttachDropSite(SimWorld world, in BuildingLayout l, long id)
    {
        long type = l.Building.Get(id, l.Building_BuildingType);
        long mask = BuildingTypes.DropMask(type);
        if (mask == 0)
        {
            return;
        }
        if (!l.DropSite.Has(id))
        {
            l.DropSite.Attach(id);
        }
        l.DropSite.Set(id, l.DropSite_AcceptMask, mask);
    }

    /// <summary>
    /// 空田重播：只对已完工且已耗尽的农田生效，重置食物节点剩余量。
    /// 扣费与归属校验放在 <see cref="GameSim.IssueReseedFarm"/>。
    /// </summary>
    public static bool ReseedFarm(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.Building.Has(id))
        {
            return false;
        }
        if (l.Building.Get(id, l.Building_BuildingType) != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.Building.Get(id, l.Building_State) != StateComplete)
        {
            return false;
        }
        if (l.ResourceNode.Has(id)
            && l.ResourceNode.Get(id, l.ResourceNode_Remaining) > 0)
        {
            return false;
        }
        AttachFoodNode(world, l, id);
        return true;
    }

    private static void AttachFoodNode(SimWorld world, in BuildingLayout l, long id)
    {
        if (l.Building.Get(id, l.Building_BuildingType) != BuildingTypes.Farm)
        {
            return;
        }
        if (!l.ResourceNode.Has(id))
        {
            l.ResourceNode.Attach(id);
        }
        l.ResourceNode.Set(id, l.ResourceNode_NodeType, GameSim.ResourceFood);
        l.ResourceNode.Set(id, l.ResourceNode_Remaining, BuildingTypes.FarmFoodAmount);
    }

    private static void StepWorker(SimWorld world, in BuildingLayout l, NavGrid grid, TerrainGrid terrain, long id)
    {
        long buildingId = l.Construct.Get(id, l.Construct_TargetBase);
        if (!IsConstructable(world, l, buildingId))
        {
            l.Construct.Detach(id);
            return;
        }
        if (!l.Position.Has(id))
        {
            return;
        }
        int originX = (int)Fixed.ToInt(
            l.Position.Get(buildingId, l.Position_X));
        int originY = (int)Fixed.ToInt(
            l.Position.Get(buildingId, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(buildingId, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(buildingId, l.Building_SizeHeight);
        int workerX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        int workerY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        if (IsAdjacent(workerX, workerY, originX, originY, sizeWidth, sizeHeight))
        {
            StopWorker(world, id);
            AdvanceProgress(world, l, id, buildingId);
            return;
        }
        Approach(world, grid, terrain, id, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
    }

    private static bool IsConstructable(SimWorld world, in BuildingLayout l, long buildingId)
    {
        if (!world.IsAlive(buildingId) || !l.Building.Has(buildingId))
        {
            return false;
        }
        return l.Building.Get(buildingId, l.Building_State) == StateFoundation;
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

    private static void AdvanceProgress(SimWorld world, in BuildingLayout l, long workerId, long buildingId)
    {
        long progress = l.Building.Get(buildingId, l.Building_Progress) + 1;
        long maxProgress = l.Building.Get(buildingId, l.Building_MaxProgress);
        if (progress >= maxProgress)
        {
            Complete(world, buildingId);
            l.Construct.Detach(workerId);
            AttachFoodNode(world, l, buildingId);
            return;
        }
        l.Building.Set(buildingId, l.Building_Progress, progress);
    }

    private static void AddPopulationCap(SimWorld world, in BuildingLayout l, long id, long sign = 1)
    {
        long type = l.Building.Get(id, l.Building_BuildingType);
        long cap = BuildingTypes.PopulationCap(type);
        if (cap == 0)
        {
            return;
        }
        long team = l.Team.Get(id, l.Team_TeamId);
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
        var l = new BuildingLayout(world);
        if (!l.Move.Has(workerId))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCell(
            grid, terrain, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
        if (approachX < 0)
        {
            return;
        }
        l.Move.Set(workerId, l.Move_TargetX, approachX);
        l.Move.Set(workerId, l.Move_TargetY, approachY);
        l.Move.Set(workerId, l.Move_Active, 1);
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
        var l = new BuildingLayout(world);
        if (!l.Move.Has(shipId))
        {
            return;
        }
        (int approachX, int approachY) = ApproachCellInDomain(
            grid, terrain, shipX, shipY, originX, originY, sizeWidth, sizeHeight, MovementDomain.Water);
        if (approachX < 0)
        {
            return;
        }
        l.Move.Set(shipId, l.Move_TargetX, approachX);
        l.Move.Set(shipId, l.Move_TargetY, approachY);
        l.Move.Set(shipId, l.Move_Active, 1);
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
        l.Move.Set(id, l.Move_Active, 0);
        l.Velocity.Set(id, l.Velocity_X, 0);
        l.Velocity.Set(id, l.Velocity_Y, 0);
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
        var l = new BuildingLayout(world);
        if (!world.IsAlive(gate) || !l.Building.Has(gate))
        {
            return false;
        }
        if (l.Team.Get(gate, l.Team_TeamId) != player)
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
            int gateX = (int)Fixed.ToInt(l.Position.Get(gate, l.Position_X));
            int gateY = (int)Fixed.ToInt(l.Position.Get(gate, l.Position_Y));
            int gateWidth = (int)l.Building.Get(gate, l.Building_SizeWidth);
            int gateHeight = (int)l.Building.Get(gate, l.Building_SizeHeight);
            sim.InvalidateFieldsForBlockedRect(gateX, gateY, gateWidth, gateHeight);
        }
        return true;
    }

    /// <summary>空田手动重播：仅本方已完工且耗尽的农田可用，扣木材后重填食物节点。</summary>
    public static bool IssueReseedFarm(GameSim sim, long building, long player)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return false;
        }
        if (l.Building.Get(building, l.Building_BuildingType)
            != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.Building.Get(building, l.Building_State) != StateComplete)
        {
            return false;
        }
        if (l.Team.Get(building, l.Team_TeamId) != player)
        {
            return false;
        }
        if (!l.ResourceNode.Has(building))
        {
            return false;
        }
        if (l.ResourceNode.Get(building, l.ResourceNode_Remaining) > 0)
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
        var l = new BuildingLayout(world);
        if (!world.IsAlive(villager) || !l.Move.Has(villager))
        {
            return;
        }
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return;
        }
        if (l.Building.Get(building, l.Building_State) != StateFoundation)
        {
            return;
        }
        if (l.Gather.Has(villager))
        {
            l.Gather.Set(villager, l.Gather_GatherState, GatherSystem.GatherStateIdle);
            l.Gather.Set(villager, l.Gather_NodeEntity, -1);
            l.Gather.Set(villager, l.Gather_Progress, 0);
        }
        l.Construct.Attach(villager);
        l.Construct.Set(villager, l.Construct_TargetBase, building);
        l.Construct.Set(villager, l.Construct_State, ConstructActive);
        l.Repair.Detach(villager);
    }

    /// <summary>村民修理受损友方建筑：校验归属与目标状态后挂载 Repair 组件。</summary>
    public static bool IssueRepair(SimWorld world, long villager, long building, long player)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(villager) || !l.Gather.Has(villager))
        {
            return false;
        }
        if (l.Team.Get(villager, l.Team_TeamId) != player)
        {
            return false;
        }
        if (!RepairSystem.CanRepair(world, villager, building))
        {
            return false;
        }
        l.Gather.Set(villager, l.Gather_GatherState, GatherSystem.GatherStateIdle);
        l.Gather.Set(villager, l.Gather_NodeEntity, -1);
        l.Gather.Set(villager, l.Gather_Progress, 0);
        l.Construct.Detach(villager);
        l.Repair.Attach(villager);
        l.Repair.Set(villager, l.Repair_TargetBase, building);
        l.Repair.Set(villager, l.Repair_State, RepairSystem.StateActive);
        return true;
    }

    private static void SetBlock(SimWorld world, in BuildingLayout l, NavGrid grid, long id, bool value)
    {
        int originX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        int originY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(id, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(id, l.Building_SizeHeight);
        grid.SetBuildingBlockedRect(originX, originY, sizeWidth, sizeHeight, value);
        if (!value)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, false);
        }
    }
}
