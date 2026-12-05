using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>资源节点（树木/矿脉/浆果等）占格阻挡通行与建造、采空后放行的语义。</summary>
public static partial class KernelSelfTest
{
    private static void CheckResourceBlocking(List<string> failures)
    {
        CheckResourceWallBlocksMovement(failures);
        CheckResourceCellRejectsBuilding(failures);
        CheckDepletedResourceReleasesBlocking(failures);
    }

    private static void CheckResourceWallBlocksMovement(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 531);
        for (int y = 0; y < 20; y++)
        {
            sim.Grid.SetResourceBlocked(10, y, true);
        }
        long unit = sim.SpawnUnit(5, 10, 0, 40, 0, 0.0, 0.0, 0.6);
        sim.IssueMove(unit, 15, 10);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        int cellX = (int)Fixed.ToInt(sim.World.GetValue(unit, SimComponents.Position, SimComponents.X));
        Expect(failures, cellX < 10, "resource wall blocks land movement");
    }

    private static void CheckResourceCellRejectsBuilding(List<string> failures)
    {
        var grid = new NavGrid(20, 20);
        var terrain = new TerrainGrid(20, 20);
        grid.SetResourceBlocked(8, 8, true);
        Expect(failures,
            !BuildingSystem.CanPlace(grid, terrain, BuildingTypes.House, 8, 8),
            "building placement rejected on resource cell");
        Expect(failures,
            BuildingSystem.CanPlace(grid, terrain, BuildingTypes.House, 12, 12),
            "building placement allowed on empty terrain");
    }

    private static void CheckDepletedResourceReleasesBlocking(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 532);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, 2);
        sim.Grid.SetResourceBlocked(4, 5, true);
        long drop = sim.SpawnDropSite(9, 5, 0b1111);
        long villager = sim.SpawnVillager(4, 6, 0, 0.2, 20, 1.0);
        Expect(failures, sim.Grid.IsResourceBlocked(4, 5), "resource cell starts blocked");
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 600; tick++)
        {
            sim.SimulateTick();
        }
        long remaining = sim.World.GetValue(node, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, remaining == 0, "resource node depletes");
        Expect(failures, !sim.Grid.IsResourceBlocked(4, 5), "depleted resource releases blocking");
    }
}
