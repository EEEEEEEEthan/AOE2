using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>移动与寻路语义：流场、缓存、占位、射程与格距。</summary>
public static partial class KernelSelfTest
{
    private static void CheckPathfinding(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var field = new FlowField(grid);
        Expect(failures, field.Compute(grid, 10, 10) && field.Reachable(2, 2), "flow field reachable goal");
        int x = 2;
        int y = 2;
        int steps = 0;
        while (field.CostAt(x, y) > 0 && steps < 200)
        {
            GridDirection direction = field.DirectionAt(x, y);
            x += direction.X;
            y += direction.Y;
            steps += 1;
        }
        Expect(failures, x == 10 && y == 10 && field.CostAt(x, y) == 0, "flow field greedy descent");

        var walled = new NavGrid(16, 16);
        for (int wallY = 0; wallY < 16; wallY++)
        {
            if (wallY != 3)
            {
                walled.SetBlocked(8, wallY, true);
            }
        }
        var sim = new GameSim(walled, 12);
        long id = sim.SpawnUnit(2, 8, 0, 50, 0, 0.0, 0.0, 0.6);
        sim.IssueMove(id, 13, 8);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            Fixed.ToInt(sim.World.GetValue(id, SimComponents.Position, SimComponents.X)) == 13
            && Fixed.ToInt(sim.World.GetValue(id, SimComponents.Position, SimComponents.Y)) == 8,
            "unit routes around wall");

        var gapField = new FlowField(walled);
        Expect(failures, gapField.Compute(walled, 13, 8) && gapField.Reachable(2, 8),
            "flow field crosses single-cell gap");

        var cornerGrid = new NavGrid(8, 8);
        cornerGrid.SetBlocked(6, 5, true);
        var cornerField = new FlowField(cornerGrid);
        cornerField.Compute(cornerGrid, 3, 3);
        GridDirection cornerDirection = cornerField.DirectionAt(5, 5);
        Expect(failures, !(cornerDirection.X == 1 && cornerDirection.Y == 1),
            "flow field does not cut blocked corner");

