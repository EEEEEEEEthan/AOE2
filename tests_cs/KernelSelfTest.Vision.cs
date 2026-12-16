using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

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
        sightSim.生成村民(18, 5, 0, 0.5, 20, 0.5);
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
    /// 本地快照视野懒物化与版本复用：构建时不预填整张位图，静止 tick 版本不变时连续快照复用同一缓存缓冲，
    /// 视野变化或切换观察者后版本与位图随之更新，且旧位图不被原地覆盖。
    /// </summary>
    private static void CheckSnapshotVisionLazyReuse(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 1515, 2, 6);
        long scout = sim.SpawnUnit(5, 5, 0, UnitDefs.Scout, CombatStance.NoAttack);
        sim.SpawnUnit(26, 26, 1, UnitDefs.Scout, CombatStance.NoAttack);
        AdvanceTicks(sim, 5);
        VisionGrid grid = sim.VisionFor(0)!;
        long version = grid.快照版本;
        var server = new SimulationServer(sim) { ViewTeam = 0 };
        server.Step();

        SnapshotFrame first = server.Snapshot();
        Expect(failures, first.HasVision && first.视野来源 == grid && first.视野版本 == version,
            "local snapshot records vision source and version");
        Expect(failures, !first.视野位图已物化,
            "local snapshot build does not materialize the vision bitmap");
        byte[] firstStates = first.VisionStates;
        Expect(failures, SameStates(firstStates, grid.States()),
            "lazy vision bitmap matches the grid states");
        byte[] oldCopy = (byte[])firstStates.Clone();

        SnapshotFrame second = server.Snapshot();
        Expect(failures, second.视野版本 == version && ReferenceEquals(firstStates, second.VisionStates),
            "unchanged vision reuses the cached bitmap without allocating a new one");

        SnapshotFrame third = server.Snapshot();
        Expect(failures, ReferenceEquals(firstStates, third.VisionStates),
            "repeated snapshots on the same version keep sharing the cached bitmap");

        sim.World.SetValue(scout, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(14), Fixed.Half));
        sim.SimulateTick();
        Expect(failures, grid.快照版本 != version, "moving a unit changes the vision version");
        SnapshotFrame moved = server.Snapshot();
        Expect(failures, moved.视野版本 != version, "snapshot carries the new vision version");
        byte[] movedStates = moved.VisionStates;
        Expect(failures, !ReferenceEquals(movedStates, firstStates),
            "changed vision builds a fresh bitmap instead of overwriting the old one");
        Expect(failures, SameStates(movedStates, grid.States()),
            "changed vision bitmap matches the grid states");
        Expect(failures, SameStates(firstStates, oldCopy),
            "old snapshot bitmap stays intact after vision changes");

        VisionGrid other = sim.VisionFor(1)!;
        Expect(failures, other.快照版本 != grid.快照版本,
            "different observer grids never share the same vision version token");

        var delta = new SnapshotDelta();
        SnapshotFrame keyOut = delta.Build(server.Snapshot(0));
        SnapshotFrame keyDecoded = SnapshotFrame.Decode(keyOut.Encode());
        Expect(failures, keyDecoded.HasVision && keyDecoded.VisionVersion == keyOut.VisionVersion,
            "vision version survives keyframe encode/decode");
        SnapshotFrame nextOut = delta.Build(server.Snapshot(0));
        SnapshotFrame nextMerged = SnapshotFrame.Decode(nextOut.Encode()).Merge(keyDecoded);
        Expect(failures, nextMerged.VisionVersion == keyDecoded.VisionVersion
            && SameStates(nextMerged.VisionStates, keyDecoded.VisionStates),
            "unchanged vision in a delta frame keeps the previous bitmap and version after merge");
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
        long 静止处理数 = 0;
        for (int tick = 0; tick < 20; tick++)
        {
            still.SimulateTick();
            stillReveals += still.VisionRevealsThisTick;
            静止处理数 += still.每帧视野处理实体数;
        }
        Expect(failures, stillReveals == 0,
            $"static army should reveal nothing after warmup (got {stillReveals})");
        Expect(failures, 静止处理数 == 0,
            $"static army should process zero entities per tick (got {静止处理数})");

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

    /// <summary>
    /// 视野脏集完整性：静止 tick 处理量为 0；移动、改队、研究视距科技三类变化都必须进入候选集，
    /// 让静止但参数改变的实体也能刷新视野贡献。
    /// </summary>
    private static void 检查视野脏集完整性(List<string> failures)
    {
        var 模拟 = new GameSim(new NavGrid(32, 32), 613, 2, 6);
        long 侦骑 = 模拟.SpawnUnit(5, 5, 0, UnitDefs.Scout);
        long 建筑物 = 模拟.SpawnBuilding(20, 20, 0, 100);
        AdvanceTicks(模拟, 5);

        模拟.SimulateTick();
        Expect(failures, 模拟.每帧视野处理实体数 == 0,
            $"resting tick must process no entities (got {模拟.每帧视野处理实体数})");

        SetTile(模拟, 侦骑, 8, 8);
        模拟.SimulateTick();
        Expect(failures, 模拟.每帧视野处理实体数 == 1 && 模拟.VisionRevealsThisTick == 1,
            "moved unit is the only entity reprocessed");

        模拟.World.SetValue(侦骑, SimComponents.Team, SimComponents.TeamId, 1);
        模拟.SimulateTick();
        Expect(failures, 模拟.VisionRevealsThisTick == 1
            && 模拟.VisionFor(1)!.VisibleAt(8, 8),
            "team change reprocesses a static unit onto the new owner's grid");

        模拟.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTownWatch);
        模拟.SimulateTick();
        Expect(failures, 模拟.每帧视野处理实体数 > 1
            && 模拟.VisionFor(0)!.VisibleAt(20, 25),
            "sight tech research triggers a rebuild that extends building sight");
    }

    /// <summary>
    /// 快照视距回归：选择面板读取的 sight 字段须与模拟层真实视距同源——按兵种/建筑区分基础值、
    /// 叠加对应科技后随快照/编解码一致下发，无队伍实体（资源）不带视野。
    /// </summary>
    private static void CheckSnapshotSight(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 307);
        long scout = sim.SpawnUnit(4, 4, 0, UnitDefs.Scout);
        long villager = sim.生成村民(8, 4, 0, 0.5, 20, 0.5);
        long monk = sim.SpawnMonk(12, 4, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long outpost = sim.SpawnBuilding(16, 4, 0, 100);
        sim.World.SetValue(outpost, SimComponents.Building, SimComponents.BuildingType, BuildingTypes.Outpost);
        long wood = sim.SpawnResourceNode(20, 4, GameSim.ResourceWood, 100);
        sim.SimulateTick();

        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        double scoutSight = AoeSim.Fixed.ToFloat(快照实体(frame, scout).Sight);
        double villagerSight = AoeSim.Fixed.ToFloat(快照实体(frame, villager).Sight);
        double monkSight = AoeSim.Fixed.ToFloat(快照实体(frame, monk).Sight);
        double outpostSight = AoeSim.Fixed.ToFloat(快照实体(frame, outpost).Sight);
        Expect(failures, 约等于(scoutSight, UnitDefs.Get(UnitDefs.Scout).SightTiles),
            $"scout sight follows its unit def ({scoutSight})");
        Expect(failures, 约等于(villagerSight, UnitDefs.VillagerSightTiles),
            $"villager sight follows villager base ({villagerSight})");
        Expect(failures, 约等于(monkSight, UnitDefs.MonkSightTiles),
            $"monk sight follows monk base ({monkSight})");
        Expect(failures, 约等于(outpostSight, BuildingTypes.SightTiles(BuildingTypes.Outpost)),
            $"outpost sight follows building type ({outpostSight})");
        Expect(failures, 快照实体(frame, wood).Sight == 0, "resource node carries no sight");

        // 建筑视野科技（城镇瞭望）只加建筑、不加作战单位，快照值应与之一致。
        sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTownWatch);
        sim.SimulateTick();
        SnapshotFrame teched = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        double outpostTeched = AoeSim.Fixed.ToFloat(快照实体(teched, outpost).Sight);
        double scoutTeched = AoeSim.Fixed.ToFloat(快照实体(teched, scout).Sight);
        Expect(failures, 约等于(outpostTeched, BuildingTypes.SightTiles(BuildingTypes.Outpost) + 4.0),
            $"building sight includes town watch bonus ({outpostTeched})");
        Expect(failures, 约等于(scoutTeched, UnitDefs.Get(UnitDefs.Scout).SightTiles),
            "town watch does not leak into unit sight");

        // 编解码往返保留视距，联机与本地显示一致。
        SnapshotFrame decoded = SnapshotFrame.Decode(teched.Encode());
        Expect(failures, 约等于(AoeSim.Fixed.ToFloat(快照实体(decoded, outpost).Sight), outpostTeched),
            "sight survives snapshot encode/decode");
    }

    private static EntitySnapshot 快照实体(SnapshotFrame frame, long id)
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

    private static bool 约等于(double left, double right) =>
        System.Math.Abs(left - right) < 0.01;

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
