using System;
using System.Collections.Generic;
using System.Diagnostics;
using AoeSim;
using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>热路径整型列访问：解析一次、循环内直取，并对比字符串键开销。</summary>
public static partial class KernelSelfTest
{
    private const int BenchmarkIterations = 1_000_000;

    private const int NoCombatAllocationTicks = 300;
    private const long NoCombatTickAllocationBudget = 1150;

    private const int MovingCombatAllocationTicks = 120;
    private const long MovingCombatTickAllocationBudget = 1150;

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