        var openSim = new GameSim(new NavGrid(16, 16), 17);
        long walker = openSim.SpawnUnit(2, 2, 0, 50, 0, 0.0, 0.0, 0.5);
        openSim.IssueMove(walker, 12, 12);
        int previousCost = int.MaxValue;
        bool costMonotonic = true;
        for (int tick = 0; tick < 400; tick++)
        {
            openSim.SimulateTick();
            int walkerX = (int)Fixed.ToInt(
                openSim.World.GetValue(walker, SimComponents.Position, SimComponents.X));
            int walkerY = (int)Fixed.ToInt(
                openSim.World.GetValue(walker, SimComponents.Position, SimComponents.Y));
            int walkerCost = openSim.FieldFor(12, 12).CostAt(walkerX, walkerY);
            if (walkerCost < 0 || walkerCost > previousCost)
            {
                costMonotonic = false;
            }
            previousCost = walkerCost;
        }
        long settledX = openSim.World.GetValue(walker, SimComponents.Position, SimComponents.X);
        long settledY = openSim.World.GetValue(walker, SimComponents.Position, SimComponents.Y);
        for (int tick = 0; tick < 10; tick++)
        {
            openSim.SimulateTick();
        }
        Expect(failures,
            Fixed.ToInt(settledX) == 12 && Fixed.ToInt(settledY) == 12
            && openSim.World.GetValue(walker, SimComponents.Position, SimComponents.X) == settledX
            && openSim.World.GetValue(walker, SimComponents.Position, SimComponents.Y) == settledY,
            "unit reaches open-field goal without jitter");
        Expect(failures, costMonotonic, "unit flow-field cost never increases");
    }

    /// <summary>
    /// 流场重算不再整图清零 DirX/DirY：以「可达才读方向」为不变式守护——
    /// 未可达格代价恒为 -1，可达非目标格方向必被有效重写；同一实例改目标复用后方向仍正确。
    /// 目标格本身不可通行时整图不可达，Compute 返回 false。
    /// </summary>
    private static void CheckFlowFieldStaleDirections(List<string> failures)
    {
        var grid = new NavGrid(12, 12);
        for (int wallY = 0; wallY < 12; wallY++)
        {
            grid.SetBlocked(6, wallY, true);
        }
        var field = new FlowField(grid);
        Expect(failures, field.Compute(grid, 2, 2), "stale-direction field builds on open side");
        bool rightUnreachable = true;
        for (int x = 7; x < 12; x++)
        {
            for (int y = 0; y < 12; y++)
            {
                if (field.CostAt(x, y) >= 0)
                {
                    rightUnreachable = false;
                }
            }
        }
        Expect(failures, rightUnreachable, "cells behind wall stay unreachable (cost -1)");
        Expect(failures, ReachableDirectionsValid(field, 0, 6),
            "reachable cell direction points to a lower-cost neighbor");

        // 复用同一实例，目标换到墙右侧：代价整图重置，方向数组未整图清零，
        // 但右侧可达格会被重新写入，方向仍必须有效。
        Expect(failures, field.Compute(grid, 10, 10), "reused field builds on far side");
        Expect(failures, field.CostAt(2, 2) < 0, "old side becomes unreachable after retarget");
        Expect(failures, ReachableDirectionsValid(field, 7, 12),
            "reused field rewrites directions for reachable cells");

        var blockedGoal = new NavGrid(8, 8);
        blockedGoal.SetBlocked(3, 3, true);
        var blockedField = new FlowField(blockedGoal);
        Expect(failures, !blockedField.Compute(blockedGoal, 3, 3),
            "impassable target returns false");
        Expect(failures, blockedField.CostAt(3, 3) < 0, "impassable target stays unreachable");
    }

    /// <summary>检查 [xStart, xEnd) 范围内所有可达非目标格方向都指向代价严格更小的邻格。</summary>
    private static bool ReachableDirectionsValid(FlowField field, int xStart, int xEnd)
    {
        for (int x = xStart; x < xEnd; x++)
        {
            for (int y = 0; y < field.Height; y++)
            {
                int cost = field.CostAt(x, y);
                if (cost <= 0)
                {
                    continue;
                }
                GridDirection direction = field.DirectionAt(x, y);
                int neighborCost = field.CostAt(x + direction.X, y + direction.Y);
                if (neighborCost < 0 || neighborCost >= cost)
                {
                    return false;
                }
            }
        }
        return true;
    }

    private static void CheckFlowFieldCache(List<string> failures)
    {
        var shared = new GameSim(new NavGrid(32, 32), 901, 1, 6);
        const int goalX = 16;
        const int goalY = 16;
        for (int index = 0; index < 200; index++)
        {
            int spawnX = index % 32;
            int spawnY = index / 32 + 1;
            long id = shared.SpawnUnit(spawnX, spawnY, 0, 10, 0, 0.0, 0.0, 0.5);
            shared.IssueMove(id, goalX, goalY);
        }
        shared.SimulateTick();
        Expect(failures, shared.FieldsCreatedThisTick == 1, "same goal shares one flow field per tick");
        Expect(failures, shared.FieldCacheCount == 1, "same goal keeps a single cache entry");

        var bounded = new GameSim(new NavGrid(24, 24), 902, 1, 6, null, null, 4);
        for (int index = 0; index < 12; index++)
        {
            bounded.FieldFor(2 + index, 12);
        }
        Expect(failures, bounded.FieldCacheCount == 4, "flow field cache respects capacity");
        Expect(failures, bounded.FieldsCreatedTotal == 12, "distinct goals each created once");
        Expect(failures, bounded.FieldFor(2, 12).Reachable(0, 0), "evicted goal rebuilds reachable field");

        // 命中：同目标格重复取用返回同一实例，不新建。
        var hit = new GameSim(new NavGrid(16, 16), 903, 1, 6);
        FlowField firstHit = hit.FieldFor(8, 8);
        long createdAfterHit = hit.FieldsCreatedTotal;
        Expect(failures, ReferenceEquals(firstHit, hit.FieldFor(8, 8)),
            "flow field cache hit returns the same instance");
        Expect(failures, hit.FieldsCreatedTotal == createdAfterHit,
            "flow field cache hit creates nothing");

        // 区域化失效：被墙隔开的对侧目标流场，不因另一侧新增阻挡而作废。
        var split = new NavGrid(16, 16);
        for (int wallY = 0; wallY < 16; wallY++)
        {
            split.SetBlocked(8, wallY, true);
        }
        var regional = new GameSim(split, 904, 1, 6);
        regional.AddResource(0, GameSim.ResourceWood, 200);
        FlowField leftField = regional.FieldFor(2, 2);
        regional.FieldFor(14, 14);
        Expect(failures, regional.FieldCacheCount == 2, "two goals cached before blocking");
        long createdBeforeBlock = regional.FieldsCreatedTotal;
        Expect(failures, regional.IssuePlaceBuilding(BuildingTypes.House, 10, 10, 0) >= 0,
            "house placed on the far side");
        Expect(failures, regional.FieldCacheCount == 1,
            "blocking only drops the flow field on the affected side");
        Expect(failures, ReferenceEquals(leftField, regional.FieldFor(2, 2)),
            "disconnected goal keeps its cached flow field");
        Expect(failures, regional.FieldsCreatedTotal == createdBeforeBlock,
            "kept flow field is not recreated");
        Expect(failures, regional.FieldFor(14, 14).CostAt(10, 10) < 0,
            "rebuilt flow field treats the new building as blocked");

        // 全表失效：无界变化（如解除阻挡）后整表清空，可按需重建。
        regional.InvalidateFields();
        Expect(failures, regional.FieldCacheCount == 0, "full invalidation clears the cache");
        Expect(failures, regional.FieldFor(2, 2).Reachable(2, 3),
            "invalidated goal rebuilds on demand");

        // 拆除阻挡改为按矩形局部失效：被静态墙隔开、且离拆除点一派不通的目标流场应保留。
        var 拆除网格 = new NavGrid(16, 16);
        for (int 墙Y = 0; 墙Y < 16; 墙Y++)
        {
            拆除网格.SetBlocked(8, 墙Y, true);
        }
        var 拆除模拟 = new GameSim(拆除网格, 905, 1, 6);
        拆除模拟.AddResource(0, GameSim.ResourceWood, 200);
        FlowField 保留流场 = 拆除模拟.FieldFor(2, 2);
        拆除模拟.FieldFor(14, 14);
        long 房屋 = 拆除模拟.IssuePlaceBuilding(BuildingTypes.House, 12, 12, 0);
        Expect(failures, 房屋 >= 0, "house placed on the right bank before demolition");
        拆除模拟.FieldFor(14, 14);
        long 拆除前新建数 = 拆除模拟.FieldsCreatedTotal;
        Expect(failures, 拆除模拟.DeleteEntity(房屋), "placed house can be deleted to reopen its cells");
        Expect(failures, ReferenceEquals(保留流场, 拆除模拟.FieldFor(2, 2)),
            "demolition keeps the disconnected goal's cached flow field");
        Expect(failures, 拆除模拟.FieldsCreatedTotal == 拆除前新建数,
            "demolition does not force rebuilding the disconnected goal");
    }

    /// <summary>
    /// 大地图内存上界：固定 128 容量在 256×256 地图下单张约 768KB、合计约百 MB；
    /// 方向改为单字节编码后单张约 320KB，容量再按内存预算收敛，总常驻字节必须落在预算内。
    /// 容量与常驻字节按公式直接断言，不再靠在大地图上建满 200 张全图流场来验证；
    /// 填充与淘汰行为改用小地图（容量仍达固定上限、单张极小）实测，命中率与淘汰重建一致性保留。
    /// </summary>
    /// <summary>
    /// tick 级通行性缓存：同 tick 内多张不同目标的流场复用同一份「格 + 通行域 + 观察者」记忆，
    /// 每个格子最多现算一次（判定次数不超过地图格数），且带缓存与现算的代价/方向逐格一致。
    /// </summary>
    private static void CheckFlowFieldPassabilityCache(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 9201, 1, 6);
        const int cellCount = 32 * 32;
        int[] goalsX = { 4, 28, 16, 4, 28, 16, 8, 24 };
        int[] goalsY = { 4, 4, 16, 28, 28, 16, 28, 8 };
        long before = sim.通行性判定次数;
        for (int index = 0; index < goalsX.Length; index++)
        {
            sim.FieldFor(goalsX[index], goalsY[index]);
        }
        long computed = sim.通行性判定次数 - before;
        Expect(failures, computed <= cellCount,
            $"同 tick 多张流场共享通行性记忆，判定次数 {computed} 应不超过地图格数 {cellCount}");

        FlowField cached = sim.FieldFor(goalsX[0], goalsY[0]);
        var fresh = new FlowField(sim.Grid, sim.Terrain, MovementDomain.Land);
        fresh.Compute(sim.Grid, goalsX[0], goalsY[0]);
        bool identical = true;
        for (int y = 0; y < 32; y++)
        {
            for (int x = 0; x < 32; x++)
            {
                if (cached.CostAt(x, y) != fresh.CostAt(x, y))
                {
                    identical = false;
                }
                else if (cached.CostAt(x, y) > 0)
                {
                    GridDirection 带缓存 = cached.DirectionAt(x, y);
                    GridDirection 现算 = fresh.DirectionAt(x, y);
                    if (带缓存.X != 现算.X || 带缓存.Y != 现算.Y)
                    {
                        identical = false;
                    }
                }
            }
        }
        Expect(failures, identical, "带缓存流场与现算流场逐格一致");
    }

    /// <summary>
    /// 多观察者同 tick 交替查询：非城门格只计算一次观察者无关通行性；
    /// 开启城门格按观察者与外交关系返回正确结果，且与逐次调用 <see cref="Traversal.CellPassable"/> 完全一致。
    /// </summary>
    private static void CheckPassabilityCacheMultiObserver(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 9205, 4, 6);
        sim.FieldFor(4, 4, MovementDomain.Land, 0);
        long first = sim.通行性判定次数;
        sim.FieldFor(28, 28, MovementDomain.Land, 1);
        sim.FieldFor(16, 16, MovementDomain.Land, 2);
        sim.FieldFor(8, 24, MovementDomain.Land, 3);
        long extra = sim.通行性判定次数 - first;
        Expect(failures, extra == 0,
            $"同 tick 多观察者查询非城门格不重复判定，额外判定 {extra} 应等于 0");

        var grid = new NavGrid(16, 16);
        grid.SetBlocked(1, 1, true);
        grid.SetResourceBlocked(2, 2, true);
        grid.SetBuildingBlockedRect(4, 4, 1, 1, true);
        var gateSim = new GameSim(grid, 9206, 4, 6);
        gateSim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = gateSim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        Expect(failures, gate >= 0, "多观察者缓存夹具城门放置成功");
        建筑系统.Complete(gateSim.World, gate);
        Expect(failures, gateSim.IssueToggleGate(gate, 0, 建筑系统.GateOpen), "多观察者缓存夹具城门开启");

        var cache = new 通行性缓存();
        cache.开始Tick();
        long before = cache.判定次数;
        for (long observer = 0; observer < 8; observer++)
        {
            cache.可通行(grid, gateSim.Terrain, 3, 3, MovementDomain.Land, observer, gateSim.Teams);
        }
        Expect(failures, cache.判定次数 - before == 1,
            $"8 名观察者查询同一非城门格只判定一次，实际 {cache.判定次数 - before}");

        long[] observers = { 0, 1, 2, 3, 7 };
        bool matches = true;
        for (int oi = 0; oi < observers.Length; oi++)
        {
            long observer = observers[oi];
            for (int y = 0; y < 16; y++)
            {
                for (int x = 0; x < 16; x++)
                {
                    foreach (long domain in new[] { MovementDomain.Land, MovementDomain.Water })
                    {
                        bool expected = Traversal.CellPassable(
                            grid, gateSim.Terrain, x, y, domain, observer, gateSim.Teams);
                        bool actual = cache.可通行(
                            grid, gateSim.Terrain, x, y, domain, observer, gateSim.Teams);
                        if (expected != actual)
                        {
                            matches = false;
                        }
                    }
                }
            }
        }
        Expect(failures, matches, "多观察者缓存结果与 Traversal.CellPassable 逐格一致");
        Expect(failures,
            cache.可通行(grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 0, gateSim.Teams)
            && !cache.可通行(grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 1, gateSim.Teams),
            "开启城门对门主放行、对敌人阻挡");

        Expect(failures, gateSim.SetDiplomacyRelation(1, 0, (long)PlayerRelation.Ally), "设置 1 与 0 结盟");
        bool allyCached = cache.可通行(grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 1, gateSim.Teams);
        bool allyFresh = Traversal.CellPassable(
            grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 1, gateSim.Teams);
        Expect(failures, allyCached && allyFresh && allyCached == allyFresh,
            "同盟变化后城门格按新关系返回且不命中旧结果");
        Expect(failures, gateSim.SetDiplomacyRelation(1, 0, (long)PlayerRelation.Enemy), "恢复 1 与 0 敌对");
        bool enemyCached = cache.可通行(grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 1, gateSim.Teams);
        bool enemyFresh = Traversal.CellPassable(
            grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 1, gateSim.Teams);
        Expect(failures, !enemyCached && enemyCached == enemyFresh, "敌对关系恢复后城门格重新阻挡");

        Expect(failures, gateSim.IssueToggleGate(gate, 0, 建筑系统.GateClosed), "多观察者夹具关闭城门");
        cache.失效();
        bool closedOwner = cache.可通行(grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 0, gateSim.Teams);
        Expect(failures, !closedOwner && closedOwner == Traversal.CellPassable(
            grid, gateSim.Terrain, 5, 5, MovementDomain.Land, 0, gateSim.Teams),
            "关闭城门后缓存失效并对门主阻挡");

        cache.失效();
        bool resourceBlocked = cache.可通行(grid, gateSim.Terrain, 2, 2, MovementDomain.Land, 0, gateSim.Teams);
        grid.SetResourceBlocked(2, 2, false);
        cache.失效();
        bool resourceCleared = cache.可通行(grid, gateSim.Terrain, 2, 2, MovementDomain.Land, 0, gateSim.Teams);
        Expect(failures, !resourceBlocked && resourceCleared, "资源耗尽后失效并按新状态放行");
    }

    private static void CheckFlowFieldMemoryBounds(List<string> failures)
    {
        long 单张最大图 = FlowField.估算常驻字节(256, 256);
        Expect(failures, 单张最大图 < 256 * 256 * 3 * 4,
            "byte-direction field is smaller than three int arrays");

        // 256×256 只构造缓存（不建流场）：容量必须按预算收敛到固定上限以下，且满容量常驻字节仍不超预算。
        var large = new GameSim(new NavGrid(256, 256), 9101, 1, 6);
        Expect(failures, large.FieldCacheCapacity < GameSim.DefaultFieldCacheCapacity,
            $"256×256 cache capacity {large.FieldCacheCapacity} should converge below the fixed upper bound");
        Expect(failures, (long)large.FieldCacheCapacity * 单张最大图 <= GameSim.DefaultFieldCacheMemoryBudget,
            $"256×256 full cache resident bytes {(long)large.FieldCacheCapacity * 单张最大图} exceed budget {GameSim.DefaultFieldCacheMemoryBudget}");

        // 小地图上容量达固定上限，填满后条目数与常驻字节与公式一致；这是廉价的真实建场验证。
        var fill = new GameSim(new NavGrid(16, 16), 9104, 1, 6);
        int 容量 = fill.FieldCacheCapacity;
        Expect(failures, 容量 == GameSim.DefaultFieldCacheCapacity,
            $"16×16 cache capacity {容量} should reach the fixed upper bound");
        for (int index = 0; index < 容量; index++)
        {
            fill.FieldFor(index % 16, index / 16);
        }
        Expect(failures, fill.FieldCacheCount == 容量,
            "cache fills to its computed capacity");
        Expect(failures, fill.FieldCacheEstimatedBytes == (long)容量 * FlowField.估算常驻字节(16, 16),
            "resident byte estimate matches the per-field formula");
        // 再取一个未命中的目标触发淘汰：条目数不越界，常驻字节仍受预算约束。
        fill.FieldFor(8, 8);
        Expect(failures, fill.FieldCacheCount == 容量,
            "cache never exceeds capacity when evicting");

        // 命中率指标：重复取同一目标只增命中，不新建。
        var hits = new GameSim(new NavGrid(48, 48), 9102, 1, 6);
        hits.FieldFor(24, 24);
        long created = hits.FieldsCreatedTotal;
        for (int index = 0; index < 5; index++)
        {
            hits.FieldFor(24, 24);
        }
        Expect(failures, hits.FieldsCreatedTotal == created, "cache hit creates no field");
        Expect(failures, hits.FieldCacheHitsTotal >= 5 && hits.FieldCacheHitRate > 0.0,
            "cache records hit metrics");

        // 淘汰重建后方向结果与原流场逐格一致，证明缩容只影响重建频率、不影响路径。
        var small = new GameSim(new NavGrid(20, 20), 9103, 1, 6, null, null, 2);
        FlowField original = small.FieldFor(18, 2);
        var snapshot = new GridDirection[20 * 20];
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                snapshot[y * 20 + x] = original.DirectionAt(x, y);
            }
        }
        small.FieldFor(2, 18);
        small.FieldFor(10, 10);
        FlowField rebuilt = small.FieldFor(18, 2);
        bool identical = true;
        for (int y = 0; y < 20; y++)
        {
            for (int x = 0; x < 20; x++)
            {
                // 目标格代价为 0、方向不被重写（契约：仅在代价 > 0 时读取方向），跳过比较。
                if (rebuilt.CostAt(x, y) <= 0)
                {
                    continue;
                }
                GridDirection direction = rebuilt.DirectionAt(x, y);
                GridDirection expected = snapshot[y * 20 + x];
                if (direction.X != expected.X || direction.Y != expected.Y)
                {
                    identical = false;
                }
            }
        }
        Expect(failures, identical, "evicted flow field rebuilds identical directions");
    }

    /// <summary>
    /// 编队移动必须整队共享一张锚点流场：100+ 单位一次编队移动，新建流场数应为常数级，
    /// 不随单位数线性增长，且槽位仍由模拟层按阵型展开为互不相同的格。
    /// </summary>
    private static void CheckFormationMove(List<string> failures)
    {
        FormationLayout.Offset(FormationLayout.Line, 3, 0, out int lineLeftX, out int lineLeftY);
        FormationLayout.Offset(FormationLayout.Line, 3, 2, out int lineRightX, out int lineRightY);
        Expect(failures,
            lineLeftX == -1 && lineLeftY == 0 && lineRightX == 1 && lineRightY == 0,
            "line formation offsets center the anchor");
        FormationLayout.Offset(FormationLayout.Flank, 2, 0, out int flankLeftX, out _);
        FormationLayout.Offset(FormationLayout.Flank, 2, 1, out int flankRightX, out _);
        Expect(failures, flankLeftX == -2 && flankRightX == 2,
            "flank formation puts two columns west and east");

        var sim = new GameSim(new NavGrid(64, 64), 210, 1, 6);
        var ids = new List<long>();
        for (int index = 0; index < 120; index++)
        {
            int spawnX = 2 + index % 16;
            int spawnY = 2 + index / 16;
            ids.Add(sim.SpawnUnit(
                spawnX, spawnY, 0, 40, 0, 0.0, 0.0, 0.5, CombatStance.NoAttack));
        }
        long createdBefore = sim.FieldsCreatedTotal;
        sim.IssueFormationMove(ids.ToArray(), 40, 40, FormationLayout.Box);
        sim.SimulateTick();
        Expect(failures, sim.FieldsCreatedThisTick <= 1,
            $"formation move builds one anchor flow field, got {sim.FieldsCreatedThisTick}");
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.FieldsCreatedTotal - createdBefore <= 1,
            $"formation move never builds per-unit flow fields, got {sim.FieldsCreatedTotal - createdBefore}");
        Expect(failures, sim.FieldCacheCount <= 1,
            "formation move keeps a single cached flow field");

        var settledLayout = new GameSim(new NavGrid(48, 48), 211, 1, 6);
        var squad = new List<long>();
        for (int index = 0; index < 36; index++)
        {
            squad.Add(settledLayout.SpawnUnit(
                3 + index % 12, 3 + index / 12, 0, 40, 0, 0.0, 0.0, 0.5, CombatStance.NoAttack));
        }
        settledLayout.IssueFormationMove(squad.ToArray(), 30, 30, FormationLayout.Box);
        for (int tick = 0; tick < 300; tick++)
        {
            settledLayout.SimulateTick();
        }
        var occupied = new HashSet<long>();
        int arrived = 0;
        foreach (long id in squad)
        {
            int unitX = (int)Fixed.ToInt(
                settledLayout.World.GetValue(id, SimComponents.Position, SimComponents.X));
            int unitY = (int)Fixed.ToInt(
                settledLayout.World.GetValue(id, SimComponents.Position, SimComponents.Y));
            if (Chebyshev(unitX, unitY, 30, 30) <= 6)
            {
                arrived += 1;
            }
            occupied.Add(((long)unitX << 32) ^ (uint)unitY);
        }
        Expect(failures, arrived >= squad.Count - 4,
            $"formation units settle around the anchor, arrived {arrived}/{squad.Count}");
        Expect(failures, occupied.Count >= squad.Count - 4,
            $"formation units occupy distinct slots, distinct {occupied.Count}/{squad.Count}");
    }

    private static int Chebyshev(int x1, int y1, int x2, int y2)
    {
        int dx = x1 > x2 ? x1 - x2 : x2 - x1;
        int dy = y1 > y2 ? y1 - y2 : y2 - y1;
        return dx > dy ? dx : dy;
    }

    private static void CheckOccupancy(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(12, 12), 61);
        long follower = sim.SpawnUnit(2, 5, 0, 40, 0, 0.0, 0.0, 0.4);
        long leader = sim.SpawnUnit(3, 5, 0, 40, 0, 0.0, 0.0, 0.4);
        sim.IssueMove(follower, 8, 5);
        sim.IssueMove(leader, 8, 5);
        for (int tick = 0; tick < 200; tick++)
        {
            sim.SimulateTick();
        }
        long leaderX = Fixed.ToInt(sim.World.GetValue(leader, SimComponents.Position, SimComponents.X));
        long leaderY = Fixed.ToInt(sim.World.GetValue(leader, SimComponents.Position, SimComponents.Y));
        long followerX = Fixed.ToInt(sim.World.GetValue(follower, SimComponents.Position, SimComponents.X));
        long followerY = Fixed.ToInt(sim.World.GetValue(follower, SimComponents.Position, SimComponents.Y));
        Expect(failures, leaderX != followerX || leaderY != followerY, "occupancy units never overlap");
        Expect(failures, leaderX == 8 && leaderY == 5, "occupancy leading unit reaches goal");
    }

    /// <summary>大量静止实体时，占位层与空间哈希每 tick 处理量为 0，不再全量重建。</summary>
    private static void CheckIncrementalSpatial(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 7031);
        for (int index = 0; index < 300; index++)
        {
            int cellX = index % 32;
            int cellY = index / 32;
            sim.SpawnUnit(cellX, cellY, 0, 40, 0, 0.0, 0.0, 0.0);
        }
        sim.SimulateTick();
        sim.SimulateTick();
        int occupancyWork = 0;
        int spatialWork = 0;
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
            occupancyWork += sim.Occupancy.LastSyncedEntities;
            spatialWork += sim.Spatial.LastSyncedEntities;
        }
        Expect(failures, occupancyWork == 0, "静止实体占位层每 tick 无重建");
        Expect(failures, spatialWork == 0, "静止实体空间哈希每 tick 无重建");
    }

    private static void CheckGridRange(List<string> failures)
    {
        var meleeFar = new GameSim(new NavGrid(16, 16), 62);
        long meleeAttacker = meleeFar.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, CombatStance.StandGround);
        long meleeTarget = meleeFar.SpawnUnit(7, 5, 1, 10, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 60; tick++)
        {
            meleeFar.SimulateTick();
        }
        Expect(failures, meleeFar.World.IsAlive(meleeAttacker) && meleeFar.World.IsAlive(meleeTarget), "melee misses two cells away");

        var meleeNear = new GameSim(new NavGrid(16, 16), 63);
        meleeNear.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, CombatStance.StandGround);
        long adjacent = meleeNear.SpawnUnit(6, 5, 1, 10, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 20; tick++)
        {
            meleeNear.SimulateTick();
        }
        Expect(failures, !meleeNear.World.IsAlive(adjacent), "melee hits adjacent cell");

        var ranged = new GameSim(new NavGrid(16, 16), 64);
        ranged.SpawnUnit(5, 5, 0, 100, 10, 2.0, 2.0, 0.0, CombatStance.StandGround);
        long tooClose = ranged.SpawnUnit(6, 5, 1, 10, 0, 0.0, 0.0, 0.0);
        long inBand = ranged.SpawnUnit(7, 5, 1, 10, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 30; tick++)
        {
            ranged.SimulateTick();
        }
        Expect(failures, ranged.World.IsAlive(tooClose), "ranged respects minimum range");
        Expect(failures, !ranged.World.IsAlive(inBand), "ranged hits within max range");
    }
}
