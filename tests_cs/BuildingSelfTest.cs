using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>建筑一期 C# 内核自测：多格占地、放置校验、施工、摧毁废墟、寻路恢复与确定性。</summary>
public static class BuildingSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckPlacementBlocking(failures);
        CheckIllegalPlacement(failures);
        CheckEnemyExclusionZone(failures);
        CheckTerrainPlacement(failures);
        CheckConstruction(failures);
        CheckCommandDrivenConstruction(failures);
        CheckDestroyRuins(failures);
        CheckDeleteFoundation(failures);
        CheckDeletePartialRefund(failures);
        CheckDeleteCompleteBuilding(failures);
        CheckDeleteDeterminism(failures);
        CheckInsufficientResources(failures);
        CheckMultiResourceShortage(failures);
        CheckPlaceDeductsCost(failures);
        CheckPlaceDeductsByResourceKind(failures);
        CheckTowerAndSiegeWorkshopStats(failures);
        CheckAgeUnlock(failures);
        CheckFarmLifecycle(failures);
        CheckFarmReseed(failures);
        CheckAutoReseed(failures);
        CheckFarmRuin(failures);
        CheckDropBuildings(failures);
        CheckRepair(failures);
        CheckRepairResourceShortage(failures);
        CheckRepairResourceTypes(failures);
        CheckRepairRejects(failures);
        CheckRepairUnits(failures);
        CheckRepairDeterminism(failures);
        CheckWallTypes(failures);
        CheckMilitaryTechBuildings(failures);
        CheckOutpostAndPetard(failures);
        检查建筑视野(failures);
        CheckBombardTower(failures);
        CheckWonderBuild(failures);
        CheckGateTogglePathing(failures);
        CheckGateDestroyGap(failures);
        CheckGateSnapshotAndDeterminism(failures);
        检查城门阵营通行(failures);
        CheckPalisadeGate(failures);
        CheckDeterminism(failures);
        CheckCommandRoundtrip(failures);
        CheckWallSegmentRasterize(failures);
        CheckWallSegmentPlacement(failures);
        CheckWallSegmentAtomicReject(failures);
        CheckWallSegmentConnections(failures);
        CheckWallSegmentClosedLoop(failures);
        CheckWallSegmentDeterminism(failures);
        CheckWallSegmentCommand(failures);
        return failures;
    }

    private static void CheckPlacementBlocking(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 501);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 4, 4, 0);
        Expect(failures, building >= 0, "house placed on open ground");
        Expect(failures, grid.IsBuildingBlocked(4, 4), "building origin cell blocks pathing");
        Expect(failures, grid.IsBuildingBlocked(5, 5), "building far corner blocks pathing");
        Expect(failures, !grid.IsBuildingBlocked(6, 4), "cell beyond footprint stays open");
        Expect(failures, grid.IsBlocked(4, 4), "building joins pathing blocked union");
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateFoundation,
            "placed building starts as foundation");
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.SizeWidth)
                == BuildingTypes.SizeWidth(BuildingTypes.House),
            "footprint width recorded on building");
    }

    private static void CheckIllegalPlacement(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        grid.SetBlocked(2, 2, true);
        var sim = new GameSim(grid, 502);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 15, 15, 0) == -1, "out of bounds rejected");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 2, 2, 0) == -1, "terrain wall rejected");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.None, 8, 8, 0) == -1, "unknown type rejected");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 8, 8, 0) >= 0, "free spot accepted");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 9, 9, 0) == -1, "overlapping building rejected");
    }

    private static void CheckEnemyExclusionZone(List<string> failures)
    {
        var grid = new NavGrid(40, 40);
        var sim = new GameSim(grid, 601);
        sim.AddResource(0, GameSim.ResourceWood, 1000);
        sim.AddResource(0, GameSim.ResourceStone, 1000);
        long enemyCenter = sim.SpawnCompletedBuilding(10, 10, 1, BuildingTypes.TownCenter);
        Expect(failures, enemyCenter >= 0, "enemy town center spawned for exclusion test");
        long enemyCastle = sim.SpawnCompletedBuilding(25, 10, 1, BuildingTypes.Castle);
        Expect(failures, enemyCastle >= 0, "enemy castle spawned for exclusion test");
        long ownCenter = sim.SpawnCompletedBuilding(2, 32, 0, BuildingTypes.TownCenter);
        Expect(failures, ownCenter >= 0, "own town center spawned for exclusion test");

        int boundaryGap = BuildingTypes.SizeHeight(BuildingTypes.TownCenter)
            + BuildingTypes.EnemyExclusionRadius;
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 10, 10 + boundaryGap, 0) == -1,
            "house on enemy exclusion boundary rejected");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 10, 10 + boundaryGap + 1, 0) >= 0,
            "house beyond enemy exclusion radius allowed");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.Tower, 15, 10, 0) == -1,
            "tower near enemy town center rejected");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 25, 16, 0) == -1,
            "house near enemy castle rejected");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 2, 36, 0) >= 0,
            "house near own town center allowed");
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.PalisadeWall, 10, 15, 10, 16, 0).Length == 0,
            "wall segment near enemy town center rejected");
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.PalisadeWall, 30, 30, 30, 31, 0).Length == 2,
            "wall segment far from enemy core allowed");

        var allySim = new GameSim(new NavGrid(40, 40), 602, playerTeams: new long[] { 0, 0 });
        allySim.AddResource(0, GameSim.ResourceWood, 100);
        allySim.SpawnCompletedBuilding(10, 10, 1, BuildingTypes.TownCenter);
        Expect(failures,
            allySim.IssuePlaceBuilding(BuildingTypes.House, 10, 15, 0) >= 0,
            "house near allied town center allowed");

        Expect(failures,
            TryPlaceNearEnemy(603) == TryPlaceNearEnemy(603),
            "enemy exclusion decision is deterministic");
    }

    private static bool TryPlaceNearEnemy(long seed)
    {
        var sim = new GameSim(new NavGrid(40, 40), seed);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        sim.SpawnCompletedBuilding(10, 10, 1, BuildingTypes.TownCenter);
        return sim.IssuePlaceBuilding(BuildingTypes.House, 10, 15, 0) >= 0;
    }

    private static void CheckTerrainPlacement(List<string> failures)
    {
        var terrain = TerrainGrid.Flat(16, 16);
        terrain.SetType(3, 3, TerrainGrid.TypeWater);
        terrain.SetType(6, 3, TerrainGrid.TypeCliff);
        terrain.SetHeight(12, 12, 1);
        for (int cellX = 10; cellX < 12; cellX++)
        {
            for (int cellY = 10; cellY < 12; cellY++)
            {
                terrain.SetHeight(cellX, cellY, 2);
            }
        }
        var sim = new GameSim(new NavGrid(16, 16), 507, terrain: terrain);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 3, 3, 0) == -1, "water rejected");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 6, 3, 0) == -1, "cliff rejected");
        Expect(failures, sim.IssuePlaceBuilding(BuildingTypes.House, 12, 12, 0) >= 0, "sloped footprint accepted");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 10, 10, 0) >= 0,
            "flat plateau accepted");
    }

    private static void CheckConstruction(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 503);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, building);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "worker finishes construction");
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.Progress)
                == BuildingTypes.BuildTicks(BuildingTypes.House),
            "construction progress reaches maximum");
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Health, SimComponents.Hp)
                == BuildingTypes.MaxHp(BuildingTypes.House),
            "completed building holds full health");
        Expect(failures,
            !sim.World.HasComponent(builder, SimComponents.Construct),
            "worker releases construction task");
    }

    /// <summary>
    /// 玩家真实施工路径：放置指令生成地基 → 施工指令挂上村民 → 按 tick 推进完工，
    /// 且同流程两次运行校验和一致，覆盖桥接层下发的放置与施工指令。
    /// </summary>
    private static void CheckCommandDrivenConstruction(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 561);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        var place = new LockstepCommand(
            0, LockstepCommand.KindPlaceBuilding, -1, 5, 5, -1, -1, -1, 0, 0, BuildingTypes.House);
        Expect(failures, sim.IsCommandAllowed(place), "place command is a valid player command");
        sim.ApplyCommand(place);
        long building = FindBuildingOfType(sim, BuildingTypes.House);
        Expect(failures, building >= 0, "place command spawns a house foundation");
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateFoundation,
            "command-placed house starts as foundation");
        var construct = new LockstepCommand(
            0, LockstepCommand.KindConstruct, builder, 0, 0, building);
        Expect(failures, sim.IsCommandAllowed(construct), "construct command is a valid entity command");
        sim.ApplyCommand(construct);
        Expect(failures,
            sim.World.HasComponent(builder, SimComponents.Construct),
            "construct command attaches the worker to the foundation");
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "command-driven worker finishes the building");
        Expect(failures,
            !sim.World.HasComponent(builder, SimComponents.Construct),
            "worker releases the construct task after completion");
        Expect(failures,
            RunCommandConstruction() == RunCommandConstruction(),
            "command-driven construction is deterministic");
    }

    private static long RunCommandConstruction()
    {
        var sim = new GameSim(new NavGrid(20, 20), 562);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        sim.ApplyCommand(new LockstepCommand(
            0, LockstepCommand.KindPlaceBuilding, -1, 5, 5, -1, -1, -1, 0, 0, BuildingTypes.House));
        long building = FindBuildingOfType(sim, BuildingTypes.House);
        sim.ApplyCommand(new LockstepCommand(
            0, LockstepCommand.KindConstruct, builder, 0, 0, building));
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static long FindBuildingOfType(GameSim sim, long type)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) == type)
            {
                return id;
            }
        }
        return -1;
    }

    private static void CheckDestroyRuins(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        for (int wallY = 0; wallY < 16; wallY++)
        {
            grid.SetBlocked(3, wallY, true);
        }
        var sim = new GameSim(grid, 504);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 6, 6, 0);
        sim.SpawnUnit(8, 7, 1, 100, 60, 1.0, 3.0, 0.0);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateRuins,
            "destroyed building collapses into ruins");
        Expect(failures, sim.World.IsAlive(building), "ruins keep their entity");
        Expect(failures, !grid.IsBuildingBlocked(6, 6), "ruins release building block");
        Expect(failures, !grid.IsBlocked(7, 7), "ruins are walkable");
        Expect(failures, grid.IsTerrainBlocked(3, 3), "ruins keep terrain wall intact");
        Expect(failures,
            !sim.World.HasComponent(building, SimComponents.Health),
            "ruins no longer targetable");
        Expect(failures, sim.FieldFor(6, 6).Reachable(9, 9), "path reopens through ruins");
    }

    /// <summary>取消地基：命令被接受、实体消失、占地放开、施工村民解绑并全额退款。</summary>
    private static void CheckDeleteFoundation(List<string> failures)
    {
        var grid = new NavGrid(20, 20);
        var sim = new GameSim(grid, 550);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long foundation = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long woodAfterPlace = sim.Resource(0, GameSim.ResourceWood);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, foundation);
        Expect(failures, grid.IsBuildingBlocked(5, 5), "foundation blocks before cancel");
        var command = new LockstepCommand(0, LockstepCommand.KindDelete, foundation);
        Expect(failures, sim.IsCommandAllowed(command), "delete foundation command is allowed for owner");
        Expect(failures, sim.ApplyCommand(command), "delete foundation command accepted");
        Expect(failures, !sim.World.IsAlive(foundation), "cancelled foundation entity is gone");
        Expect(failures, !grid.IsBuildingBlocked(5, 5), "cancelled foundation releases its footprint");
        Expect(failures, !sim.World.HasComponent(builder, SimComponents.Construct), "builder detaches from cancelled foundation");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodAfterPlace + BuildingTypes.Cost(BuildingTypes.House).Wood,
            "unworked foundation refunds its full cost");
        Expect(failures, sim.FieldFor(8, 8).Reachable(5, 5), "path opens through the cancelled foundation");
    }

    /// <summary>已部分施工的地基按剩余进度退款：退款大于零且小于全额。</summary>
    private static void CheckDeletePartialRefund(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 551);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long foundation = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long woodAfterPlace = sim.Resource(0, GameSim.ResourceWood);
        long builder = sim.生成村民(4, 5, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, foundation);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        long progress = sim.World.GetValue(foundation, SimComponents.Building, SimComponents.Progress);
        Expect(failures, progress > 0, "worker made progress before cancel");
        Expect(failures, sim.DeleteEntity(foundation), "partially built foundation can be deleted");
        long refund = sim.Resource(0, GameSim.ResourceWood) - woodAfterPlace;
        Expect(failures, refund > 0, "partial foundation still refunds something");
        Expect(failures,
            refund <= BuildingTypes.Cost(BuildingTypes.House).Wood,
            "partial refund never exceeds the original cost");
    }

    /// <summary>删除完工建筑：扣回人口上限、释放占地，且按玩家归属校验。</summary>
    private static void CheckDeleteCompleteBuilding(List<string> failures)
    {
        var grid = new NavGrid(20, 20);
        var sim = new GameSim(grid, 552);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long house = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        建筑系统.Complete(sim.World, house);
        long capAfterBuild = sim.PopulationCap(0);
        Expect(failures, capAfterBuild > 0, "completed house raises the population cap");
        Expect(failures, grid.IsBuildingBlocked(5, 5), "completed house blocks before delete");

        var foreign = new LockstepCommand(1, LockstepCommand.KindDelete, house);
        Expect(failures, !sim.IsCommandAllowed(foreign), "enemy cannot delete the house");

        var own = new LockstepCommand(0, LockstepCommand.KindDelete, house);
        Expect(failures, sim.ApplyCommand(own), "owner deletes the completed house");
        Expect(failures, !sim.World.IsAlive(house), "deleted house entity is gone");
        Expect(failures, sim.PopulationCap(0) < capAfterBuild, "deleting a house lowers the population cap");
        Expect(failures, !grid.IsBuildingBlocked(5, 5), "deleted house releases its footprint");
        int width = BuildingTypes.SizeWidth(BuildingTypes.House);
        Expect(failures, !grid.IsBlocked(5 + width - 1, 5 + width - 1), "deleted house joins walkable union");
    }

    private static void CheckDeleteDeterminism(List<string> failures)
    {
        Expect(failures, RunDeleteCycle() == RunDeleteCycle(), "delete cycles are deterministic");
    }

    private static long RunDeleteCycle()
    {
        var sim = new GameSim(new NavGrid(20, 20), 553);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long house = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, house);
        for (int tick = 0; tick < 30; tick++)
        {
            sim.SimulateTick();
        }
        sim.ApplyCommand(new LockstepCommand(0, LockstepCommand.KindDelete, house));
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckInsufficientResources(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 508);
        sim.AddResource(0, GameSim.ResourceWood, BuildingTypes.Cost(BuildingTypes.House).Wood - 1);
        long before = sim.Resource(0, GameSim.ResourceWood);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 4, 4, 0);
        Expect(failures, building == -1, "insufficient resources reject placement");
        Expect(failures, !grid.IsBuildingBlocked(4, 4), "rejected placement leaves no foundation");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == before, "rejected placement spends nothing");
    }

    private static void CheckMultiResourceShortage(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 513);
        ResourceCost cost = BuildingTypes.Cost(BuildingTypes.Tower);
        sim.AddResource(0, GameSim.ResourceWood, cost.Wood + 100);
        sim.AddResource(0, GameSim.ResourceStone, cost.Stone - 1);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long stoneBefore = sim.Resource(0, GameSim.ResourceStone);
        long building = sim.IssuePlaceBuilding(BuildingTypes.Tower, 4, 4, 0);
        Expect(failures, building == -1, "short stone rejects tower despite ample wood");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore
                && sim.Resource(0, GameSim.ResourceStone) == stoneBefore,
            "rejected multi-resource placement spends nothing");
    }

    private static void CheckPlaceDeductsCost(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 509);
        long cost = BuildingTypes.Cost(BuildingTypes.House).Wood;
        long before = cost + 100;
        sim.AddResource(0, GameSim.ResourceWood, before);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 4, 4, 0);
        Expect(failures, building >= 0, "affordable placement accepted");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == before - cost,
            "placement deducts the building cost");
    }

    private static void CheckPlaceDeductsByResourceKind(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 514);
        ResourceCost tower = BuildingTypes.Cost(BuildingTypes.Tower);
        sim.AddResource(0, GameSim.ResourceWood, tower.Wood + 100);
        sim.AddResource(0, GameSim.ResourceStone, tower.Stone + 100);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long stoneBefore = sim.Resource(0, GameSim.ResourceStone);
        long building = sim.IssuePlaceBuilding(BuildingTypes.Tower, 4, 4, 0);
        Expect(failures, building >= 0, "affordable two-resource tower accepted");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - tower.Wood
                && sim.Resource(0, GameSim.ResourceStone) == stoneBefore - tower.Stone,
            "tower cost deducts wood and stone separately");

        var wallSim = new GameSim(new NavGrid(16, 16), 515);
        ResourceCost wall = BuildingTypes.Cost(BuildingTypes.Wall);
        wallSim.AddResource(0, GameSim.ResourceWood, 100);
        wallSim.AddResource(0, GameSim.ResourceStone, wall.Stone + 100);
        long wallWoodBefore = wallSim.Resource(0, GameSim.ResourceWood);
        long wallStoneBefore = wallSim.Resource(0, GameSim.ResourceStone);
        long wallId = wallSim.IssuePlaceBuilding(BuildingTypes.Wall, 4, 4, 0);
        Expect(failures, wallId >= 0, "wall placeable with stone only");
        Expect(failures,
            wallSim.Resource(0, GameSim.ResourceWood) == wallWoodBefore
                && wallSim.Resource(0, GameSim.ResourceStone) == wallStoneBefore - wall.Stone,
            "wall cost comes from stone, not wood");
    }

    /// <summary>校对原作数值：攻城武器工厂造价 200 木材，箭塔 1×1 占地且可相邻放置。</summary>
    private static void CheckTowerAndSiegeWorkshopStats(List<string> failures)
    {
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.SiegeWorkshop).Wood == 200,
            "siege workshop costs 200 wood");

        var sim = new GameSim(new NavGrid(20, 20), 730);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceWood, 1000);
        sim.AddResource(0, GameSim.ResourceStone, 1000);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long workshop = sim.IssuePlaceBuilding(BuildingTypes.SiegeWorkshop, 2, 2, 0);
        Expect(failures, workshop >= 0, "siege workshop is placeable");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - 200,
            "placing a siege workshop deducts 200 wood");

        Expect(failures,
            BuildingTypes.SizeWidth(BuildingTypes.Tower) == 1
                && BuildingTypes.SizeHeight(BuildingTypes.Tower) == 1,
            "tower uses a 1x1 footprint");
        long tower = sim.IssuePlaceBuilding(BuildingTypes.Tower, 12, 12, 0);
        Expect(failures, tower >= 0, "tower is placeable");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.SizeWidth) == 1
                && sim.World.GetValue(tower, SimComponents.Building, SimComponents.SizeHeight) == 1,
            "tower records its 1x1 footprint");
        Expect(failures,
            !sim.Grid.IsBuildingBlocked(13, 12) && !sim.Grid.IsBuildingBlocked(12, 13),
            "tower footprint does not exceed its single cell");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.Tower, 13, 12, 0) >= 0,
            "two towers can be placed side by side");
    }

    private static void CheckFarmLifecycle(List<string> failures)
    {
        var grid = new NavGrid(20, 20);
        var sim = new GameSim(grid, 510);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        Expect(failures, farm >= 0, "farm placed on open ground");
        Expect(failures, grid.IsBuildingBlocked(4, 4) && grid.IsBuildingBlocked(6, 6), "farm occupies its 3x3 footprint");
        Expect(failures, grid.IsBuildingBlocked(4, 4) && !grid.IsBuildingBlocked(7, 4), "farm does not exceed its footprint");
        Expect(failures, !grid.IsBlocked(5, 5), "farm footprint stays walkable");
        Expect(failures, grid.IsBuildingBlocked(5, 5), "walkable farm still reserves its footprint for placement");
        Expect(failures,
            sim.FieldFor(10, 5).CostAt(2, 5) == 8000,
            "pathing crosses the farm instead of detouring around it");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0) == -1,
            "another building cannot overlap the farm");
        Expect(failures,
            !sim.World.HasComponent(farm, SimComponents.ResourceNode),
            "farm carries no food node before completion");
        long builder = sim.生成村民(10, 5, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, farm);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "farm construction completes");
        Expect(failures, sim.World.HasComponent(farm, SimComponents.ResourceNode), "completed farm grows a food node");
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.NodeType)
                == GameSim.ResourceFood,
            "farm node holds food");
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining)
                == BuildingTypes.FarmFoodAmount,
            "farm node starts full");
    }

    private static void CheckFarmReseed(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 511);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long builder = sim.生成村民(10, 5, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, farm);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.IssueReseedFarm(farm, 0), "half-full farm rejects reseed");
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        long before = sim.Resource(0, GameSim.ResourceWood);
        Expect(failures, sim.IssueReseedFarm(farm, 0), "empty farm accepts reseed");
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining)
                == BuildingTypes.FarmFoodAmount,
            "reseed refills the food node");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == before - BuildingTypes.FarmReseedCost,
            "reseed deducts wood");
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        long woodBeforeCommand = sim.Resource(0, GameSim.ResourceWood);
        var reseedCommand = new LockstepCommand(0, LockstepCommand.KindReseedFarm, farm);
        Expect(failures, sim.ApplyCommand(reseedCommand), "reseed farm command reaches simulation");
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining)
                == BuildingTypes.FarmFoodAmount,
            "reseed farm command refills the food node");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBeforeCommand - BuildingTypes.FarmReseedCost,
            "reseed farm command deducts wood");
        SnapshotFrame reseedFrame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        Expect(failures,
            FindEntity(reseedFrame, farm).NodeRemaining == BuildingTypes.FarmFoodAmount,
            "reseed farm command enters the snapshot");
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.AddResource(0, GameSim.ResourceWood, -sim.Resource(0, GameSim.ResourceWood));
        Expect(failures, !sim.IssueReseedFarm(farm, 0), "reseed without wood is rejected");
        long foodBefore = sim.Resource(0, GameSim.ResourceFood);
        long drop = sim.SpawnDropSite(10, 10, 0b1111);
        long villager = sim.生成村民(7, 4, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, farm, drop);
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 2);
        for (int tick = 0; tick < 200; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) == foodBefore + 2, "villagers harvest food from the farm");
    }

    /// <summary>自动重播：开关进入校验和/快照，空田按实体 id 升序续种，木材不足跳过，关闭后不生效。</summary>
    private static void CheckAutoReseed(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(28, 28), 5121);
        sim.AddResource(0, GameSim.ResourceWood, 1000);
        long first = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long second = sim.IssuePlaceBuilding(BuildingTypes.Farm, 8, 4, 0);
        建筑系统.Complete(sim.World, first);
        建筑系统.Complete(sim.World, second);
        long full = BuildingTypes.FarmFoodAmount;

        Expect(failures, !sim.PlayerAutoReseed(0), "auto reseed starts disabled");
        long beforeToggle = sim.Checksum();
        Expect(failures, sim.IssueSetAutoReseed(0, true), "owner enables auto reseed");
        Expect(failures, sim.PlayerAutoReseed(0), "auto reseed switch reads back on");
        Expect(failures, sim.Checksum() != beforeToggle, "auto reseed switch enters checksum");
        var snapshotSim = new GameSim(new NavGrid(8, 8), 5123, 2, 6, MatchConfig.Standard);
        snapshotSim.IssueSetAutoReseed(1, true);
        SnapshotFrame frame = SnapshotFrame.Build(snapshotSim.World, 0, snapshotSim.Match);
        Expect(failures,
            frame.Players.Length > 1 && frame.Players[1].AutoReseed == 1,
            "auto reseed switch enters player snapshot");

        sim.World.SetValue(first, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.World.SetValue(second, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        sim.SimulateTick();
        Expect(failures,
            sim.World.GetValue(first, SimComponents.ResourceNode, SimComponents.Remaining) == full
                && sim.World.GetValue(second, SimComponents.ResourceNode, SimComponents.Remaining) == full,
            "both empty farms reseed in one tick");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - 2 * BuildingTypes.FarmReseedCost,
            "auto reseed deducts 60 wood per farm");

        // 木材只够一块时，按实体 id 升序先续种第一块，第二块保持空田且不吞资源。
        sim.World.SetValue(first, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.World.SetValue(second, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.AddResource(0, GameSim.ResourceWood, -sim.Resource(0, GameSim.ResourceWood) + BuildingTypes.FarmReseedCost);
        sim.SimulateTick();
        Expect(failures,
            sim.World.GetValue(first, SimComponents.ResourceNode, SimComponents.Remaining) == full,
            "lowest-id farm reseeds first when wood is short");
        Expect(failures,
            sim.World.GetValue(second, SimComponents.ResourceNode, SimComponents.Remaining) == 0,
            "second farm stays empty when wood is short");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == 0, "short wood is fully spent on the first farm");

        sim.IssueSetAutoReseed(0, false);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        sim.World.SetValue(first, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.World.SetValue(second, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        long woodOff = sim.Resource(0, GameSim.ResourceWood);
        sim.SimulateTick();
        Expect(failures,
            sim.World.GetValue(first, SimComponents.ResourceNode, SimComponents.Remaining) == 0
                && sim.World.GetValue(second, SimComponents.ResourceNode, SimComponents.Remaining) == 0,
            "farms stay empty after auto reseed is disabled");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) == woodOff, "disabled auto reseed spends no wood");

        var command = new LockstepCommand(
            0, LockstepCommand.KindSetAutoReseed, -1, 0, 0, -1, -1, -1, 0, 0, 1, 0);
        LockstepCommand restored = LockstepCommand.FromArray(command.ToArray());
        Expect(failures,
            restored.Kind == LockstepCommand.KindSetAutoReseed && restored.Aux == 1,
            "auto reseed command survives array roundtrip");
        Expect(failures, sim.ApplyCommand(command) && sim.PlayerAutoReseed(0), "auto reseed command reaches simulation");

        Expect(failures, AutoReseedRunChecksum() == AutoReseedRunChecksum(), "auto reseed run is deterministic");
    }

    private static long AutoReseedRunChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 5122);
        sim.AddResource(0, GameSim.ResourceWood, 600);
        long first = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long second = sim.IssuePlaceBuilding(BuildingTypes.Farm, 8, 4, 0);
        建筑系统.Complete(sim.World, first);
        建筑系统.Complete(sim.World, second);
        sim.IssueSetAutoReseed(0, true);
        sim.World.SetValue(first, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        sim.World.SetValue(second, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckFarmRuin(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 512);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long builder = sim.生成村民(10, 5, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, farm);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        sim.SpawnUnit(9, 4, 1, 100, 600, 1.0, 6.0, 0.0);
        for (int tick = 0; tick < 200; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateRuins,
            "destroyed farm turns into ruins");
        Expect(failures, !sim.World.HasComponent(farm, SimComponents.ResourceNode), "ruined farm loses its food node");
        Expect(failures, !sim.Grid.IsBuildingBlocked(4, 4), "ruined farm releases its footprint");
    }

    private static void CheckDropBuildings(List<string> failures)
    {
        long woodBit = 1L << (int)GameSim.ResourceWood;
        long foodBit = 1L << (int)GameSim.ResourceFood;
        long goldBit = 1L << (int)GameSim.ResourceGold;
        long stoneBit = 1L << (int)GameSim.ResourceStone;

        var sim = new GameSim(new NavGrid(24, 24), 530);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        sim.AddResource(0, GameSim.ResourceStone, 1000);
        long townCenter = sim.IssuePlaceBuilding(BuildingTypes.TownCenter, 1, 1, 0);
        long lumber = sim.IssuePlaceBuilding(BuildingTypes.LumberCamp, 12, 12, 0);
        long mill = sim.IssuePlaceBuilding(BuildingTypes.Mill, 12, 4, 0);
        long mining = sim.IssuePlaceBuilding(BuildingTypes.MiningCamp, 4, 12, 0);
        Expect(failures,
            townCenter >= 0 && lumber >= 0 && mill >= 0 && mining >= 0,
            "resource drop buildings can be placed");
        Expect(failures,
            !sim.World.HasComponent(lumber, SimComponents.DropSite),
            "unfinished lumber camp provides no drop site");
        建筑系统.Complete(sim.World, townCenter);
        建筑系统.Complete(sim.World, lumber);
        建筑系统.Complete(sim.World, mill);
        建筑系统.Complete(sim.World, mining);
        Expect(failures,
            sim.World.GetValue(lumber, SimComponents.DropSite, SimComponents.AcceptMask) == woodBit,
            "completed lumber camp only accepts wood");
        Expect(failures,
            sim.World.GetValue(mill, SimComponents.DropSite, SimComponents.AcceptMask) == foodBit,
            "completed mill only accepts food");
        Expect(failures,
            sim.World.GetValue(mining, SimComponents.DropSite, SimComponents.AcceptMask) == (goldBit | stoneBit),
            "completed mining camp accepts gold and stone");
        Expect(failures,
            sim.World.GetValue(townCenter, SimComponents.DropSite, SimComponents.AcceptMask) == 0b1111,
            "completed town center accepts all resources");

        long nearLumber = GatherSystem.NearestDropSite(sim.World, 0, GameSim.ResourceWood, 14, 13);
        long nearMining = GatherSystem.NearestDropSite(sim.World, 0, GameSim.ResourceGold, 14, 13);
        long nearMill = GatherSystem.NearestDropSite(sim.World, 0, GameSim.ResourceFood, 14, 13);
        long nearMiningStone = GatherSystem.NearestDropSite(sim.World, 0, GameSim.ResourceStone, 14, 13);
        Expect(failures, nearLumber == lumber, "wood pick selects the nearest lumber camp");
        Expect(failures, nearMining == mining, "gold pick selects the nearest mining camp");
        Expect(failures, nearMill == mill, "food pick selects the nearest mill");
        Expect(failures, nearMiningStone == mining, "stone pick selects the nearest mining camp");

        long woodNode = sim.SpawnResourceNode(14, 12, GameSim.ResourceWood, 50);
        long villager = sim.生成村民(14, 13, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, woodNode, -1);
        Expect(failures,
            sim.World.GetValue(villager, SimComponents.Gather, SimComponents.DropEntity) == lumber,
            "gather command without a drop site auto-selects by resource");

        建筑系统.Ruin(sim.World, sim.Grid, lumber);
        Expect(failures,
            !sim.World.HasComponent(lumber, SimComponents.DropSite),
            "ruined building loses its drop site");
        Expect(failures,
            GatherSystem.NearestDropSite(sim.World, 0, GameSim.ResourceWood, 14, 13) == townCenter,
            "ruined lumber camp is skipped, town center takes over");

        var mismatch = new GameSim(new NavGrid(16, 16), 531);
        mismatch.AddResource(0, GameSim.ResourceWood, 500);
        long mismatchMill = mismatch.IssuePlaceBuilding(BuildingTypes.Mill, 4, 4, 0);
        建筑系统.Complete(mismatch.World, mismatchMill);
        long carrier = mismatch.生成村民(6, 4, 0, 0.2, 10, 1.0);
        long mismatchWoodBefore = mismatch.Resource(0, GameSim.ResourceWood);
        mismatch.World.SetValue(carrier, SimComponents.Gather, SimComponents.GatherState, GatherSystem.GatherStateReturning);
        mismatch.World.SetValue(carrier, SimComponents.Gather, SimComponents.DropEntity, mismatchMill);
        mismatch.World.SetValue(carrier, SimComponents.Gather, SimComponents.CarryType, GameSim.ResourceWood);
        mismatch.World.SetValue(carrier, SimComponents.Gather, SimComponents.CarryAmount, 5);
        mismatch.SimulateTick();
        Expect(failures,
            mismatch.Resource(0, GameSim.ResourceWood) == mismatchWoodBefore,
            "mill rejects a wood delivery");
        Expect(failures,
            mismatch.World.GetValue(carrier, SimComponents.Gather, SimComponents.GatherState)
                == GatherSystem.GatherStateIdle,
            "rejected delivery drops the villager to idle");
    }

    private static void CheckRepair(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 520);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long builder = sim.生成村民(9, 6, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, building);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        long maxHp = sim.World.GetValue(building, SimComponents.Health, SimComponents.MaxHp);
        sim.World.SetValue(building, SimComponents.Health, SimComponents.Hp, maxHp - 100);
        long repairer = sim.生成村民(7, 5, 0, 0.5, 20, 0.5);
        Expect(failures, sim.IssueRepair(repairer, building, 0), "villager accepts repair of damaged building");
        Expect(failures, sim.World.HasComponent(repairer, SimComponents.Repair), "repair task attaches to villager");
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        EntitySnapshot repairSnapshot = FindEntity(frame, repairer);
        Expect(failures,
            repairSnapshot.RepairState == RepairSystem.StateActive && repairSnapshot.RepairTarget == building,
            "snapshot carries repair state and target");
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Health, SimComponents.Hp) == maxHp,
            "repair restores building to full health");
        Expect(failures,
            woodBefore - sim.Resource(0, GameSim.ResourceWood) == 10,
            "repair spends wood per repaired tick");
        Expect(failures, !sim.World.HasComponent(repairer, SimComponents.Repair), "repair task ends at full health");
    }

    private static void CheckRepairResourceShortage(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 521);
        sim.AddResource(0, GameSim.ResourceWood, BuildingTypes.Cost(BuildingTypes.House).Wood);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        sim.World.SetValue(building, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        long maxHp = sim.World.GetValue(building, SimComponents.Health, SimComponents.MaxHp);
        sim.World.SetValue(building, SimComponents.Health, SimComponents.Hp, maxHp - 100);
        long repairer = sim.生成村民(7, 5, 0, 0.5, 20, 0.5);
        Expect(failures, sim.IssueRepair(repairer, building, 0), "repair accepted regardless of stockpile");
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(building, SimComponents.Health, SimComponents.Hp) == maxHp - 100,
            "repair stalls without wood");
    }

    private static void CheckRepairResourceTypes(List<string> failures)
    {
        var wallSim = new GameSim(new NavGrid(16, 16), 524);
        ResourceCost wallCost = BuildingTypes.Cost(BuildingTypes.Wall);
        wallSim.AddResource(0, GameSim.ResourceWood, 100);
        wallSim.AddResource(0, GameSim.ResourceStone, wallCost.Stone + 100);
        long wall = wallSim.IssuePlaceBuilding(BuildingTypes.Wall, 5, 5, 0);
        wallSim.World.SetValue(wall, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        long wallMaxHp = wallSim.World.GetValue(wall, SimComponents.Health, SimComponents.MaxHp);
        wallSim.World.SetValue(wall, SimComponents.Health, SimComponents.Hp, wallMaxHp - 100);
        long wallRepairer = wallSim.生成村民(6, 5, 0, 0.5, 20, 0.5);
        Expect(failures, wallSim.IssueRepair(wallRepairer, wall, 0), "villager accepts repair of stone wall");
        long wallWoodBefore = wallSim.Resource(0, GameSim.ResourceWood);
        long wallStoneBefore = wallSim.Resource(0, GameSim.ResourceStone);
        for (int tick = 0; tick < 10; tick++)
        {
            wallSim.SimulateTick();
        }
        Expect(failures,
            wallSim.World.GetValue(wall, SimComponents.Health, SimComponents.Hp) == wallMaxHp,
            "stone wall repair restores full health");
        Expect(failures,
            wallStoneBefore - wallSim.Resource(0, GameSim.ResourceStone) == 10,
            "stone wall repair spends stone");
        Expect(failures,
            wallSim.Resource(0, GameSim.ResourceWood) == wallWoodBefore,
            "stone wall repair does not spend wood");

        var shortageSim = new GameSim(new NavGrid(16, 16), 525);
        shortageSim.AddResource(0, GameSim.ResourceWood, 100);
        shortageSim.AddResource(0, GameSim.ResourceStone, wallCost.Stone);
        long dryWall = shortageSim.IssuePlaceBuilding(BuildingTypes.Wall, 5, 5, 0);
        shortageSim.World.SetValue(dryWall, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        long dryMaxHp = shortageSim.World.GetValue(dryWall, SimComponents.Health, SimComponents.MaxHp);
        shortageSim.World.SetValue(dryWall, SimComponents.Health, SimComponents.Hp, dryMaxHp - 100);
        long dryRepairer = shortageSim.生成村民(6, 5, 0, 0.5, 20, 0.5);
        Expect(failures, shortageSim.IssueRepair(dryRepairer, dryWall, 0), "repair accepted despite missing stone");
        long dryWoodBefore = shortageSim.Resource(0, GameSim.ResourceWood);
        for (int tick = 0; tick < 20; tick++)
        {
            shortageSim.SimulateTick();
        }
        Expect(failures,
            shortageSim.World.GetValue(dryWall, SimComponents.Health, SimComponents.Hp) == dryMaxHp - 100,
            "stone wall repair stalls without stone");
        Expect(failures,
            shortageSim.Resource(0, GameSim.ResourceWood) == dryWoodBefore,
            "stalled stone repair does not spend wood");
    }

    private static void CheckRepairRejects(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 522);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long foundation = sim.IssuePlaceBuilding(BuildingTypes.House, 4, 4, 0);
        long repairer = sim.生成村民(10, 10, 0, 0.5, 20, 0.5);
        Expect(failures, !sim.IssueRepair(repairer, foundation, 0), "foundation cannot be repaired");
        long complete = sim.IssuePlaceBuilding(BuildingTypes.House, 8, 8, 0);
        sim.World.SetValue(complete, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        Expect(failures, !sim.IssueRepair(repairer, complete, 0), "full health building cannot be repaired");
        sim.World.SetValue(complete, SimComponents.Health, SimComponents.Hp, 10);
        long enemy = sim.生成村民(9, 8, 1, 0.5, 20, 0.5);
        Expect(failures, !sim.IssueRepair(enemy, complete, 1), "enemy cannot repair foreign building");
        Expect(failures, !sim.IssueRepair(repairer, complete, 1), "command player must own the villager");
    }

    private static void CheckRepairUnits(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 560);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        sim.AddResource(0, GameSim.ResourceGold, 100);
        long ram = sim.SpawnUnit(6, 6, 0, UnitDefs.BatteringRam);
        long ramMaxHp = sim.World.GetValue(ram, SimComponents.Health, SimComponents.MaxHp);
        sim.World.SetValue(ram, SimComponents.Health, SimComponents.Hp, ramMaxHp - 100);
        long repairer = sim.生成村民(5, 6, 0, 0.5, 20, 0.5);
        Expect(failures, sim.IssueRepair(repairer, ram, 0), "villager accepts repair of damaged siege unit");
        Expect(failures, sim.World.HasComponent(repairer, SimComponents.Repair), "repair task attaches for siege unit");
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        EntitySnapshot ramSnapshot = FindEntity(frame, repairer);
        Expect(failures, ramSnapshot.RepairTarget == ram, "snapshot carries siege repair target");
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Health, SimComponents.Hp) == ramMaxHp,
            "repair restores siege unit to full health");
        Expect(failures,
            woodBefore - sim.Resource(0, GameSim.ResourceWood) == 10,
            "siege repair spends wood per repaired tick");
        Expect(failures,
            goldBefore - sim.Resource(0, GameSim.ResourceGold) == 10,
            "siege repair spends gold per repaired tick");
        Expect(failures, !sim.World.HasComponent(repairer, SimComponents.Repair), "siege repair ends at full health");

        long swordsman = sim.SpawnUnit(10, 6, 0, UnitDefs.Swordsman);
        sim.World.SetValue(swordsman, SimComponents.Health, SimComponents.Hp, 10);
        Expect(failures, !sim.IssueRepair(repairer, swordsman, 0), "ordinary infantry cannot be repaired");
        long healthyRam = sim.SpawnUnit(12, 6, 0, UnitDefs.BatteringRam);
        Expect(failures, !sim.IssueRepair(repairer, healthyRam, 0), "full health siege unit cannot be repaired");
        long enemyRam = sim.SpawnUnit(3, 3, 1, UnitDefs.BatteringRam);
        sim.World.SetValue(enemyRam, SimComponents.Health, SimComponents.Hp, 10);
        Expect(failures, !sim.IssueRepair(repairer, enemyRam, 0), "enemy siege unit cannot be repaired");

        TerrainGrid terrain = TerrainGrid.Flat(16, 16);
        var waterNav = new NavGrid(16, 16);
        for (int cellY = 0; cellY < 16; cellY++)
        {
            for (int cellX = 8; cellX < 16; cellX++)
            {
                terrain.Set(cellX, cellY, TerrainGrid.TypeWater, 0);
                waterNav.SetBlocked(cellX, cellY, true);
            }
        }
        var sea = new GameSim(waterNav, 561, terrain: terrain);
        sea.AddResource(0, GameSim.ResourceWood, 100);
        sea.AddResource(0, GameSim.ResourceGold, 100);
        long ship = sea.SpawnWarship(8, 6, 0);
        long shipMaxHp = sea.World.GetValue(ship, SimComponents.Health, SimComponents.MaxHp);
        sea.World.SetValue(ship, SimComponents.Health, SimComponents.Hp, shipMaxHp - 100);
        long shipRepairer = sea.生成村民(6, 6, 0, 0.5, 20, 0.5);
        Expect(failures, sea.IssueRepair(shipRepairer, ship, 0), "villager accepts repair of damaged ship from shore");
        long shipWoodBefore = sea.Resource(0, GameSim.ResourceWood);
        long shipGoldBefore = sea.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 60; tick++)
        {
            sea.SimulateTick();
        }
        Expect(failures,
            sea.World.GetValue(ship, SimComponents.Health, SimComponents.Hp) == shipMaxHp,
            "villager walks to shore and repairs ship to full health");
        Expect(failures,
            shipWoodBefore - sea.Resource(0, GameSim.ResourceWood) == 10,
            "ship repair spends wood per repaired tick");
        Expect(failures,
            shipGoldBefore - sea.Resource(0, GameSim.ResourceGold) == 10,
            "ship repair spends gold per repaired tick");
    }

    private static void CheckRepairDeterminism(List<string> failures)
    {
        Expect(failures, RunRepairCycle(true) == RunRepairCycle(true), "repair cycles are deterministic");
        Expect(failures, RunRepairCycle(true) != RunRepairCycle(false), "repair state participates in checksum");
        Expect(failures, RunUnitRepairCycle(true) == RunUnitRepairCycle(true), "unit repair cycles are deterministic");
        Expect(failures,
            RunUnitRepairCycle(true) != RunUnitRepairCycle(false),
            "unit repair state participates in checksum");
    }

    private static long RunRepairCycle(bool repair)
    {
        var sim = new GameSim(new NavGrid(16, 16), 523);
        sim.AddResource(0, GameSim.ResourceWood, 300);
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        sim.World.SetValue(building, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        long maxHp = sim.World.GetValue(building, SimComponents.Health, SimComponents.MaxHp);
        sim.World.SetValue(building, SimComponents.Health, SimComponents.Hp, maxHp - 100);
        long repairer = sim.生成村民(7, 5, 0, 0.5, 20, 0.5);
        if (repair)
        {
            sim.IssueRepair(repairer, building, 0);
        }
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static long RunUnitRepairCycle(bool repair)
    {
        var sim = new GameSim(new NavGrid(16, 16), 562);
        sim.AddResource(0, GameSim.ResourceWood, 300);
        long ram = sim.SpawnUnit(6, 6, 0, UnitDefs.BatteringRam);
        long maxHp = sim.World.GetValue(ram, SimComponents.Health, SimComponents.MaxHp);
        sim.World.SetValue(ram, SimComponents.Health, SimComponents.Hp, maxHp - 100);
        long repairer = sim.生成村民(5, 6, 0, 0.5, 20, 0.5);
        if (repair)
        {
            sim.IssueRepair(repairer, ram, 0);
        }
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static EntitySnapshot FindEntity(SnapshotFrame frame, long id)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == id)
            {
                return entity;
            }
        }
        return default;
    }

    private static void CheckWallTypes(List<string> failures)
    {
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.PalisadeWall), "palisade wall is a known building");
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.Gate), "gate is a known building");
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.FortifiedWall), "fortified wall is a known building");
        Expect(failures,
            BuildingTypes.SizeWidth(BuildingTypes.PalisadeWall) == 1
                && BuildingTypes.SizeHeight(BuildingTypes.Gate) == 1,
            "palisade wall and gate use a 1x1 footprint");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.PalisadeWall).Wood > 0
                && BuildingTypes.Cost(BuildingTypes.PalisadeWall).Stone == 0,
            "palisade wall costs wood only");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.PalisadeWall).Wood == 2,
            "palisade wall costs 2 wood per segment like the original");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.Gate).Stone > 0
                && BuildingTypes.Cost(BuildingTypes.FortifiedWall).Stone
                    > BuildingTypes.Cost(BuildingTypes.Wall).Stone,
            "gate and fortified wall cost stone, fortified above plain wall");
        Expect(failures,
            BuildingTypes.MaxHp(BuildingTypes.PalisadeWall) < BuildingTypes.MaxHp(BuildingTypes.Wall)
                && BuildingTypes.MaxHp(BuildingTypes.FortifiedWall) > BuildingTypes.MaxHp(BuildingTypes.Wall),
            "wall hp ladder: palisade < stone < fortified");
        Expect(failures,
            BuildingTypes.MaxHp(BuildingTypes.Wall) == 1800
                && BuildingTypes.MaxHp(BuildingTypes.FortifiedWall) == 3000
                && BuildingTypes.MaxHp(BuildingTypes.Gate) == 2670,
            "wall hp tiers match the original: stone 1800, fortified 3000, gate 2670");

        var sim = new GameSim(new NavGrid(16, 16), 540);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long palisade = sim.IssuePlaceBuilding(BuildingTypes.PalisadeWall, 3, 3, 0);
        Expect(failures, palisade >= 0, "palisade placed with wood only");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == 100 - BuildingTypes.Cost(BuildingTypes.PalisadeWall).Wood,
            "palisade deducts wood");
        Expect(failures, sim.Grid.IsBuildingBlocked(3, 3), "palisade blocks pathing");
    }

    private static void CheckMilitaryTechBuildings(List<string> failures)
    {
        long[] types =
        {
            BuildingTypes.ArcheryRange,
            BuildingTypes.Stable,
            BuildingTypes.Blacksmith,
            BuildingTypes.Monastery,
            BuildingTypes.University,
            BuildingTypes.Castle,
        };
        int[] originsX = { 0, 5, 10, 15, 20, 26 };
        foreach (long type in types)
        {
            Expect(failures, BuildingTypes.IsKnown(type), $"new building {type} is known");
            Expect(failures, BuildingTypes.DisplayName(type).Length > 0, $"new building {type} has a name");
            Expect(failures,
                BuildingTypes.SizeWidth(type) > 0 && BuildingTypes.SizeHeight(type) > 0,
                $"new building {type} has a footprint");
            Expect(failures, BuildingTypes.MaxHp(type) > 0, $"new building {type} has hp");
            Expect(failures, BuildingTypes.BuildTicks(type) > 0, $"new building {type} has build ticks");
        }

        var grid = new NavGrid(32, 24);
        var sim = new GameSim(grid, 701);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        long castle = -1;
        for (int index = 0; index < types.Length; index++)
        {
            long placement = sim.IssuePlaceBuilding(types[index], originsX[index], 2, 0);
            Expect(failures, placement >= 0, $"new building {types[index]} placeable");
            Expect(failures,
                grid.IsBuildingBlocked(originsX[index], 2),
                $"new building {types[index]} blocks pathing");
            if (types[index] == BuildingTypes.Castle)
            {
                castle = placement;
            }
        }
        Expect(failures, castle >= 0, "castle placed");
        建筑系统.Complete(sim.World, castle);
        Expect(failures,
            sim.World.GetValue(castle, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "castle completes");
        Expect(failures,
            sim.World.HasComponent(castle, SimComponents.Garrison)
                && sim.World.GetValue(castle, SimComponents.Garrison, SimComponents.Capacity) == 20,
            "castle carries a 20-slot garrison");
        Expect(failures,
            sim.World.HasComponent(castle, SimComponents.Combat)
                && sim.World.GetValue(castle, SimComponents.Combat, SimComponents.RangeMax) == 8
                && sim.World.GetValue(castle, SimComponents.Combat, SimComponents.Damage) == 11,
            "castle carries its own attack");

        var buildSim = new GameSim(new NavGrid(16, 16), 702);
        buildSim.AddResource(0, GameSim.ResourceWood, 500);
        long range = buildSim.IssuePlaceBuilding(BuildingTypes.ArcheryRange, 4, 4, 0);
        long builder = buildSim.生成村民(9, 5, 0, 0.5, 20, 0.5);
        buildSim.IssueConstruct(builder, range);
        for (int tick = 0; tick < 300; tick++)
        {
            buildSim.SimulateTick();
        }
        Expect(failures,
            buildSim.World.GetValue(range, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "archery range can be built by a villager");
    }

    /// <summary>
    /// 建筑视野按类型区分且防御建筑视野覆盖射程：城镇中心/箭塔/城堡不再统一为 4 格，
    /// 迷雾下能看到射程内的敌方目标，射程外仍不可见。
    /// </summary>
    private static void 检查建筑视野(List<string> failures)
    {
        Expect(failures, BuildingTypes.SightTiles(BuildingTypes.TownCenter) == 8,
            "town center sight is eight tiles");
        Expect(failures, BuildingTypes.SightTiles(BuildingTypes.Tower) == 8,
            "tower sight is eight tiles");
        Expect(failures, BuildingTypes.SightTiles(BuildingTypes.Castle) == 11,
            "castle sight is eleven tiles");
        Expect(failures, BuildingTypes.SightTiles(BuildingTypes.Market) == 6,
            "market sight is six tiles");
        Expect(failures, BuildingTypes.SightTiles(BuildingTypes.House) == 4,
            "house sight stays four tiles");

        for (long 类型 = BuildingTypes.TownCenter; 类型 <= BuildingTypes.MaxKnown; 类型++)
        {
            Expect(failures,
                BuildingTypes.SightTiles(类型) >= BuildingTypes.AttackRange(类型),
                $"{BuildingTypes.DisplayName(类型)} 视野覆盖攻击射程");
        }

        var 模拟 = new GameSim(new NavGrid(32, 32), 3801);
        模拟.SpawnCompletedBuilding(10, 10, 0, BuildingTypes.Tower);
        模拟.SpawnUnit(18, 10, 1, UnitDefs.Scout);
        模拟.SimulateTick();
        VisionGrid 塔视野 = 模拟.VisionFor(0)!;
        Expect(failures, 塔视野.VisibleAt(18, 10),
            "tower reveals an enemy at the edge of its range");
        Expect(failures, !塔视野.VisibleAt(10, 19),
            "tower sight still has a finite radius beyond its range");
    }

    private static void CheckOutpostAndPetard(List<string> failures)
    {
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.Outpost), "outpost is a known building");
        Expect(failures, BuildingTypes.DisplayName(BuildingTypes.Outpost) == "哨站", "outpost has a name");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.Outpost) == TechCatalog.AgeDark,
            "outpost is buildable from the dark age");
        Expect(failures,
            BuildingTypes.SizeWidth(BuildingTypes.Outpost) == 1
                && BuildingTypes.SizeHeight(BuildingTypes.Outpost) == 1,
            "outpost uses a 1x1 footprint");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.Outpost).Wood > 0
                && BuildingTypes.Cost(BuildingTypes.Outpost).Stone > 0,
            "outpost costs wood and stone");
        Expect(failures,
            BuildingTypes.SightTiles(BuildingTypes.Outpost) > BuildingTypes.SightTiles(BuildingTypes.House),
            "outpost sight exceeds ordinary buildings");

        var visionSim = new GameSim(new NavGrid(24, 24), 704);
        visionSim.SpawnCompletedBuilding(5, 5, 0, BuildingTypes.Outpost);
        visionSim.SimulateTick();
        VisionGrid outpostGrid = visionSim.VisionFor(0)!;
        Expect(failures, outpostGrid.VisibleAt(5, 13), "outpost reveals far tiles");
        Expect(failures, !outpostGrid.VisibleAt(5, 17), "outpost sight still has a finite radius");

        var sim = new GameSim(new NavGrid(24, 24), 705);
        long hall = sim.SpawnBuilding(8, 8, 1, 2000);
        long petard = sim.SpawnUnit(4, 8, 0, UnitDefs.Petard);
        Expect(failures, petard >= 0, "petard spawns");
        sim.IssueAttack(petard, hall);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.World.IsAlive(petard), "petard detonates and dies");
        long hallHp = sim.World.GetValue(hall, SimComponents.Health, SimComponents.Hp);
        Expect(failures, hallHp <= 2000 - 400, "petard deals high siege damage to the building");
        Expect(failures,
            UnitCatalog.是否可训练(sim, 0, BuildingTypes.Castle, UnitDefs.Petard),
            "petard is trainable at the castle");
        Expect(failures,
            System.Array.IndexOf(UnitCatalog.建筑可训练单位(BuildingTypes.Castle, sim.Civ(0)), UnitDefs.Petard) >= 0,
            "petard appears in the castle training list");
        Expect(failures,
            PetardChecksum() == PetardChecksum(),
            "petard detonation stays deterministic");
    }

    private static long PetardChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 706);
        long hall = sim.SpawnBuilding(8, 8, 1, 2000);
        long petard = sim.SpawnUnit(4, 8, 0, UnitDefs.Petard);
        sim.IssueAttack(petard, hall);
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>校对原作建筑时代门槛：兵营属黑暗，石墙/箭塔/捕鱼陷阱属封建。</summary>
    private static void CheckAgeUnlock(List<string> failures)
    {
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.Barracks) == TechCatalog.AgeDark,
            "barracks is buildable from the dark age");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.Wall) == TechCatalog.AgeFeudal,
            "stone wall requires the feudal age");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.Tower) == TechCatalog.AgeFeudal,
            "tower requires the feudal age");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.FishTrap) == TechCatalog.AgeFeudal,
            "fish trap requires the feudal age");
        Expect(failures,
            TechCatalog.AgeDark < BuildingTypes.AgeOf(BuildingTypes.Wall)
                && TechCatalog.AgeDark < BuildingTypes.AgeOf(BuildingTypes.Tower),
            "dark age cannot build stone walls or towers");
    }

    /// <summary>火炮塔（编号 26）：帝王时代 + 已研究「炮塔」科技门槛、独立建筑数值、攻城攻击与驻军不追加箭矢。</summary>
    private static void CheckBombardTower(List<string> failures)
    {
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.BombardTower), "bombard tower is a known building");
        Expect(failures, BuildingTypes.DisplayName(BuildingTypes.BombardTower) == "火炮塔",
            "bombard tower has its Chinese name");
        Expect(failures, BuildingTypes.AgeOf(BuildingTypes.BombardTower) == TechCatalog.AgeImperial,
            "bombard tower belongs to the imperial age");
        Expect(failures,
            BuildingTypes.SizeWidth(BuildingTypes.BombardTower) == 2
                && BuildingTypes.SizeHeight(BuildingTypes.BombardTower) == 2,
            "bombard tower uses a 2x2 footprint");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.BombardTower).Wood == 800
                && BuildingTypes.Cost(BuildingTypes.BombardTower).Stone == 400,
            "bombard tower costs 800 wood and 400 stone");
        Expect(failures,
            BuildingTypes.RequiresTech(BuildingTypes.BombardTower) == TechCatalog.TechBombardTower
                && BuildingTypes.RequiresTech(BuildingTypes.Tower) < 0,
            "only bombard tower requires the bombard tower tech");
        Expect(failures,
            BuildingTypes.IsGarrisonable(BuildingTypes.BombardTower)
                && BuildingTypes.GarrisonCapacity(BuildingTypes.BombardTower) == 5
                && !BuildingTypes.驻军追加箭矢(BuildingTypes.BombardTower)
                && BuildingTypes.驻军追加箭矢(BuildingTypes.Tower),
            "bombard tower garrisons without extra volley arrows");
        Expect(failures, BuildingTypes.IsMilitary(BuildingTypes.BombardTower),
            "bombard tower counts as a military building");

        var sim = new GameSim(new NavGrid(24, 24), 781, 2, 6);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.BombardTower, 6, 6, 0) == -1,
            "bombard tower rejected before the imperial age");
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.Progress(0).Research = 研究位图.空;
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.BombardTower, 6, 6, 0) == -1,
            "bombard tower rejected before researching the bombard tower tech");
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long stoneBefore = sim.Resource(0, GameSim.ResourceStone);
        long tower = sim.IssuePlaceBuilding(BuildingTypes.BombardTower, 6, 6, 0);
        Expect(failures, tower >= 0, "bombard tower placeable in the imperial age with the tech");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - 800
                && sim.Resource(0, GameSim.ResourceStone) == stoneBefore - 400,
            "bombard tower placement deducts wood and stone");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.SizeWidth) == 2
                && sim.World.GetValue(tower, SimComponents.Building, SimComponents.SizeHeight) == 2
                && sim.Grid.IsBuildingBlocked(7, 7)
                && !sim.Grid.IsBuildingBlocked(8, 6),
            "bombard tower records and blocks its 2x2 footprint");
        建筑系统.Complete(sim.World, tower);
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Combat, SimComponents.AttackClass)
                    == UnitAttackClass.Siege
                && sim.World.GetValue(tower, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.BombardCannon,
            "bombard tower fights with siege attack class");
        long enemy = sim.SpawnUnit(12, 6, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        Expect(failures, sim.IssueGarrison(
                sim.SpawnUnit(8, 8, 0, UnitDefs.Archer, CombatStance.NoAttack), tower),
            "unit can garrison inside bombard tower");
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        EntitySnapshot restored = FindEntity(decoded, tower);
        Expect(failures, restored.Id == tower && restored.BuildingType == BuildingTypes.BombardTower,
            "bombard tower type survives snapshot roundtrip");
        Expect(failures, 检查火炮塔循环() == 检查火炮塔循环(),
            "bombard tower combat is deterministic");

        long 对地单发 = 火炮塔首击伤害(false, false);
        long 对船单发 = 火炮塔首击伤害(true, false);
        long 对船加热 = 火炮塔首击伤害(true, true);
        long 对地步兵护甲 = UnitDefs.Get(UnitDefs.Knight).ArmorSiege;
        Expect(failures,
            对地单发 == System.Math.Max(
                BuildingTypes.AttackDamage(BuildingTypes.BombardTower) - 对地步兵护甲, 1),
            $"bombard tower cannon shot uses siege class damage (actual={对地单发})");
        Expect(failures, 对船单发 - 对地单发 == BuildingTypes.BombardTowerBonusVsShip,
            $"bombard tower deals bonus damage against ships ({对地单发} vs {对船单发})");
        Expect(failures, 对船加热 - 对船单发 == 2,
            $"heated shot adds ship damage to bombard tower ({对船单发} vs {对船加热})");
        long 对建筑单发 = 火炮塔首击对建筑伤害();
        long 建筑护甲 = BuildingTypes.Armor(BuildingTypes.House, UnitAttackClass.Siege);
        Expect(failures,
            对建筑单发 == System.Math.Max(
                BuildingTypes.AttackDamage(BuildingTypes.BombardTower) - 建筑护甲, 1)
                + UnitDefs.BonusDamage(UnitDefs.BombardCannon, UnitArmorClass.Building),
            $"bombard tower cannon shot gets the bombard cannon building bonus (actual={对建筑单发})");
        // 远程炮弹对主目标之外的邻近单位造成溅射伤害。
        Expect(failures, 检查火炮塔溅射(),
            "bombard tower cannonball splashes nearby enemies");

        // 研究流程：帝王时代 + 大学，缺化学不能研究，补齐化学后研究完成。
        var researchSim = new GameSim(new NavGrid(20, 20), 782, 2, 6);
        researchSim.Progress(0).Age = TechCatalog.AgeImperial;
        researchSim.AddResource(0, GameSim.ResourceFood, 2000);
        researchSim.AddResource(0, GameSim.ResourceGold, 2000);
        researchSim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.University);
        Expect(failures, !researchSim.Research(0, TechCatalog.TechBombardTower),
            "bombard tower tech requires chemistry prerequisite");
        researchSim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechChemistry);
        Expect(failures, researchSim.Research(0, TechCatalog.TechBombardTower),
            "bombard tower tech accepted with chemistry and university");
        AdvanceTicks(researchSim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechBombardTower) + 2);
        Expect(failures, researchSim.IsResearched(0, TechCatalog.TechBombardTower),
            "bombard tower tech completes research");
        researchSim.AddResource(0, GameSim.ResourceWood, 2000);
        researchSim.AddResource(0, GameSim.ResourceStone, 2000);
        Expect(failures, researchSim.IssuePlaceBuilding(BuildingTypes.BombardTower, 10, 10, 0) >= 0,
            "researched bombard tower tech unlocks placement");
    }

    private static long 火炮塔首击伤害(bool shipTarget, bool heatedShot)
    {
        var sim = new GameSim(new NavGrid(24, 24), 784, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        if (heatedShot)
        {
            sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechHeatedShot);
        }
        long tower = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.BombardTower);
        long target = shipTarget
            ? sim.SpawnWarship(10, 5, 1, popCost: 0)
            : sim.SpawnUnit(10, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        long fullHp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(tower, target);
        long after = fullHp;
        for (int tick = 0; tick < 120 && after == fullHp; tick++)
        {
            sim.SimulateTick();
            if (sim.World.IsAlive(target))
            {
                after = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
            }
        }
        return fullHp - after;
    }

    private static long 火炮塔首击对建筑伤害()
    {
        var sim = new GameSim(new NavGrid(24, 24), 785, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        long tower = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.BombardTower);
        long target = sim.SpawnCompletedBuilding(10, 4, 1, BuildingTypes.House);
        long fullHp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(tower, target);
        long after = fullHp;
        for (int tick = 0; tick < 120 && after == fullHp; tick++)
        {
            sim.SimulateTick();
            after = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        }
        return fullHp - after;
    }

    private static bool 检查火炮塔溅射()
    {
        var sim = new GameSim(new NavGrid(24, 24), 786, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        long tower = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.BombardTower);
        long primary = sim.SpawnUnit(10, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        long neighbor = sim.SpawnUnit(11, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        long neighborHp = sim.World.GetValue(neighbor, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(tower, primary);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        return !sim.World.IsAlive(neighbor)
            || sim.World.GetValue(neighbor, SimComponents.Health, SimComponents.Hp) < neighborHp;
    }

    private static long 检查火炮塔循环()
    {
        var sim = new GameSim(new NavGrid(24, 24), 783, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechBombardTower);
        long tower = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.BombardTower);
        long target = sim.SpawnUnit(10, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.IssueAttack(tower, target);
        for (int tick = 0; tick < 60; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckWonderBuild(List<string> failures)
    {
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.Wonder), "wonder is a known building");
        Expect(failures, BuildingTypes.DisplayName(BuildingTypes.Wonder) == "奇观", "wonder has a name");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.Wonder) == TechCatalog.AgeImperial,
            "wonder belongs to the imperial age");

        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 703, 2, 6);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.Wonder, 4, 4, 0) == -1,
            "wonder rejected before the imperial age");

        sim.Progress(0).Age = TechCatalog.AgeCastle;
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.Wonder, 4, 4, 0) == -1,
            "wonder rejected in the castle age");

        sim.Progress(0).Age = TechCatalog.AgeImperial;
        long wonder = sim.IssuePlaceBuilding(BuildingTypes.Wonder, 4, 4, 0);
        Expect(failures, wonder >= 0, "wonder placeable in the imperial age");
        Expect(failures,
            sim.World.HasComponent(wonder, SimComponents.Wonder)
                && sim.World.GetValue(wonder, SimComponents.Wonder, SimComponents.Complete) == 0,
            "placed wonder starts incomplete");

        建筑系统.Complete(sim.World, wonder);
        Expect(failures,
            sim.World.GetValue(wonder, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete,
            "wonder completes");
        Expect(failures,
            sim.World.GetValue(wonder, SimComponents.Wonder, SimComponents.Complete) == 1,
            "completed wonder arms the victory countdown");

        建筑系统.Ruin(sim.World, grid, wonder);
        Expect(failures,
            sim.World.GetValue(wonder, SimComponents.Wonder, SimComponents.Complete) == 0,
            "destroyed wonder clears the victory countdown");
    }

    private static void CheckGateTogglePathing(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 541);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        Expect(failures, gate >= 0, "gate placed with stone");
        Expect(failures, grid.IsBuildingBlocked(5, 5), "gate foundation blocks pathing");
        Expect(failures,
            !sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen),
            "foundation gate rejects toggle");
        建筑系统.Complete(sim.World, gate);
        Expect(failures,
            sim.World.GetValue(gate, SimComponents.Building, SimComponents.GateState)
                == 建筑系统.GateClosed,
            "completed gate defaults to closed");
        Expect(failures, grid.IsStructureBlocked(5, 5), "closed gate blocks movement");

        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen), "owning player opens gate");
        Expect(failures, !grid.IsStructureBlocked(5, 5), "open gate lets units through");
        Expect(failures, !grid.IsBlocked(5, 5), "open gate leaves pathing union open");
        Expect(failures, grid.IsBuildingBlocked(5, 5), "open gate keeps its footprint occupied");
        Expect(failures,
            sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0) == -1,
            "open gate footprint still rejects overlapping building");

        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateLocked), "gate can be locked");
        Expect(failures, grid.IsStructureBlocked(5, 5), "locked gate blocks movement");
        Expect(failures,
            sim.World.GetValue(gate, SimComponents.Building, SimComponents.GateState)
                == 建筑系统.GateLocked,
            "locked state written to building");
        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateClosed), "gate can close again");
        Expect(failures, grid.IsStructureBlocked(5, 5), "closed gate blocks again");
        Expect(failures, !sim.IssueToggleGate(gate, 1, 建筑系统.GateOpen), "enemy cannot toggle gate");
        Expect(failures, !sim.IssueToggleGate(gate, 0, 3), "invalid gate state rejected");
    }

    private static void CheckGateDestroyGap(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 542);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);
        Expect(failures, grid.IsBlocked(5, 5), "closed gate blocks before attack");
        sim.SpawnUnit(6, 5, 1, 100, 500, 1.0, 1.0, 0.0);
        for (int tick = 0; tick < 300; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(gate, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateRuins,
            "attacked gate collapses into ruins");
        Expect(failures, !grid.IsBuildingBlocked(5, 5), "ruined gate releases its footprint");
        Expect(failures, !grid.IsBlocked(5, 5), "ruined gate leaves a walkable gap");
        Expect(failures, sim.FieldFor(5, 5).Reachable(8, 5), "path reopens through the breach");
    }

    private static void CheckGateSnapshotAndDeterminism(List<string> failures)
    {
        long first = RunGateCycle();
        long second = RunGateCycle();
        Expect(failures, first == second, "identical gate cycles share checksum");

        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 543);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);
        sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        EntitySnapshot snapshot = FindEntity(frame, gate);
        Expect(failures, snapshot.GateState == 建筑系统.GateOpen, "snapshot carries open gate state");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        EntitySnapshot restored = FindEntity(decoded, gate);
        Expect(failures, restored.GateState == 建筑系统.GateOpen, "gate state survives snapshot roundtrip");
    }

    private static bool 城门格可通行(GameSim sim, int x, int y, long 观察者) =>
        Traversal.CellPassable(sim.Grid, sim.Terrain, x, y, MovementDomain.Land, 观察者, sim.Teams);

    private static void 检查城门阵营通行(List<string> failures)
    {
        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 547);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);

        Expect(failures,
            !城门格可通行(sim, 5, 5, 0) && !城门格可通行(sim, 5, 5, 1),
            "closed gate blocks owner and enemy");

        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen), "owner opens gate");
        Expect(failures, 城门格可通行(sim, 5, 5, 0), "open gate lets owner through");
        Expect(failures, !城门格可通行(sim, 5, 5, 1), "enemy never passes an open gate");
        Expect(failures, !城门格可通行(sim, 5, 5, 2), "third player never passes an open gate");

        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateLocked), "owner locks gate");
        Expect(failures, !城门格可通行(sim, 5, 5, 0), "locked gate blocks owner");

        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateClosed), "gate back to closed");
        Expect(failures, !城门格可通行(sim, 5, 5, 0), "closed gate blocks before approach");
        long ally = sim.SpawnUnit(4, 5, 0, 100, 0, 0.0, 1.0, 0.0);
        Expect(failures, ally >= 0, "friendly unit spawned beside gate");
        sim.SimulateTick();
        Expect(failures, grid.城门是否开启(5, 5), "friendly proximity auto-opens the gate");
        Expect(failures, 城门格可通行(sim, 5, 5, 0), "auto-opened gate lets friend through");
        Expect(failures, !城门格可通行(sim, 5, 5, 1), "auto-opened gate still blocks enemy");

        sim.World.SetValue(ally, SimComponents.Position, SimComponents.X, Fixed.FromInt(12) + Fixed.Half);
        sim.World.SetValue(ally, SimComponents.Position, SimComponents.Y, Fixed.FromInt(5) + Fixed.Half);
        sim.SimulateTick();
        sim.SimulateTick();
        Expect(failures, !grid.城门是否开启(5, 5), "gate auto-closes after friend leaves");
        Expect(failures, !城门格可通行(sim, 5, 5, 0), "closed gate blocks friend again");

        Expect(failures, 运行城门自动开合周期() == 运行城门自动开合周期(),
            "identical auto-open gate cycles share checksum");
    }

    private static long 运行城门自动开合周期()
    {
        var sim = new GameSim(new NavGrid(16, 16), 548);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);
        sim.SpawnUnit(4, 5, 0, 100, 0, 0.0, 1.0, 0.0);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckPalisadeGate(List<string> failures)
    {
        Expect(failures, BuildingTypes.IsKnown(BuildingTypes.PalisadeGate), "palisade gate is a known building");
        Expect(failures, BuildingTypes.IsGate(BuildingTypes.PalisadeGate), "palisade gate is a gate");
        Expect(failures, BuildingTypes.IsWallLike(BuildingTypes.PalisadeGate), "palisade gate joins the wall family");
        Expect(failures,
            BuildingTypes.AgeOf(BuildingTypes.PalisadeGate) == TechCatalog.AgeDark,
            "palisade gate unlocks in the dark age");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.PalisadeGate).Wood > 0
                && BuildingTypes.Cost(BuildingTypes.PalisadeGate).Stone == 0,
            "palisade gate costs wood only");
        Expect(failures,
            BuildingTypes.Cost(BuildingTypes.PalisadeGate).Wood == 30,
            "palisade gate costs 30 wood like the original");
        Expect(failures,
            BuildingTypes.MaxHp(BuildingTypes.PalisadeGate) > BuildingTypes.MaxHp(BuildingTypes.PalisadeWall)
                && BuildingTypes.MaxHp(BuildingTypes.PalisadeGate) < BuildingTypes.MaxHp(BuildingTypes.Gate),
            "palisade gate hp sits between palisade wall and stone gate");

        var grid = new NavGrid(16, 16);
        var sim = new GameSim(grid, 545);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long wall = sim.IssuePlaceBuilding(BuildingTypes.PalisadeWall, 4, 5, 0);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.PalisadeGate, 5, 5, 0);
        Expect(failures, wall >= 0 && gate >= 0, "palisade wall and gate place side by side");
        Expect(failures,
            grid.IsBuildingBlocked(4, 5) && grid.IsBuildingBlocked(5, 5),
            "palisade gate seals the gap next to the wall");
        建筑系统.Complete(sim.World, gate);
        Expect(failures,
            sim.World.GetValue(gate, SimComponents.Building, SimComponents.GateState)
                == 建筑系统.GateClosed,
            "completed palisade gate defaults to closed");
        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen), "owning player opens palisade gate");
        Expect(failures,
            !grid.IsStructureBlocked(5, 5) && grid.IsBuildingBlocked(5, 5),
            "open palisade gate frees movement but keeps its footprint");
        Expect(failures, grid.IsBuildingBlocked(4, 5), "adjacent palisade wall stays blocking");
        Expect(failures, sim.IssueToggleGate(gate, 0, 建筑系统.GateLocked), "palisade gate can be locked");
        Expect(failures, grid.IsStructureBlocked(5, 5), "locked palisade gate blocks movement");
        Expect(failures, !sim.IssueToggleGate(gate, 1, 建筑系统.GateOpen), "enemy cannot toggle palisade gate");

        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        EntitySnapshot snapshot = FindEntity(frame, gate);
        Expect(failures, snapshot.GateState == 建筑系统.GateLocked, "palisade gate state reaches snapshot");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            FindEntity(decoded, gate).GateState == 建筑系统.GateLocked,
            "palisade gate state survives snapshot roundtrip");

        Expect(failures, RunPalisadeGateCycle() == RunPalisadeGateCycle(),
            "identical palisade gate cycles share checksum");
    }

    private static long RunPalisadeGateCycle()
    {
        var sim = new GameSim(new NavGrid(16, 16), 546);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.PalisadeGate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);
        sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen);
        sim.IssueToggleGate(gate, 0, 建筑系统.GateLocked);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static long RunGateCycle()
    {
        var sim = new GameSim(new NavGrid(16, 16), 544);
        sim.AddResource(0, GameSim.ResourceStone, 200);
        long gate = sim.IssuePlaceBuilding(BuildingTypes.Gate, 5, 5, 0);
        建筑系统.Complete(sim.World, gate);
        sim.IssueToggleGate(gate, 0, 建筑系统.GateOpen);
        sim.IssueToggleGate(gate, 0, 建筑系统.GateLocked);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckDeterminism(List<string> failures)
    {
        Expect(failures, RunBuildCycle() == RunBuildCycle(), "identical build cycles share checksum");
    }

    private static long RunBuildCycle()
    {
        var sim = new GameSim(new NavGrid(20, 20), 505);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        long building = sim.IssuePlaceBuilding(BuildingTypes.Barracks, 4, 4, 0);
        long builder = sim.生成村民(10, 6, 0, 0.4, 20, 0.5);
        sim.IssueConstruct(builder, building);
        for (int tick = 0; tick < 220; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckCommandRoundtrip(List<string> failures)
    {
        var place = new LockstepCommand(
            1,
            LockstepCommand.KindPlaceBuilding,
            -1,
            7,
            9,
            -1,
            -1,
            -1,
            0,
            0,
            BuildingTypes.Tower,
            0);
        LockstepCommand restored = LockstepCommand.FromArray(place.ToArray());
        Expect(failures, restored.Kind == LockstepCommand.KindPlaceBuilding, "placement kind survives array roundtrip");
        Expect(failures, restored.Aux == BuildingTypes.Tower, "build type survives array roundtrip");
        Expect(failures, restored.CellX == 7 && restored.CellY == 9, "placement cell survives array roundtrip");
        LockstepCommand legacy = LockstepCommand.FromArray(new long[]
        {
            0, LockstepCommand.KindMove, 3, 4, 5,
        });
        Expect(failures, legacy.Aux == 0, "short payload defaults build type");

        Expect(failures, LockstepCommand.KindRepair == 22, "repair kind keeps its wire number");
        var repair = new LockstepCommand(0, LockstepCommand.KindRepair, 4, 0, 0, 5);
        LockstepCommand repairRestored = LockstepCommand.FromArray(repair.ToArray());
        Expect(failures,
            repairRestored.Kind == LockstepCommand.KindRepair
                && repairRestored.Entity == 4
                && repairRestored.TargetEntity == 5,
            "repair command survives array roundtrip");

        var toggle = new LockstepCommand(
            0, LockstepCommand.KindToggleGate, 7, 0, 0, -1, -1, -1, 0, 0, 建筑系统.GateOpen, 0);
        LockstepCommand toggleRestored = LockstepCommand.FromArray(toggle.ToArray());
        Expect(failures,
            toggleRestored.Kind == LockstepCommand.KindToggleGate
                && toggleRestored.Entity == 7
                && toggleRestored.Aux == 建筑系统.GateOpen,
            "gate toggle command survives array roundtrip");

        var sim = new GameSim(new NavGrid(12, 12), 506);
        sim.AddResource(place.Player, GameSim.ResourceWood, 200);
        sim.AddResource(place.Player, GameSim.ResourceStone, 200);
        sim.ApplyCommand(place);
        Expect(failures, sim.Grid.IsBuildingBlocked(7, 9), "place command reaches building system");
    }

    private static void CheckWallSegmentRasterize(List<string> failures)
    {
        var straight = WallSegment.Rasterize(2, 3, 6, 3);
        Expect(failures, straight.Count == 5, "horizontal segment spans 5 cells");
        Expect(failures,
            straight[0] == (2, 3) && straight[^1] == (6, 3),
            "horizontal segment keeps both endpoints");
        Expect(failures, straight.TrueForAll(cell => cell.Y == 3), "horizontal segment stays on its row");

        var vertical = WallSegment.Rasterize(4, 1, 4, 5);
        Expect(failures,
            vertical.Count == 5 && vertical[^1] == (4, 5),
            "vertical segment spans 5 cells");
        Expect(failures, WallSegment.Rasterize(3, 3, 3, 3).Count == 1, "single cell segment keeps one cell");

        var corner = WallSegment.Rasterize(2, 2, 5, 4);
        Expect(failures, corner.Count == 6, "L segment counts absX + absY + 1");
        Expect(failures,
            corner[0] == (2, 2) && corner[^1] == (5, 4) && corner.Contains((5, 2)),
            "L segment turns at the dominant-axis corner");
        Expect(failures, !corner.Contains((2, 3)), "L segment does not wander off its two axes");

        var dominantY = WallSegment.Rasterize(2, 2, 3, 6);
        Expect(failures,
            dominantY.Count == 6 && dominantY[^1] == (3, 6) && dominantY.Contains((2, 6)),
            "vertical-dominant L turns on its column first");

        var reversed = WallSegment.Rasterize(5, 4, 2, 2);
        Expect(failures,
            reversed.Count == corner.Count && reversed[0] == (5, 4) && reversed[^1] == (2, 2),
            "reversing endpoints keeps the same cell count");
    }

    private static void CheckWallSegmentPlacement(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 510);
        sim.AddResource(0, GameSim.ResourceStone, 1000);
        long[] ids = sim.IssuePlaceWallSegment(BuildingTypes.Wall, 2, 2, 6, 2, 0);
        Expect(failures, ids.Length == 5, "wall segment places one building per cell");
        bool allBlocked = true;
        for (int cellX = 2; cellX <= 6; cellX++)
        {
            allBlocked &= sim.Grid.IsBuildingBlocked(cellX, 2);
        }
        Expect(failures, allBlocked, "every wall cell blocks its footprint");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceStone)
                == 1000 - BuildingTypes.Cost(BuildingTypes.Wall).Stone * 5,
            "wall segment deducts per-cell stone");

        long[] corner = sim.IssuePlaceWallSegment(BuildingTypes.Wall, 8, 8, 10, 10, 0);
        Expect(failures, corner.Length == 5, "corner segment places its L cells");
        Expect(failures,
            sim.Grid.IsBuildingBlocked(8, 8) && sim.Grid.IsBuildingBlocked(10, 10),
            "corner segment blocks both endpoints");

        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.House, 14, 14, 16, 14, 0).Length == 0,
            "segment placement rejects non-wall types");
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.Wall, 14, 14, 16, 14, 5).Length == 0,
            "segment placement rejects a player outside the match");
    }

    private static void CheckWallSegmentAtomicReject(List<string> failures)
    {
        var broke = new GameSim(new NavGrid(20, 20), 511);
        broke.AddResource(0, GameSim.ResourceStone, 4);
        Expect(failures,
            broke.IssuePlaceWallSegment(BuildingTypes.Wall, 2, 2, 6, 2, 0).Length == 0,
            "segment rejected when total cost is unaffordable");
        Expect(failures, !broke.Grid.IsBuildingBlocked(2, 2), "rejected segment places nothing");
        Expect(failures,
            broke.Resource(0, GameSim.ResourceStone) == 4,
            "rejected segment deducts nothing");

        var blocked = new GameSim(new NavGrid(20, 20), 512);
        blocked.AddResource(0, GameSim.ResourceWood, 100);
        blocked.AddResource(0, GameSim.ResourceStone, 100);
        long house = blocked.IssuePlaceBuilding(BuildingTypes.House, 10, 10, 0);
        Expect(failures, house >= 0, "house sits in the segment path");
        long stoneBefore = blocked.Resource(0, GameSim.ResourceStone);
        Expect(failures,
            blocked.IssuePlaceWallSegment(BuildingTypes.Wall, 8, 10, 12, 10, 0).Length == 0,
            "segment rejected when one cell overlaps a building");
        Expect(failures, !blocked.Grid.IsBuildingBlocked(8, 10), "no partial cells survive rejection");
        Expect(failures,
            blocked.Resource(0, GameSim.ResourceStone) == stoneBefore,
            "overlapping segment refunds the whole cost");
    }

    private static void CheckWallSegmentConnections(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 520);
        sim.AddResource(0, GameSim.ResourceWood, 400);
        sim.AddResource(0, GameSim.ResourceStone, 400);
        long townCenter = sim.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        Expect(failures, townCenter >= 0, "town center placed for connection test");

        var abutting = WallSegment.Rasterize(6, 2, 6, 2);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 6, 2, 6, 2, 0);
        Expect(failures,
            WallSegment.EndpointsConnected(sim.Grid, abutting),
            "a wall cell touching a building footprint counts as connected");

        var lone = WallSegment.Rasterize(12, 12, 12, 12);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 12, 12, 12, 12, 0);
        Expect(failures,
            !WallSegment.EndpointsConnected(sim.Grid, lone),
            "an isolated wall cell is not connected");

        var floating = WallSegment.Rasterize(14, 14, 15, 14);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 14, 14, 15, 14, 0);
        Expect(failures,
            !WallSegment.EndpointsConnected(sim.Grid, floating),
            "a segment touching only itself is not externally connected");

        var halfLinked = WallSegment.Rasterize(12, 13, 13, 13);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 12, 13, 13, 13, 0);
        Expect(failures,
            !WallSegment.EndpointsConnected(sim.Grid, halfLinked),
            "one linked endpoint is not enough for a full connection");
    }

    private static void CheckWallSegmentClosedLoop(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 530);
        sim.AddResource(0, GameSim.ResourceStone, 1000);
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.Wall, 3, 3, 6, 3, 0).Length == 4,
            "ring top segment placed");
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.Wall, 6, 4, 6, 6, 0).Length == 3,
            "ring right segment placed");
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.Wall, 3, 6, 5, 6, 0).Length == 3,
            "ring bottom segment placed");
        Expect(failures,
            sim.FieldFor(12, 12).Reachable(4, 4),
            "interior stays reachable while the ring has a gap");

        var closing = WallSegment.Rasterize(3, 4, 3, 5);
        Expect(failures,
            sim.IssuePlaceWallSegment(BuildingTypes.Wall, 3, 4, 3, 5, 0).Length == 2,
            "ring left segment closes the loop");
        Expect(failures,
            WallSegment.EndpointsConnected(sim.Grid, closing),
            "closing segment links both ends to the existing ring");
        Expect(failures, sim.FieldFor(12, 12).Reachable(12, 11), "outside stays walkable");
        Expect(failures,
            !sim.FieldFor(12, 12).Reachable(4, 4)
                && !sim.FieldFor(12, 12).Reachable(5, 5),
            "completed legal ring seals its interior");
    }

    private static void CheckWallSegmentDeterminism(List<string> failures)
    {
        Expect(failures,
            RunWallSegmentCycle() == RunWallSegmentCycle(),
            "identical wall segment cycles share checksum");
    }

    private static long RunWallSegmentCycle()
    {
        var sim = new GameSim(new NavGrid(20, 20), 535);
        sim.AddResource(0, GameSim.ResourceStone, 500);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 3, 3, 6, 3, 0);
        sim.IssuePlaceWallSegment(BuildingTypes.Wall, 6, 4, 6, 6, 0);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckWallSegmentCommand(List<string> failures)
    {
        Expect(failures, LockstepCommand.KindPlaceWallSegment == 33, "wall segment kind keeps its wire number");
        var command = new LockstepCommand(
            0,
            LockstepCommand.KindPlaceWallSegment,
            -1,
            2,
            2,
            -1,
            -1,
            -1,
            6,
            2,
            BuildingTypes.Wall,
            0);
        LockstepCommand restored = LockstepCommand.FromArray(command.ToArray());
        Expect(failures,
            restored.Kind == LockstepCommand.KindPlaceWallSegment
                && restored.CellX == 2
                && restored.CellY == 2
                && restored.Cell2X == 6
                && restored.Cell2Y == 2
                && restored.Aux == BuildingTypes.Wall,
            "wall segment command survives array roundtrip");

        var sim = new GameSim(new NavGrid(12, 12), 545);
        sim.AddResource(0, GameSim.ResourceStone, 500);
        Expect(failures, sim.IsCommandAllowed(command), "wall segment command is a player command");
        sim.ApplyCommand(command);
        bool allBlocked = true;
        for (int cellX = 2; cellX <= 6; cellX++)
        {
            allBlocked &= sim.Grid.IsBuildingBlocked(cellX, 2);
        }
        Expect(failures, allBlocked, "wall segment command reaches the building system");
    }
}
