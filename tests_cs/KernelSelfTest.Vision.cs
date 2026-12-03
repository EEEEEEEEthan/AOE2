using System.Collections.Generic;
using AoeSim;
using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>视野揭示、双玩家独立与快照裁剪语义。</summary>
public static partial class KernelSelfTest
{
    private static void CheckVision(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 301);
        long scout = sim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        VisionGrid grid = sim.VisionFor(0)!;
        Expect(failures, grid.StateAt(5, 5) == VisionGrid.StateUnexplored, "vision starts unexplored");
        sim.SimulateTick();
        Expect(failures, grid.StateAt(5, 5) == VisionGrid.StateVisible, "unit tile becomes visible");
        Expect(failures, grid.VisibleAt(6, 6), "tile inside sight radius is visible");
        Expect(failures, grid.StateAt(15, 15) == VisionGrid.StateUnexplored, "far tile stays unexplored");

        SetTile(sim, scout, 12, 12);
        sim.SimulateTick();
        Expect(failures, grid.StateAt(5, 5) == VisionGrid.StateExplored, "left tile becomes explored");
        Expect(failures, !grid.VisibleAt(5, 5), "left tile is no longer visible");
        Expect(failures, grid.StateAt(12, 12) == VisionGrid.StateVisible, "new tile is visible");

        var shared = new GameSim(new NavGrid(24, 24), 302);
        long blue = shared.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        long red = shared.SpawnUnit(18, 18, 1, 40, 0, 0.0, 0.0, 0.0);
        shared.SimulateTick();
        VisionGrid blueGrid = shared.VisionFor(0)!;
        VisionGrid redGrid = shared.VisionFor(1)!;
        Expect(failures, blueGrid.VisibleAt(5, 5) && !blueGrid.VisibleAt(18, 18), "blue vision independent");
        Expect(failures, redGrid.VisibleAt(18, 18) && !redGrid.VisibleAt(5, 5), "red vision independent");

        SnapshotFrame filtered = SnapshotFrame.Build(shared.World, shared.Lockstep.Turn, shared.Match, blueGrid, 0);
        Expect(failures, ContainsEntity(filtered, blue), "own unit stays in viewer snapshot");
        Expect(failures, !ContainsEntity(filtered, red), "hidden enemy filtered from snapshot");
        SnapshotFrame redView = SnapshotFrame.Build(shared.World, shared.Lockstep.Turn, shared.Match, redGrid, 1);
        Expect(failures, ContainsEntity(redView, red), "red viewer keeps its own unit");
        Expect(failures, !ContainsEntity(redView, blue), "red viewer filters hidden blue unit");
        Expect(failures, !SameStates(filtered.VisionStates, redView.VisionStates),
            "different viewer teams carry different vision bitmaps");
        var server = new SimulationServer(shared);
        SnapshotFrame blueServer = server.Snapshot(0);
        SnapshotFrame redServer = server.Snapshot(1);
        Expect(failures, ContainsEntity(blueServer, blue) && !ContainsEntity(blueServer, red),
            "server snapshot overload clips for team 0");
        Expect(failures, ContainsEntity(redServer, red) && !ContainsEntity(redServer, blue),
            "server snapshot overload clips for team 1");
        SnapshotFrame full = SnapshotFrame.Build(shared.World, shared.Lockstep.Turn, shared.Match);
        Expect(failures, ContainsEntity(full, blue) && ContainsEntity(full, red), "unfiltered snapshot keeps everyone");
        Expect(failures, filtered.VisionStates.Length == 24 * 24, "snapshot carries vision bitmap");

        Expect(failures, VisionDeterminismChecksum() == VisionDeterminismChecksum(), "vision deterministic");

        // 按兵种视距：侦察骑兵明显大于村民，同队仍共享揭示。
        var sightSim = new GameSim(new NavGrid(24, 24), 306);
        sightSim.SpawnUnit(5, 5, 0, UnitDefs.Scout);
        sightSim.SpawnVillager(18, 5, 0, 0.5, 20, 0.5);
        sightSim.SimulateTick();
        VisionGrid sightGrid = sightSim.VisionFor(0)!;
        Expect(failures, sightGrid.VisibleAt(5, 11), "scout cavalry sees farther than villagers");
        Expect(failures, sightGrid.VisibleAt(18, 5), "villager keeps its own tile visible");
        Expect(failures, !sightGrid.VisibleAt(18, 12), "villager sight stays short");
        Expect(failures, !sightGrid.VisibleAt(5, 13), "scout sight still has a finite radius");
        Expect(failures, VisionDeterminismChecksum() == VisionDeterminismChecksum(),
            "per-unit sight keeps checksum stable");

