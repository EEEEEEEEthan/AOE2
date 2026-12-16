using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>锁步回合时钟、输入前瞻与指令编解码语义。</summary>
public static partial class KernelSelfTest
{
    private static void CheckLockstep(List<string> failures)
    {
        var lockstep = new Lockstep(2, 6);
        Expect(failures,
            lockstep.Turn == 0 && lockstep.PlayerCount == 2 && lockstep.TicksPerTurn == 6,
            "lockstep exposes the fixed turn clock");
        lockstep.AdvanceTurn();
        Expect(failures, lockstep.Turn == 1, "lockstep advances without waiting for submissions");

        Expect(failures, InputTiming.LookaheadForLatency(300, 6) == 3, "300ms one way maps to three turns");
        Expect(failures, InputTiming.LookaheadForLatency(0, 6) == 1, "zero latency still looks one turn ahead");
        Expect(failures,
            InputTiming.LookaheadForLatency(5000, 6) == InputTiming.MaxLookaheadTurns,
            "lookahead clamps to the server window");
        Expect(failures,
            InputTiming.PlanTurn(7) == 7 + InputTiming.DefaultLookaheadTurns,
            "planned turn offsets the snapshot turn by the lookahead");

        long now = 0;
        var tracker = new RttTracker(() => now);
        Expect(failures,
            tracker.LookaheadFor(6, 30) == InputTiming.DefaultLookaheadTurns,
            "no RTT sample falls back to the default lookahead");
        tracker.Record(20);
        Expect(failures, tracker.LookaheadFor(6, 30) == 1,
            "low RTT keeps lookahead at one turn instead of over-advancing");
        var laggyTracker = new RttTracker(() => now);
        laggyTracker.Record(600);
        Expect(failures, laggyTracker.LookaheadFor(6, 30) > tracker.LookaheadFor(6, 30),
            "high RTT raises the lookahead above the low-latency case");
        Expect(failures,
            laggyTracker.LookaheadFor(6, 30) <= InputTiming.MaxLookaheadTurns,
            "RTT-derived lookahead stays inside the server window");
        var smoothingTracker = new RttTracker(() => now);
        smoothingTracker.Record(1000);
        smoothingTracker.Record(0);
        Expect(failures,
            smoothingTracker.SmoothedRttMilliseconds > 0
            && smoothingTracker.SmoothedRttMilliseconds < 1000,
            "RTT samples are smoothed instead of replaced");
        now += RttTracker.SampleTimeoutMilliseconds + 1;
        Expect(failures,
            laggyTracker.LookaheadFor(6, 30) == InputTiming.DefaultLookaheadTurns,
            "expired RTT sample falls back to the default lookahead");

        var original = new LockstepCommand(1, LockstepCommand.KindGather, 12, 0, 0, 30, 31);
        LockstepCommand restored = LockstepCommand.FromArray(original.ToArray());
        Expect(failures,
            restored.Player == 1 && restored.Kind == LockstepCommand.KindGather && restored.Entity == 12
            && restored.TargetEntity == 30 && restored.DropEntity == 31,
            "lockstep command roundtrip");

        var attackCommand = new LockstepCommand(1, LockstepCommand.KindAttack, 5, 0, 0, 99, -1);
        LockstepCommand restoredAttack = LockstepCommand.FromArray(attackCommand.ToArray());
        Expect(failures,
            restoredAttack.Kind == LockstepCommand.KindAttack && restoredAttack.Entity == 5
            && restoredAttack.TargetEntity == 99,
            "lockstep attack command roundtrip");

        var stanceCommand = new LockstepCommand(0, LockstepCommand.KindStance, 4, 0, 0, -1, -1, CombatStance.StandGround);
        LockstepCommand restoredStance = LockstepCommand.FromArray(stanceCommand.ToArray());
        Expect(failures,
            restoredStance.Kind == LockstepCommand.KindStance && restoredStance.Entity == 4
            && restoredStance.Stance == CombatStance.StandGround,
            "lockstep stance command roundtrip");

        Expect(failures,
            new LockstepCommand(0, LockstepCommand.KindHeal, 3, 0, 0, 8, -1).ToArray().Length == LockstepCommand.FieldCount,
            "command serialized with fixed width");
        Expect(failures, LockstepCommand.KindHeal == 5 && LockstepCommand.KindConvert == 6
            && LockstepCommand.KindPickupRelic == 7 && LockstepCommand.KindDepositRelic == 8,
            "monk command kinds stable");
        Expect(failures, LockstepCommand.KindStance == 9, "stance command kind avoids reserved ids");
        Expect(failures, LockstepCommand.KindAttackMove == 10 && LockstepCommand.KindPatrol == 11
            && LockstepCommand.KindGuard == 12 && LockstepCommand.KindFollow == 13
            && LockstepCommand.KindHold == 14 && LockstepCommand.KindSetRally == 15,
            "order command kinds stable after stance");
        Expect(failures, LockstepCommand.KindDelete == 36, "delete command kind keeps its wire number");

        var patrol = new LockstepCommand(
            0, LockstepCommand.KindPatrol, 6, 2, 3, -1, -1,
            stance: -1, cell2X: 8, cell2Y: 9, aux: 0, queue: 1);
        LockstepCommand restoredPatrol = LockstepCommand.FromArray(patrol.ToArray());
        Expect(failures,
            restoredPatrol.Kind == LockstepCommand.KindPatrol && restoredPatrol.Entity == 6
            && restoredPatrol.CellX == 2 && restoredPatrol.CellY == 3
            && restoredPatrol.Cell2X == 8 && restoredPatrol.Cell2Y == 9 && restoredPatrol.Queue == 1,
            "patrol command roundtrip keeps second endpoint");

        var frame = new CommandFrame { Player = 0, Turn = 3, Commands = new[] { patrol } };
        LockstepCommand decodedPatrol = CommandFrame.Decode(frame.Encode()).Commands[0];
        Expect(failures,
            decodedPatrol.Cell2X == 8 && decodedPatrol.Cell2Y == 9
            && decodedPatrol.Aux == 0 && decodedPatrol.Queue == 1,
            "command frame encodes patrol endpoints and queue flag");

        检查编队指令(failures);
    }

