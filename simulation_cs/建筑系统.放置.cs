using System.Collections.Generic;

namespace AoeSim;

public static partial class 建筑系统
{
    /// <summary>无队伍上下文的地形放置校验：供地图生成与不涉及敌我关系的既有场景使用。</summary>
    public static bool CanPlace(NavGrid grid, TerrainGrid terrain, long type, int originX, int originY) =>
        CanPlaceOnTerrain(grid, terrain, type, originX, originY);

    /// <summary>
    /// 带队伍上下文的放置校验：地形合法之外，还要避开敌方城镇中心/城堡的禁建区。
    /// 单建筑与城墙段共用本入口，保证正式放置、预览与 AI 选点同源。
    /// </summary>
    public static bool CanPlace(
        SimWorld world, NavGrid grid, TerrainGrid terrain, long type, int originX, int originY, long team) =>
        CanPlaceOnTerrain(grid, terrain, type, originX, originY)
        && !IsInEnemyExclusionZone(world, type, originX, originY, team);

    private static bool CanPlaceOnTerrain(
        NavGrid grid, TerrainGrid terrain, long type, int originX, int originY)
    {
        if (!BuildingTypes.IsKnown(type))
        {
            return false;
        }
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        // 捕鱼陷阱建在水面，其余建筑建在陆地；两者的占地判定方向相反。
        bool waterBuilding = type == BuildingTypes.FishTrap;
        int footprintMinHeight = int.MaxValue;
        int footprintMaxHeight = int.MinValue;
        bool waterAdjacent = false;
        for (int cellY = originY; cellY < originY + sizeHeight; cellY++)
        {
            for (int cellX = originX; cellX < originX + sizeWidth; cellX++)
            {
                if (!grid.InBounds(cellX, cellY) || grid.IsBuildingBlocked(cellX, cellY))
                {
                    return false;
                }
                if (waterBuilding)
                {
                    if (!terrain.IsWaterPassable(cellX, cellY))
                    {
                        return false;
                    }
                    continue;
                }
                // 仍存有资源的格子（树木/矿脉/浆果）不可建造，采空清空资源层后才放行。
                if (grid.IsResourceBlocked(cellX, cellY)
                    || grid.IsTerrainBlocked(cellX, cellY)
                    || !IsBuildableGround(terrain, cellX, cellY))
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
        if (waterBuilding)
        {
            return true;
        }
        if (type == BuildingTypes.Dock && !waterAdjacent)
        {
            return false;
        }
        return footprintMaxHeight - footprintMinHeight <= TerrainGrid.MaxWalkableSlope;
    }

    /// <summary>
    /// 是否落入敌方城镇中心/城堡的禁建区。距离按两块占地外沿之间隔开的整格数、
    /// 以欧氏距离判定；遍历建筑 id 升序且全程整型运算，保证同世界同输入的判定确定。
    /// </summary>
    private static bool IsInEnemyExclusionZone(
        SimWorld world, long type, int originX, int originY, long team)
    {
        var l = new 建筑列组(world);
        int targetMaxX = originX + BuildingTypes.SizeWidth(type) - 1;
        int targetMaxY = originY + BuildingTypes.SizeHeight(type) - 1;
        int radius = BuildingTypes.EnemyExclusionRadius;
        int radiusSquared = radius * radius;
        foreach (long id in l.建筑.组件.Store.ActiveIds())
        {
            if (!BuildingTypes.ProjectsEnemyExclusionZone(l.建筑.组件.Get(id, l.建筑.BuildingType)))
            {
                continue;
            }
            if (!world.Teams.AreHostile(team, l.阵营.组件.Get(id, l.阵营.TeamId)))
            {
                continue;
            }
            int enemyOriginX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int enemyOriginY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int enemyMaxX = enemyOriginX + (int)l.建筑.组件.Get(id, l.建筑.SizeWidth) - 1;
            int enemyMaxY = enemyOriginY + (int)l.建筑.组件.Get(id, l.建筑.SizeHeight) - 1;
            int gapX = AxisGap(originX, targetMaxX, enemyOriginX, enemyMaxX);
            int gapY = AxisGap(originY, targetMaxY, enemyOriginY, enemyMaxY);
            if (gapX * gapX + gapY * gapY <= radiusSquared)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>两段闭区间之间隔开的整格数：重叠或相邻时为 0。</summary>
    private static int AxisGap(int firstMin, int firstMax, int secondMin, int secondMax)
    {
        if (firstMax < secondMin)
        {
            return secondMin - firstMax - 1;
        }
        if (secondMax < firstMin)
        {
            return firstMin - secondMax - 1;
        }
        return 0;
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
        // 奇观按原作要求限帝王时代起建；火炮塔需帝王时代且已研究「炮塔」科技，
        // 并在模拟层校验以免大厅/录像绕过界面门槛造成分歧。其余建筑的时代限制仍由 HUD 按钮控制。
        if ((type == BuildingTypes.Wonder || type == BuildingTypes.BombardTower)
            && sim.PlayerAge(player) < BuildingTypes.AgeOf(type))
        {
            return -1;
        }
        if (!BuildingTypes.TechUnlocked(world, player, type))
        {
            return -1;
        }
        if (!CanPlace(world, sim.Grid, sim.Terrain, type, cellX, cellY, player))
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
            if (!CanPlace(world, sim.Grid, sim.Terrain, type, cellX, cellY, player))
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

}
