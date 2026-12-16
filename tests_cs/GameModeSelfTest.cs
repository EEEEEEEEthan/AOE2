using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>游戏模式的自测：默认身份、存档/录像往返与大厅协议携带，确保模式随各条链路存活。</summary>
public static class GameModeSelfTest
{
    private const long Seed = 20261206;
    private const int PlayerCount = 2;

    public static List<string> Run()
    {
        var failures = new List<string>();
        Expect(failures, new MatchConfig().Mode == GameMode.Standard, "默认对局为标准模式");
        CheckSaveRoundTrip(failures);
        CheckReplayRoundTrip(failures);
        CheckLobbyMessageRoundTrip(failures);
        CheckRegicideMode(failures);
        CheckRegicideAiKeepsKingHome(failures);
        return failures;
    }

    /// <summary>弑君模式：开局每方一王、快照/存档/录像携带国王身份，击杀敌王触发弑君结算。</summary>
    private static void CheckRegicideMode(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 2, PlayerCount);
        var config = new MatchConfig
        {
            Mode = GameMode.Regicide,
            Rules = VictoryCondition.Regicide,
        };
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed + 2, PlayerCount, 6, config);
        long 王零 = 查找国王(sim, 0);
        long 王一 = 查找国王(sim, 1);
        Expect(failures, 王零 >= 0 && 王一 >= 0, "弑君开局每方生成一名国王");
        Expect(failures, 统计国王(sim) == PlayerCount, "弑君开局国王总数等于玩家数");
        Expect(failures,
            sim.Match != null && sim.Match.Player(0).HadKing && sim.Match.Player(1).HadKing,
            "国王生成后记录曾有王");
        Expect(failures,
            sim.World.GetValue(王零, SimComponents.Health, SimComponents.Hp) == MapSetup.KingMaxHp
                && sim.World.GetValue(王零, SimComponents.Combat, SimComponents.UnitType) == UnitDefs.Swordsman,
            "国王使用独立属性且保留剑士战斗身份");

        SnapshotFrame 帧 = SnapshotFrame.Decode(
            SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match).Encode());
        Expect(failures, 统计快照国王(帧) == PlayerCount, "快照编码往返保留国王标记");
        Expect(failures,
            帧.Players.Length == PlayerCount
                && 帧.Players[0].KingAlive == 1
                && 帧.Players[1].KingAlive == 1
                && 帧.Players[0].HadKing == 1
                && 帧.Players[1].HadKing == 1,
            "快照玩家状态保留国王存活与曾有王");

        string savePath = Path.Combine(
            Path.GetTempPath(), $"aoe2_regicide_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            MatchSaveData.Build(sim, map, "弑君存档", 1).Save(savePath);
            GameSim restored = MatchSaveData.Load(savePath).Restore();
            Expect(failures,
                restored.Match?.Config.Mode == GameMode.Regicide
                    && restored.Match?.Config.Rules == VictoryCondition.Regicide,
                "存档往返保留弑君模式与胜利条件");
            Expect(failures,
                统计国王(restored) == PlayerCount && restored.Match!.Player(0).HadKing,
                "读档后恢复国王实体与曾有王");
        }
        finally
        {
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }
        }

        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 2, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config);
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 6; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }
        string replayPath = Path.Combine(
            Path.GetTempPath(), $"aoe2_regicide_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            recorder.Build(session.Checksum()).Save(replayPath);
            ReplayData loaded = ReplayData.Load(replayPath);
            Expect(failures,
                loaded.Config.Mode == GameMode.Regicide
                    && loaded.Config.Rules == VictoryCondition.Regicide,
                "录像往返保留弑君模式与胜利条件");
        }
        finally
        {
            if (File.Exists(replayPath))
            {
                File.Delete(replayPath);
            }
        }

        int 敌王格X = (int)Fixed.ToInt(sim.World.GetValue(王一, SimComponents.Position, SimComponents.X));
        int 敌王格Y = (int)Fixed.ToInt(sim.World.GetValue(王一, SimComponents.Position, SimComponents.Y));
        long 攻击者 = -1;
        for (int 偏移X = -1; 偏移X <= 1 && 攻击者 < 0; 偏移X++)
        {
            for (int 偏移Y = -1; 偏移Y <= 1 && 攻击者 < 0; 偏移Y++)
            {
                if (偏移X == 0 && 偏移Y == 0)
                {
                    continue;
                }
                攻击者 = sim.SpawnUnit(敌王格X + 偏移X, 敌王格Y + 偏移Y, 0, 100, 50, 1.0, 2.0, 0.0);
            }
        }
        Expect(failures, 攻击者 >= 0, "可在敌王旁生成测试攻击者");
        for (int tick = 0; tick < 60 && sim.Match != null && !sim.Match.Ended; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.Match != null && sim.Match.Ended
                && sim.Match.WinnerTeam == 0
                && sim.Match.Reason == VictoryReason.Regicide
                && sim.Match.Player(1).Defeated,
            "击杀敌王触发弑君淘汰与结算");
    }

    /// <summary>AI 不把国王当军事单位派去进攻：最富资源与最高难度下国王仍守在出生点附近。</summary>
    private static void CheckRegicideAiKeepsKingHome(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 3, PlayerCount);
        var config = new MatchConfig
        {
            Mode = GameMode.Regicide,
            Rules = VictoryCondition.Regicide,
        };
        long[] resources = { 20000, 20000, 20000, 20000 };
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, Seed + 3, PlayerCount, 6, config, null, null, resources, (int)TechCatalog.AgeDark);
        long 国王 = 查找国王(sim, 1);
        long 初始X = sim.World.GetValue(国王, SimComponents.Position, SimComponents.X);
        long 初始Y = sim.World.GetValue(国王, SimComponents.Position, SimComponents.Y);
        var server = new SimulationServer(sim);
        server.AddComputerPlayer(new ComputerPlayer(sim, 1, AiDifficulty.最难, map.Starts, Seed + 3));
        for (int tick = 0; tick < 1200; tick++)
        {
            server.Step();
        }
        bool 仍存活 = sim.World.IsAlive(国王);
        long 位移X = Fixed.Abs(sim.World.GetValue(国王, SimComponents.Position, SimComponents.X) - 初始X);
        long 位移Y = Fixed.Abs(sim.World.GetValue(国王, SimComponents.Position, SimComponents.Y) - 初始Y);
        Expect(failures, 仍存活, "AI 对局中国王存活");
        Expect(failures,
            位移X <= Fixed.FromInt(1) && 位移Y <= Fixed.FromInt(1),
            "AI 不把国王编入进攻部队");
    }

    private static long 查找国王(GameSim sim, long team)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id)
                || !sim.World.HasComponent(id, SimComponents.King)
                || !sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            return id;
        }
        return -1;
    }

    private static int 统计国王(GameSim sim)
    {
        int 数量 = 0;
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id) && sim.World.HasComponent(id, SimComponents.King))
            {
                数量++;
            }
        }
        return 数量;
    }

    private static int 统计快照国王(SnapshotFrame 帧)
    {
        int 数量 = 0;
        foreach (EntitySnapshot 项 in 帧.Entities)
        {
            if (项.IsKing != 0)
            {
                数量++;
            }
        }
        return 数量;
    }

    /// <summary>死斗模式与极多起始资源随存档往返：模式身份和落盘资源都要恢复。</summary>
    private static void CheckSaveRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed, PlayerCount);
        var config = new MatchConfig
        {
            Mode = GameMode.DeathMatch,
            Rules = MatchConfig.Standard.Rules,
        };
        long[] resources = { 20000, 20000, 20000, 20000 };
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, Seed, PlayerCount, 6, config, null, null, resources, (int)TechCatalog.AgeDark);
        MatchSaveData data = MatchSaveData.Build(sim, map, "死斗存档", 1);
        Expect(failures, data.Config.Mode == GameMode.DeathMatch, "存档头部携带死斗模式");

        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_match_mode_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            data.Save(path);
            GameSim restored = MatchSaveData.Load(path).Restore();
            Expect(failures, restored.Match?.Config.Mode == GameMode.DeathMatch,
                "读档后仍为死斗模式");
            Expect(failures, restored.Match?.Config.Rules == MatchConfig.Standard.Rules,
                "读档后胜利条件保持标准");
            Expect(failures, restored.Resource(0, GameSim.ResourceWood) >= 1000,
                "读档后起始资源按死斗预设生效");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>奇观竞赛模式随录像往返，回放重建的对局带着同一模式与仅奇观胜利条件。</summary>
    private static void CheckReplayRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 1, PlayerCount);
        var config = new MatchConfig
        {
            Mode = GameMode.WonderRace,
            Rules = VictoryCondition.Wonder,
        };
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed + 1, PlayerCount, 6, config);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 1, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config);
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 6; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_replay_mode_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            recorder.Build(session.Checksum()).Save(path);
            ReplayData loaded = ReplayData.Load(path);
            Expect(failures, loaded.Config.Mode == GameMode.WonderRace, "录像头部携带奇观竞赛模式");
            Expect(failures, loaded.Config.Rules == VictoryCondition.Wonder, "录像保持仅奇观胜利条件");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>大厅规则帧往返携带模式，且大厅默认模式为标准。</summary>
    private static void CheckLobbyMessageRoundTrip(List<string> failures)
    {
        Expect(failures, new LobbyRules().Mode == GameMode.Standard, "大厅默认标准模式");
        var message = new LobbyMessage
        {
            Kind = LobbyMessage.KindRules,
            MapType = (long)MapType.Arabia,
            RuleMask = (long)MatchConfig.Standard.Rules,
            MapWidth = 64,
            MapHeight = 64,
            Seed = Seed,
            StartingWood = 20000,
            StartingFood = 20000,
            StartingGold = 20000,
            StartingStone = 20000,
            StartingAge = (int)TechCatalog.AgeDark,
            GameMode = (long)GameMode.DeathMatch,
        };
        LobbyMessage decoded = LobbyMessage.Decode(message.Encode());
        Expect(failures, decoded.GameMode == (long)GameMode.DeathMatch, "大厅规则帧携带死斗模式");
        Expect(failures, decoded.StartingWood == 20000, "大厅规则帧同时携带起始资源");

        message.GameMode = (long)GameMode.Regicide;
        message.RuleMask = (long)VictoryCondition.Regicide;
        LobbyMessage 弑君帧 = LobbyMessage.Decode(message.Encode());
        Expect(failures,
            弑君帧.GameMode == (long)GameMode.Regicide
                && 弑君帧.RuleMask == (long)VictoryCondition.Regicide,
            "大厅规则帧携带弑君模式与胜利条件");
    }
}
