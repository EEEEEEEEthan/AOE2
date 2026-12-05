using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>队伍/同盟语义：同队免伤、共享视野、按队伍判胜负与确定性。</summary>
public static partial class KernelSelfTest
{
    private static void CheckTeams(List<string> failures)
    {
        CheckTeamFriendlyFire(failures);
        CheckTeamSharedVision(failures);
        CheckCartographyVision(failures);
        CheckTeamExplicitAttack(failures);
        CheckTeamVictory(failures);
        CheckTeamWonderHold(failures);
        CheckTeamRelicHold(failures);
        CheckTeamProtocol(failures);
        CheckPlayerRelationOverrides(failures);
        CheckTeamDeterminism(failures);
    }

    private static void CheckPlayerRelationOverrides(List<string> failures)
    {
        var friendly = new GameSim(
            new NavGrid(16, 16), 720, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 1 });
        long first = friendly.SpawnUnit(5, 5, 0, 40, 10, 1.0, 1.0, 0.0);
        long second = friendly.SpawnUnit(6, 5, 1, 40, 10, 1.0, 1.0, 0.0);
        Expect(failures, friendly.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Ally),
            "diplomacy override changes the relation matrix");
        for (int tick = 0; tick < 60; tick++)
        {
            friendly.SimulateTick();
        }
        Expect(failures, friendly.World.IsAlive(first) && friendly.World.IsAlive(second),
            "allied cross-team players no longer auto-attack each other");

        var vision = new GameSim(
            new NavGrid(24, 24), 721, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 1 });
        vision.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        vision.SpawnUnit(18, 18, 1, 40, 0, 0.0, 0.0, 0.0);
        vision.SimulateTick();
        Expect(failures, !vision.VisionFor(1)!.VisibleAt(5, 5),
            "enemy players do not share vision");
        vision.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Ally);
        vision.SimulateTick();
        Expect(failures, !vision.VisionFor(1)!.VisibleAt(5, 5)
            && !vision.VisionFor(0)!.VisibleAt(18, 18),
            "cross-team allies do not share vision");
        // 异队盟友即使双方都研究制图学也不共享：制图学是队伍内视野。
        vision.Progress(0).Research |= TechCatalog.ResearchBit(TechCatalog.TechCartography);
        vision.Progress(1).Research |= TechCatalog.ResearchBit(TechCatalog.TechCartography);
        vision.SimulateTick();
        Expect(failures, !vision.VisionFor(1)!.VisibleAt(5, 5)
            && !vision.VisionFor(0)!.VisibleAt(18, 18),
            "cartography shares vision only within the same team");
        vision.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Neutral);
        vision.SimulateTick();
        Expect(failures, !vision.VisionFor(1)!.VisibleAt(5, 5),
            "neutral players stop sharing vision");
        vision.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Enemy);
        Expect(failures, vision.World.Teams.AreHostile(0, 1)
            && !vision.World.Teams.AreHostile(0, 0),
            "enemy relation marks players hostile but not self");

        var neutral = new GameSim(
            new NavGrid(16, 16), 722, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 1 });
        long belligerent = neutral.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0);
        long passive = neutral.SpawnUnit(6, 5, 1, 100, 10, 1.0, 1.0, 0.0);
        neutral.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Neutral);
        neutral.IssueAttack(belligerent, passive);
        for (int tick = 0; tick < 60; tick++)
        {
            neutral.SimulateTick();
        }
        Expect(failures, HpOf(neutral, passive) < 100 && HpOf(neutral, belligerent) == 100,
            "explicitly attacked neutral player does not retaliate");

        var civilWar = new GameSim(
            new NavGrid(16, 16), 723, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        long royalist = civilWar.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0);
        long rebel = civilWar.SpawnUnit(6, 5, 1, 100, 10, 1.0, 1.0, 0.0);
        civilWar.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Enemy);
        civilWar.IssueAttack(royalist, rebel);
        for (int tick = 0; tick < 60; tick++)
        {
            civilWar.SimulateTick();
        }
        Expect(failures, HpOf(civilWar, rebel) < 100,
            "same-team players set to enemy can fight each other");

        var heal = new GameSim(
            new NavGrid(16, 16), 724, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 1 });
        long monk = heal.SpawnMonk(5, 5, 0, 30, 1.0, 2, 1, 10, 4.0, 0);
        long patient = heal.SpawnUnit(6, 5, 1, 40, 0, 0.0, 0.0, 0.0);
        heal.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 20L);
        heal.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Ally);
        heal.IssueHeal(monk, patient);
        for (int tick = 0; tick < 60; tick++)
        {
            heal.SimulateTick();
        }
        Expect(failures, HpOf(heal, patient) > 20,
            "allied cross-team monk can heal the ally");
    }

    private static long HpOf(GameSim sim, long entity) =>
        sim.World.GetValue(entity, SimComponents.Health, SimComponents.Hp);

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
        Expect(failures, first.VisibleAt(5, 5) && !first.VisibleAt(18, 18),
            "teammate vision is independent before cartography");
        Expect(failures, second.VisibleAt(18, 18) && !second.VisibleAt(5, 5),
            "teammate vision is independent before cartography in both directions");
        // 任一队友研究制图学后，全队共享视野（这里让玩家 1 研究，验证跨成员聚合）。
        sim.Progress(1).Research |= TechCatalog.ResearchBit(TechCatalog.TechCartography);
        sim.SimulateTick();
        Expect(failures, second.VisibleAt(5, 5), "cartography reveals ally's unit");
        Expect(failures, first.VisibleAt(18, 18), "cartography pools vision both ways");
        Expect(failures, SameStates(first.States(), second.States()),
            "cartography gives same-team players the same visibility");
    }

    /// <summary>
    /// 制图学（AOE-320）：市场承载、封建时代；研究前同队视野各自独立，任一同队成员研究后
    /// 队伍视野双向共享，且该场景的校验和确定。
    /// </summary>
    private static void CheckCartographyVision(List<string> failures)
    {
        var sim = new GameSim(
            new NavGrid(24, 24), 730, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        sim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        sim.SpawnUnit(18, 18, 1, 40, 0, 0.0, 0.0, 0.0);
        sim.Progress(0).Age = TechCatalog.AgeFeudal;
        sim.AddResource(0, GameSim.ResourceFood, 500);
        sim.AddResource(0, GameSim.ResourceGold, 500);
        SpawnCompleteBuilding(sim, BuildingTypes.Market, 8, 8, 0);
        sim.SimulateTick();
        Expect(failures, TechCatalog.RequiredBuilding(TechCatalog.TechCartography) == BuildingTypes.Market
            && TechCatalog.RequiredAge(TechCatalog.TechCartography) == TechCatalog.AgeFeudal,
            "cartography is a feudal market tech");
        Expect(failures, !sim.VisionFor(1)!.VisibleAt(5, 5),
            "no shared vision before cartography");
        Expect(failures, sim.Research(0, TechCatalog.TechCartography),
            "cartography research starts at the market");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechCartography) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechCartography), "cartography completes");
        Expect(failures, sim.VisionFor(1)!.VisibleAt(5, 5)
            && sim.VisionFor(0)!.VisibleAt(18, 18),
            "team vision is shared after cartography");
        Expect(failures, CartographyScenarioChecksum() == CartographyScenarioChecksum(),
            "cartography scenario is deterministic");
    }

    private static long CartographyScenarioChecksum()
    {
        var sim = new GameSim(
            new NavGrid(24, 24), 731, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        sim.SpawnUnit(5, 5, 0, 40, 0, 0.0, 0.0, 0.0);
        sim.SpawnUnit(18, 18, 1, 40, 0, 0.0, 0.0, 0.0);
        sim.Progress(1).Research |= TechCatalog.ResearchBit(TechCatalog.TechCartography);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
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

    private static void CheckTeamWonderHold(List<string> failures)
    {
        var tolerant = new MatchConfig { Rules = VictoryCondition.Wonder, WonderHoldTicks = 20 };
        var sim = new GameSim(
            new NavGrid(16, 16), 707, 2, 6, tolerant, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        long wonder = sim.SpawnWonder(3, 3, 0, 100);
        sim.CompleteWonder(wonder);
        sim.SpawnUnit(12, 12, 1, 100, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Match != null
            && sim.Match.Player(0).WonderHold == 5 && sim.Match.Player(1).WonderHold == 5,
            "team wonder hold increments once per tick and stays in sync");

        var decisive = new MatchConfig { Rules = VictoryCondition.Wonder, WonderHoldTicks = 5 };
        var win = new GameSim(
            new NavGrid(16, 16), 708, 2, 6, decisive, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        long winnerWonder = win.SpawnWonder(3, 3, 0, 100);
        win.CompleteWonder(winnerWonder);
        win.SpawnUnit(12, 12, 1, 100, 0, 0.0, 0.0, 0.0);
        for (int tick = 0; tick < 5; tick++)
        {
            win.SimulateTick();
        }
        Expect(failures, win.Match != null && win.Match.Ended && win.Match.WinnerTeam == 0,
            "team wonder victory triggers at the configured hold ticks");
    }

    private static void CheckTeamRelicHold(List<string> failures)
    {
        var config = new MatchConfig { Rules = VictoryCondition.Relic, RelicHoldTicks = 20 };
        var sim = new GameSim(
            new NavGrid(16, 16), 709, 2, 6, config, null,
            GameSim.DefaultFieldCacheCapacity, null, new long[] { 0, 0 });
        sim.SpawnUnit(3, 3, 0, 100, 0, 0.0, 0.0, 0.0);
        sim.SpawnUnit(12, 12, 1, 100, 0, 0.0, 0.0, 0.0);
        long relic = sim.SpawnRelic(7, 7);
        // 圣物由同队另一名玩家持有，队伍应共享集齐判定与计时。
        sim.SetRelicHolder(relic, 1);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Match != null
            && sim.Match.Player(0).RelicHold == 5 && sim.Match.Player(1).RelicHold == 5,
            "team relic hold is shared across teammates and increments once per tick");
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

        sim.SetDiplomacyRelation(0, 1, (long)PlayerRelation.Neutral);
        SnapshotFrame relationFrame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        SnapshotFrame relationDecoded = SnapshotFrame.Decode(relationFrame.Encode());
        Expect(failures, relationDecoded.PlayerRelations.Length == 4
            && relationDecoded.PlayerRelations[1] == (long)PlayerRelation.Neutral
            && relationDecoded.PlayerRelations[2] == (long)PlayerRelation.Neutral,
            "snapshot round-trips the player relation matrix");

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
