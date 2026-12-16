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
        检查弑君模式(failures);
        检查弑君电脑玩家留守国王(failures);
        return failures;
    }

    /// <summary>弑君模式：开局每方一王、快照/存档/录像携带国王身份，击杀敌王触发弑君结算。</summary>
    private static void 检查弑君模式(List<string> failures)
    {
        MapData 地图 = MapGenerator.Generate(MapType.Arabia, Seed + 2, PlayerCount);
        var 配置 = new MatchConfig
        {
            Mode = GameMode.Regicide,
            Rules = VictoryCondition.Regicide,
        };
        GameSim 模拟 = MapSetup.BuildGeneratedMatch(地图, Seed + 2, PlayerCount, 6, 配置);
        long 王零 = 查找国王(模拟, 0);
        long 王一 = 查找国王(模拟, 1);
        Expect(failures, 王零 >= 0 && 王一 >= 0, "弑君开局每方生成一名国王");
        Expect(failures, 统计国王(模拟) == PlayerCount, "弑君开局国王总数等于玩家数");
        Expect(failures,
            模拟.Match != null && 模拟.Match.Player(0).HadKing && 模拟.Match.Player(1).HadKing,
            "国王生成后记录曾有王");
        Expect(failures,
            模拟.World.GetValue(王零, SimComponents.Health, SimComponents.Hp) == MapSetup.国王生命上限
                && 模拟.World.GetValue(王零, SimComponents.Combat, SimComponents.UnitType) == UnitDefs.Swordsman,
            "国王使用独立属性且保留剑士战斗身份");

        SnapshotFrame 帧 = SnapshotFrame.Decode(
            SnapshotFrame.Build(模拟.World, 模拟.Lockstep.Turn, 模拟.Match).Encode());
        Expect(failures, 统计快照国王(帧) == PlayerCount, "快照编码往返保留国王标记");
        Expect(failures,
            帧.Players.Length == PlayerCount
                && 帧.Players[0].KingAlive == 1
                && 帧.Players[1].KingAlive == 1
                && 帧.Players[0].HadKing == 1
                && 帧.Players[1].HadKing == 1,
            "快照玩家状态保留国王存活与曾有王");

        string 存档路径 = Path.Combine(
            Path.GetTempPath(), $"aoe2_regicide_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            MatchSaveData.Build(模拟, 地图, "弑君存档", 1).Save(存档路径);
            GameSim 读档模拟 = MatchSaveData.Load(存档路径).Restore();
            Expect(failures,
                读档模拟.Match?.Config.Mode == GameMode.Regicide
                    && 读档模拟.Match?.Config.Rules == VictoryCondition.Regicide,
                "存档往返保留弑君模式与胜利条件");
            Expect(failures,
                统计国王(读档模拟) == PlayerCount && 读档模拟.Match!.Player(0).HadKing,
                "读档后恢复国王实体与曾有王");
        }
        finally
        {
            if (File.Exists(存档路径))
            {
                File.Delete(存档路径);
            }
        }

        var 会话 = new LocalSession(模拟);
        var 录制器 = new ReplayRecorder(
            地图, Seed + 2, PlayerCount, 模拟.Lockstep.TicksPerTurn, 模拟.Match!.Config);
        会话.Server.Recorder = 录制器;
        for (int 刻 = 0; 刻 < 6; 刻++)
        {
            会话.Step();
            录制器.NoteTick(模拟.World.Tick);
        }
        string 录像路径 = Path.Combine(
            Path.GetTempPath(), $"aoe2_regicide_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            录制器.Build(会话.Checksum()).Save(录像路径);
            ReplayData 录像 = ReplayData.Load(录像路径);
            Expect(failures,
                录像.Config.Mode == GameMode.Regicide
                    && 录像.Config.Rules == VictoryCondition.Regicide,
                "录像往返保留弑君模式与胜利条件");
        }
        finally
        {
            if (File.Exists(录像路径))
            {
                File.Delete(录像路径);
            }
        }

        int 敌王格X = (int)Fixed.ToInt(模拟.World.GetValue(王一, SimComponents.Position, SimComponents.X));
        int 敌王格Y = (int)Fixed.ToInt(模拟.World.GetValue(王一, SimComponents.Position, SimComponents.Y));
        long 攻击者 = -1;
        for (int 偏移X = -1; 偏移X <= 1 && 攻击者 < 0; 偏移X++)
        {
            for (int 偏移Y = -1; 偏移Y <= 1 && 攻击者 < 0; 偏移Y++)
            {
                if (偏移X == 0 && 偏移Y == 0)
                {
                    continue;
                }
                攻击者 = 模拟.SpawnUnit(敌王格X + 偏移X, 敌王格Y + 偏移Y, 0, 100, 50, 1.0, 2.0, 0.0);
            }
        }
        Expect(failures, 攻击者 >= 0, "可在敌王旁生成测试攻击者");
        for (int 刻 = 0; 刻 < 60 && 模拟.Match != null && !模拟.Match.Ended; 刻++)
        {
            模拟.SimulateTick();
        }
        Expect(failures,
            模拟.Match != null && 模拟.Match.Ended
                && 模拟.Match.WinnerTeam == 0
                && 模拟.Match.Reason == VictoryReason.Regicide
                && 模拟.Match.Player(1).Defeated,
            "击杀敌王触发弑君淘汰与结算");
    }

    /// <summary>AI 不把国王当军事单位派去进攻：最富资源与最高难度下国王仍守在出生点附近。</summary>
    private static void 检查弑君电脑玩家留守国王(List<string> failures)
    {
        MapData 地图 = MapGenerator.Generate(MapType.Arabia, Seed + 3, PlayerCount);
        var 配置 = new MatchConfig
        {
            Mode = GameMode.Regicide,
            Rules = VictoryCondition.Regicide,
        };
        long[] 起始资源 = { 20000, 20000, 20000, 20000 };
        GameSim 模拟 = MapSetup.BuildGeneratedMatch(
            地图, Seed + 3, PlayerCount, 6, 配置, null, null, 起始资源, (int)TechCatalog.AgeDark);
        long 国王 = 查找国王(模拟, 1);
        long 初始X = 模拟.World.GetValue(国王, SimComponents.Position, SimComponents.X);
        long 初始Y = 模拟.World.GetValue(国王, SimComponents.Position, SimComponents.Y);
        var 服务器 = new SimulationServer(模拟);
        服务器.AddComputerPlayer(new ComputerPlayer(模拟, 1, AiDifficulty.最难, 地图.Starts, Seed + 3));
        for (int 刻 = 0; 刻 < 1200; 刻++)
        {
            服务器.Step();
        }
        bool 仍存活 = 模拟.World.IsAlive(国王);
        long 位移X = Fixed.Abs(模拟.World.GetValue(国王, SimComponents.Position, SimComponents.X) - 初始X);
        long 位移Y = Fixed.Abs(模拟.World.GetValue(国王, SimComponents.Position, SimComponents.Y) - 初始Y);
        Expect(failures, 仍存活, "AI 对局中国王存活");
        Expect(failures,
            位移X <= Fixed.FromInt(1) && 位移Y <= Fixed.FromInt(1),
            "AI 不把国王编入进攻部队");
    }

    private static long 查找国王(GameSim 模拟, long 队伍)
    {
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(编号)
                || !模拟.World.HasComponent(编号, SimComponents.King)
                || !模拟.World.HasComponent(编号, SimComponents.Team)
                || 模拟.World.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != 队伍)
            {
                continue;
            }
            return 编号;
        }
        return -1;
    }

    private static int 统计国王(GameSim 模拟)
    {
        int 数量 = 0;
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (模拟.World.IsAlive(编号) && 模拟.World.HasComponent(编号, SimComponents.King))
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
