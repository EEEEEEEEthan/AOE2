using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>教程关的目标判定与胜负语义自测。</summary>
public static class TutorialSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckObjectives(failures);
        CheckCompletion(failures);
        return failures;
    }

    private static void CheckObjectives(List<string> failures)
    {
        GameSim sim = TutorialScenario.Build(TutorialScenario.ValleyId);
        Expect(failures, sim.Tutorial != null, "tutorial scenario is attached to the sim");
        if (sim.Tutorial == null)
        {
            return;
        }
        List<TutorialObjectiveProgress> progress = sim.Tutorial.Evaluate(sim);
        Expect(failures, progress.Count == 3, "valley tutorial exposes three objectives");
        bool anyDone = false;
        foreach (TutorialObjectiveProgress item in progress)
        {
            anyDone |= item.Done;
        }
        Expect(failures, !anyDone, "tutorial objectives start unfinished");
        AdvanceTicks(sim, 12);
        Expect(failures, sim.Match != null && !sim.Match.Ended,
            "tutorial does not end while objectives are incomplete");
    }

    private static void CheckCompletion(List<string> failures)
    {
        GameSim sim = TutorialScenario.Build(TutorialScenario.ValleyId);
        sim.SpawnCompletedBuilding(5, 5, TutorialScenario.PlayerTeam, BuildingTypes.House);
        sim.SpawnVillager(12, 12, TutorialScenario.PlayerTeam, MapSetup.VillagerSpeed,
            MapSetup.VillagerCarryCapacity, MapSetup.VillagerGatherRate, 1);
        sim.SpawnVillager(13, 12, TutorialScenario.PlayerTeam, MapSetup.VillagerSpeed,
            MapSetup.VillagerCarryCapacity, MapSetup.VillagerGatherRate, 1);
        sim.Match!.RecordKill(TutorialScenario.PlayerTeam, TutorialScenario.EnemyTeam);
        sim.SimulateTick();
        Expect(failures, sim.Match.Ended, "tutorial ends once every objective is complete");
        Expect(failures, sim.Match.WinnerTeam == TutorialScenario.PlayerTeam,
            "tutorial victory goes to the player team");
        Expect(failures, sim.Match.Reason == VictoryReason.Tutorial,
            "tutorial victory uses the tutorial reason");
    }
}