        // 「显示地图」档位：全图整张可见，已探索只补地形信息、不点亮敌方单位。
        var fullSim = new GameSim(
            new NavGrid(16, 16), 304, 2, 6, new MatchConfig { Visibility = VisionMode.Full });
        fullSim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        fullSim.SpawnUnit(12, 12, 1, 40, 0, 0.0, 0.0, 0.0);
        fullSim.SimulateTick();
        VisionGrid fullGrid = fullSim.VisionFor(0)!;
        Expect(failures, fullGrid.StateAt(15, 15) == VisionGrid.StateVisible,
            "full map reveals the whole map");
        Expect(failures, fullGrid.VisibleAt(12, 12), "full map keeps enemy tiles visible");

        var exploredSim = new GameSim(
            new NavGrid(16, 16), 305, 2, 6, new MatchConfig { Visibility = VisionMode.Explored });
        exploredSim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        long exploredEnemy = exploredSim.SpawnUnit(12, 12, 1, 40, 0, 0.0, 0.0, 0.0);
        exploredSim.SimulateTick();
        VisionGrid exploredGrid = exploredSim.VisionFor(0)!;
        Expect(failures, exploredGrid.StateAt(15, 15) == VisionGrid.StateExplored,
            "explored map marks distant tiles explored");
        Expect(failures, !exploredGrid.VisibleAt(15, 15),
            "explored map does not keep distant tiles visible");
        SnapshotFrame exploredView = SnapshotFrame.Build(
            exploredSim.World, exploredSim.Lockstep.Turn, exploredSim.Match, exploredGrid, 0);
        Expect(failures, !ContainsEntity(exploredView, exploredEnemy),
            "explored map still hides unseen enemy units");
    }

    /// <summary>
    /// 增量视野回归：预热后静止军团连续推进不应产生任何重新揭示；同等规模但每 tick 移动的军团
    /// 每 tick 都应重新揭示，两者开销应拉开数量级差距。
    /// </summary>
    private static void CheckVisionIncremental(List<string> failures)
    {
        var still = new GameSim(new NavGrid(48, 48), 611);
        for (int index = 0; index < 100; index++)
        {
            int cellX = 2 + (index % 10) * 3;
            int cellY = 2 + (index / 10) * 3;
            still.SpawnUnit(cellX, cellY, 0, 40, 0, 0.0, 0.0, 0.0, CombatStance.NoAttack);
        }
        AdvanceTicks(still, 10);
        long stillReveals = 0;
        for (int tick = 0; tick < 20; tick++)
        {
            still.SimulateTick();
            stillReveals += still.VisionRevealsThisTick;
        }
        Expect(failures, stillReveals == 0,
            $"static army should reveal nothing after warmup (got {stillReveals})");

        var moving = new GameSim(new NavGrid(64, 64), 612);
        var movingIds = new long[100];
        for (int index = 0; index < movingIds.Length; index++)
        {
            int cellX = 2 + (index % 10) * 3;
            int cellY = 2 + (index / 10) * 3;
            movingIds[index] = moving.SpawnUnit(
                cellX, cellY, 0, 40, 0, 0.0, 0.0, 0.0, CombatStance.NoAttack);
        }
        AdvanceTicks(moving, 5);
        long movingReveals = 0;
        for (int tick = 0; tick < 20; tick++)
        {
            for (int index = 0; index < movingIds.Length; index++)
            {
                int cellX = 2 + (index % 10) * 3 + tick;
                int cellY = 2 + (index / 10) * 3;
                SetTile(moving, movingIds[index], cellX, cellY);
            }
            moving.SimulateTick();
            movingReveals += moving.VisionRevealsThisTick;
        }
        Expect(failures, movingReveals > stillReveals * 10,
            $"moving army should re-reveal far more than static ({movingReveals} vs {stillReveals})");
    }

    private static void SetTile(GameSim sim, long id, int cellX, int cellY)
    {
        sim.World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        sim.World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
    }

    private static long VisionDeterminismChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 303);
        for (int index = 0; index < 4; index++)
        {
            sim.SpawnUnit(4, 4 + index, 0, 50, 7, 1.5, 1.5, 0.2);
            sim.SpawnUnit(18, 4 + index, 1, 50, 7, 1.5, 1.5, 0.2);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }
}
