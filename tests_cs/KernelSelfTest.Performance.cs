using System;
using System.Collections.Generic;
using System.Diagnostics;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>热路径整型列访问：解析一次、循环内直取，并对比字符串键开销。</summary>
public static partial class KernelSelfTest
{
    private const int BenchmarkIterations = 1_000_000;

    private const int NoCombatAllocationTicks = 300;
    private const long NoCombatTickAllocationBudget = 1150;

    private const int MovingCombatAllocationTicks = 120;
    private const long MovingCombatTickAllocationBudget = 1150;

    private const int 大单位每方数量 = 400;
    private const int 大单位预热Tick数 = 60;
    private const int 大单位测量轮数 = 3;
    private const int 大单位每轮Tick数 = 60;
    // 预算按开发机 Release/Debug 实测（见 PR 说明）留出 CI 慢机余量，避免抖动假红，
    // 同时数量级 CPU 退化（O(n²) 索敌、每实体全量扫表、重复全图寻路）仍会越界。
    private const double 大单位每Tick耗时预算微秒 = 80_000.0;

    private const int 快照基准实体数 = 2000;
    private const int 快照基准观察者数 = 4;
    private const int 快照基准预热轮数 = 4;
    private const int 快照基准测量轮数 = 30;
    private const double 快照基准单次耗时预算微秒 = 100_000.0;
    private const long 快照基准单次分配预算字节 = 2_000_000;

    /// <summary>
    /// 无战斗场景连续推进时，每 tick 托管分配应稳定在固定预算内：
    /// 模拟内核复用死亡/击杀/弹道缓冲后不再逐 tick 新建容器，超预算即说明热路径又热分配了。
    /// </summary>
    private static void CheckSimulationTickAllocation(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 77);
        sim.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.SpawnUnit(8, 8, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        AdvanceTicks(sim, 30);
        long start = GC.GetAllocatedBytesForCurrentThread();
        AdvanceTicks(sim, NoCombatAllocationTicks);
        long perTick = (GC.GetAllocatedBytesForCurrentThread() - start) / NoCombatAllocationTicks;
        Expect(failures,
            perTick <= NoCombatTickAllocationBudget,
            $"no-combat tick allocation {perTick} exceeds {NoCombatTickAllocationBudget}");
    }

