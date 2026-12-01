using System.Collections.Generic;
using AoeSim;
using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>队伍/同盟语义：同队免伤、共享视野、按队伍判胜负与确定性。</summary>
public static partial class KernelSelfTest
{
    private static void CheckTeams(List<string> failures)
    {
        CheckTeamFriendlyFire(failures);
        CheckTeamSharedVision(failures);
        CheckTeamExplicitAttack(failures);
        CheckTeamVictory(failures);
        CheckTeamProtocol(failures);
        CheckTeamDeterminism(failures);
    }

    private static void CheckTeamFriendlyFire(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(16, 16), 701, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        long first = sim.SpawnUnit(5, 5, 0, 40, 10, 1.0, 1.0, 0.0);
        long second = sim.SpawnUnit(6, 5, 1, 40, 10, 1.0, 1.0, 0.0);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.World.IsAlive(first) && sim.World.IsAlive(second),
            "same-team players do not auto-attack each other");
    }

    private static void CheckTeamSharedVision(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(24, 24), 702, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        sim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        sim.SpawnUnit(18, 18, 1, 40, 0, 0.0, 0.0, 0.0);
        sim.SimulateTick();
        VisionGrid first = sim.VisionFor(0)!;
        VisionGrid second = sim.VisionFor(1)!;
        Expect(failures, second.VisibleAt(5, 5), "teammate vision reveals ally's unit");
        Expect(failures, first.VisibleAt(18, 18), "teammate vision is pooled both ways");
        Expect(failures, SameStates(first.States(), second.States()), "same-team players share the same visibility");
    }

    private static void CheckTeamExplicitAttack(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(16, 16), 703, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        long attacker = sim.SpawnUnit(5, 5, 0, 40, 10, 1.0, 1.0, 0.0);
        long ally = sim.SpawnUnit(6, 5, 1, 40, 10, 1.0, 1.0, 0.0);
        sim.IssueAttack(attacker, ally);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.World.IsAlive(attacker) && sim.World.IsAlive(ally),
            "explicit attack order on teammate is ignored");
    }

    private static void CheckTeamVictory(List<string> failures)
    {
        var config = new MatchConfig { Rules = VictoryCondition.Conquest };
        var sim = new GameSim(
            new NavGrid(24, 24), 704, 3, 6, config, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0, 1 });
        sim.SpawnUnit(5, 5, 0, 100, 20, 1.0, 2.0, 0.0);
        sim.SpawnUnit(12, 12, 1, 100, 0, 0.0, 0.0, 0.0);
        sim.SpawnUnit(6, 5, 2, 6, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Match != null && sim.Match.Ended, "team victory ends the match");
        Expect(failures, sim.Match != null && sim.Match.WinnerTeam == 0, "winning team is the surviving alliance");
        Expect(failures, sim.Match != null
            && sim.Match.Player(0).Winner && sim.Match.Player(1).Winner,
            "all players of the winning team are marked winners");
        Expect(failures, sim.Match != null && sim.Match.Player(2).Defeated, "losing team is defeated");
    }

    private static void CheckTeamProtocol(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(12, 12), 706, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        sim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        sim.SimulateTick();
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures, decoded.PlayerTeams.Length == 2 && decoded.PlayerTeams[0] == 0
            && decoded.PlayerTeams[1] == 0, "snapshot round-trips the player-to-team mapping");

        var welcome = new WelcomeFrame { ViewerTeam = 1, PlayerTeams = new long[] { 0, 0 } };
        WelcomeFrame welcomeDecoded = WelcomeFrame.Decode(welcome.Encode());
        Expect(failures, welcomeDecoded.PlayerTeams.Length == 2 && welcomeDecoded.PlayerTeams[1] == 0,
            "welcome frame round-trips the player-to-team mapping");
    }

    private static void CheckTeamDeterminism(List<string> failures)
    {
        Expect(failures, TeamScenarioChecksum() == TeamScenarioChecksum(),
            "team mapping scenario is deterministic");
    }

    private static long TeamScenarioChecksum()
    {
        var sim = new GameSim(
            new NavGrid(24, 24), 705, 4, 6, MatchConfig.Standard, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0, 1, 1 });
        for (int index = 0; index < 3; index++)
        {
            sim.SpawnUnit(4, 4 + index, 0, 60, 8, 1.0, 1.5, 0.2);
            sim.SpawnUnit(5, 4 + index, 1, 60, 8, 1.0, 1.5, 0.2);
            sim.SpawnUnit(18, 4 + index, 2, 60, 8, 1.0, 1.5, 0.2);
            sim.SpawnUnit(19, 4 + index, 3, 60, 8, 1.0, 1.5, 0.2);
        }
        for (int tick = 0; tick < 30; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }
}
