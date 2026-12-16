using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>全科技开关：只放开本文明禁用位图，保留全局禁用与独特科技归属，并贯通协议、快照、存档与录像。</summary>
public static class AllTechsSelfTest
{
    private const long Seed = 426426;
    private const int PlayerCount = 2;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckDefaults(failures);
        CheckTechAvailability(failures);
        CheckResearchAndDeterminism(failures);
        CheckLobbyMessageRoundTrip(failures);
        CheckSnapshotRoundTrip(failures);
        CheckSaveRoundTrip(failures);
        CheckReplayRoundTrip(failures);
        return failures;
    }

    private static void CheckDefaults(List<string> failures)
    {
        Expect(failures, !MatchConfig.Standard.AllTechs, "标准对局默认关闭全科技");
        Expect(failures, !new LobbyRules().AllTechs, "大厅规则默认关闭全科技");
    }

    private static void CheckTechAvailability(List<string> failures)
    {
        Expect(failures,
            !CivilizationCatalog.IsTechEnabled(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail),
            "全科技关闭时文明禁用科技不可研究");
        Expect(failures,
            CivilizationCatalog.IsTechEnabled(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail, true),
            "全科技开启时放开文明禁用科技");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBombardTower, true)
                && !TechCatalog.IsAvailable(
                    CivilizationCatalog.Longbow, TechCatalog.TechCivGenericMilitiaDrill, true),
            "全科技仍尊重全局禁用位图");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Franks, TechCatalog.TechCivBritonsYeomen, true)
                && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechCivBritonsYeomen, true),
            "全科技仍限制独特科技归属");
    }

    private static void CheckResearchAndDeterminism(List<string> failures)
    {
        var config = new MatchConfig { Rules = VictoryCondition.Wonder, AllTechs = true };
        GameSim enabled = BuildResearchSim(config, Seed);
        Expect(failures, enabled.Research(0, TechCatalog.TechScaleMail),
            "全科技开启后不列颠可研究被禁用的锁甲");
        AdvanceTicks(enabled, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechScaleMail) + 5);
        Expect(failures, enabled.IsResearched(0, TechCatalog.TechScaleMail),
            "全科技开启时被禁用科技可完成研究");

        GameSim disabled = BuildResearchSim(new MatchConfig { Rules = VictoryCondition.Wonder }, Seed);
        Expect(failures, !disabled.Research(0, TechCatalog.TechScaleMail),
            "全科技关闭时不列颠仍不可研究锁甲");

        GameSim left = BuildResearchSim(config, Seed + 1);
        GameSim right = BuildResearchSim(config, Seed + 1);
        Expect(failures,
            left.Research(0, TechCatalog.TechScaleMail) && right.Research(0, TechCatalog.TechScaleMail),
            "全科技确定性场景双方研究同时开始");
        bool deterministic = true;
        for (int tick = 0; tick < 120; tick++)
        {
            left.SimulateTick();
            right.SimulateTick();
            if (left.World.Checksum() != right.World.Checksum())
            {
                deterministic = false;
                break;
            }
        }
        Expect(failures, deterministic, "全科技对局相同种子与指令下校验和一致");
        Expect(failures, left.IsResearched(0, TechCatalog.TechScaleMail),
            "全科技确定性场景研究已生效");
    }

    private static GameSim BuildResearchSim(MatchConfig config, long seed)
    {
        var sim = new GameSim(
            new NavGrid(24, 24),
            seed,
            PlayerCount,
            6,
            config,
            null,
            GameSim.DefaultFieldCacheCapacity,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        sim.Progress(0).Age = TechCatalog.RequiredAge(TechCatalog.TechScaleMail);
        sim.AddResource(0, GameSim.ResourceFood, 500);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        sim.SpawnCompletedBuilding(6, 6, 0, TechCatalog.RequiredBuilding(TechCatalog.TechScaleMail));
        return sim;
    }

    private static void CheckLobbyMessageRoundTrip(List<string> failures)
    {
        var message = new LobbyMessage
        {
            Kind = LobbyMessage.KindRules,
            MapType = (long)MapType.Arabia,
            RuleMask = (long)MatchConfig.Standard.Rules,
            MapWidth = 64,
            MapHeight = 64,
            Seed = Seed,
            StartingWood = 200,
            StartingFood = 200,
            StartingGold = 100,
            StartingStone = 100,
            StartingAge = (int)TechCatalog.AgeDark,
            AllTechs = 1,
        };
        LobbyMessage decoded = LobbyMessage.Decode(message.Encode());
        Expect(failures, decoded.AllTechs == 1, "大厅规则帧携带全科技开启");

        message.AllTechs = 0;
        LobbyMessage off = LobbyMessage.Decode(message.Encode());
        Expect(failures, off.AllTechs == 0, "大厅规则帧携带全科技关闭");
        Expect(failures, new LobbyMessage().AllTechs == -1, "大厅规则帧默认不修改全科技");
    }

    private static void CheckSnapshotRoundTrip(List<string> failures)
    {
        var onConfig = new MatchConfig { Rules = MatchConfig.Standard.Rules, AllTechs = true };
        var onSim = new GameSim(new NavGrid(12, 12), Seed, PlayerCount, 6, onConfig);
        SnapshotFrame frame = SnapshotFrame.Build(onSim.World, onSim.Lockstep.Turn, onSim.Match);
        Expect(failures, frame.AllTechs, "开启全科技的对局快照标记全科技");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures, decoded.AllTechs, "开启全科技的快照编解码往返保留标记");

        var offSim = new GameSim(new NavGrid(12, 12), Seed, PlayerCount, 6, MatchConfig.Standard);
        SnapshotFrame offDecoded = SnapshotFrame.Decode(
            SnapshotFrame.Build(offSim.World, offSim.Lockstep.Turn, offSim.Match).Encode());
        Expect(failures, !offDecoded.AllTechs, "关闭全科技的快照编解码往返保持关闭");
    }

    private static void CheckSaveRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 2, PlayerCount);
        var config = new MatchConfig { Rules = MatchConfig.Standard.Rules, AllTechs = true };
        GameSim original = MapSetup.BuildGeneratedMatch(
            map, Seed + 2, PlayerCount, 6, config,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        MatchSaveData data = MatchSaveData.Build(original, map, "全科技存档", 1);
        Expect(failures, data.Config.AllTechs, "存档记录全科技设置");

        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_alltechs_save_{System.Guid.NewGuid():N}.aoe2save");
        try
        {
            data.Save(path);
            GameSim restored = MatchSaveData.Load(path).Restore();
            Expect(failures, restored.AllTechs, "读档后对局保留全科技设置");
            Expect(failures, restored.Match?.Config.AllTechs == true, "读档后对局配置保留全科技设置");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void CheckReplayRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 3, PlayerCount);
        var config = new MatchConfig { Rules = MatchConfig.Standard.Rules, AllTechs = true };
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, Seed + 3, PlayerCount, 6, config,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 3, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config,
            new[] { (int)CivilizationCatalog.Longbow, (int)CivilizationCatalog.Generic });
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 12; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_alltechs_replay_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            recorder.Build(session.Checksum()).Save(path);
            ReplayData loaded = ReplayData.Load(path);
            Expect(failures, loaded.Config.AllTechs, "录像记录全科技设置");
            var replay = new ReplaySession(loaded);
            Expect(failures, replay.Server.Sim.AllTechs, "回放重建的对局保留全科技设置");
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch, "全科技录像回放校验和一致");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
