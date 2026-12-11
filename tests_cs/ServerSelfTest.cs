using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 服务器权威自测：多连接各拿自己的 observer team 与视野快照；连接身份绑定覆盖客户端自报玩家；
/// 越权指令被拒绝；锁步按回合边界应用指令并推进回合号。
/// </summary>
public static class ServerSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckCommandAuthority(failures);
        CheckEntitySnapshotColumns(failures);
        CheckConnectionBinding(failures);
        CheckLockstepTurns(failures);
        CheckHighLatencyCommands(failures);
        CheckRttLookahead(failures);
        CheckLatencyBroadcast(failures);
        CheckLocalServerParity(failures);
        CheckMultiClient(failures);
        CheckDeltaSnapshots(failures);
        CheckSnapshotDownrate(failures);
        CheckObserverSnapshotBuild(failures);
        CheckSharedSnapshotBase(failures);
        CheckLocalSnapshotBufferReuse(failures);
        CheckSocialRelay(failures);
        CheckTickPacerCatchUp(failures);
        return failures;
    }

    /// <summary>
    /// 快照字段契约表自检：掩码位、构造序、投影键各自必须是 0..53 的一个排列，
    /// 线上序列按掩码位升序排列，保证编码/解码/投影共用的字段清单无重复、无遗漏。
    /// </summary>
    private static void CheckEntitySnapshotColumns(List<string> failures)
    {
        Expect(failures, 实体快照列.全部.Length == 实体快照列.字段数,
            $"entity snapshot columns: expected {实体快照列.字段数}, got {实体快照列.全部.Length}");
        var 掩码位 = new bool[实体快照列.字段数];
        var 构造序 = new bool[实体快照列.字段数];
        var 投影键 = new HashSet<string>();
        foreach (实体快照列.列定义 列 in 实体快照列.全部)
        {
            bool 掩码合法 = 列.掩码位 >= 0 && 列.掩码位 < 实体快照列.字段数 && !掩码位[列.掩码位];
            Expect(failures, 掩码合法, $"entity snapshot columns: duplicate or invalid mask bit {列.掩码位}");
            if (掩码合法)
            {
                掩码位[列.掩码位] = true;
            }
            bool 构造合法 = 列.构造序 >= 0 && 列.构造序 < 实体快照列.字段数 && !构造序[列.构造序];
            Expect(failures, 构造合法, $"entity snapshot columns: duplicate or invalid constructor slot {列.构造序}");
            if (构造合法)
            {
                构造序[列.构造序] = true;
            }
            Expect(failures, !string.IsNullOrEmpty(列.投影键), "entity snapshot columns: empty projection key");
            Expect(failures, 投影键.Add(列.投影键), $"entity snapshot columns: duplicate projection key {列.投影键}");
        }
        int 上一掩码 = -1;
        foreach (实体快照列.列定义 列 in 实体快照列.线上序列)
        {
            Expect(failures, 列.掩码位 > 上一掩码, "entity snapshot columns: wire order must be ascending by mask bit");
            上一掩码 = 列.掩码位;
        }
    }


    /// <summary>
    /// 固定节拍调度：单 tick 超时后应连续补跑追上墙钟，欠账不丢；落后超过单轮上限时只补跑上限并记入漂移。
    /// </summary>
    private static void CheckTickPacerCatchUp(List<string> failures)
    {
        long 假时钟 = 0;
        var 调度器 = new 固定节拍调度器(() => 假时钟, 33, 5);
        int 共推进tick = 0;
        假时钟 = 33;
        共推进tick += 调度器.取本轮应推进tick数();
        假时钟 = 66;
        共推进tick += 调度器.取本轮应推进tick数();
        假时钟 = 166;
        共推进tick += 调度器.取本轮应推进tick数();
        假时钟 = 198;
        共推进tick += 调度器.取本轮应推进tick数();
        Expect(failures, 共推进tick == 6,
            $"tick pacer: overrun tick should catch up to wall clock, got {共推进tick} ticks at 198ms");
        Expect(failures, 调度器.累计丢弃漂移毫秒 == 0,
            "tick pacer: transient overrun within cap must not drop debt");

        long 卡顿时钟 = 0;
        var 卡顿调度器 = new 固定节拍调度器(() => 卡顿时钟, 33, 5);
        卡顿时钟 = 100000;
        int 卡顿首轮 = 卡顿调度器.取本轮应推进tick数();
        int 卡顿次轮 = 卡顿调度器.取本轮应推进tick数();
        Expect(failures, 卡顿首轮 == 5,
            $"tick pacer: catch-up must cap at max per round, got {卡顿首轮}");
        Expect(failures, 卡顿次轮 == 0,
            "tick pacer: after dropping debt the next round should wait instead of bursting again");
        Expect(failures, 卡顿调度器.累计丢弃漂移毫秒 > 0,
            "tick pacer: dropped debt should be recorded as drift");
    }

    /// <summary>
    /// 社交中继：全体聊天广播到所有其他连接，队伍聊天与地图信号只到同队；
    /// 发送方自己的回显由客户端负责，服务器不回传，避免重复。
    /// </summary>
    private static void CheckSocialRelay(List<string> failures)
    {
        long[] teams = { 0, 0, 1 };
        var sim = MapSetup.BuildGeneratedMatch(
            MapType.Arabia, 4242, 3, 6, MatchConfig.Standard, null, teams);
        var server = new 专用服务器(0, sim, 60);
        var first = new 远程客户端();
        var teammate = new 远程客户端();
        var outsider = new 远程客户端();
        server.Start();
        try
        {
            first.Connect("127.0.0.1", server.Port);
            teammate.Connect("127.0.0.1", server.Port);
            outsider.Connect("127.0.0.1", server.Port);
            Expect(failures,
                first.ViewerTeam == 0 && teammate.ViewerTeam == 1 && outsider.ViewerTeam == 2,
                "social: three seats assigned in join order");

            first.发送聊天(new 聊天帧 { 频道 = 社交频道.全体, 正文 = "全体你好" });
            first.发送聊天(new 聊天帧 { 频道 = 社交频道.队伍, 正文 = "队伍你好" });
            first.发送地图信号(new 地图信号帧 { 格子X = 7, 格子Y = 9 });

            var teammateChats = new List<聊天帧>();
            var outsiderChats = new List<聊天帧>();
            var teammateSignals = new List<地图信号帧>();
            var outsiderSignals = new List<地图信号帧>();
            long deadline = System.Environment.TickCount64 + 3000;
            while (System.Environment.TickCount64 < deadline
                && (teammateChats.Count < 2 || outsiderChats.Count < 1 || teammateSignals.Count < 1))
            {
                first.Poll();
                teammate.Poll();
                outsider.Poll();
                DrainChat(teammate, teammateChats);
                DrainChat(outsider, outsiderChats);
                DrainSignal(teammate, teammateSignals);
                DrainSignal(outsider, outsiderSignals);
                Thread.Sleep(3);
            }

            Expect(failures, teammateChats.Count == 2,
                "social: teammate receives both all and team chat");
            Expect(failures, outsiderChats.Count == 1 && outsiderChats[0].正文 == "全体你好",
                "social: outsider only receives all chat");
            Expect(failures,
                teammateChats.Exists(frame => frame.正文 == "队伍你好")
                && !outsiderChats.Exists(frame => frame.正文 == "队伍你好"),
                "social: team chat never reaches the outsider");
            Expect(failures,
                teammateSignals.Count == 1 && teammateSignals[0].格子X == 7 && teammateSignals[0].格子Y == 9,
                "social: teammate receives the map signal");
            Expect(failures, outsiderSignals.Count == 0,
                "social: outsider receives no map signal");
        }
        catch (System.Exception error)
        {
            failures.Add($"social relay threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            first.Disconnect();
            teammate.Disconnect();
            outsider.Disconnect();
            server.Stop();
        }
    }

    private static void DrainChat(远程客户端 client, List<聊天帧> sink)
    {
        聊天帧? frame = client.取出聊天();
        while (frame != null)
        {
            sink.Add(frame);
            frame = client.取出聊天();
        }
    }

    private static void DrainSignal(远程客户端 client, List<地图信号帧> sink)
    {
        地图信号帧? frame = client.取出地图信号();
        while (frame != null)
        {
            sink.Add(frame);
            frame = client.取出地图信号();
        }
    }

    /// <summary>
    /// 千单位场景：关键帧后只下发变化实体与字段，客户端合并结果必须与全量快照逐实体一致，
    /// 且总字节数显著低于每 tick 全量编码。
    /// </summary>
    private static void CheckDeltaSnapshots(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(48, 48), 4242, 2, 2);
        var ids = new List<long>();
        for (int index = 0; index < 1000; index++)
        {
            long id = sim.SpawnUnit(2 + index % 44, 2 + index / 44 % 44, 0, 50, 0, 0.0, 0.0, 0.0);
            if (id < 0)
            {
                failures.Add("delta snapshot: spawn failed");
                return;
            }
            ids.Add(id);
        }

        var delta = new SnapshotDelta();
        SnapshotFrame? merged = null;
        SnapshotFrame? keyframe = null;
        long fullBytes = 0;
        long deltaBytes = 0;
        bool mismatch = false;
        for (int tick = 0; tick < 20; tick++)
        {
            SnapshotFrame full = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
            SnapshotFrame outgoing = delta.Build(full);
            fullBytes += full.Encode().Length;
            byte[] encoded = outgoing.Encode();
            deltaBytes += encoded.Length;
            SnapshotFrame decoded = SnapshotFrame.Decode(encoded, merged);
            merged = decoded.Delta && merged != null ? decoded.Merge(merged) : decoded;
            if (keyframe == null)
            {
                keyframe = outgoing;
            }
            mismatch |= !SameEntities(full, merged);
            for (int index = 0; index < ids.Count; index++)
            {
                long x = sim.World.GetValue(ids[index], SimComponents.Position, SimComponents.X);
                sim.World.SetValue(ids[index], SimComponents.Position, SimComponents.X, x + Fixed.FromInt(1));
            }
        }
        Expect(failures, keyframe != null && !keyframe.Delta, "delta snapshot: first frame is a keyframe");
        Expect(failures, !mismatch, "delta snapshot: merged client state matches full snapshot every tick");
        Expect(failures, deltaBytes * 2 < fullBytes,
            $"delta snapshot: bandwidth {deltaBytes} should be far below full {fullBytes}");
        double deltaPerFrame = deltaBytes / 20.0;
        double fullPerFrame = fullBytes / 20.0;
        System.Console.WriteLine(
            $"[REPORT] bandwidth per client: full {fullPerFrame:F0} B/frame; delta {deltaPerFrame:F0} B/frame; "
            + $"30Hz {deltaPerFrame * 30 / 1024:F1} KB/s; 15Hz {deltaPerFrame * 15 / 1024:F1} KB/s");
    }

    private static bool SameEntities(SnapshotFrame full, SnapshotFrame merged)
    {
        if (full.Entities.Length != merged.Entities.Length)
        {
            return false;
        }
        var map = new System.Collections.Generic.Dictionary<long, EntitySnapshot>(merged.Entities.Length);
        foreach (EntitySnapshot entity in merged.Entities)
        {
            map[entity.Id] = entity;
        }
        foreach (EntitySnapshot entity in full.Entities)
        {
            if (!map.TryGetValue(entity.Id, out EntitySnapshot candidate) || !candidate.相同于(entity))
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 快照降频：模拟 120Hz 下每 3 tick 才发一次快照，客户端仍持续收到快照并推进 tick，
    /// 但收到的帧数明显少于模拟 tick 数。
    /// </summary>
    private static void CheckSnapshotDownrate(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 930, 2, 6);
        sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.5);
        sim.SpawnUnit(12, 12, 1, 50, 0, 0.0, 0.0, 0.5);
        var server = new 专用服务器(0, sim, 120, 3);
        var client = new 远程客户端();
        server.Start();
        try
        {
            client.Connect("127.0.0.1", server.Port);
            long deadline = System.Environment.TickCount64 + 5000;
            while ((client.State.Latest == null || client.State.Latest.Tick < 90)
                && System.Environment.TickCount64 < deadline)
            {
                client.Poll();
                Thread.Sleep(2);
            }
            SnapshotFrame? latest = client.State.Latest;
            Expect(failures, server.SnapshotIntervalTicks == 3, "snapshot interval is configurable");
            Expect(failures, latest != null && latest.Tick >= 90,
                "downrated snapshots still advance the simulation");
            if (latest != null)
            {
                Expect(failures, client.SnapshotFrames >= 4, "downrated snapshots keep arriving");
                Expect(failures, client.SnapshotFrames <= latest.Tick / 2 + 2,
                    $"snapshot frames {client.SnapshotFrames} should be well below ticks {latest.Tick}");
            }
        }
        catch (System.Exception error)
        {
            failures.Add($"snapshot downrate threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            client.Disconnect();
            server.Stop();
        }
    }

    /// <summary>
    /// 逐观察者快照构建：各队伍直接构建的实体集合必须与全量快照按视野筛选的参考一致，
    /// 重复构建逐字节相同（确定性），同时输出 2 观察者单 tick CPU 数据。
    /// </summary>
    private static void CheckObserverSnapshotBuild(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(48, 48), 931, 2, 2);
        for (int index = 0; index < 600; index++)
        {
            sim.SpawnUnit(2 + index % 44, 2 + index / 44 % 44, index % 2, 50, 0, 0.0, 0.0, 0.0);
        }
        var server = new SimulationServer(sim);
        server.Step();

        SnapshotFrame full = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        for (long team = 0; team < 2; team++)
        {
            SnapshotFrame direct = server.Snapshot(team);
            VisionGrid? vision = sim.VisionFor(team);
            var expected = new HashSet<long>();
            foreach (EntitySnapshot entity in full.Entities)
            {
                if (vision == null || SnapshotFrame.ShouldInclude(sim.World, entity.Id, vision, team))
                {
                    expected.Add(entity.Id);
                }
            }
            var actual = new HashSet<long>();
            foreach (EntitySnapshot entity in direct.Entities)
            {
                actual.Add(entity.Id);
            }
            Expect(failures, actual.SetEquals(expected),
                $"direct snapshot includes exactly the explored/visible entities for team {team}");
            Expect(failures, vision == null || SameBytes(direct.VisionStates, vision.States()),
                $"direct snapshot keeps team {team} vision bitmap");

            SnapshotFrame again = server.Snapshot(team);
            Expect(failures, SameEntities(direct, again),
                $"direct snapshot is deterministic for team {team}");
            Expect(failures, SameBytes(direct.VisionStates, again.VisionStates),
                $"direct snapshot vision bitmap is deterministic for team {team}");
        }

        const int iterations = 30;
        server.Snapshot(0);
        server.Snapshot(1);
        var watch = Stopwatch.StartNew();
        for (int index = 0; index < iterations; index++)
        {
            server.Snapshot(0);
            server.Snapshot(1);
        }
        watch.Stop();
        double directMicros = watch.Elapsed.TotalMilliseconds * 1000.0 / iterations;
        System.Console.WriteLine(
            $"[REPORT] 2 observers direct snapshot build per tick: {directMicros:F0} us");
        Expect(failures, directMicros < 50_000.0,
            "per-observer snapshot build stays within a sane CPU bound");
    }

    /// <summary>
    /// 同一 tick 多观察者共享基座：Players/PlayerTeams/PlayerRelations/History 数组应被各观察者帧复用
    /// （证明世界与共享数据只构建一次），且按视野裁剪出的实体集合与逐观察者直接构建一致。
    /// </summary>
    private static void CheckSharedSnapshotBase(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(48, 48), 445, 2, 2);
        for (int index = 0; index < 600; index++)
        {
            sim.SpawnUnit(2 + index % 44, 2 + index / 44 % 44, index % 2, 50, 0, 0.0, 0.0, 0.0);
        }
        var server = new SimulationServer(sim);
        server.Step();

        long[] teams = { 0, 1 };
        SnapshotFrame[] frames = server.SnapshotForTeams(teams);
        Expect(failures, frames.Length == 2, "shared base returns one frame per observer");
        Expect(failures, ReferenceEquals(frames[0].Players, frames[1].Players),
            "same tick observers reuse the shared Players projection");
        Expect(failures, ReferenceEquals(frames[0].PlayerTeams, frames[1].PlayerTeams),
            "same tick observers reuse the shared PlayerTeams array");
        Expect(failures, ReferenceEquals(frames[0].PlayerRelations, frames[1].PlayerRelations),
            "same tick observers reuse the shared PlayerRelations array");
        Expect(failures, ReferenceEquals(frames[0].HistoryTicks, frames[1].HistoryTicks),
            "same tick observers reuse the shared history samples");
        Expect(failures, !ReferenceEquals(frames[0].Entities, frames[1].Entities),
            "each observer still gets its own trimmed entity list");

        for (long team = 0; team < 2; team++)
        {
            SnapshotFrame direct = server.Snapshot(team);
            Expect(failures, SameEntities(frames[team], direct),
                $"shared base trim matches direct build for team {team}");
            VisionGrid? vision = sim.VisionFor(team);
            Expect(failures, vision == null || SameBytes(frames[team].VisionStates, vision.States()),
                $"shared base keeps team {team} vision bitmap");
        }
    }

    /// <summary>
    /// 单机/本地热路径：参数化 Snapshot() 复用单观察者实体缓冲，稳态下两次构建返回同一数组，
    /// 且内容与独立全量构建逐实体一致；多观察者快照仍各自持有独立实体数组。
    /// </summary>
    private static void CheckLocalSnapshotBufferReuse(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 778, 2, 2);
        for (int index = 0; index < 400; index++)
        {
            sim.SpawnUnit(2 + index % 28, 2 + index / 28 % 28, index % 2, 50, 0, 0.0, 0.0, 0.0);
        }
        var server = new SimulationServer(sim) { ViewTeam = -1 };
        server.Step();

        SnapshotFrame first = server.Snapshot();
        SnapshotFrame second = server.Snapshot();
        Expect(failures, ReferenceEquals(first.Entities, second.Entities),
            "local snapshot reuses the single-observer entity buffer between frames");

        SnapshotFrame fresh = SnapshotFrame.Build(
            sim.World, sim.Lockstep.Turn, sim.Match, sim.VisionFor(server.ViewTeam), server.ViewTeam);
        Expect(failures, SameEntities(first, fresh),
            "reused local snapshot matches an independent full build");

        SnapshotFrame[] byTeam = server.SnapshotForTeams(new long[] { 0, 1 });
        Expect(failures, !ReferenceEquals(byTeam[0].Entities, server.Snapshot().Entities),
            "multi-observer frames keep their own entity arrays apart from the local buffer");
    }

    private static void CheckCommandAuthority(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 707, 2, 2);
        long blue = sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.5);
        long red = sim.SpawnUnit(12, 12, 1, 50, 0, 0.0, 0.0, 0.5);
        long checksum = sim.Checksum();

        var forbidden = new LockstepCommand(0, LockstepCommand.KindMove, red, 8, 8);
        Expect(failures, !sim.ApplyCommand(forbidden), "command targeting opponent unit is rejected");
        Expect(failures, sim.Checksum() == checksum, "rejected command leaves world checksum unchanged");

        long startX = PositionX(sim, blue);
        long startY = PositionY(sim, blue);
        long redStartX = PositionX(sim, red);
        long redStartY = PositionY(sim, red);
        var own = new LockstepCommand(0, LockstepCommand.KindMove, blue, 6, 6);
        Expect(failures, sim.ApplyCommand(own), "command targeting own unit is accepted");
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            PositionX(sim, blue) != startX || PositionY(sim, blue) != startY,
            "accepted move command takes effect");
        Expect(failures, PositionX(sim, red) == redStartX && PositionY(sim, red) == redStartY,
            "opponent unit never moved from a rejected command");
    }

    private static void CheckConnectionBinding(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 708, 2, 4);
        long blue = sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.5);
        long red = sim.SpawnUnit(12, 12, 1, 50, 0, 0.0, 0.0, 0.5);
        var server = new SimulationServer(sim);
        var frame = new CommandFrame
        {
            // 客户端自报为对手玩家 1，服务器必须用连接对应的 team 0 覆盖它。
            Player = 1,
            Turn = server.Turn,
            Commands = new[]
            {
                new LockstepCommand(1, LockstepCommand.KindMove, blue, 6, 6),
                new LockstepCommand(1, LockstepCommand.KindMove, red, 8, 8),
            },
        };
        server.Enqueue(frame, 0);
        Expect(failures, server.AcceptedCommands == 1, "source player overwrites self-reported player");
        Expect(failures, server.RejectedCommands == 1, "opponent unit command rejected at enqueue");

        long blueX = PositionX(sim, blue);
        long blueY = PositionY(sim, blue);
        long redX = PositionX(sim, red);
        long redY = PositionY(sim, red);
        for (int tick = 0; tick < 10; tick++)
        {
            server.Step();
        }
        Expect(failures, PositionX(sim, blue) != blueX || PositionY(sim, blue) != blueY,
            "bound own command still takes effect");
        Expect(failures, PositionX(sim, red) == redX && PositionY(sim, red) == redY,
            "spoofed command cannot move the opponent unit");
    }

    private static void CheckLockstepTurns(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 709, 2, 3);
        long unit = sim.SpawnUnit(2, 2, 0, 50, 0, 0.0, 0.0, 0.0);
        var server = new SimulationServer(sim);
        Expect(failures, server.Turn == 0, "lockstep turn starts at zero");

        var frame = new CommandFrame
        {
            Player = 0,
            Turn = server.Turn,
            Commands = new[] { new LockstepCommand(0, LockstepCommand.KindMove, unit, 8, 8) },
        };
        server.Enqueue(frame, 0);
        server.Step();
        Expect(failures, server.Turn == 0, "turn does not advance before ticksPerTurn ticks");
        server.Step();
        server.Step();
        Expect(failures, server.Turn == 1, "turn advances at the fixed tick boundary");

        long rejected = server.RejectedCommands;
        var stale = new CommandFrame
        {
            Player = 0,
            Turn = 0,
            Commands = new[] { new LockstepCommand(0, LockstepCommand.KindMove, unit, 1, 1) },
        };
        server.Enqueue(stale, 0);
        Expect(failures, server.RejectedCommands == rejected + 1, "stale turn frame is rejected");

        long accepted = server.AcceptedCommands;
        var future = new CommandFrame
        {
            Player = 0,
            Turn = server.Turn + 2,
            Commands = new[] { new LockstepCommand(0, LockstepCommand.KindMove, unit, 5, 5) },
        };
        server.Enqueue(future, 0);
        Expect(failures, server.AcceptedCommands == accepted + 1, "future turn frame is queued");
    }

    /// <summary>
    /// 单向延迟回归：客户端按快照回合加提前量提交，帧延迟到达服务器后仍落在未来回合，
    /// 指令被接受并生效，不会因回合已过被静默丢弃。
    /// </summary>
    private static void CheckHighLatencyCommands(List<string> failures)
    {
        const int ticksPerSecond = 30;
        const int oneWayMs = 300;
        int travelTicks = oneWayMs * ticksPerSecond / 1000;
        int ticksPerTurn = 6;
        var sim = new GameSim(new NavGrid(24, 24), 910, 2, ticksPerTurn);
        long unit = sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.5);
        var server = new SimulationServer(sim);
        long startX = PositionX(sim, unit);
        long startY = PositionY(sim, unit);

        var pending = new Queue<(long DeliverTick, CommandFrame Frame)>();
        bool sent = false;
        long plannedTurn = -1;
        long turnAtDelivery = -1;
        for (int tick = 0; tick < 90; tick++)
        {
            while (pending.Count > 0 && pending.Peek().DeliverTick <= tick)
            {
                turnAtDelivery = server.Turn;
                server.Enqueue(pending.Dequeue().Frame, 0);
            }
            if (!sent)
            {
                plannedTurn = InputTiming.PlanTurn(server.Turn, InputTiming.DefaultLookaheadTurns);
                pending.Enqueue((tick + travelTicks, new CommandFrame
                {
                    Player = 0,
                    Turn = plannedTurn,
                    Commands = new[] { new LockstepCommand(0, LockstepCommand.KindMove, unit, 14, 14) },
                }));
                sent = true;
            }
            server.Step();
        }

        Expect(failures, server.AcceptedCommands == 1, "delayed command is accepted, not silently dropped");
        Expect(failures, server.RejectedCommands == 0, "300ms delay adds no rejected command");
        Expect(failures, plannedTurn > turnAtDelivery, "planned turn stays ahead of the server after 300ms");
        Expect(failures,
            plannedTurn <= turnAtDelivery + InputTiming.MaxLookaheadTurns,
            "planned turn stays inside the server lookahead window");
        Expect(failures,
            PositionX(sim, unit) != startX || PositionY(sim, unit) != startY,
            "delayed command takes effect within a bounded number of turns");
    }

    /// <summary>
    /// RTT 采样链路：客户端定期 ping，服务器经写锁回 echo，客户端据回显算出往返并据此换算提前量；
    /// 环回延迟接近 0，换算出的提前量应落在窗口内而不是固定默认值。
    /// </summary>
    private static void CheckRttLookahead(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 950, 2, 6);
        sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.5);
        sim.SpawnUnit(12, 12, 1, 50, 0, 0.0, 0.0, 0.5);
        var server = new 专用服务器(0, sim, 30);
        var client = new 远程客户端();
        server.Start();
        try
        {
            client.Connect("127.0.0.1", server.Port);
            Expect(failures, client.TicksPerTurn == 6 && client.TicksPerSecond == 30,
                "handshake carries the match pace for lookahead math");

            long deadline = System.Environment.TickCount64 + 3000;
            while (client.RttSampleCount == 0 && System.Environment.TickCount64 < deadline)
            {
                client.Poll();
                Thread.Sleep(5);
            }
            Expect(failures, client.RttSampleCount > 0, "ping is echoed and yields an RTT sample");
            if (client.RttSampleCount > 0)
            {
                int oneWayMilliseconds = (int)System.Math.Round(client.SmoothedRttMilliseconds / 2.0);
                Expect(failures,
                    client.LookaheadTurns == InputTiming.LookaheadForLatency(oneWayMilliseconds, 6, 30),
                    "measured RTT drives the lookahead conversion");
                Expect(failures,
                    client.LookaheadTurns >= 1 && client.LookaheadTurns <= InputTiming.MaxLookaheadTurns,
                    "RTT-derived lookahead stays inside the server window");
            }
        }
        catch (System.Exception error)
        {
            failures.Add($"rtt lookahead threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            client.Disconnect();
            server.Stop();
        }
    }

    /// <summary>
    /// 延迟广播链路：大厅里两条连接各自上报平滑 RTT 后，服务器把逐座位延迟与在线状态
    /// 广播给所有客户端，界面据此显示每位玩家的 ping。
    /// </summary>
    private static void CheckLatencyBroadcast(List<string> failures)
    {
        var server = new 专用服务器(0, new LobbyRules(), 30);
        var first = new 远程客户端();
        var second = new 远程客户端();
        server.Start();
        try
        {
            first.ConnectLobby("127.0.0.1", server.Port);
            first.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "甲" });
            second.ConnectLobby("127.0.0.1", server.Port);
            second.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "乙" });

            long deadline = System.Environment.TickCount64 + 5000;
            var entries = System.Array.Empty<延迟帧.条目>();
            while (System.Environment.TickCount64 < deadline)
            {
                first.Poll();
                second.Poll();
                entries = first.延迟条目;
                bool listsBoth = System.Array.Exists(entries, entry => entry.座位 == 0)
                    && System.Array.Exists(entries, entry => entry.座位 == 1);
                bool sampled = System.Array.Exists(
                    entries, entry => entry.往返毫秒 >= 0 && entry.在线);
                if (listsBoth && sampled)
                {
                    break;
                }
                Thread.Sleep(5);
            }

            Expect(failures, System.Array.Exists(entries, entry => entry.座位 == 0),
                "latency broadcast lists the first seat");
            Expect(failures, System.Array.Exists(entries, entry => entry.座位 == 1),
                "latency broadcast lists the second seat");
            Expect(failures, System.Array.Exists(
                entries, entry => entry.往返毫秒 >= 0 && entry.在线),
                "latency broadcast carries a measured RTT marked online");
        }
        catch (System.Exception error)
        {
            failures.Add($"latency broadcast threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            first.Disconnect();
            second.Disconnect();
            server.Stop();
        }
    }

    /// <summary>本机直推与经服务器回合边界应用走同一套推进语义，得到相同校验和。</summary>
    private static void CheckLocalServerParity(List<string> failures)
    {
        Expect(failures, LocalParityChecksum(viaServer: false) == LocalParityChecksum(viaServer: true),
            "local and server-driven advance produce the same checksum");
    }

    private static long LocalParityChecksum(bool viaServer)
    {
        var sim = new GameSim(new NavGrid(24, 24), 911, 2, 6);
        long blue = sim.SpawnUnit(3, 3, 0, 50, 0, 0.0, 0.0, 0.2);
        long red = sim.SpawnUnit(3, 16, 1, 50, 0, 0.0, 0.0, 0.2);
        var commands = new[]
        {
            new LockstepCommand(0, LockstepCommand.KindMove, blue, 8, 10),
            new LockstepCommand(1, LockstepCommand.KindMove, red, 8, 9),
        };
        if (viaServer)
        {
            var server = new SimulationServer(sim);
            server.Enqueue(commands);
            for (int tick = 0; tick < 60; tick++)
            {
                server.Step();
            }
        }
        else
        {
            foreach (LockstepCommand command in commands)
            {
                sim.ApplyCommand(command);
            }
            for (int tick = 0; tick < 60; tick++)
            {
                sim.SimulateTick();
            }
        }
        return sim.Checksum();
    }

    private static void CheckMultiClient(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 909, 2, 6);
        long blue = sim.SpawnUnit(4, 4, 0, 50, 0, 0.0, 0.0, 0.0);
        long red = sim.SpawnUnit(19, 19, 1, 50, 0, 0.0, 0.0, 0.0);

        var server = new 专用服务器(0, sim, 60);
        var first = new 远程客户端();
        var second = new 远程客户端();
        var third = new 远程客户端();
        server.Start();
        try
        {
            first.Connect("127.0.0.1", server.Port);
            second.Connect("127.0.0.1", server.Port);

            Expect(failures,
                first.ViewerTeam != second.ViewerTeam
                && System.Math.Min(first.ViewerTeam, second.ViewerTeam) == 0
                && System.Math.Max(first.ViewerTeam, second.ViewerTeam) == 1,
                "handshake assigns distinct observer teams 0 and 1");

            bool thirdRejected = false;
            try
            {
                third.Connect("127.0.0.1", server.Port);
            }
            catch (System.Exception)
            {
                thirdRejected = true;
            }
            Expect(failures, thirdRejected, "connection beyond player count is refused");
            third.Disconnect();

            bool received = WaitForSnapshots(first, second, 3000);
            Expect(failures, received, "both connections receive snapshots");
            if (received)
            {
                CheckViewer(failures, first, blue, red);
                CheckViewer(failures, second, red, blue);
                Expect(failures,
                    !SameBytes(first.State.Latest!.VisionStates, second.State.Latest!.VisionStates),
                    "each connection carries its own vision bitmap");
            }
        }
        catch (System.Exception error)
        {
            failures.Add($"dedicated server integration threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            first.Disconnect();
            second.Disconnect();
            server.Stop();
        }
    }

    private static void CheckViewer(
        List<string> failures, 远程客户端 client, long ownUnit, long enemyUnit)
    {
        SnapshotFrame? latest = client.State.Latest;
        if (latest == null)
        {
            failures.Add($"team {client.ViewerTeam} has no snapshot");
            return;
        }
        bool hasOwn = false;
        bool hasEnemy = false;
        foreach (EntitySnapshot entity in latest.Entities)
        {
            hasOwn |= entity.Id == ownUnit;
            hasEnemy |= entity.Id == enemyUnit;
        }
        Expect(failures, hasOwn, $"team {client.ViewerTeam} snapshot keeps its own unit");
        Expect(failures, !hasEnemy, $"team {client.ViewerTeam} snapshot hides the other team");
    }

    private static long PositionX(GameSim sim, long entity) =>
        sim.World.GetValue(entity, SimComponents.Position, SimComponents.X);

    private static long PositionY(GameSim sim, long entity) =>
        sim.World.GetValue(entity, SimComponents.Position, SimComponents.Y);

    private static bool WaitForSnapshots(远程客户端 first, 远程客户端 second, int timeoutMilliseconds)
    {
        long deadline = System.Environment.TickCount64 + timeoutMilliseconds;
        while (System.Environment.TickCount64 < deadline)
        {
            first.Poll();
            second.Poll();
            if (first.State.Latest != null && second.State.Latest != null
                && first.State.Latest.Tick > 0 && second.State.Latest.Tick > 0)
            {
                return true;
            }
            Thread.Sleep(5);
        }
        return first.State.Latest != null && second.State.Latest != null;
    }

    private static bool SameBytes(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (int index = 0; index < left.Length; index++)
        {
            if (left[index] != right[index])
            {
                return false;
            }
        }
        return true;
    }
}