    /// <summary>
    /// 编队指令（KindFormationMove）的锁步往返与边界：Aux=阵型、DropEntity=人数、
    /// Stance=阵型序号、Queue=排队标记，两者分开保真；实体归属校验；异常人数/序号
    /// 与越界槽位不崩溃、不越界；旧版指令（Stance=-1、序号在 Queue）仍按旧语义兼容。
    /// </summary>
    private static void 检查编队指令(List<string> 失败列表)
    {
        var 编队指令 = new LockstepCommand(
            1, LockstepCommand.KindFormationMove, 20, 10, 11,
            targetEntity: -1, dropEntity: 4, stance: 3, cell2X: 0, cell2Y: 0,
            aux: FormationLayout.Box, queue: 1);
        LockstepCommand 恢复指令 = LockstepCommand.FromArray(编队指令.ToArray());
        Expect(失败列表,
            恢复指令.Kind == LockstepCommand.KindFormationMove && 恢复指令.Entity == 20
            && 恢复指令.CellX == 10 && 恢复指令.CellY == 11
            && 恢复指令.DropEntity == 4 && 恢复指令.Aux == FormationLayout.Box
            && 恢复指令.Stance == 3 && 恢复指令.Queue == 1,
            "formation move command roundtrip keeps formation, count, index and queue flag");

        var 旧版编队指令 = new LockstepCommand(
            1, LockstepCommand.KindFormationMove, 20, 10, 11,
            targetEntity: -1, dropEntity: 4, stance: -1, cell2X: 0, cell2Y: 0,
            aux: FormationLayout.Box, queue: 2);
        LockstepCommand 恢复旧版指令 = LockstepCommand.FromArray(旧版编队指令.ToArray());
        Expect(失败列表,
            恢复旧版指令.Stance == -1 && 恢复旧版指令.Queue == 2,
            "legacy formation command keeps index in Queue field");

        var 模拟 = new GameSim(new NavGrid(16, 16), 900, 2, 6);
        long 我方 = 模拟.SpawnUnit(4, 4, 0, 40, 0, 0.0, 0.0, 0.5, CombatStance.NoAttack);
        long 敌方 = 模拟.SpawnUnit(10, 10, 1, 40, 0, 0.0, 0.0, 0.5, CombatStance.NoAttack);

        Expect(失败列表,
            模拟.IsCommandAllowed(new LockstepCommand(
                0, LockstepCommand.KindFormationMove, 我方, 6, 6, -1, 1, -1, 0, 0,
                FormationLayout.Line, 0)),
            "formation command is allowed for the owning player");
        Expect(失败列表,
            !模拟.IsCommandAllowed(new LockstepCommand(
                0, LockstepCommand.KindFormationMove, 敌方, 6, 6, -1, 1, -1, 0, 0,
                FormationLayout.Line, 0)),
            "formation command rejects another player's unit");
        Expect(失败列表,
            !模拟.IsCommandAllowed(new LockstepCommand(
                0, LockstepCommand.KindFormationMove, 99999, 6, 6, -1, 1, -1, 0, 0,
                FormationLayout.Line, 0)),
            "formation command rejects a missing entity");

        foreach (var (人数, 序号) in new[] { (-5, 0), (0, 0), (3, -1), (3, 5), (1, 0) })
        {
            FormationLayout.Offset(FormationLayout.Box, 人数, 序号, out int 偏移X, out int 偏移Y);
            Expect(失败列表,
                人数 <= 0 || 序号 < 0 || 序号 >= 人数
                    ? 偏移X == 0 && 偏移Y == 0
                    : true,
                $"formation offset ignores abnormal count/index ({人数},{序号})");
        }

        long 越界单位 = 模拟.SpawnUnit(1, 1, 0, 40, 0, 0.0, 0.0, 0.5, CombatStance.NoAttack);
        bool 已接受 = 模拟.ApplyCommand(new LockstepCommand(
            0, LockstepCommand.KindFormationMove, 越界单位, 0, 0, -1, 4, -1, 0, 0,
            FormationLayout.Flank, 0));
        long 槽位X = 模拟.World.GetValue(越界单位, SimComponents.Move, SimComponents.FormationSlotX);
        long 槽位Y = 模拟.World.GetValue(越界单位, SimComponents.Move, SimComponents.FormationSlotY);
        Expect(失败列表, 已接受, "formation command with an out-of-bounds slot is still accepted");
        Expect(失败列表,
            槽位X >= 0 && 槽位Y >= 0 && 槽位X < 模拟.Grid.Width && 槽位Y < 模拟.Grid.Height,
            "out-of-bounds formation slot clamps back inside the map");
    }
}
