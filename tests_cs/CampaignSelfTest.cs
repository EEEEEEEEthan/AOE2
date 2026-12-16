using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>战役剧本的目标判定、触发事件、胜负结算、快照/存档/录像携带与确定性自测。</summary>
public static class CampaignSelfTest
{
    private const long Seed = 20261216;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckAttachAndIntroHint(failures);
        CheckObjectivesReinforcementsAndVictory(failures);
        CheckTownCenterLostFails(failures);
        CheckReachAreaAndTrigger(failures);
        CheckHoldWonderObjective(failures);
        CheckDeterminismAndSnapshotRoundTrip(failures);
        CheckSaveAndReplayCarryState(failures);
        return failures;
    }

    private static GameSim BuildCampaign(string mission, int playerCount = 2, int width = 64, int height = 64)
    {
        MapData map = MapGenerator.For(MapType.Arabia, width, height).Generate(Seed, playerCount);
        var config = new MatchConfig
        {
            Rules = MatchConfig.Standard.Rules,
            CampaignMissionId = mission,
        };
        return MapSetup.BuildGeneratedMatch(map, Seed, playerCount, 6, config, null, null, null, 0);
    }

    private static void CheckAttachAndIntroHint(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第一关, 2, 48, 48);
        Expect(failures, sim.Campaign != null, "campaign mission attaches a script runner");
        Expect(failures, sim.Match?.Config.CampaignMissionId == 战役任务目录.第一关,
            "campaign mission id is carried by match config");
        Expect(failures, sim.Match != null && !sim.Match.Ended, "campaign does not end at start");
        CampaignObjectiveSnapshot[] objectives = 战役剧本.读取快照(sim.World, sim.Match!).目标;
        Expect(failures, objectives.Length == 4, "first mission exposes four objectives");
        foreach (CampaignObjectiveSnapshot objective in objectives)
        {
            if (objective.Progress != 0 || objective.Done != 0)
            {
                failures.Add($"campaign objective {objective.Id} should start unfinished");
            }
        }
        AdvanceTicks(sim, 70);
        CampaignObjectiveSnapshot[] after = 战役剧本.读取快照(sim.World, sim.Match!).目标;
        Expect(failures, after.Length == 4, "objectives remain visible after advancing");
        string hint = 战役剧本.读取快照(sim.World, sim.Match!).提示;
        Expect(failures, hint.Contains("侦察兵报告"), "timed intro trigger fires its hint");
        long[] fired = 战役剧本.读取快照(sim.World, sim.Match!).触发已发生;
        Expect(failures, fired.Length > 0 && fired[0] == 1, "intro trigger is marked fired");
    }

    private static void CheckObjectivesReinforcementsAndVictory(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第一关, 2, 48, 48);
        if (sim.Match == null)
        {
            failures.Add("campaign match state missing");
            return;
        }
        long swordsmenBefore = CountUnits(sim, 0, UnitDefs.Swordsman);
        FindFreeArea(sim.Grid, BuildingTypes.SizeWidth(BuildingTypes.Barracks),
            BuildingTypes.SizeHeight(BuildingTypes.Barracks), out int x, out int y);
        sim.SpawnCompletedBuilding(x, y, 0, BuildingTypes.Barracks);
        AdvanceTicks(sim, 2);
        战役快照数据 状态 = 战役剧本.读取快照(sim.World, sim.Match);
        Expect(failures, ObjectiveDone(状态, "build_barracks"), "building a barracks completes its objective");
        Expect(failures, 状态.触发已发生.Length > 1 && 状态.触发已发生[1] == 1,
            "barracks completion fires its trigger");
        Expect(failures, CountUnits(sim, 0, UnitDefs.Swordsman) == swordsmenBefore + 2,
            "barracks trigger spawns two swordsman reinforcements");
        Expect(failures, 状态.提示.Contains("兵营落成"), "barracks trigger updates the hint");

        sim.Match.RecordGathered(0, 300);
        for (int index = 0; index < 3; index++)
        {
            sim.Match.RecordKill(0, 1);
        }
        AdvanceTicks(sim, 2);
        状态 = 战役剧本.读取快照(sim.World, sim.Match);
        Expect(failures, ObjectiveDone(状态, "gather_supplies"), "gathered resources complete the gather objective");
        Expect(failures, ObjectiveDone(状态, "defeat_enemies"), "kills complete the defeat objective");
        Expect(failures, !sim.Match.Ended, "campaign waits for the timed hold objective");
        AdvanceTicks(sim, 900);
        Expect(failures, sim.Match.Ended, "campaign ends once every objective is complete");
        Expect(failures, sim.Match.WinnerTeam == 战役剧本.玩家阵营,
            "campaign victory goes to the player team");
        Expect(failures, sim.Match.Reason == VictoryReason.Campaign,
            "campaign victory uses the campaign victory reason");
    }

    private static void CheckTownCenterLostFails(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第一关, 2, 48, 48);
        if (sim.Match == null)
        {
            failures.Add("campaign match state missing for failure test");
            return;
        }
        long townCenter = FindBuilding(sim, 0, BuildingTypes.TownCenter);
        Expect(failures, townCenter >= 0, "campaign player starts with a town center");
        if (townCenter < 0)
        {
            return;
        }
        sim.World.Despawn(townCenter);
        AdvanceTicks(sim, 1);
        Expect(failures, sim.Match.Ended, "losing the town center ends the campaign");
        Expect(failures, sim.Match.WinnerTeam == 战役剧本.敌方阵营,
            "town center loss awards the enemy team");
        Expect(failures, sim.Match.Reason == VictoryReason.Campaign,
            "town center loss uses the campaign reason");
    }

    private static void CheckReachAreaAndTrigger(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第二关, 3, 64, 64);
        if (sim.Match == null)
        {
            failures.Add("second campaign match state missing");
            return;
        }
        long spearmenBefore = CountUnits(sim, 1, UnitDefs.Spearman);
        long scout = FindUnit(sim, 0);
        Expect(failures, scout >= 0, "campaign player has a unit to move to the center");
        if (scout < 0)
        {
            return;
        }
        int centerX = sim.Grid.Width / 2;
        int centerY = sim.Grid.Height / 2;
        sim.World.SetValue(scout, SimComponents.Position, SimComponents.X,
            Fixed.Add(Fixed.FromInt(centerX), Fixed.Half));
        sim.World.SetValue(scout, SimComponents.Position, SimComponents.Y,
            Fixed.Add(Fixed.FromInt(centerY), Fixed.Half));
        AdvanceTicks(sim, 2);
        战役快照数据 状态 = 战役剧本.读取快照(sim.World, sim.Match);
        Expect(failures, ObjectiveDone(状态, "reach_center"), "unit entering the center completes the reach objective");
        Expect(failures, 状态.触发已发生.Length > 1 && 状态.触发已发生[1] == 1,
            "reaching the center fires the reinforcement trigger");
        Expect(failures, CountUnits(sim, 1, UnitDefs.Spearman) == spearmenBefore + 3,
            "center trigger spawns three enemy spearmen");
        Expect(failures, 状态.提示.Contains("集会点"), "center trigger updates the hint");
    }

    private static void CheckHoldWonderObjective(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第三关, 4, 96, 96);
        if (sim.Match == null)
        {
            failures.Add("third campaign match state missing");
            return;
        }
        FindFreeArea(sim.Grid, BuildingTypes.SizeWidth(BuildingTypes.Wonder),
            BuildingTypes.SizeHeight(BuildingTypes.Wonder), out int x, out int y);
        sim.SpawnCompletedBuilding(x, y, 0, BuildingTypes.Wonder);
        AdvanceTicks(sim, 2);
        战役快照数据 状态 = 战役剧本.读取快照(sim.World, sim.Match);
        Expect(failures, ObjectiveDone(状态, "build_wonder"), "completed wonder completes the build objective");
        Expect(failures, !ObjectiveDone(状态, "hold_wonder"), "wonder hold objective is not done immediately");
        long before = ObjectiveProgress(状态, "hold_wonder");
        Expect(failures, before > 0 && before < 600, "wonder hold objective accumulates ticks");
        AdvanceTicks(sim, 600);
        Expect(failures, !sim.Match.Ended, "wonder campaign still waits for other objectives");
        sim.Match.RecordGathered(0, 800);
        for (int index = 0; index < 6; index++)
        {
            sim.Match.RecordKill(0, 1);
        }
        AdvanceTicks(sim, 1);
        Expect(failures, sim.Match.Ended && sim.Match.WinnerTeam == 战役剧本.玩家阵营,
            "completing every wonder campaign objective wins");
    }

    private static void CheckDeterminismAndSnapshotRoundTrip(List<string> failures)
    {
        GameSim first = BuildCampaign(战役任务目录.第二关, 3, 64, 64);
        GameSim second = BuildCampaign(战役任务目录.第二关, 3, 64, 64);
        AdvanceTicks(first, 90);
        AdvanceTicks(second, 90);
        Expect(failures, first.Checksum() == second.Checksum(),
            "two identical campaign runs produce the same checksum");
        Expect(failures, first.World.Checksum() == second.World.Checksum(),
            "campaign state is covered by the world checksum");

        SnapshotFrame frame = SnapshotFrame.Build(first.World, first.Lockstep.Turn, first.Match);
        Expect(failures, frame.CampaignMissionId == 战役任务目录.第二关,
            "snapshot carries the campaign mission id");
        Expect(failures, frame.CampaignObjectives.Length == 3,
            "snapshot carries campaign objectives");
        Expect(failures, frame.CampaignTriggerFired.Length == 4,
            "snapshot carries campaign trigger state");
        Expect(failures, frame.CampaignHint.Length > 0, "snapshot carries the latest campaign hint");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures, decoded.CampaignMissionId == frame.CampaignMissionId,
            "encoded snapshot restores campaign mission id");
        Expect(failures, decoded.CampaignTitle == frame.CampaignTitle,
            "encoded snapshot restores campaign title");
        Expect(failures, decoded.CampaignHint == frame.CampaignHint,
            "encoded snapshot restores campaign hint");
        Expect(failures, decoded.CampaignObjectives.Length == frame.CampaignObjectives.Length,
            "encoded snapshot restores campaign objectives");
        for (int index = 0; index < frame.CampaignObjectives.Length
            && index < decoded.CampaignObjectives.Length; index++)
        {
            CampaignObjectiveSnapshot left = frame.CampaignObjectives[index];
            CampaignObjectiveSnapshot right = decoded.CampaignObjectives[index];
            if (left.Id != right.Id || left.Text != right.Text || left.Progress != right.Progress
                || left.Target != right.Target || left.Done != right.Done || left.Kind != right.Kind)
            {
                failures.Add($"snapshot campaign objective {index} mismatch after round-trip");
            }
        }
    }

    private static void CheckSaveAndReplayCarryState(List<string> failures)
    {
        GameSim sim = BuildCampaign(战役任务目录.第一关, 2, 48, 48);
        if (sim.Match == null)
        {
            failures.Add("campaign match state missing for save test");
            return;
        }
        AdvanceTicks(sim, 70);
        long savedChecksum = sim.World.Checksum();
        MapData map = MapGenerator.For(MapType.Arabia, 48, 48).Generate(Seed, 2);
        MatchSaveData data = MatchSaveData.Build(sim, map, "战役存档", 1);
        Expect(failures, data.Config.CampaignMissionId == 战役任务目录.第一关,
            "match save header carries campaign mission id");
        string savePath = Path.Combine(Path.GetTempPath(), $"aoe2_campaign_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            data.Save(savePath);
            MatchSaveData loaded = MatchSaveData.Load(savePath);
            GameSim restored = loaded.Restore();
            Expect(failures, restored.Match?.Config.CampaignMissionId == 战役任务目录.第一关,
                "restored match keeps campaign mission id");
            Expect(failures, restored.Campaign != null, "restored match reattaches campaign script");
            Expect(failures, restored.World.Checksum() == savedChecksum,
                "restored campaign checksum matches the save");
            for (int tick = 0; tick < 60; tick++)
            {
                sim.SimulateTick();
                restored.SimulateTick();
                if (sim.World.Checksum() != restored.World.Checksum())
                {
                    failures.Add($"restored campaign diverged at continued tick {tick}");
                    break;
                }
            }
        }
        finally
        {
            if (File.Exists(savePath))
            {
                File.Delete(savePath);
            }
        }

        GameSim replaySim = BuildCampaign(战役任务目录.第一关, 2, 48, 48);
        if (replaySim.Match == null)
        {
            return;
        }
        MapData replayMap = MapGenerator.For(MapType.Arabia, 48, 48).Generate(Seed, 2);
        var session = new LocalSession(replaySim);
        var recorder = new ReplayRecorder(
            replayMap, Seed, 2, replaySim.Lockstep.TicksPerTurn, replaySim.Match.Config);
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 90; tick++)
        {
            session.Step();
            recorder.NoteTick(replaySim.World.Tick);
        }
        string replayPath = Path.Combine(Path.GetTempPath(), $"aoe2_campaign_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            recorder.Build(session.Checksum()).Save(replayPath);
            ReplayData replayData = ReplayData.Load(replayPath);
            Expect(failures, replayData.Config.CampaignMissionId == 战役任务目录.第一关,
                "replay header carries campaign mission id");
            var replay = new ReplaySession(replayData);
            int guard = 300;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch,
                "campaign replay checksum matches the recording");
            Expect(failures, replay.Client.Latest?.CampaignMissionId == 战役任务目录.第一关,
                "campaign replay snapshot carries mission id");
            Expect(failures, replay.Server.Sim.Campaign != null,
                "campaign replay rebuilds the campaign script");
        }
        finally
        {
            if (File.Exists(replayPath))
            {
                File.Delete(replayPath);
            }
        }
    }

    private static bool ObjectiveDone(战役快照数据 状态, string id)
    {
        foreach (CampaignObjectiveSnapshot objective in 状态.目标)
        {
            if (objective.Id == id)
            {
                return objective.Done != 0;
            }
        }
        return false;
    }

    private static long ObjectiveProgress(战役快照数据 状态, string id)
    {
        foreach (CampaignObjectiveSnapshot objective in 状态.目标)
        {
            if (objective.Id == id)
            {
                return objective.Progress;
            }
        }
        return -1;
    }

    private static long CountUnits(GameSim sim, long team, long unitType)
    {
        long count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat)
                || !sim.World.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType) == unitType)
            {
                count += 1;
            }
        }
        return count;
    }

    private static long FindUnit(GameSim sim, long team)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat)
                || !sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.HasComponent(id, SimComponents.Building))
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

    private static long FindBuilding(GameSim sim, long team, long buildingType)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building)
                || !sim.World.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) == buildingType)
            {
                return id;
            }
        }
        return -1;
    }

    private static void FindFreeArea(NavGrid nav, int width, int height, out int x, out int y)
    {
        for (int cellY = 2; cellY + height <= nav.Height; cellY++)
        {
            for (int cellX = 2; cellX + width <= nav.Width; cellX++)
            {
                bool free = true;
                for (int dy = 0; dy < height && free; dy++)
                {
                    for (int dx = 0; dx < width; dx++)
                    {
                        if (nav.IsBlocked(cellX + dx, cellY + dy))
                        {
                            free = false;
                            break;
                        }
                    }
                }
                if (free)
                {
                    x = cellX;
                    y = cellY;
                    return;
                }
            }
        }
        x = 2;
        y = 2;
    }
}
