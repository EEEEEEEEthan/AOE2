using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 六文明团队加成语义：只在有队友时对全队生效，按同队文明人数叠加，
/// 覆盖训练、视野、抗招降、治疗、生产队列与界面同源口径，以及存档/录像/确定性。
/// </summary>
public static class TeamBonusSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckCatalogFlags(failures);
        CheckTeamActivation(failures);
        CheckBritonsArcheryTraining(failures);
        CheckGothsBarracksTraining(failures);
        CheckFranksKnightVision(failures);
        CheckMongolsScoutVision(failures);
        CheckTeutonsResistance(failures);
        CheckTeutonBuildingExempt(failures);
        CheckByzantinesHealing(failures);
        CheckSaveKeepsTeamBonus(failures);
        CheckReplayKeepsTeamBonus(failures);
        CheckDeterminism(failures);
        return failures;
    }

    private static GameSim Build(long seed, long[] civs, long[]? teams) =>
        new(
            new NavGrid(32, 32), seed, civs.Length, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, civs, teams);

    private static void GrantResources(GameSim sim, long player)
    {
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(player, kind, 5000);
        }
        sim.AddPopulationCap(player, 50);
    }

    private static long Sight(GameSim sim, long player, long unitType) =>
        VisionSystem.SightRadius(
            sim.World, player, false, BuildingTypes.None, true, unitType,
            UnitDefs.Get(unitType).ArmorClass, false);

    private static long BaseSightTiles(long unitType) =>
        Fixed.FromFloat(UnitDefs.Get(unitType).SightTiles);

    private static void CheckCatalogFlags(List<string> failures)
    {
        Expect(failures, !CivilizationCatalog.Get(CivilizationCatalog.Generic).TeamBonusImplemented,
            "generic civilization has no implemented team bonus");
        foreach (long civ in CivilizationCatalog.可选文明编号列表)
        {
            Expect(failures, CivilizationCatalog.Get(civ).TeamBonusImplemented,
                $"{CivilizationCatalog.Name(civ)} team bonus is marked implemented");
        }
        Expect(failures,
            TechCatalog.训练建筑目标(BuildingTypes.ArcheryRange) == TechCatalog.目标靶场训练,
            "archery range maps to its training target");
        Expect(failures,
            TechCatalog.效果对象名称(TechCatalog.目标靶场训练) == "靶场训练",
            "archery training target has a readable name");
    }

    private static void CheckTeamActivation(List<string> failures)
    {
        var single = Build(900, new[] { CivilizationCatalog.Longbow }, null);
        long baseTicks = UnitCatalog.Ticks(UnitDefs.Archer);
        Expect(failures,
            ProductionSystem.有效训练耗时(
                single.World, 0, AoeSim.研究位图.空, UnitDefs.Archer, BuildingTypes.ArcheryRange)
                == baseTicks,
            "single player does not receive own team bonus");

        var split = Build(
            900,
            new[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        Expect(failures,
            ProductionSystem.有效训练耗时(
                split.World, 0, AoeSim.研究位图.空, UnitDefs.Archer, BuildingTypes.ArcheryRange)
                == baseTicks,
            "different teams do not share team bonus");

        var teamed = Build(
            900,
            new[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        long expected = baseTicks * Fixed.Scale / (Fixed.Scale + 13107);
        Expect(failures,
            ProductionSystem.有效训练耗时(
                teamed.World, 0, AoeSim.研究位图.空, UnitDefs.Archer, BuildingTypes.ArcheryRange)
                == expected,
            "teamed Britons speeds up own archery range");
        Expect(failures,
            ProductionSystem.有效训练耗时(
                teamed.World, 1, AoeSim.研究位图.空, UnitDefs.Archer, BuildingTypes.ArcheryRange)
                == expected,
            "teammate shares Britons archery range bonus");
    }

    private static void CheckBritonsArcheryTraining(List<string> failures)
    {
        var sim = Build(
            901,
            new[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        long archery = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.ArcheryRange);
        long barracks = sim.SpawnCompletedBuilding(9, 4, 0, BuildingTypes.Barracks);
        GrantResources(sim, 0);
        long baseTicks = UnitCatalog.Ticks(UnitDefs.Archer);
        long expected = baseTicks * Fixed.Scale / (Fixed.Scale + 13107);
        Expect(failures, sim.Train(archery, UnitDefs.Archer), "archery range trains archer");
        Expect(failures,
            sim.World.GetValue(archery, SimComponents.Production, SimComponents.ProdTicksTotal)
                == expected
            && sim.World.GetValue(archery, SimComponents.Production, SimComponents.ProdTicksLeft)
                == expected,
            "production queue timer uses the teamed archery speed");
        Expect(failures,
            ProductionSystem.有效训练耗时(
                sim.World, 0, AoeSim.研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks)
                == UnitCatalog.Ticks(UnitDefs.Swordsman),
            "Britons team bonus does not speed up barracks");
        Expect(failures,
            sim.World.GetValue(barracks, SimComponents.Production, SimComponents.ProdTicksTotal) == 0,
            "unused barracks keeps empty production timer");
    }

    private static void CheckGothsBarracksTraining(List<string> failures)
    {
        var split = Build(
            902,
            new[] { CivilizationCatalog.Goths, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        long singleGoths = ProductionSystem.有效训练耗时(
            split.World, 0, AoeSim.研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks);
        long singleGeneric = ProductionSystem.有效训练耗时(
            split.World, 1, AoeSim.研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks);
        long genericBase = UnitCatalog.Ticks(UnitDefs.Swordsman);
        Expect(failures, singleGoths < genericBase, "Goths own civ bonus still applies solo");
        Expect(failures, singleGeneric == genericBase, "solo generic has no training bonus");

        var team = Build(
            902,
            new[] { CivilizationCatalog.Goths, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        long teamedGoths = ProductionSystem.有效训练耗时(
            team.World, 0, AoeSim.研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks);
        long teamedGeneric = ProductionSystem.有效训练耗时(
            team.World, 1, AoeSim.研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks);
        long expectedGeneric = genericBase * Fixed.Scale / (Fixed.Scale + 13107);
        Expect(failures, teamedGoths < singleGoths, "Goths team bonus further speeds own barracks");
        Expect(failures, teamedGeneric == expectedGeneric,
            "Goths teammate gets +20% barracks training speed");
        Expect(failures,
            ProductionSystem.有效训练耗时(
                team.World, 1, AoeSim.研究位图.空, UnitDefs.Archer, BuildingTypes.ArcheryRange)
                == UnitCatalog.Ticks(UnitDefs.Archer),
            "Goths team bonus does not speed up archery range");

        long barracks = team.SpawnCompletedBuilding(4, 4, 1, BuildingTypes.Barracks);
        GrantResources(team, 1);
        Expect(failures, team.Train(barracks, UnitDefs.Swordsman),
            "teammate barracks starts training");
        Expect(failures,
            team.World.GetValue(barracks, SimComponents.Production, SimComponents.ProdTicksTotal)
                == expectedGeneric,
            "teammate barracks queue timer matches team bonus formula");
    }

    private static void CheckFranksKnightVision(List<string> failures)
    {
        var split = Build(
            903,
            new[] { CivilizationCatalog.Franks, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        Expect(failures, Sight(split, 0, UnitDefs.Knight) == BaseSightTiles(UnitDefs.Knight),
            "solo Franks knight gets no team vision bonus");

        var team = Build(
            903,
            new[] { CivilizationCatalog.Franks, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        long bonus = Fixed.FromInt(2);
        foreach (long knightFamily in new[] { UnitDefs.Knight, UnitDefs.Cavalier, UnitDefs.Paladin })
        {
            Expect(failures, Sight(team, 0, knightFamily) == BaseSightTiles(knightFamily) + bonus,
                $"Franks teammate sees +2 on knight family {knightFamily}");
            Expect(failures, Sight(team, 1, knightFamily) == BaseSightTiles(knightFamily) + bonus,
                $"Franks team bonus is shared for knight family {knightFamily}");
        }
        Expect(failures, Sight(team, 0, UnitDefs.Swordsman) == BaseSightTiles(UnitDefs.Swordsman),
            "Franks team bonus does not touch infantry");
        Expect(failures, Sight(team, 0, UnitDefs.Scout) == BaseSightTiles(UnitDefs.Scout),
            "Franks team bonus does not leak onto scout cavalry");

        var stacked = Build(
            904,
            new[]
            {
                CivilizationCatalog.Franks,
                CivilizationCatalog.Franks,
                CivilizationCatalog.Generic,
            },
            new long[] { 0, 0, 0 });
        Expect(failures,
            Sight(stacked, 2, UnitDefs.Knight) == BaseSightTiles(UnitDefs.Knight) + Fixed.FromInt(4),
            "duplicate Franks teammates stack knight vision bonus");

        var reveal = Build(
            905,
            new[] { CivilizationCatalog.Franks, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        reveal.SpawnUnit(5, 5, 1, UnitDefs.Knight);
        AdvanceTicks(reveal, 1);
        Expect(failures, reveal.VisionFor(1)!.VisibleAt(12, 5),
            "Franks teammate knight actually reveals tiles at +2 radius");
        Expect(failures, !reveal.VisionFor(1)!.VisibleAt(13, 5),
            "boosted vision remains bounded by the new radius");

        var plainReveal = Build(
            905,
            new[] { CivilizationCatalog.Generic, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        plainReveal.SpawnUnit(5, 5, 1, UnitDefs.Knight);
        AdvanceTicks(plainReveal, 1);
        Expect(failures, !plainReveal.VisionFor(1)!.VisibleAt(12, 5),
            "knight without Franks teammate keeps base vision radius");
    }

    private static void CheckMongolsScoutVision(List<string> failures)
    {
        var split = Build(
            906,
            new[] { CivilizationCatalog.Mongols, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        Expect(failures, Sight(split, 0, UnitDefs.Scout) == BaseSightTiles(UnitDefs.Scout),
            "solo Mongols scout gets no team vision bonus");

        var team = Build(
            906,
            new[] { CivilizationCatalog.Mongols, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        long bonus = Fixed.FromInt(2);
        foreach (long scoutFamily in new[] { UnitDefs.Scout, UnitDefs.LightCavalry, UnitDefs.Hussar })
        {
            Expect(failures, Sight(team, 0, scoutFamily) == BaseSightTiles(scoutFamily) + bonus,
                $"Mongols teammate sees +2 on scout family {scoutFamily}");
            Expect(failures, Sight(team, 1, scoutFamily) == BaseSightTiles(scoutFamily) + bonus,
                $"Mongols team bonus is shared for scout family {scoutFamily}");
        }
        Expect(failures, Sight(team, 0, UnitDefs.Knight) == BaseSightTiles(UnitDefs.Knight),
            "Mongols team bonus does not leak onto knight family");
    }

    private static long ConvertProgressAfterOneTick(
        long[] civs, long[] teams, long targetPlayer, long targetResistance, bool targetIsMonk)
    {
        GameSim sim = Build(907, civs, teams);
        long converter = sim.SpawnMonk(
            5, 5, 2, 60, 0.0, 10, 10, 30, 1.5, 0);
        long target = targetIsMonk
            ? sim.SpawnMonk(5, 6, targetPlayer, 60, 0.0, 0, 10, 30, 1.5, targetResistance)
            : sim.SpawnUnit(5, 6, targetPlayer, 100, 0, 0.0, 0.0, 0.0);
        if (targetIsMonk)
        {
            sim.Progress(2).Research = TechCatalog.ResearchBit(TechCatalog.TechAtonement);
        }
        sim.IssueConvert(converter, target);
        sim.SimulateTick();
        return sim.World.GetValue(converter, SimComponents.Monk, SimComponents.ConvertProgress);
    }

    private static void CheckTeutonsResistance(List<string> failures)
    {
        long[] civs = { CivilizationCatalog.Teutons, CivilizationCatalog.Generic, CivilizationCatalog.Generic };
        // 目标玩家 1 与条顿同队：普通单位抗招降 +2，单次进度 10 -> 8。
        long teamedProgress = ConvertProgressAfterOneTick(civs, new long[] { 0, 0, 1 }, 1, 0, false);
        Expect(failures, teamedProgress == 8,
            $"Teutons teammate grants +2 conversion resistance (got {teamedProgress})");
        // 目标玩家 1 独队、条顿在其他队：不生效，进度保持 10。
        long splitProgress = ConvertProgressAfterOneTick(civs, new long[] { 0, 1, 0 }, 1, 0, false);
        Expect(failures, splitProgress == 10,
            $"conversion resistance skips non-teammates (got {splitProgress})");
        // 独狼条顿玩家自己的单位也不吃团队加成。
        long soloProgress = ConvertProgressAfterOneTick(civs, new long[] { 0, 1, 1 }, 0, 0, false);
        Expect(failures, soloProgress == 10,
            $"solo Teutons does not grant conversion resistance (got {soloProgress})");
        // 僧侣目标既有抗性 5 再叠团队 +2：进度 10 - 7 = 3。
        long monkProgress = ConvertProgressAfterOneTick(civs, new long[] { 0, 0, 1 }, 1, 5, true);
        Expect(failures, monkProgress == 3,
            $"Teutons team bonus stacks with stored monk resistance (got {monkProgress})");
    }

    private static void CheckTeutonBuildingExempt(List<string> failures)
    {
        long[] civs = { CivilizationCatalog.Teutons, CivilizationCatalog.Generic, CivilizationCatalog.Generic };
        var sim = Build(908, civs, new long[] { 0, 0, 1 });
        long converter = sim.SpawnMonk(5, 5, 2, 60, 0.0, 10, 10, 30, 1.5, 0);
        long building = sim.SpawnCompletedBuilding(5, 6, 1, BuildingTypes.House);
        sim.Progress(2).Research = TechCatalog.ResearchBit(TechCatalog.TechRedemption);
        sim.IssueConvert(converter, building);
        sim.SimulateTick();
        Expect(failures,
            sim.World.GetValue(converter, SimComponents.Monk, SimComponents.ConvertProgress) == 10,
            "Teutons team bonus does not slow down building conversion");
    }

    private static void CheckByzantinesHealing(List<string> failures)
    {
        long HealOnce(long[] civs, long[]? teams, long healerPlayer, long healRate)
        {
            GameSim sim = Build(909, civs, teams);
            long healer = sim.SpawnMonk(
                5, 5, healerPlayer, 60, 0.0, healRate, 10, 30, 1.5, 0);
            long patient = sim.SpawnUnit(5, 6, healerPlayer, 100, 0, 0.0, 0.0, 0.0);
            sim.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 40);
            sim.IssueHeal(healer, patient);
            sim.SimulateTick();
            return sim.World.GetValue(patient, SimComponents.Health, SimComponents.Hp) - 40;
        }

        long[] byzPair = { CivilizationCatalog.Byzantines, CivilizationCatalog.Generic };
        Expect(failures, HealOnce(byzPair, new long[] { 0, 0 }, 1, 10) == 15,
            "Byzantine teammate boosts allied monk healing 10 -> 15");
        Expect(failures, HealOnce(byzPair, new long[] { 0, 0 }, 1, 12) == 18,
            "Byzantine team bonus scales stacked tech heal rate 12 -> 18");
        Expect(failures, HealOnce(byzPair, new long[] { 0, 1 }, 0, 10) == 10,
            "solo Byzantines monk keeps base heal rate");
        Expect(failures, HealOnce(new[] { CivilizationCatalog.Byzantines }, null, 0, 10) == 10,
            "single player Byzantine match keeps base heal rate");
        Expect(failures,
            HealOnce(
                new[]
                {
                    CivilizationCatalog.Byzantines,
                    CivilizationCatalog.Byzantines,
                    CivilizationCatalog.Generic,
                },
                new long[] { 0, 0, 0 }, 2, 10) == 20,
            "duplicate Byzantine teammates stack healing bonus");
    }

    private static void CheckSaveKeepsTeamBonus(List<string> failures)
    {
        long seed = 910;
        MapData map = MapGenerator.Generate(MapType.Arabia, seed, 2);
        long[] civs = { CivilizationCatalog.Longbow, CivilizationCatalog.Generic };
        long[] teams = { 0, 0 };
        GameSim original = MapSetup.BuildGeneratedMatch(map, seed, 2, 6, MatchConfig.Standard, civs, teams);
        AdvanceTicks(original, 10);
        MatchSaveData data = MatchSaveData.Build(original, map, "团队加成存档", 1);
        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_teambonus_save_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            data.Save(path);
            GameSim restored = MatchSaveData.Load(path).Restore();
            Expect(failures, restored.Teams.SameTeam(0, 1), "save restores team mapping");
            Expect(failures, restored.Civ(0) == CivilizationCatalog.Longbow,
                "save restores player civilization");
            long baseTicks = UnitCatalog.Ticks(UnitDefs.Archer);
            long expected = baseTicks * Fixed.Scale / (Fixed.Scale + 13107);
            Expect(failures,
                ProductionSystem.有效训练耗时(
                    restored.World, 1, restored.PlayerResearch(1), UnitDefs.Archer,
                    BuildingTypes.ArcheryRange) == expected,
                "restored team still receives Britons archery bonus");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static void CheckReplayKeepsTeamBonus(List<string> failures)
    {
        long seed = 911;
        MapData map = MapGenerator.Generate(MapType.Arabia, seed, 2);
        long[] civs = { CivilizationCatalog.Franks, CivilizationCatalog.Generic };
        long[] teams = { 0, 0 };
        GameSim sim = MapSetup.BuildGeneratedMatch(map, seed, 2, 6, MatchConfig.Standard, civs, teams);
        var session = new LocalSession(sim);
        var recorder = new ReplayRecorder(
            map, seed, 2, sim.Lockstep.TicksPerTurn, sim.Match!.Config,
            new[] { (int)CivilizationCatalog.Franks, (int)CivilizationCatalog.Generic }, teams);
        session.Server.Recorder = recorder;
        for (int tick = 0; tick < 12; tick++)
        {
            session.Step();
            recorder.NoteTick(sim.World.Tick);
        }
        ReplayData data = recorder.Build(session.Checksum());
        string path = Path.Combine(
            Path.GetTempPath(), $"aoe2_teambonus_replay_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            data.Save(path);
            ReplayData loaded = ReplayData.Load(path);
            var replay = new ReplaySession(loaded);
            Expect(failures, replay.Server.Sim.Teams.SameTeam(0, 1),
                "replay restores team mapping");
            Expect(failures, replay.Server.Sim.Civ(1) == CivilizationCatalog.Generic,
                "replay restores teammate civilization");
            Expect(failures,
                Sight(replay.Server.Sim, 1, UnitDefs.Knight)
                    == BaseSightTiles(UnitDefs.Knight) + Fixed.FromInt(2),
                "replay restores Franks team knight vision bonus");
            int guard = (int)loaded.FinalTick + 30;
            while (!replay.Finished && guard-- > 0)
            {
                replay.Step();
            }
            Expect(failures, !replay.ChecksumMismatch,
                "team bonus replay checksum matches the recording");
        }
        finally
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }

    private static long TeamScenarioChecksum(long[] teams)
    {
        var sim = Build(
            912,
            new[]
            {
                CivilizationCatalog.Byzantines,
                CivilizationCatalog.Franks,
                CivilizationCatalog.Generic,
            },
            teams);
        long healer = sim.SpawnMonk(5, 5, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long patient = sim.SpawnUnit(5, 6, 0, 100, 0, 0.0, 0.0, 0.0);
        sim.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 20);
        sim.IssueHeal(healer, patient);
        sim.SpawnUnit(8, 8, 1, UnitDefs.Knight);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckDeterminism(List<string> failures)
    {
        long[] teamed = { 0, 0, 1 };
        long[] split = { 0, 1, 2 };
        long first = TeamScenarioChecksum(teamed);
        long second = TeamScenarioChecksum(teamed);
        Expect(failures, first == second, "team bonus scenario is deterministic");
        Expect(failures, first != TeamScenarioChecksum(split),
            "team bonuses change the simulation checksum");
        var sim = Build(
            913,
            new[] { CivilizationCatalog.Franks, CivilizationCatalog.Generic },
            new long[] { 0, 0 });
        sim.SpawnUnit(4, 4, 1, UnitDefs.Knight);
        sim.SimulateTick();
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        bool matched = false;
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Kind == EntityKind.Unit && entity.UnitType == UnitDefs.Knight)
            {
                matched = entity.Sight == BaseSightTiles(UnitDefs.Knight) + Fixed.FromInt(2);
                break;
            }
        }
        Expect(failures, matched, "snapshot sight matches team-boosted knight vision");
    }
}
