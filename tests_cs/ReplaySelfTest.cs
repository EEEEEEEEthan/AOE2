using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>录像录制与回放的语义断言：往返校验和一致、损坏文件被拒、被拒指令不入录像。</summary>
public static class ReplaySelfTest
{
    private const long Seed = 424242;
    private const int PlayerCount = 2;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckRecordReplayRoundTrip(failures);
        CheckMoveQueueReplayRoundTrip(failures);
        CheckCivRoundTrip(failures);
        CheckMatchSettingsRoundTrip(failures);
        CheckReplayInfoMetadata(failures);
        CheckCorruptedReplayInfoDowngrade(failures);
        CheckCorruptedReplayRejected(failures);
        return failures;
    }

    /// <summary>起始资源、起始时代、队伍与胜利条件随录像往返，回放重建的对局与录制时一致。</summary>
    private static void CheckMatchSettingsRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 2, PlayerCount);
        var config = new MatchConfig
        {
            Rules = VictoryCondition.Wonder,
            PopulationCapMax = 125,
        };
        long[] teams = { 0, 0 };
        long[] resources = { 1000, 600, 300, 200 };
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, Seed + 2, PlayerCount, 6, config, null, teams, resources, (int)TechCatalog.AgeCastle);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 2, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config,
            null, teams, resources, (int)TechCatalog.AgeCastle);
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 12; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_replay_settings_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            recorder.Build(session.Checksum()).Save(path);
            ReplayData loaded = ReplayData.Load(path);
            Expect(failures, loaded.StartingAge == TechCatalog.AgeCastle,
                "loaded replay keeps the starting age");
            Expect(failures,
                loaded.StartingResources.Length == 4 && loaded.StartingResources[0] == 1000,
                "loaded replay keeps the starting resources");
            var replay = new ReplaySession(loaded);
            Expect(failures, replay.Server.Sim.PlayerAge(0) == TechCatalog.AgeCastle,
                "replay restores the starting age");
            Expect(failures, replay.Server.Sim.Resource(0, GameSim.ResourceFood) >= 600,
                "replay restores the starting resources");
            Expect(failures, replay.Server.Sim.Teams.SameTeam(0, 1),
                "replay restores the player teams");
            Expect(failures, replay.Server.Sim.Match?.Config.Rules == config.Rules,
                "replay restores the victory rules");
            Expect(failures, loaded.Config.PopulationCapMax == 125,
                "loaded replay keeps the population cap setting");
            Expect(failures, PopulationSystem.CapMax(replay.Server.Sim.World, 0) == 125,
                "replay restores the configured population cap");
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch,
                "settings replay checksum matches the recording");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>排队移动指令随录像往返：第二段 move（Queue=1）回放后校验和与录制时一致。</summary>
    private static void CheckMoveQueueReplayRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 4, PlayerCount);
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed + 4, PlayerCount);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(map, Seed + 4, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config);
        session.Server.Recorder = recorder;

        long villager = FindEntity(sim, 0, SimComponents.Gather);
        Expect(failures, villager >= 0, "generated match spawns a villager for queued move replay");
        if (villager >= 0)
        {
            session.Submit(new CommandFrame
            {
                Player = 0,
                Turn = 0,
                Commands = new[]
                {
                    new LockstepCommand(0, LockstepCommand.KindMove, villager, 6, 6),
                    new LockstepCommand(0, LockstepCommand.KindMove, villager, 9, 7, queue: 1),
                },
            });
        }

        for (int tick = 0; tick < 80; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        ReplayData data = recorder.Build(session.Checksum());
        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_movequeue_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            data.Save(path);
            ReplayData loaded = ReplayData.Load(path);
            var replay = new ReplaySession(loaded);
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch,
                "queued move replay checksum matches the recording");
            Expect(failures, replay.Server.Checksum() == loaded.FinalChecksum,
                "queued move replay final checksum equals the recorded checksum");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>选文明录制后回放：文明随录像往返，独特单位仍可用，最终校验和一致。</summary>
    private static void CheckCivRoundTrip(List<string> failures)
    {
        long[] civs = { CivilizationCatalog.Longbow, CivilizationCatalog.Generic };
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 1, PlayerCount);
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed + 1, PlayerCount, civs);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 1, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config,
            new[] { (int)CivilizationCatalog.Longbow, (int)CivilizationCatalog.Generic });
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 20; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        ReplayData data = recorder.Build(session.Checksum());
        Expect(failures, data.CivIds.Length == PlayerCount, "recording stores per-player civs");

        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_civ_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            data.Save(path);
            ReplayData loaded = ReplayData.Load(path);
            Expect(failures,
                loaded.CivIds.Length == PlayerCount
                    && loaded.CivIds[0] == CivilizationCatalog.Longbow
                    && loaded.CivIds[1] == CivilizationCatalog.Generic,
                "loaded replay keeps per-player civs");

            var replay = new ReplaySession(loaded);
            Expect(failures,
                replay.Server.Sim.Civ(0) == CivilizationCatalog.Longbow,
                "replay restores player 0 civ");
            Expect(failures,
                replay.Server.Sim.Civ(1) == CivilizationCatalog.Generic,
                "replay restores player 1 civ");
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch, "civ replay checksum matches the recording");
            Expect(failures,
                replay.Server.Checksum() == loaded.FinalChecksum,
                "civ replay final checksum equals the recorded checksum");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void CheckRecordReplayRoundTrip(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed, PlayerCount);
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed, PlayerCount);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(map, Seed, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config);
        session.Server.Recorder = recorder;

        long ownVillager = FindEntity(sim, 0, SimComponents.Gather);
        Expect(failures, ownVillager >= 0, "generated match spawns an own villager");
        long otherVillager = FindEntity(sim, 1, SimComponents.Gather);
        Expect(failures, otherVillager >= 0, "generated match spawns an enemy villager");

        if (ownVillager >= 0)
        {
            session.Submit(new CommandFrame
            {
                Player = 0,
                Turn = 0,
                Commands = new[]
                {
                    new LockstepCommand(0, LockstepCommand.KindMove, ownVillager, 6, 6),
                },
            });
        }
        if (otherVillager >= 0)
        {
            // 冒充敌方单位：服务器会把 Player 覆盖为 0，归属校验应拒绝且不写入录像。
            session.Submit(new CommandFrame
            {
                Player = 0,
                Turn = 0,
                Commands = new[]
                {
                    new LockstepCommand(0, LockstepCommand.KindMove, otherVillager, 1, 1),
                },
            });
        }

        for (int tick = 0; tick < 30; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        ReplayData data = recorder.Build(session.Checksum());
        Expect(failures, data.TotalCommands() == 1, "only accepted commands are recorded");
        Expect(failures, data.FinalTick == sim.World.Tick, "recording captures the final tick");

        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            data.Save(path);
            ReplayData loaded = ReplayData.Load(path);
            Expect(failures, loaded.TotalCommands() == 1, "loaded replay keeps accepted commands");
            Expect(failures, loaded.FinalChecksum == data.FinalChecksum, "loaded replay keeps final checksum");

            var replay = new ReplaySession(loaded);
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, replay.Finished, "replay reaches the recorded final tick");
            Expect(failures, !replay.ChecksumMismatch, "replay checksum matches the recording");
            Expect(failures,
                replay.Server.Checksum() == loaded.FinalChecksum,
                "replay final checksum equals the recorded checksum");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>列表元信息只需头部与文件尾：地图名、文明名、最终 tick、录制时间都能读出。</summary>
    private static void CheckReplayInfoMetadata(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, Seed + 3, PlayerCount);
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, Seed + 3, PlayerCount,
            new[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, Seed + 3, PlayerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config,
            new[] { (int)CivilizationCatalog.Longbow, (int)CivilizationCatalog.Generic });
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 10; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }

        ReplayData data = recorder.Build(session.Checksum());
        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_info_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            data.Save(path);
            ReplayInfo info = ReplayData.LoadInfo(path);
            Expect(failures, info.Ok, "replay info reads a valid recording");
            Expect(failures, info.MapName == map.Name, "replay info reports the map name");
            string expectedCivs = CivilizationCatalog.Name(CivilizationCatalog.Longbow)
                + "、" + CivilizationCatalog.Name(CivilizationCatalog.Generic);
            Expect(failures, info.CivNames == expectedCivs, "replay info reports the per-player civ names");
            Expect(failures, info.FinalTick == data.FinalTick && info.FinalTick > 0,
                "replay info reports the final tick");
            Expect(failures, info.CreatedUnix > 0, "replay info reports the recording time");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    /// <summary>损坏录像的元信息读取必须降级为 Ok=false 并给出错误，而不是抛异常，列表仍可显示与删除。</summary>
    private static void CheckCorruptedReplayInfoDowngrade(List<string> failures)
    {
        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_info_bad_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            File.WriteAllBytes(path, new byte[] { 9, 8, 7, 6, 5 });
            ReplayInfo info = ReplayData.LoadInfo(path);
            Expect(failures, !info.Ok, "corrupted replay info is downgraded to not ok");
            Expect(failures, !string.IsNullOrEmpty(info.Error), "corrupted replay info carries a clear error");
            Expect(failures, info.Name == Path.GetFileName(path),
                "corrupted replay info falls back to the file name");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void CheckCorruptedReplayRejected(List<string> failures)
    {
        string path = Path.Combine(Path.GetTempPath(), $"aoe2_replay_bad_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            File.WriteAllBytes(path, new byte[] { 1, 2, 3, 4, 5, 6, 7, 8 });
            bool threw = false;
            try
            {
                ReplayData.Load(path);
            }
            catch (InvalidDataException)
            {
                threw = true;
            }
            Expect(failures, threw, "corrupted replay is rejected with a clear error");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static long FindEntity(GameSim sim, long team, string component)
    {
        ComponentStore store = sim.World.Store(component);
        foreach (long id in sim.World.Entities())
        {
            if (!store.Has(id) || !sim.World.IsAlive(id))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) == team)
            {
                return id;
            }
        }
        return -1;
    }
}
