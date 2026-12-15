using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>僧侣治疗/转化与圣物语义。</summary>
public static partial class KernelSelfTest
{
    private static void CheckMonk(List<string> failures)
    {
        var heal = new GameSim(new NavGrid(16, 16), 101);
        long healer = heal.SpawnMonk(5, 5, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long ally = heal.SpawnUnit(5, 6, 0, 100, 0, 0.0, 0.0, 0.0);
        heal.World.SetValue(ally, SimComponents.Health, SimComponents.Hp, 40);
        heal.IssueHeal(healer, ally);
        for (int tick = 0; tick < 3; tick++)
        {
            heal.SimulateTick();
        }
        Expect(failures,
            heal.World.GetValue(ally, SimComponents.Health, SimComponents.Hp) == 70,
            "monk heals friendly up to max");
        for (int tick = 0; tick < 20; tick++)
        {
            heal.SimulateTick();
        }
        Expect(failures,
            heal.World.GetValue(ally, SimComponents.Health, SimComponents.Hp) == 100,
            "monk heal capped at max hp");

        long enemy = heal.SpawnUnit(6, 5, 1, 100, 0, 0.0, 0.0, 0.0);
        heal.World.SetValue(enemy, SimComponents.Health, SimComponents.Hp, 40);
        heal.IssueHeal(healer, enemy);
        Expect(failures,
            heal.World.GetValue(healer, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "heal ignores enemy target");

        var convert = new GameSim(new NavGrid(16, 16), 102);
        long monk = convert.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long victim = convert.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        convert.IssueConvert(monk, victim);
        for (int tick = 0; tick < 3; tick++)
        {
            convert.SimulateTick();
        }
        Expect(failures,
            convert.World.GetValue(victim, SimComponents.Team, SimComponents.TeamId) == 0,
            "convert flips target team at threshold");
        Expect(failures,
            convert.World.GetValue(monk, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "convert resets monk after success");

        var resist = new GameSim(new NavGrid(16, 16), 103);
        long converter = resist.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long resistant = resist.SpawnMonk(5, 6, 1, 60, 0.0, 0, 10, 30, 1.5, 25);
        resist.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechAtonement);
        resist.IssueConvert(converter, resistant);
        for (int tick = 0; tick < 5; tick++)
        {
            resist.SimulateTick();
        }
        Expect(failures,
            resist.World.GetValue(resistant, SimComponents.Team, SimComponents.TeamId) == 1,
            "conversion resistance slows conversion");
        for (int tick = 0; tick < 40; tick++)
        {
            resist.SimulateTick();
        }
        Expect(failures,
            resist.World.GetValue(resistant, SimComponents.Team, SimComponents.TeamId) == 0,
            "resistant target still converts eventually");

        var interrupt = new GameSim(new NavGrid(16, 16), 104);
        long damaged = interrupt.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long prey = interrupt.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        interrupt.IssueConvert(damaged, prey);
        interrupt.SimulateTick();
        long progressBefore = interrupt.World.GetValue(damaged, SimComponents.Monk, SimComponents.ConvertProgress);
        interrupt.World.SetValue(damaged, SimComponents.Health, SimComponents.Hp, 50);
        interrupt.SimulateTick();
        long progressAfterHit = interrupt.World.GetValue(damaged, SimComponents.Monk, SimComponents.ConvertProgress);
        Expect(failures, progressBefore == 10, "convert progress accumulates");
        Expect(failures, progressAfterHit == 20, "monk damage does not reset convert progress");

        interrupt.World.SetValue(
            prey,
            SimComponents.Position,
            SimComponents.X,
            AoeSim.Fixed.FromInt(14));
        interrupt.SimulateTick();
        Expect(failures,
            interrupt.World.GetValue(damaged, SimComponents.Monk, SimComponents.ConvertProgress) == 0,
            "target leaving range resets convert progress");

        var mover = new GameSim(new NavGrid(16, 16), 105);
        long moving = mover.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long mark = mover.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        mover.IssueConvert(moving, mark);
        mover.SimulateTick();
        Expect(failures,
            mover.World.GetValue(moving, SimComponents.Monk, SimComponents.ConvertProgress) == 10,
            "convert progress before move");
        mover.IssueMove(moving, 12, 12);
        Expect(failures,
            mover.World.GetValue(moving, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle
                && mover.World.GetValue(moving, SimComponents.Monk, SimComponents.ConvertProgress) == 0,
            "moving interrupts convert progress");
        mover.SimulateTick();
        Expect(failures,
            mover.World.GetValue(moving, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "interrupted monk stays idle");

        Expect(failures, MonkDeterminismChecksum() == MonkDeterminismChecksum(), "monk behavior deterministic");
    }

    private static long MonkDeterminismChecksum()
    {
        var sim = new GameSim(new NavGrid(20, 20), 111, 2, 6);
        long first = sim.SpawnMonk(4, 5, 0, 60, 0.1, 5, 6, 24, 2.0, 0);
        long second = sim.SpawnMonk(4, 8, 0, 60, 0.1, 5, 6, 24, 2.0, 0);
        long patient = sim.SpawnUnit(5, 5, 0, 100, 0, 0.0, 0.0, 0.0);
        sim.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 30);
        long foe = sim.SpawnUnit(10, 8, 1, 100, 0, 0.0, 0.0, 0.0);
        sim.IssueHeal(first, patient);
        sim.IssueConvert(second, foe);
        long checksum = 0;
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
            checksum = sim.World.Checksum();
        }
        return checksum;
    }

    private static void CheckRelic(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 201);
        long slot = sim.SpawnRelicSlot(7, 5, 0, 1, 5);
        long relic = sim.SpawnRelic(5, 6);
        long monk = sim.SpawnMonk(5, 5, 0, 60, 0.5, 0, 0, 0, 2.0, 0);
        sim.IssuePickupRelic(monk, relic);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Relic, SimComponents.Carrier) == monk,
            "monk picks up relic");
        Expect(failures, sim.RelicCountOf(0) == 1, "carried relic counts for team");
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Position, SimComponents.X)
                == sim.World.GetValue(monk, SimComponents.Position, SimComponents.X),
            "carried relic follows monk position");

        sim.IssueDepositRelic(monk, slot);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Relic, SimComponents.StoredIn) == slot,
            "monk deposits relic into slot");
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Relic, SimComponents.Carrier) == -1,
            "deposited relic no longer carried");
        Expect(failures, sim.RelicCountOf(0) == 1, "stored relic counts for slot team");

        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        long goldAfter = sim.Resource(0, GameSim.ResourceGold);
        Expect(failures, goldAfter - goldBefore == 2, "stored relic generates gold per period");

        long second = sim.SpawnRelic(6, 6);
        sim.World.SetValue(second, SimComponents.Relic, SimComponents.Carrier, -1);
        sim.World.SetValue(second, SimComponents.Relic, SimComponents.StoredIn, slot);
        sim.SimulateTick();
        Expect(failures, sim.RelicCountOf(0) == 2, "multiple relics counted");
        long goldTwoBefore = sim.Resource(0, GameSim.ResourceGold);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.Resource(0, GameSim.ResourceGold) - goldTwoBefore == 2,
            "gold generation stacks linearly with relics");
    }

    /// <summary>表现层经内核纯数据构造的治疗/招降/拾取/存放四条指令都应落到模拟层。</summary>
    private static void CheckMonkCommands(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 301);
        long monk = sim.SpawnMonk(5, 5, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long patient = sim.SpawnUnit(5, 6, 0, 100, 0, 0.0, 0.0, 0.0);
        sim.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 40);
        ApplyCommands(sim, new[] { new AoeSim.LockstepCommand(0, AoeSim.LockstepCommand.KindHeal, monk, 0, 0, patient) });
        sim.SimulateTick();
        Expect(failures,
            sim.World.GetValue(patient, SimComponents.Health, SimComponents.Hp) == 50,
            "command factory heal reaches simulation");

        long foe = sim.SpawnUnit(6, 5, 1, 100, 0, 0.0, 0.0, 0.0);
        ApplyCommands(sim, new[] { new AoeSim.LockstepCommand(0, AoeSim.LockstepCommand.KindConvert, monk, 0, 0, foe) });
        for (int tick = 0; tick < 4; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(foe, SimComponents.Team, SimComponents.TeamId) == 0,
            "command factory convert reaches simulation");

        long relic = sim.SpawnRelic(6, 6);
        ApplyCommands(sim, new[] { new AoeSim.LockstepCommand(0, AoeSim.LockstepCommand.KindPickupRelic, monk, 0, 0, relic) });
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Relic, SimComponents.Carrier) == monk,
            "command factory pickup relic reaches simulation");

        long slot = sim.SpawnRelicSlot(6, 5, 0, 1, 5);
        ApplyCommands(sim, new[] { new AoeSim.LockstepCommand(0, AoeSim.LockstepCommand.KindDepositRelic, monk, 0, 0, slot) });
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(relic, SimComponents.Relic, SimComponents.StoredIn) == slot,
            "command factory deposit relic reaches simulation");

        var match = new GameSim(new NavGrid(24, 24), 302);
        long monastery = match.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Monastery);
        Expect(failures, monastery >= 0, "completed monastery is spawned");
        Expect(failures,
            match.World.HasComponent(monastery, SimComponents.RelicSlot),
            "completed monastery carries a relic slot");
    }

    /// <summary>救赎科技：未研究时拒绝招降建筑，研究后可招降，且易主后驻军/人口/生产/研究槽一并结算。</summary>
    private static void CheckRedemption(List<string> failures)
    {
        var denied = new GameSim(new NavGrid(20, 20), 401);
        long deniedBarracks = denied.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.Barracks);
        long deniedMonk = denied.SpawnMonk(7, 8, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        denied.IssueConvert(deniedMonk, deniedBarracks);
        for (int tick = 0; tick < 5; tick++)
        {
            denied.SimulateTick();
        }
        Expect(failures,
            denied.World.GetValue(deniedBarracks, SimComponents.Team, SimComponents.TeamId) == 1,
            "redemption missing blocks building conversion");
        Expect(failures,
            denied.World.GetValue(deniedMonk, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "redemption missing leaves monk idle");

        var converted = new GameSim(new NavGrid(20, 20), 402);
        long barracks = converted.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.Barracks);
        converted.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechRedemption);
        long monk = converted.SpawnMonk(7, 8, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        converted.IssueConvert(monk, barracks);
        for (int tick = 0; tick < 5; tick++)
        {
            converted.SimulateTick();
        }
        Expect(failures,
            converted.World.GetValue(barracks, SimComponents.Team, SimComponents.TeamId) == 0,
            "redemption research enables building conversion");
        Expect(failures,
            converted.World.GetValue(monk, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "monk idle after converting building");

        var settlement = new GameSim(new NavGrid(24, 24), 403);
        long center = settlement.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.TownCenter);
        long guard = settlement.SpawnUnit(7, 9, 1, 100, 0, 0.0, 0.0, 0.0);
        settlement.IssueGarrison(guard, center);
        Expect(failures, GarrisonSystem.GarrisonCount(settlement.World, center) == 1, "unit garrisoned before transfer");
        Expect(failures,
            PopulationSystem.Cap(settlement.World, 1) == 5,
            "old owner holds population cap before transfer");
        建筑易主结算.Transfer(settlement, center, 0);
        Expect(failures, GarrisonSystem.GarrisonCount(settlement.World, center) == 0, "garrison released on transfer");
        Expect(failures,
            settlement.World.HasComponent(guard, SimComponents.Position),
            "released garrison regains position");
        Expect(failures,
            PopulationSystem.Cap(settlement.World, 0) == 5
                && PopulationSystem.Cap(settlement.World, 1) == 0,
            "population cap moves to new owner");

        var production = new GameSim(new NavGrid(24, 24), 404);
        long queueBarracks = production.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.Barracks);
        production.AddResource(1, GameSim.ResourceFood, 1000);
        production.AddResource(1, GameSim.ResourceGold, 1000);
        Expect(failures, production.Train(queueBarracks, UnitDefs.Swordsman), "enemy barracks queues unit");
        建筑易主结算.Transfer(production, queueBarracks, 0);
        Expect(failures,
            !production.World.HasComponent(queueBarracks, SimComponents.Production),
            "production queue cleared on transfer");

        var research = new GameSim(new NavGrid(24, 24), 405);
        long monastery = research.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.Monastery);
        research.AddResource(1, GameSim.ResourceFood, 1000);
        research.AddResource(1, GameSim.ResourceGold, 1000);
        research.Progress(1).Age = TechCatalog.AgeCastle;
        Expect(failures, research.Research(1, TechCatalog.TechRedemption), "enemy starts redemption research");
        long foodBefore = research.Resource(1, GameSim.ResourceFood);
        long goldBefore = research.Resource(1, GameSim.ResourceGold);
        建筑易主结算.Transfer(research, monastery, 0);
        Expect(failures,
            !research.World.HasComponent(monastery, SimComponents.ResearchSlot),
            "research slot cancelled on transfer");
        Expect(failures,
            research.Resource(1, GameSim.ResourceFood) == foodBefore + TechCatalog.TechFoodCostOf(TechCatalog.TechRedemption)
                && research.Resource(1, GameSim.ResourceGold) == goldBefore + TechCatalog.TechGoldCostOf(TechCatalog.TechRedemption),
            "in-progress research refunded to old owner");
    }

    /// <summary>异端邪说：守方研究后己方单位被招降即死，建筑仍可被招降，两条路径确定性稳定。</summary>
    private static void CheckHeresy(List<string> failures)
    {
        var killed = new GameSim(new NavGrid(16, 16), 501);
        long killerMonk = killed.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long doomed = killed.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        killed.Progress(1).Research = TechCatalog.ResearchBit(TechCatalog.TechHeresy);
        killed.IssueConvert(killerMonk, doomed);
        for (int tick = 0; tick < 3; tick++)
        {
            killed.SimulateTick();
        }
        Expect(failures,
            !killed.World.IsAlive(doomed),
            "heresy kills converted unit instead of flipping team");
        Expect(failures,
            killed.World.GetValue(killerMonk, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "monk idle after heresy conversion");

        var building = new GameSim(new NavGrid(20, 20), 502);
        long barracks = building.SpawnCompletedBuilding(8, 8, 1, BuildingTypes.Barracks);
        building.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechRedemption);
        building.Progress(1).Research = TechCatalog.ResearchBit(TechCatalog.TechHeresy);
        long buildingMonk = building.SpawnMonk(7, 8, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        building.IssueConvert(buildingMonk, barracks);
        for (int tick = 0; tick < 5; tick++)
        {
            building.SimulateTick();
        }
        Expect(failures,
            building.World.IsAlive(barracks)
                && building.World.GetValue(barracks, SimComponents.Team, SimComponents.TeamId) == 0,
            "heresy does not protect buildings from conversion");

        Expect(failures,
            HeresyDeterminismChecksum() == HeresyDeterminismChecksum(),
            "heresy path deterministic");
    }

    private static long HeresyDeterminismChecksum()
    {
        var sim = new GameSim(new NavGrid(20, 20), 503);
        sim.Progress(1).Research = TechCatalog.ResearchBit(TechCatalog.TechHeresy);
        long monk = sim.SpawnMonk(5, 5, 0, 60, 0.1, 5, 6, 24, 2.0, 0);
        long foe = sim.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        sim.IssueConvert(monk, foe);
        long checksum = 0;
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
            checksum = sim.World.Checksum();
        }
        return checksum;
    }

    /// <summary>赎罪科技：未研究时拒绝招降敌方僧侣，研究后允许。</summary>
    private static void CheckAtonement(List<string> failures)
    {
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechAtonement) == TechCatalog.StatNone
                && TechCatalog.TechDescription(TechCatalog.TechAtonement).Contains("敌方僧侣"),
            "atonement unlocks enemy monk conversion instead of convert speed");

        var denied = new GameSim(new NavGrid(16, 16), 601);
        long deniedMonk = denied.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long deniedTarget = denied.SpawnMonk(5, 6, 1, 60, 0.0, 0, 10, 30, 1.5, 0);
        denied.IssueConvert(deniedMonk, deniedTarget);
        for (int tick = 0; tick < 5; tick++)
        {
            denied.SimulateTick();
        }
        Expect(failures,
            denied.World.GetValue(deniedMonk, SimComponents.Monk, SimComponents.State) == MonkSystem.StateIdle,
            "atonement missing leaves monk idle");
        Expect(failures,
            denied.World.GetValue(deniedTarget, SimComponents.Team, SimComponents.TeamId) == 1,
            "atonement missing blocks enemy monk conversion");

        var allowed = new GameSim(new NavGrid(16, 16), 602);
        long converter = allowed.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long target = allowed.SpawnMonk(5, 6, 1, 60, 0.0, 0, 10, 30, 1.5, 0);
        allowed.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechAtonement);
        allowed.IssueConvert(converter, target);
        for (int tick = 0; tick < 3; tick++)
        {
            allowed.SimulateTick();
        }
        Expect(failures,
            allowed.World.GetValue(target, SimComponents.Team, SimComponents.TeamId) == 0,
            "atonement research enables enemy monk conversion");
    }

    /// <summary>印刷术科技：招降射程 +3，分别作用于现存与新造僧侣，不改变治疗/圣物范围。</summary>
    private static void CheckBlockPrinting(List<string> failures)
    {
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechBlockPrinting) == TechCatalog.StatConvertRange
                && TechCatalog.EffectTargetOf(TechCatalog.TechBlockPrinting) == TechCatalog.TargetMonk
                && TechCatalog.EffectAmountOf(TechCatalog.TechBlockPrinting) == Fixed.FromFloat(3),
            "block printing adds three conversion range to monks");

        var sim = new GameSim(new NavGrid(24, 24), 611);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        SpawnCompleteBuilding(sim, BuildingTypes.Monastery, 20, 20, 0);
        long monk = sim.SpawnMonk(10, 10, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long baseRangeSq = sim.World.GetValue(monk, SimComponents.Monk, SimComponents.RangeSq);
        Expect(failures,
            sim.World.GetValue(monk, SimComponents.Monk, SimComponents.ConvertRange) == Fixed.FromFloat(1.5),
            "monk starts with base conversion range");
        Expect(failures, sim.Research(0, TechCatalog.TechBlockPrinting), "block printing research starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechBlockPrinting) + 5);
        Expect(failures,
            sim.IsResearched(0, TechCatalog.TechBlockPrinting),
            "block printing completes");
        Expect(failures,
            sim.World.GetValue(monk, SimComponents.Monk, SimComponents.ConvertRange) == Fixed.FromFloat(4.5),
            "block printing extends existing monk conversion range");
        Expect(failures,
            sim.World.GetValue(monk, SimComponents.Monk, SimComponents.RangeSq) == baseRangeSq,
            "block printing leaves heal and relic range unchanged");
        long printed = sim.SpawnMonk(15, 10, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        Expect(failures,
            sim.World.GetValue(printed, SimComponents.Monk, SimComponents.ConvertRange) == Fixed.FromFloat(4.5),
            "new monk inherits researched conversion range");

        var before = new GameSim(new NavGrid(16, 16), 612);
        long beforeMonk = before.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long beforeTarget = before.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        PutAtDistance(before, beforeMonk, beforeTarget, 2.0);
        before.IssueConvert(beforeMonk, beforeTarget);
        before.SimulateTick();
        Expect(failures,
            before.World.GetValue(beforeMonk, SimComponents.Monk, SimComponents.ConvertProgress) == 0,
            "target beyond base conversion range does not progress");

        var after = new GameSim(new NavGrid(16, 16), 613);
        after.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechBlockPrinting);
        long afterMonk = after.SpawnMonk(5, 5, 0, 60, 0.0, 0, 10, 30, 1.5, 0);
        long inRange = after.SpawnUnit(5, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        PutAtDistance(after, afterMonk, inRange, 4.5);
        after.IssueConvert(afterMonk, inRange);
        after.SimulateTick();
        Expect(failures,
            after.World.GetValue(afterMonk, SimComponents.Monk, SimComponents.ConvertProgress) == 10,
            "printed conversion reaches target at four and a half tiles");
        long outOfRange = after.SpawnUnit(6, 6, 1, 100, 0, 0.0, 0.0, 0.0);
        PutAtDistance(after, afterMonk, outOfRange, 4.6);
        after.IssueConvert(afterMonk, outOfRange);
        after.SimulateTick();
        Expect(failures,
            after.World.GetValue(afterMonk, SimComponents.Monk, SimComponents.ConvertProgress) == 0,
            "printed conversion ignores target beyond four and a half tiles");

        var heal = new GameSim(new NavGrid(16, 16), 614);
        heal.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechBlockPrinting);
        long healMonk = heal.SpawnMonk(5, 5, 0, 60, 0.0, 10, 10, 30, 1.5, 0);
        long patient = heal.SpawnUnit(5, 6, 0, 100, 0, 0.0, 0.0, 0.0);
        heal.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 40);
        PutAtDistance(heal, healMonk, patient, 2.0);
        heal.IssueHeal(healMonk, patient);
        heal.SimulateTick();
        Expect(failures,
            heal.World.GetValue(patient, SimComponents.Health, SimComponents.Hp) == 40,
            "block printing does not extend healing range");
    }

    private static void PutAtDistance(GameSim sim, long source, long target, double tiles)
    {
        long sourceX = sim.World.GetValue(source, SimComponents.Position, SimComponents.X);
        long sourceY = sim.World.GetValue(source, SimComponents.Position, SimComponents.Y);
        sim.World.SetValue(
            target, SimComponents.Position, SimComponents.X, Fixed.Add(sourceX, Fixed.FromFloat(tiles)));
        sim.World.SetValue(target, SimComponents.Position, SimComponents.Y, sourceY);
    }

    private static void ApplyCommands(GameSim sim, LockstepCommand[] commands)
    {
        foreach (LockstepCommand command in commands)
        {
            sim.ApplyCommand(command);
        }
    }
}