    /// <summary>
    /// 数百单位持续行进、同时另有单位贴脸交战：占位层/空间哈希每 tick 的脏集合快照应复用常驻缓冲，
    /// 每 tick 托管分配稳定在上界内，不再随脏实体数线性新分配数组。
    /// </summary>
    private static void CheckMovingCombatTickAllocation(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(80, 80), 951);
        const int marchingPerSide = 100;
        for (int index = 0; index < marchingPerSide; index++)
        {
            int column = index % 10;
            int row = index / 10;
            long left = sim.SpawnUnit(2 + column * 2, 2 + row * 2, 0, UnitDefs.Swordsman);
            long right = sim.SpawnUnit(58 + column * 2, 2 + row * 2, 1, UnitDefs.Swordsman);
            sim.IssueAttackMove(left, 70, 40);
            sim.IssueAttackMove(right, 10, 40);
        }
        const int brawlingPerSide = 20;
        for (int index = 0; index < brawlingPerSide; index++)
        {
            int column = index % 8;
            int row = index / 8;
            sim.SpawnUnit(2 + column, 60 + row, 0, 100_000, 5, 1.0, 1.0, 0.0, CombatStance.Aggressive);
            sim.SpawnUnit(11 + column, 60 + row, 1, 100_000, 5, 1.0, 1.0, 0.0, CombatStance.Aggressive);
        }
        AdvanceTicks(sim, 40);
        long start = GC.GetAllocatedBytesForCurrentThread();
        AdvanceTicks(sim, MovingCombatAllocationTicks);
        long perTick = (GC.GetAllocatedBytesForCurrentThread() - start) / MovingCombatAllocationTicks;
        Expect(failures,
            perTick <= MovingCombatTickAllocationBudget,
            $"moving-combat tick allocation {perTick} exceeds {MovingCombatTickAllocationBudget}");
    }

    /// <summary>
    /// 追击一个不断移动的目标：若按目标当前格建流场，目标每 tick 换格就会新建整图流场。
    /// 共享锚点按块量化后，整段追击只应在跨块时新建（本例 240 tick 摆动实测 4 张，旧实现为 13 张），
    /// 上界取 8 以区分修复前后；同时单位仍须真正追上目标并击杀，不能因复用锚点而停在原地。
    /// </summary>
    private static void CheckChaseFieldChurn(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(64, 64), 4242);
        long chaser = sim.SpawnUnit(20, 20, 0, 100_000, 6, 1.0, 1.0, 0.6, CombatStance.NoAttack);
        long target = sim.SpawnUnit(34, 20, 1, 1_000_000, 0, 0.0, 0.0, 0.0, CombatStance.NoAttack);
        sim.IssueAttack(chaser, target);
        long createdBefore = sim.FieldsCreatedTotal;
        const int ticks = 240;
        for (int tick = 0; tick < ticks; tick++)
        {
            // 目标沿 x 轴往返摆动，每 tick 换格：暴露「按精确目标格取流场」的抖动。
            int phase = tick % 24;
            int targetX = phase <= 12 ? 34 + phase : 46 - (phase - 12);
            sim.World.SetValue(target, SimComponents.Position, SimComponents.X, Fixed.FromInt(targetX));
            sim.World.SetValue(target, SimComponents.Position, SimComponents.Y, Fixed.FromInt(20));
            sim.SimulateTick();
        }
        long created = sim.FieldsCreatedTotal - createdBefore;
        Expect(failures,
            created <= 8,
            $"chasing a moving target rebuilt too many whole-map flow fields, created {created} over {ticks} ticks");
        int chaserX = (int)Fixed.ToInt(
            sim.World.GetValue(chaser, SimComponents.Position, SimComponents.X));
        Expect(failures, chaserX > 34, $"chaser follows the moving target, stopped at x={chaserX}");
        // 目标停下并削弱后应被追上击杀，证明共享锚点没有牺牲追击能力。
        sim.World.SetValue(target, SimComponents.Health, SimComponents.Hp, 10);
        for (int tick = 0; tick < 240; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.World.IsAlive(target), "chaser catches and kills the moving target");
    }

    /// <summary>
    /// 大单位规模的整 tick CPU 时间预算：双方各 400 单位（共 800）成阵向中线进攻、交战，
    /// 地图「显示全图」视野档位全开。先预热后分多轮计时取中位数，打印实际每 tick 微秒数并断言宽松上界。
    /// 分配量断言只守托管堆，算法级 CPU 退化（每实体全量扫科技表、O(n²) 索敌、重复全图寻路）不增分配却拖慢 tick，
    /// 由本用例兜住。阈值取宽松绝对上界以避免 CI 机器抖动假红，顺序数量级的退化仍会越界。
    /// </summary>
    private static void 检查大单位规模Tick耗时(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(120, 120),
            2026,
            playerCount: 2,
            matchConfig: new MatchConfig { Visibility = VisionMode.Full });
        const int 每排列数 = 25;
        for (int index = 0; index < 大单位每方数量; index++)
        {
            int column = index % 每排列数;
            int row = index / 每排列数;
            long 蓝方 = sim.SpawnUnit(28 + column, 22 + row, 0, 1_000_000, 1, 0.0, 1.0, 0.5);
            long 红方 = sim.SpawnUnit(70 + column, 22 + row, 1, 1_000_000, 1, 0.0, 1.0, 0.5);
            sim.IssueAttackMove(蓝方, 95, 30);
            sim.IssueAttackMove(红方, 25, 30);
        }

        AdvanceTicks(sim, 大单位预热Tick数);

        double[] 各轮微秒 = new double[大单位测量轮数];
        for (int round = 0; round < 大单位测量轮数; round++)
        {
            var watch = Stopwatch.StartNew();
            AdvanceTicks(sim, 大单位每轮Tick数);
            watch.Stop();
            各轮微秒[round] = watch.Elapsed.TotalMilliseconds * 1000.0 / 大单位每轮Tick数;
        }

        Array.Sort(各轮微秒);
        double 中位微秒 = 各轮微秒[大单位测量轮数 / 2];
        System.Console.WriteLine(
            $"[REPORT] {大单位每方数量 * 2}-unit full-vision tick: median {中位微秒:F0} us/tick "
            + $"(min {各轮微秒[0]:F0}, max {各轮微秒[大单位测量轮数 - 1]:F0})");

        Expect(failures,
            sim.Match == null || !sim.Match.Ended,
            "800-unit benchmark match stays running so every tick is actually simulated");
        Expect(failures,
            中位微秒 <= 大单位每Tick耗时预算微秒,
            $"800-unit tick median {中位微秒:F0} us exceeds {大单位每Tick耗时预算微秒:F0} us budget");
    }

    /// <summary>
    /// 快照路径：2000 实体、4 观察者，重复走「共享基座 → 按视野裁剪 → 增量编码 → 写复用缓冲」，
    /// 统计单次快照耗时与每秒托管分配，守护「不再每观察者每帧克隆整份视野/实体数组」的优化。
    /// 场景静止，实体与视野均不变化，测的是稳定状态下的生产与编码开销。
    /// </summary>
    private static void CheckSnapshotPathCost(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(128, 128),
            7331,
            playerCount: 快照基准观察者数,
            matchConfig: new MatchConfig { Visibility = VisionMode.Normal });
        for (int index = 0; index < 快照基准实体数; index++)
        {
            long team = index % 快照基准观察者数;
            int slot = index / 快照基准观察者数;
            int x = 4 + slot % 28 * 4;
            int y = 4 + slot / 28 % 28 * 4;
            long id = sim.SpawnUnit(x, y, team, 50, 0, 0.0, 0.0, 0.0);
            if (id < 0)
            {
                failures.Add("snapshot benchmark: spawn failed");
                return;
            }
        }
        AdvanceTicks(sim, 1);
        var server = new SimulationServer(sim);
        long[] teams = { 0, 1, 2, 3 };
        var deltas = new SnapshotDelta[teams.Length];
        for (int index = 0; index < deltas.Length; index++)
        {
            deltas[index] = new SnapshotDelta();
        }
        for (int round = 0; round < 快照基准预热轮数; round++)
        {
            运行一轮快照(server, teams, deltas);
        }

        long 起始分配 = GC.GetAllocatedBytesForCurrentThread();
        var watch = Stopwatch.StartNew();
        for (int round = 0; round < 快照基准测量轮数; round++)
        {
            运行一轮快照(server, teams, deltas);
        }
        watch.Stop();
        long 分配字节 = GC.GetAllocatedBytesForCurrentThread() - 起始分配;
        double 单次微秒 = watch.Elapsed.TotalMilliseconds * 1000.0 / 快照基准测量轮数;
        double 单次分配 = (double)分配字节 / 快照基准测量轮数;
        System.Console.WriteLine(
            $"[REPORT] snapshot path {快照基准实体数} entities x {快照基准观察者数} observers: "
            + $"{单次微秒:F0} us/snapshot, {单次分配:F0} B/snapshot "
            + $"({(单次分配 * 15.0 / 1024.0):F1} KB/s at 15Hz)");

        Expect(failures,
            单次微秒 <= 快照基准单次耗时预算微秒,
            $"snapshot path {单次微秒:F0} us exceeds {快照基准单次耗时预算微秒:F0} us budget");
        Expect(failures,
            单次分配 <= 快照基准单次分配预算字节,
            $"snapshot path allocates {单次分配:F0} B/snapshot, exceeds {快照基准单次分配预算字节} B budget");
    }

    private static void 运行一轮快照(SimulationServer server, long[] teams, SnapshotDelta[] deltas)
    {
        SnapshotFrame[] frames = server.SnapshotForTeams(teams);
        for (int index = 0; index < frames.Length; index++)
        {
            SnapshotFrame outgoing = deltas[index].Build(frames[index]);
            outgoing.EncodeToBuffer(out _);
        }
    }

    /// <summary>
    /// 热点系统候选集回归：场上大批无生产/研究/圣物关系的单位不应进入每 tick 候选遍历。
    /// 生产、研究、圣物三个系统只按各自组件活跃集遍历，实体访问数在单位总量扩大后保持不变。
    /// </summary>
    private static void CheckHotSystemCandidateScaling(List<string> failures)
    {
        AdvanceHotSystemScenario(120, out long smallProduction, out long smallResearch, out long smallRelic);
        AdvanceHotSystemScenario(1200, out long largeProduction, out long largeResearch, out long largeRelic);
        Expect(failures,
            largeProduction == smallProduction && largeProduction <= 2,
            $"production candidates scale with unit total: {smallProduction} -> {largeProduction}");
        Expect(failures,
            largeResearch == smallResearch && largeResearch <= 2,
            $"research candidates scale with unit total: {smallResearch} -> {largeResearch}");
        Expect(failures,
            largeRelic == smallRelic && largeRelic <= 8,
            $"relic candidates scale with unit total: {smallRelic} -> {largeRelic}");
    }

    private static void AdvanceHotSystemScenario(
        int unitCount,
        out long productionVisited,
        out long researchVisited,
        out long relicVisited)
    {
        var sim = new GameSim(new NavGrid(80, 80), 414);
        long barracks = sim.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Barracks);
        ProductionSystem.Ensure(sim.World, barracks);
        long monastery = sim.SpawnCompletedBuilding(6, 2, 0, BuildingTypes.Monastery);
        SimWorld world = sim.World;
        world.Attach(monastery, SimComponents.ResearchSlot);
        world.SetValue(monastery, SimComponents.ResearchSlot, SimComponents.ResearchKind, ResearchSystem.KindTech);
        world.SetValue(monastery, SimComponents.ResearchSlot, SimComponents.ResearchTarget, 0);
        world.SetValue(monastery, SimComponents.ResearchSlot, SimComponents.ResearchProgress, 0);
        world.SetValue(monastery, SimComponents.ResearchSlot, SimComponents.ResearchMaxProgress, 1_000_000);
        sim.SpawnRelic(10, 10);
        for (int index = 0; index < unitCount; index++)
        {
            int cellX = 12 + index % 50;
            int cellY = 12 + index / 50 % 50;
            sim.SpawnUnit(cellX, cellY, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        }
        sim.SimulateTick();
        productionVisited = ProductionSystem.上次遍历实体数;
        researchVisited = ResearchSystem.上次遍历实体数;
        relicVisited = RelicSystem.上次遍历实体数;
    }

    /// <summary>
    /// MatchSystem 每 tick 复用玩家统计与上一 tick 快照缓冲：
    /// 除分数曲线采样 tick 外，反复推进不应为玩家数组成数组分配托管内存。
    /// </summary>
    private static void CheckMatchTickPlayerBuffers(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(24, 24),
            414,
            playerCount: 4,
            matchConfig: new MatchConfig { Rules = VictoryCondition.Conquest });
        for (long team = 0; team < 4; team++)
        {
            sim.SpawnUnit(2 + (int)team * 3, 2, team, UnitDefs.Swordsman, CombatStance.NoAttack);
            sim.Progress(team);
        }
        sim.SpawnRelic(20, 20);
        SimWorld world = sim.World;
        MatchState match = sim.Match!;
        world.Tick = 1;
        for (int tick = 0; tick < 5; tick++)
        {
            MatchSystem.Step(world, match);
            world.Tick += 1;
        }
        long start = GC.GetAllocatedBytesForCurrentThread();
        for (int tick = 0; tick < 20; tick++)
        {
            MatchSystem.Step(world, match);
            world.Tick += 1;
        }
        long allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        Expect(failures,
            allocated == 0,
            $"MatchSystem allocated {allocated} B over 20 ticks for player buffers");
    }

    private static void CheckColumnBinding(List<string> failures)
    {
        var world = new SimWorld(1);
        long id = world.Spawn();
        world.Attach(id, SimComponents.Position);
        world.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.FromInt(5));
        world.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.FromInt(7));

        ComponentAccess position = world.Access(SimComponents.Position);
        int xColumn = position.Column(SimComponents.X);
        int yColumn = position.Column(SimComponents.Y);
        Expect(failures, xColumn >= 0 && yColumn >= 0, "known columns resolve to ids");
        Expect(failures, position.Get(id, xColumn) == Fixed.FromInt(5), "int access reads x column");
        Expect(failures, position.Get(id, yColumn) == Fixed.FromInt(7), "int access reads y column");
        Expect(failures, position.Get(id, xColumn) == world.GetValue(id, SimComponents.Position, SimComponents.X), "int access matches string access");
        int unsetColumn = position.Column(SimComponents.Meat);
        Expect(failures, unsetColumn < 0, "declared but unwritten column resolves to -1");
        Expect(failures, position.Get(id, unsetColumn) == 0, "unwritten column int read returns 0");

        int freshColumn = position.ColumnForWrite("regression_fresh_column");
        Expect(failures, freshColumn >= 0, "ColumnForWrite creates a missing column");
        position.Set(id, freshColumn, 42);
        Expect(failures, position.Get(id, freshColumn) == 42, "first write to a freshly created column round-trips");
