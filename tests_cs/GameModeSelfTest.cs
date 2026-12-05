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
        return failures;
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
    }
}