#if DEBUG
        bool getThrew = false;
        try
        {
            world.GetValue(id, SimComponents.Position, "no_such_column");
        }
        catch (InvalidOperationException)
        {
            getThrew = true;
        }
        Expect(failures, getThrew, "unknown column string read throws in debug");
#endif

        long stringValue = 0;
        long intValue = 0;
        for (int index = 0; index < 10_000; index++)
        {
            stringValue += world.GetValue(id, SimComponents.Position, SimComponents.X);
            intValue += position.Get(id, xColumn);
        }
        var watch = Stopwatch.StartNew();
        for (int index = 0; index < BenchmarkIterations; index++)
        {
            stringValue += world.GetValue(id, SimComponents.Position, SimComponents.X);
        }
        watch.Stop();
        long stringTicks = watch.ElapsedTicks;
        watch.Restart();
        for (int index = 0; index < BenchmarkIterations; index++)
        {
            intValue += position.Get(id, xColumn);
        }
        watch.Stop();
        long intTicks = watch.ElapsedTicks;
        Expect(failures, intValue == stringValue, "benchmark reads same values");
        Expect(failures, intTicks <= stringTicks, "int column access no slower than string");

        // 交替访问不同组件/列：真实系统内层循环会在多个列之间来回切换，
        // 只测同一个 Position.X 列会恒定命中单槽缓存，掩盖交替访问的字典回落开销。
        world.Attach(id, SimComponents.Move);
        world.SetValue(id, SimComponents.Move, SimComponents.TargetX, 3);
        world.SetValue(id, SimComponents.Move, SimComponents.TargetY, 4);
        world.SetValue(id, SimComponents.Move, SimComponents.Speed, 5);
        ComponentAccess move = world.Access(SimComponents.Move);
        int moveYColumn = move.Column(SimComponents.TargetY);
        int moveSpeedColumn = move.Column(SimComponents.Speed);
        long alternateStringValue = 0;
        long alternateIntValue = 0;
        for (int index = 0; index < 10_000; index++)
        {
            alternateStringValue += world.GetValue(id, SimComponents.Position, SimComponents.X);
            alternateStringValue += world.GetValue(id, SimComponents.Move, SimComponents.TargetY);
            alternateStringValue += world.GetValue(id, SimComponents.Position, SimComponents.Y);
            alternateStringValue += world.GetValue(id, SimComponents.Move, SimComponents.Speed);
            alternateIntValue += position.Get(id, xColumn);
            alternateIntValue += move.Get(id, moveYColumn);
            alternateIntValue += position.Get(id, yColumn);
            alternateIntValue += move.Get(id, moveSpeedColumn);
        }
        watch.Restart();
        for (int index = 0; index < BenchmarkIterations; index++)
        {
            alternateStringValue += world.GetValue(id, SimComponents.Position, SimComponents.X);
            alternateStringValue += world.GetValue(id, SimComponents.Move, SimComponents.TargetY);
            alternateStringValue += world.GetValue(id, SimComponents.Position, SimComponents.Y);
            alternateStringValue += world.GetValue(id, SimComponents.Move, SimComponents.Speed);
        }
        watch.Stop();
        long alternateStringTicks = watch.ElapsedTicks;
        watch.Restart();
        for (int index = 0; index < BenchmarkIterations; index++)
        {
            alternateIntValue += position.Get(id, xColumn);
            alternateIntValue += move.Get(id, moveYColumn);
            alternateIntValue += position.Get(id, yColumn);
            alternateIntValue += move.Get(id, moveSpeedColumn);
        }
        watch.Stop();
        long alternateIntTicks = watch.ElapsedTicks;
        Expect(failures, alternateIntValue == alternateStringValue, "alternating access reads same values");
        Expect(failures, alternateIntTicks <= alternateStringTicks, "alternating int access no slower than string");
    }
}
