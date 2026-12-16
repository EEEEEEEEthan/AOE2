using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>升时代与科技研究语义。</summary>
public static partial class KernelSelfTest
{
    private static void 检查升时代与科技研究(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 401, 2, 6);
        Expect(failures, sim.PlayerAge(0) == TechCatalog.AgeDark, "players start in dark age");
        Expect(failures, sim.PlayerResearch(0) == 0, "players start with no research");
        long darkUnit = sim.SpawnUnit(2, 2, 0, 50, 5, 1.0, 1.0, 0.0);
        Expect(failures,
            sim.World.GetValue(darkUnit, SimComponents.Health, SimComponents.MaxHp) == 50
            && sim.World.GetValue(darkUnit, SimComponents.Combat, SimComponents.Damage) == 5,
            "dark age spawn uses base stats");

        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeFeudal), "age up without resources rejected");

        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        long foodBeforeAge = sim.Resource(0, GameSim.ResourceFood);
        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeFeudal),
            "feudal age up rejected without dark age buildings");
        SpawnCompleteBuilding(sim, BuildingTypes.PalisadeWall, 14, 15, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.PalisadeWall, 15, 15, 0);
        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeFeudal),
            "walls alone do not count toward the dark age building requirement");
        SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 6, 6, 0);
        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeFeudal),
            "feudal age up rejected with only one dark age building");
        SpawnCompleteBuilding(sim, BuildingTypes.Mill, 10, 6, 0);
        Expect(failures, sim.AgeUp(0, TechCatalog.AgeFeudal), "age up starts research");
        Expect(failures, sim.PlayerAge(0) == TechCatalog.AgeDark, "age does not apply instantly");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceFood) == foodBeforeAge - TechCatalog.AgeFoodCostOf(TechCatalog.AgeFeudal),
            "age up deducts food");
        Expect(failures,
            ResearchSystem.ActiveKind(sim.World, 0) == ResearchSystem.KindAge,
            "age research recorded");
        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeFeudal), "duplicate age up rejected while researching");
        Expect(failures, !sim.AgeUp(0, TechCatalog.AgeCastle), "age up cannot skip an age");

        AdvanceTicks(sim, 220);
        Expect(failures, sim.PlayerAge(0) == TechCatalog.AgeFeudal, "age applies after research ticks");
        Expect(failures,
            ResearchSystem.ActiveKind(sim.World, 0) == ResearchSystem.KindNone,
            "research slot clears on age completion");

        long feudalMaxHp = TechCatalog.EffectiveStat(
            0, TechCatalog.StatMaxHp, 50);
        long feudalDamage = TechCatalog.EffectiveStat(
            0, TechCatalog.StatDamage, 5);
        long feudalUnit = sim.SpawnUnit(3, 2, 0, 50, 5, 1.0, 1.0, 0.0);
        Expect(failures,
            sim.World.GetValue(feudalUnit, SimComponents.Health, SimComponents.MaxHp) == feudalMaxHp
            && sim.World.GetValue(feudalUnit, SimComponents.Combat, SimComponents.Damage) == feudalDamage,
            "new spawn keeps base stats across age up");
        Expect(failures,
            sim.World.GetValue(darkUnit, SimComponents.Health, SimComponents.MaxHp) == feudalMaxHp
            && sim.World.GetValue(darkUnit, SimComponents.Combat, SimComponents.Damage) == feudalDamage,
            "existing unit unchanged on age up");

        long foodBeforeResearch = sim.Resource(0, GameSim.ResourceFood);
        Expect(failures, !sim.Research(0, TechCatalog.TechForging), "research needs its prerequisite building");
        SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 6, 10, 0);
        Expect(failures, sim.Research(0, TechCatalog.TechForging), "feudal research starts after blacksmith");
        Expect(failures, !sim.IsResearched(0, TechCatalog.TechForging), "research not applied instantly");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceFood)
                == foodBeforeResearch - TechCatalog.TechFoodCostOf(TechCatalog.TechForging),
            "research deducts food");
        Expect(failures, !sim.Research(0, TechCatalog.TechForging), "duplicate research rejected");
        AdvanceTicks(sim, 120);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechForging), "research bit set after ticks");
        long researchedDamage = feudalDamage + 1;
        Expect(failures,
            sim.World.GetValue(darkUnit, SimComponents.Combat, SimComponents.Damage) == researchedDamage,
            "research recomputes existing unit damage");
        long expectedSpawnDamage = TechCatalog.TeamEffectiveStat(
            sim.World,
            0,
            TechCatalog.StatDamage,
            UnitDefs.Get(UnitDefs.Swordsman).AttackDamage,
            TechCatalog.TargetInfantry);
        Expect(failures,
            sim.World.GetValue(
                sim.SpawnUnit(4, 2, 0, UnitDefs.Swordsman),
                SimComponents.Combat,
                SimComponents.Damage) == expectedSpawnDamage,
            "research applies to new spawn");
        Expect(failures, !sim.Research(0, TechCatalog.TechMailArmor), "age gated research rejected");
        Expect(failures, !sim.Research(0, 999), "unknown tech rejected");
        Expect(failures, !sim.Research(5, TechCatalog.TechForging), "unknown player rejected");

        SpawnCompleteBuilding(sim, BuildingTypes.Market, 10, 9, 0);
        Expect(failures, sim.AgeUp(0, TechCatalog.AgeCastle), "castle age up needs two feudal buildings");
        AdvanceTicks(sim, 280);
        Expect(failures, sim.PlayerAge(0) == TechCatalog.AgeCastle, "castle age applies after research ticks");
        SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 2, 12, 0);
        long archerUnit = sim.SpawnUnit(5, 2, 0, UnitDefs.Archer);
        long archerBaseRange = sim.World.GetValue(
            archerUnit, SimComponents.Combat, SimComponents.RangeMax);
        long archerBaseDamage = sim.World.GetValue(
            archerUnit, SimComponents.Combat, SimComponents.Damage);
        Expect(failures, sim.Research(0, TechCatalog.TechFletching), "castle research starts");
        AdvanceTicks(sim, 140);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechFletching), "castle research completes");
        Expect(failures,
            sim.World.GetValue(archerUnit, SimComponents.Combat, SimComponents.RangeMax)
                == archerBaseRange + 1,
            "fletching adds range to existing archers");
        Expect(failures,
            sim.World.GetValue(archerUnit, SimComponents.Combat, SimComponents.Damage)
                == archerBaseDamage + 1,
            "fletching adds damage to existing archers");
        Expect(failures,
            sim.World.GetValue(darkUnit, SimComponents.Combat, SimComponents.RangeMax)
                == ToRangeCellsForTest(1.0),
            "fletching leaves melee range unchanged");

        var dispatch = new GameSim(new NavGrid(12, 12), 405, 2, 6);
        dispatch.AddResource(0, GameSim.ResourceFood, 2000);
        dispatch.AddResource(0, GameSim.ResourceGold, 1000);
        SpawnCompleteBuilding(dispatch, BuildingTypes.Barracks, 4, 4, 0);
        SpawnCompleteBuilding(dispatch, BuildingTypes.Mill, 8, 4, 0);
        dispatch.ApplyCommand(new LockstepCommand(
            player: 0, kind: LockstepCommand.KindAgeUp, aux: TechCatalog.AgeFeudal));
        Expect(failures,
            ResearchSystem.ActiveKind(dispatch.World, 0) == ResearchSystem.KindAge,
            "age up command starts research");
        AdvanceTicks(dispatch, 220);
        Expect(failures, dispatch.PlayerAge(0) == TechCatalog.AgeFeudal, "age up command completes");
        SpawnCompleteBuilding(dispatch, BuildingTypes.Blacksmith, 8, 8, 0);
        dispatch.ApplyCommand(new LockstepCommand(
            player: 0, kind: LockstepCommand.KindResearch, aux: TechCatalog.TechForging));
        Expect(failures,
            ResearchSystem.ActiveKind(dispatch.World, 0) == ResearchSystem.KindTech,
            "research command starts research");
        AdvanceTicks(dispatch, 120);
        Expect(failures, dispatch.IsResearched(0, TechCatalog.TechForging), "research command completes");

        var cancelSim = new GameSim(new NavGrid(12, 12), 409, 2, 6);
        cancelSim.AddResource(0, GameSim.ResourceFood, 2000);
        SpawnCompleteBuilding(cancelSim, BuildingTypes.Barracks, 4, 4, 0);
        SpawnCompleteBuilding(cancelSim, BuildingTypes.Mill, 8, 4, 0);
        long foodBeforeCancel = cancelSim.Resource(0, GameSim.ResourceFood);
        Expect(failures, cancelSim.AgeUp(0, TechCatalog.AgeFeudal), "cancel case starts age up");
        cancelSim.ApplyCommand(new LockstepCommand(
            player: 0, kind: LockstepCommand.KindCancelResearch));
        Expect(failures,
            ResearchSystem.ActiveKind(cancelSim.World, 0) == ResearchSystem.KindNone,
            "cancel command clears research");
        Expect(failures,
            cancelSim.Resource(0, GameSim.ResourceFood) == foodBeforeCancel,
            "cancel refunds paid resources");

        var ruinSim = new GameSim(new NavGrid(12, 12), 410, 2, 6);
        ruinSim.Progress(0).Age = TechCatalog.AgeFeudal;
        ruinSim.AddResource(0, GameSim.ResourceFood, 1000);
        long ruinBarracks = SpawnCompleteBuilding(ruinSim, BuildingTypes.Blacksmith, 6, 6, 0);
        long foodBeforeRuin = ruinSim.Resource(0, GameSim.ResourceFood);
        Expect(failures, ruinSim.Research(0, TechCatalog.TechForging), "ruin case starts research");
        ruinSim.World.SetValue(
            ruinBarracks, SimComponents.Building, SimComponents.State, 建筑系统.StateRuins);
        ruinSim.SimulateTick();
        Expect(failures, !ruinSim.IsResearched(0, TechCatalog.TechForging), "ruined carrier aborts research");
        Expect(failures,
            ruinSim.Resource(0, GameSim.ResourceFood) == foodBeforeRuin,
            "ruined carrier refunds paid resources");

        var snapshotSim = new GameSim(new NavGrid(12, 12), 406, 2, 6, MatchConfig.Standard);
        snapshotSim.SpawnUnit(1, 1, 0, 50, 0, 0.0, 0.0, 0.0);
        snapshotSim.SpawnUnit(10, 10, 1, 50, 0, 0.0, 0.0, 0.0);
        snapshotSim.AddResource(0, GameSim.ResourceFood, 2000);
        snapshotSim.AddResource(0, GameSim.ResourceGold, 1000);
        SpawnCompleteBuilding(snapshotSim, BuildingTypes.Barracks, 4, 4, 0);
        SpawnCompleteBuilding(snapshotSim, BuildingTypes.Mill, 8, 4, 0);
        snapshotSim.AgeUp(0, TechCatalog.AgeFeudal);
        SnapshotFrame frame = SnapshotFrame.Build(
            snapshotSim.World, snapshotSim.Lockstep.Turn, snapshotSim.Match);
        Expect(failures, frame.Players.Length == 2, "snapshot carries players");
        Expect(failures,
            frame.Players[0].Age == TechCatalog.AgeDark
            && frame.Players[0].ResearchKind == ResearchSystem.KindAge
            && frame.Players[0].ResearchMaxProgress > 0
            && frame.Players[1].ResearchKind == ResearchSystem.KindNone,
            "snapshot carries in-progress research");
        AdvanceTicks(snapshotSim, 220);
        SpawnCompleteBuilding(snapshotSim, BuildingTypes.Blacksmith, 6, 8, 0);
        snapshotSim.Research(0, TechCatalog.TechForging);
        AdvanceTicks(snapshotSim, 120);
        frame = SnapshotFrame.Build(
            snapshotSim.World, snapshotSim.Lockstep.Turn, snapshotSim.Match);
        Expect(failures,
            frame.Players[0].Age == TechCatalog.AgeFeudal
            && frame.Players[0].Research == TechCatalog.ResearchBit(TechCatalog.TechForging)
            && frame.Players[1].Age == TechCatalog.AgeDark,
            "snapshot carries completed age and research");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            decoded.Players[0].Age == TechCatalog.AgeFeudal
            && decoded.Players[0].Research == TechCatalog.ResearchBit(TechCatalog.TechForging)
            && decoded.Players[0].ResearchKind == ResearchSystem.KindNone,
            "snapshot roundtrip keeps age and research");

        Expect(failures,
            TechProgressionChecksum(true) == TechProgressionChecksum(true),
            "tech progression deterministic");
        Expect(failures,
            TechProgressionChecksum(true) != TechProgressionChecksum(false),
            "tech progression participates in checksum");

        // 高位科技段：编号 ≥64 写入高段，快照往返与校验和都随两段同步。
        研究位图 两段 = 研究位图.位(TechCatalog.TechDockGillnets)
            | 研究位图.位(TechCatalog.TechDockCareening);
        snapshotSim.Progress(0).Research = 两段;
        frame = SnapshotFrame.Build(
            snapshotSim.World, snapshotSim.Lockstep.Turn, snapshotSim.Match);
        Expect(failures,
            frame.Players[0].Research == 两段.低段
            && frame.Players[0].ResearchHigh == 两段.高段
            && frame.Players[0].ResearchHigh != 0,
            "snapshot carries high research segment");
        SnapshotFrame 两段解码 = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            两段解码.Players[0].Research == 两段.低段
            && 两段解码.Players[0].ResearchHigh == 两段.高段,
            "snapshot roundtrip keeps high research segment");
        Expect(failures,
            WideResearchChecksum(true) == WideResearchChecksum(true)
            && WideResearchChecksum(true) != WideResearchChecksum(false),
            "high research segment participates in checksum deterministically");
    }

    /// <summary>多建筑并行研究：不同建筑各自计时、同建筑单槽、同科技去重、按建筑取消只退该项。</summary>
    private static void 检查多建筑并行研究(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 411, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        long blacksmith = SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 4, 4, 0);
        Expect(failures, sim.Research(0, TechCatalog.TechForging), "parallel: first research starts");
        Expect(failures,
            !sim.Research(0, TechCatalog.TechMailArmor),
            "parallel: one blacksmith cannot host a second research");
        long secondBlacksmith = SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 12, 4, 0);
        Expect(failures,
            sim.Research(0, TechCatalog.TechMailArmor),
            "parallel: second blacksmith starts a different research");
        Expect(failures,
            !sim.Research(0, TechCatalog.TechForging),
            "parallel: same tech cannot be researched in two buildings");
        AdvanceTicks(sim, 40);
        Expect(failures,
            !sim.IsResearched(0, TechCatalog.TechForging)
            && !sim.IsResearched(0, TechCatalog.TechMailArmor),
            "parallel: both researches still in progress");

        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        Expect(failures, SnapshotCarries(frame, blacksmith, TechCatalog.TechForging), "parallel: snapshot carries first building research");
        Expect(failures, SnapshotCarries(frame, secondBlacksmith, TechCatalog.TechMailArmor), "parallel: snapshot carries second building research");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures, SnapshotCarries(decoded, blacksmith, TechCatalog.TechForging), "parallel: roundtrip keeps first research");

        long foodBeforeCancel = sim.Resource(0, GameSim.ResourceFood);
        Expect(failures, sim.CancelResearch(0, blacksmith), "parallel: cancel targets one building");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceFood)
                == foodBeforeCancel + TechCatalog.TechFoodCostOf(TechCatalog.TechForging),
            "parallel: cancel refunds only that research");
        Expect(failures,
            ResearchSystem.IsResearching(sim.World, secondBlacksmith),
            "parallel: cancel leaves the other research running");
        AdvanceTicks(sim, 80);
        Expect(failures,
            sim.IsResearched(0, TechCatalog.TechMailArmor)
            && !sim.IsResearched(0, TechCatalog.TechForging),
            "parallel: surviving research completes independently");
        Expect(failures,
            !ResearchSystem.IsResearching(sim.World, blacksmith)
            && !ResearchSystem.IsResearching(sim.World, secondBlacksmith),
            "parallel: slots clear after cancel and completion");
    }

    private static bool SnapshotCarries(SnapshotFrame frame, long entityId, long techId)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == entityId)
            {
                return entity.ResearchKind == ResearchSystem.KindTech
                    && entity.ResearchTarget == techId
                    && entity.ResearchMaxProgress > 0;
            }
        }
        return false;
    }

    /// <summary>数据驱动科技：经济采集、按作用对象的攻防、建筑血量与确定性。</summary>
    private static void 检查科技效果(List<string> failures)
    {
        var economy = new GameSim(new NavGrid(16, 16), 501, 2, 6);
        economy.Progress(0).Age = TechCatalog.AgeFeudal;
        economy.AddResource(0, GameSim.ResourceFood, 2000);
        economy.AddResource(0, GameSim.ResourceGold, 2000);
        long lumberCamp = SpawnCompleteBuilding(economy, BuildingTypes.LumberCamp, 8, 8, 0);
        long existingVillager = economy.生成村民(2, 2, 0, 0.10, 10, 0.45);
        long baseGatherRate = economy.World.GetValue(
            existingVillager, SimComponents.Gather, SimComponents.Rate);
        Expect(failures, lumberCamp >= 0, "economy tech carrier placed");
        Expect(failures, economy.Research(0, TechCatalog.TechDoubleBitAxe), "gather tech starts");
        AdvanceTicks(economy, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDoubleBitAxe) + 5);
        Expect(failures, economy.IsResearched(0, TechCatalog.TechDoubleBitAxe), "gather tech completes");
        long 木材加成 = TechCatalog.EffectAmountOf(TechCatalog.TechDoubleBitAxe);
        string 木材加成列 = SimComponents.采集速率加成列名[(int)GameSim.ResourceWood];
        Expect(failures,
            economy.World.GetValue(existingVillager, SimComponents.Gather, SimComponents.Rate) == baseGatherRate
            && economy.World.GetValue(existingVillager, SimComponents.Gather, 木材加成列) == 木材加成,
            "wood gather tech applies to existing villagers without touching other resources");
        Expect(failures,
            economy.World.GetValue(existingVillager, SimComponents.Gather, SimComponents.采集速率加成列名[1]) == 0
            && economy.World.GetValue(existingVillager, SimComponents.Gather, SimComponents.采集速率加成列名[2]) == 0
            && economy.World.GetValue(existingVillager, SimComponents.Gather, SimComponents.采集速率加成列名[3]) == 0,
            "wood gather tech leaves food, gold and stone rates unchanged");
        long freshVillager = economy.生成村民(3, 2, 0, 0.10, 10, 0.45);
        Expect(failures,
            economy.World.GetValue(freshVillager, SimComponents.Gather, SimComponents.Rate) == baseGatherRate
            && economy.World.GetValue(freshVillager, SimComponents.Gather, 木材加成列) == 木材加成,
            "wood gather tech applies to new villagers");

        var cart = new GameSim(new NavGrid(16, 16), 505, 2, 6);
        cart.Progress(0).Age = TechCatalog.AgeFeudal;
        for (long kind = 0; kind < 4; kind++)
        {
            cart.AddResource(0, kind, 5000);
        }
        SpawnCompleteBuilding(cart, BuildingTypes.TownCenter, 8, 8, 0);
        long cartVillager = cart.生成村民(2, 2, 0, 0.10, 20, 0.45);
        long baseSpeed = cart.World.GetValue(cartVillager, SimComponents.Move, SimComponents.Speed);
        long baseCapacity = cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.CarryCapacity);
        long baseRate = cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.Rate);
        cart.World.SetValue(cartVillager, SimComponents.Gather, SimComponents.CarryAmount, baseCapacity);
        Expect(failures, cart.Research(0, TechCatalog.TechWheelbarrow), "wheelbarrow research starts");
        AdvanceTicks(cart, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechWheelbarrow) + 5);
        Expect(failures,
            cart.World.GetValue(cartVillager, SimComponents.Move, SimComponents.Speed)
                == baseSpeed + TechCatalog.EffectAmountOf(TechCatalog.TechWheelbarrow)
            && cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.CarryCapacity)
                == baseCapacity + 3,
            "wheelbarrow adds villager speed and carry capacity");
        Expect(failures,
            cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.CarryAmount) == baseCapacity
            && cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.Rate) == baseRate,
            "wheelbarrow keeps in-flight load and leaves gather rate unchanged");
        cart.Progress(0).Age = TechCatalog.AgeCastle;
        Expect(failures, cart.Research(0, TechCatalog.TechHandCart), "hand cart research starts");
        AdvanceTicks(cart, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHandCart) + 5);
        long handCartSpeed = baseSpeed
            + TechCatalog.EffectAmountOf(TechCatalog.TechWheelbarrow)
            + TechCatalog.EffectAmountOf(TechCatalog.TechHandCart);
        long handCartCapacity = baseCapacity + 3 + 4;
        long freshCartVillager = cart.生成村民(3, 2, 0, 0.10, 20, 0.45);
        Expect(failures,
            cart.World.GetValue(cartVillager, SimComponents.Move, SimComponents.Speed) == handCartSpeed
            && cart.World.GetValue(cartVillager, SimComponents.Gather, SimComponents.CarryCapacity)
                == handCartCapacity,
            "hand cart further adds villager speed and carry capacity");
        Expect(failures,
            cart.World.GetValue(freshCartVillager, SimComponents.Move, SimComponents.Speed) == handCartSpeed
            && cart.World.GetValue(freshCartVillager, SimComponents.Gather, SimComponents.CarryCapacity)
                == handCartCapacity,
            "new villagers inherit wheelbarrow and hand cart bonuses");

        var defense = new GameSim(new NavGrid(16, 16), 502, 2, 6);
        defense.Progress(0).Age = TechCatalog.AgeCastle;
        defense.AddResource(0, GameSim.ResourceFood, 2000);
        defense.AddResource(0, GameSim.ResourceGold, 2000);
        SpawnCompleteBuilding(defense, BuildingTypes.Blacksmith, 8, 8, 0);
        long swordsman = defense.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long baseArmor = defense.World.GetValue(swordsman, SimComponents.Combat, SimComponents.ArmorMelee);
        Expect(failures, defense.Research(0, TechCatalog.TechMailArmor), "armor tech starts");
        AdvanceTicks(defense, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechMailArmor) + 5);
        Expect(failures, defense.IsResearched(0, TechCatalog.TechMailArmor), "armor tech completes");
        Expect(failures,
            defense.World.GetValue(swordsman, SimComponents.Combat, SimComponents.ArmorMelee) == baseArmor + 1,
            "armor tech applies to existing infantry");
        long freshSwordsman = defense.SpawnUnit(3, 2, 0, UnitDefs.Swordsman);
        Expect(failures,
            defense.World.GetValue(freshSwordsman, SimComponents.Combat, SimComponents.ArmorMelee) == baseArmor + 1,
            "armor tech applies to new infantry");
        long archer = defense.SpawnUnit(4, 2, 0, UnitDefs.Archer);
        Expect(failures,
            defense.World.GetValue(archer, SimComponents.Combat, SimComponents.ArmorMelee)
                == UnitDefs.Get(UnitDefs.Archer).ArmorMelee,
            "infantry armor tech leaves archers unchanged");

        var builder = new GameSim(new NavGrid(16, 16), 503, 2, 6);
        builder.Progress(0).Age = TechCatalog.AgeCastle;
        builder.AddResource(0, GameSim.ResourceFood, 2000);
        builder.AddResource(0, GameSim.ResourceGold, 2000);
        SpawnCompleteBuilding(builder, BuildingTypes.University, 8, 8, 0);
        long house = builder.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.House);
        long baseHouseMax = builder.World.GetValue(house, SimComponents.Health, SimComponents.MaxHp);
        Expect(failures, builder.Research(0, TechCatalog.TechMasonry), "building hp tech starts");
        AdvanceTicks(builder, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechMasonry) + 5);
        Expect(failures,
            builder.World.GetValue(house, SimComponents.Health, SimComponents.MaxHp)
                == baseHouseMax + TechCatalog.EffectAmountOf(TechCatalog.TechMasonry),
            "building hp tech applies to existing buildings");
        long freshHouse = builder.SpawnCompletedBuilding(6, 2, 0, BuildingTypes.House);
        long expectedHouseMax = BuildingTypes.MaxHp(BuildingTypes.House)
            + TechCatalog.EffectAmountOf(TechCatalog.TechMasonry);
        Expect(failures,
            builder.World.GetValue(freshHouse, SimComponents.Health, SimComponents.MaxHp) == expectedHouseMax,
            "building hp tech applies to new buildings");

        Expect(failures,
            科技效果校验和() == 科技效果校验和(),
            "new tech effects deterministic and checksum-stable");
    }

    /// <summary>码头经济科技：刺网只加速渔船、倾覆维修加舰船护甲、干船坞加全部船只移速、造船匠给船只打折。</summary>
    private static void CheckDockTechs(List<string> failures)
    {
        TerrainGrid terrain = TerrainGrid.Flat(24, 12);
        var nav = new NavGrid(24, 12);
        for (int y = 0; y < 12; y++)
        {
            for (int x = 12; x < 24; x++)
            {
                terrain.Set(x, y, TerrainGrid.TypeWater, 0);
                nav.SetBlocked(x, y, true);
            }
        }
        var sim = new GameSim(nav, 631, 2, 6, null, terrain);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 20000);
        }
        sim.AddPopulationCap(0, 40);
        long dock = sim.SpawnDock(9, 4, 0);
        Expect(failures, dock >= 0, "dock tech: carrier placed on shore");
        long villager = sim.生成村民(2, 2, 0, 0.10, 10, 0.45);
        long fishing = sim.SpawnFishingShip(14, 4, 0);
        long warship = sim.SpawnWarship(15, 4, 0);
        long transport = sim.SpawnTransportShip(16, 4, 0);
        Expect(failures,
            fishing >= 0 && warship >= 0 && transport >= 0,
            "dock tech: fishing ship, warship and transport spawned");

        long villagerRate = sim.World.GetValue(villager, SimComponents.Gather, SimComponents.Rate);
        long fishingRate = sim.World.GetValue(fishing, SimComponents.Gather, SimComponents.Rate);
        long warshipArmorMelee = sim.World.GetValue(warship, SimComponents.Combat, SimComponents.ArmorMelee);
        long warshipArmorPierce = sim.World.GetValue(warship, SimComponents.Combat, SimComponents.ArmorPierce);
        long transportSpeed = sim.World.GetValue(transport, SimComponents.Move, SimComponents.Speed);

        Expect(failures, sim.Research(0, TechCatalog.TechDockGillnets), "dock tech: gillnets starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDockGillnets) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechDockGillnets), "dock tech: gillnets completes");
        long gillnets = TechCatalog.EffectAmountOf(TechCatalog.TechDockGillnets);
        string 食物加成列 = SimComponents.采集速率加成列名[(int)GameSim.ResourceFood];
        Expect(failures,
            sim.World.GetValue(fishing, SimComponents.Gather, SimComponents.Rate) == fishingRate
            && sim.World.GetValue(fishing, SimComponents.Gather, 食物加成列) == gillnets,
            "dock tech: gillnets speeds up existing fishing ships");
        Expect(failures,
            sim.World.GetValue(villager, SimComponents.Gather, SimComponents.Rate) == villagerRate
            && sim.World.GetValue(villager, SimComponents.Gather, 食物加成列) == 0,
            "dock tech: gillnets leaves land villagers unchanged");
        long freshFishing = sim.SpawnFishingShip(14, 5, 0);
        Expect(failures,
            sim.World.GetValue(freshFishing, SimComponents.Gather, SimComponents.Rate) == fishingRate
            && sim.World.GetValue(freshFishing, SimComponents.Gather, 食物加成列) == gillnets,
            "dock tech: new fishing ships inherit gillnets");

        Expect(failures, sim.Research(0, TechCatalog.TechDockCareening), "dock tech: careening starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDockCareening) + 5);
        Expect(failures,
            sim.World.GetValue(warship, SimComponents.Combat, SimComponents.ArmorMelee) == warshipArmorMelee + 1
            && sim.World.GetValue(warship, SimComponents.Combat, SimComponents.ArmorPierce) == warshipArmorPierce + 1,
            "dock tech: careening adds ship armor to existing warships");
        long freshWarship = sim.SpawnWarship(15, 5, 0);
        Expect(failures,
            sim.World.GetValue(freshWarship, SimComponents.Combat, SimComponents.ArmorMelee) == warshipArmorMelee + 1
            && sim.World.GetValue(freshWarship, SimComponents.Combat, SimComponents.ArmorPierce) == warshipArmorPierce + 1,
            "dock tech: new warships inherit careening armor");

        long fishingSpeedBeforeDryDock = sim.World.GetValue(fishing, SimComponents.Move, SimComponents.Speed);
        long warshipSpeedBeforeDryDock = sim.World.GetValue(warship, SimComponents.Move, SimComponents.Speed);
        long transportSpeedBeforeDryDock = sim.World.GetValue(transport, SimComponents.Move, SimComponents.Speed);
        Expect(failures, sim.Research(0, TechCatalog.TechDockDryDock), "dock tech: dry dock starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDockDryDock) + 5);
        long dryDock = TechCatalog.EffectAmountOf(TechCatalog.TechDockDryDock);
        Expect(failures,
            sim.World.GetValue(fishing, SimComponents.Move, SimComponents.Speed) == fishingSpeedBeforeDryDock + dryDock
            && sim.World.GetValue(warship, SimComponents.Move, SimComponents.Speed) == warshipSpeedBeforeDryDock + dryDock
            && sim.World.GetValue(transport, SimComponents.Move, SimComponents.Speed) == transportSpeedBeforeDryDock + dryDock,
            "dock tech: dry dock speeds up all existing ships");
        long freshTransport = sim.SpawnTransportShip(17, 4, 0);
        Expect(failures,
            sim.World.GetValue(freshTransport, SimComponents.Move, SimComponents.Speed) == transportSpeed + dryDock,
            "dock tech: new ships inherit dry dock speed");

        Expect(failures, sim.Research(0, TechCatalog.TechDockShipwright), "dock tech: shipwright starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDockShipwright) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechDockShipwright), "dock tech: shipwright completes");
        研究位图 research = sim.PlayerResearch(0);
        long shipWood = TechCatalog.UnitCostAmount(UnitDefs.Warship, GameSim.ResourceWood, research);
        long shipGold = TechCatalog.UnitCostAmount(UnitDefs.Warship, GameSim.ResourceGold, research);
        Expect(failures,
            shipWood == UnitDefs.Cost(UnitDefs.Warship).Wood * TechCatalog.ShipwrightCostPercent / 100
            && shipWood < UnitDefs.Cost(UnitDefs.Warship).Wood,
            "dock tech: shipwright discounts ship cost");
        Expect(failures,
            TechCatalog.UnitCostAmount(UnitDefs.Swordsman, GameSim.ResourceWood, research)
                == UnitDefs.Cost(UnitDefs.Swordsman).Wood,
            "dock tech: shipwright leaves land units at full price");
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long goldBeforeTrain = sim.Resource(0, GameSim.ResourceGold);
        Expect(failures, sim.Train(dock, UnitDefs.Warship), "dock tech: discounted warship trains");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - shipWood
            && sim.Resource(0, GameSim.ResourceGold) == goldBeforeTrain - shipGold,
            "dock tech: training charges the discounted ship cost");

        Expect(failures, DockTechChecksum() == DockTechChecksum(),
            "dock tech: effects deterministic and checksum-stable");
    }

    private static long DockTechChecksum()
    {
        TerrainGrid terrain = TerrainGrid.Flat(24, 12);
        var nav = new NavGrid(24, 12);
        for (int y = 0; y < 12; y++)
        {
            for (int x = 12; x < 24; x++)
            {
                terrain.Set(x, y, TerrainGrid.TypeWater, 0);
                nav.SetBlocked(x, y, true);
            }
        }
        var sim = new GameSim(nav, 632, 2, 6, null, terrain);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.AddPopulationCap(0, 20);
        sim.SpawnDock(9, 4, 0);
        sim.SpawnFishingShip(14, 4, 0);
        sim.SpawnWarship(15, 4, 0);
        sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechDockGillnets)
            | TechCatalog.ResearchBit(TechCatalog.TechDockCareening)
            | TechCatalog.ResearchBit(TechCatalog.TechDockDryDock)
            | TechCatalog.ResearchBit(TechCatalog.TechDockShipwright);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>黑暗/封建铁匠铺基础科技对齐原作：锻造只加步兵与近战骑兵、鳞甲同时加步兵双护甲、锥形箭加弓兵攻击与射程，并校验铸铁/高炉覆盖近战骑兵。</summary>
    private static void 检查铁匠铺基础科技(List<string> failures)
    {
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechForging) == TechCatalog.StatDamage
            && TechCatalog.EffectTargetOf(TechCatalog.TechForging)
                == TechCatalog.TargetMeleeInfantryCavalry
            && TechCatalog.EffectAmountOf(TechCatalog.TechForging) == 1,
            "forging is melee-only +1 damage");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechScaleMail) == TechCatalog.StatArmorMelee
            && TechCatalog.EffectTargetOf(TechCatalog.TechScaleMail) == TechCatalog.TargetInfantry
            && TechCatalog.EffectAmountOf(TechCatalog.TechScaleMail) == 1
            && TechCatalog.EffectCountOf(TechCatalog.TechScaleMail) == 2,
            "scale mail is infantry melee and pierce armor +1");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechIronCasting) == TechCatalog.StatDamage
            && TechCatalog.EffectTargetOf(TechCatalog.TechIronCasting)
                == TechCatalog.TargetMeleeInfantryCavalry
            && TechCatalog.EffectAmountOf(TechCatalog.TechIronCasting) == 1
            && TechCatalog.EffectStatOf(TechCatalog.TechBlastFurnace) == TechCatalog.StatDamage
            && TechCatalog.EffectTargetOf(TechCatalog.TechBlastFurnace)
                == TechCatalog.TargetMeleeInfantryCavalry
            && TechCatalog.EffectAmountOf(TechCatalog.TechBlastFurnace) == 2,
            "iron casting and blast furnace buff melee infantry and cavalry");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechFletching) == TechCatalog.StatDamage
            && TechCatalog.EffectTargetOf(TechCatalog.TechFletching)
                == TechCatalog.目标弓兵与骑射手及建筑
            && TechCatalog.EffectCountOf(TechCatalog.TechFletching) == 2,
            "fletching carries damage (archers/cavalry archers/buildings) and range effects");
        Expect(failures,
            TechCatalog.EffectTargetOf(TechCatalog.TechBodkinArrow)
                == TechCatalog.目标弓兵与骑射手及建筑
            && TechCatalog.EffectTargetOf(TechCatalog.TechBracer)
                == TechCatalog.目标弓兵与骑射手及建筑,
            "bodkin arrow and bracer share the ranged-and-building attack target");

        var 基础模拟 = new GameSim(new NavGrid(20, 20), 524, 2, 6);
        基础模拟.Progress(0).Age = TechCatalog.AgeFeudal;
        基础模拟.AddResource(0, GameSim.ResourceFood, 5000);
        基础模拟.AddResource(0, GameSim.ResourceGold, 5000);
        SpawnCompleteBuilding(基础模拟, BuildingTypes.Blacksmith, 8, 8, 0);
        long 近战步兵 = 基础模拟.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long 近战骑兵 = 基础模拟.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        long 基础骑射手 = 基础模拟.SpawnUnit(4, 2, 0, UnitDefs.CavalryArcher);
        long 基础弓兵 = 基础模拟.SpawnUnit(5, 2, 0, UnitDefs.Archer);
        long 基础攻城武器 = 基础模拟.SpawnUnit(6, 2, 0, UnitDefs.BatteringRam);
        long 步兵基础伤害 = 基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.Damage);
        long 骑兵基础伤害 = 基础模拟.World.GetValue(近战骑兵, SimComponents.Combat, SimComponents.Damage);
        long 骑射手基础伤害 = 基础模拟.World.GetValue(基础骑射手, SimComponents.Combat, SimComponents.Damage);
        long 弓兵基础伤害 = 基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.Damage);
        long 攻城武器基础伤害 = 基础模拟.World.GetValue(基础攻城武器, SimComponents.Combat, SimComponents.Damage);
        long 步兵基础近战护甲 = 基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.ArmorMelee);
        long 步兵基础远程护甲 = 基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.ArmorPierce);

        Expect(failures, 基础模拟.Research(0, TechCatalog.TechForging), "basic: forging starts");
        AdvanceTicks(基础模拟, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechForging) + 5);
        Expect(failures,
            基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.Damage) == 步兵基础伤害 + 1
            && 基础模拟.World.GetValue(近战骑兵, SimComponents.Combat, SimComponents.Damage) == 骑兵基础伤害 + 1,
            "basic: forging buffs infantry and melee cavalry");
        Expect(failures,
            基础模拟.World.GetValue(基础骑射手, SimComponents.Combat, SimComponents.Damage) == 骑射手基础伤害
            && 基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.Damage) == 弓兵基础伤害
            && 基础模拟.World.GetValue(基础攻城武器, SimComponents.Combat, SimComponents.Damage) == 攻城武器基础伤害,
            "basic: forging leaves cavalry archers, archers and siege unchanged");

        Expect(failures, 基础模拟.Research(0, TechCatalog.TechScaleMail), "basic: scale mail starts");
        AdvanceTicks(基础模拟, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechScaleMail) + 5);
        Expect(failures,
            基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.ArmorMelee) == 步兵基础近战护甲 + 1
            && 基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.ArmorPierce)
                == 步兵基础远程护甲 + 1,
            "basic: scale mail buffs infantry melee and pierce armor");
        Expect(failures,
            基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.ArmorMelee)
                == UnitDefs.Get(UnitDefs.Archer).ArmorMelee
            && 基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.ArmorPierce)
                == UnitDefs.Get(UnitDefs.Archer).ArmorPierce,
            "basic: scale mail leaves archers unchanged");

        基础模拟.Progress(0).Age = TechCatalog.AgeImperial;
        long 锻造后步兵伤害 = 基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.Damage);
        long 锻造后骑兵伤害 = 基础模拟.World.GetValue(近战骑兵, SimComponents.Combat, SimComponents.Damage);
        Expect(failures, 基础模拟.Research(0, TechCatalog.TechIronCasting), "basic: iron casting starts");
        AdvanceTicks(基础模拟, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechIronCasting) + 5);
        Expect(failures,
            基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.Damage)
                == 锻造后步兵伤害 + 1
            && 基础模拟.World.GetValue(近战骑兵, SimComponents.Combat, SimComponents.Damage)
                == 锻造后骑兵伤害 + 1
            && 基础模拟.World.GetValue(基础骑射手, SimComponents.Combat, SimComponents.Damage) == 骑射手基础伤害
            && 基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.Damage) == 弓兵基础伤害,
            "basic: iron casting buffs melee infantry and cavalry only");
        Expect(failures, 基础模拟.Research(0, TechCatalog.TechBlastFurnace), "basic: blast furnace starts");
        AdvanceTicks(基础模拟, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechBlastFurnace) + 5);
        Expect(failures,
            基础模拟.World.GetValue(近战步兵, SimComponents.Combat, SimComponents.Damage)
                == 锻造后步兵伤害 + 3
            && 基础模拟.World.GetValue(近战骑兵, SimComponents.Combat, SimComponents.Damage)
                == 锻造后骑兵伤害 + 3
            && 基础模拟.World.GetValue(基础骑射手, SimComponents.Combat, SimComponents.Damage) == 骑射手基础伤害
            && 基础模拟.World.GetValue(基础弓兵, SimComponents.Combat, SimComponents.Damage) == 弓兵基础伤害,
            "basic: blast furnace adds +2 to melee infantry and cavalry only");

        // 箭术攻击线：锥形箭/锥头箭/护腕覆盖弓兵、散兵、骑射手与防御建筑，
        // 射程只覆盖弓兵与骑射手，建筑不获得射程，近战单位不受影响。
        var 箭术模拟 = new GameSim(new NavGrid(40, 40), 525, 2, 6);
        箭术模拟.Progress(0).Age = TechCatalog.AgeImperial;
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            箭术模拟.AddResource(0, 资源种类, 50000);
        }
        箭术模拟.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.ArcheryRange);
        箭术模拟.SpawnCompletedBuilding(4, 10, 0, BuildingTypes.Blacksmith);
        long 弓兵 = 箭术模拟.SpawnUnit(2, 2, 0, UnitDefs.Archer);
        long 散兵 = 箭术模拟.SpawnUnit(3, 2, 0, UnitDefs.Skirmisher);
        long 骑射手 = 箭术模拟.SpawnUnit(4, 2, 0, UnitDefs.CavalryArcher);
        long 剑士 = 箭术模拟.SpawnUnit(5, 2, 0, UnitDefs.Swordsman);
        long 城镇中心 = 箭术模拟.SpawnCompletedBuilding(24, 4, 0, BuildingTypes.TownCenter);
        long 箭塔 = 箭术模拟.SpawnCompletedBuilding(30, 4, 0, BuildingTypes.Tower);
        long 城堡 = 箭术模拟.SpawnCompletedBuilding(34, 4, 0, BuildingTypes.Castle);
        long[] 防御建筑列表 = { 城镇中心, 箭塔, 城堡 };
        long 弓兵伤害 = 战斗值(箭术模拟, 弓兵, SimComponents.Damage);
        long 散兵伤害 = 战斗值(箭术模拟, 散兵, SimComponents.Damage);
        long 骑射手伤害 = 战斗值(箭术模拟, 骑射手, SimComponents.Damage);
        long 剑士伤害 = 战斗值(箭术模拟, 剑士, SimComponents.Damage);
        long 弓兵射程 = 战斗值(箭术模拟, 弓兵, SimComponents.RangeMax);
        long 散兵射程 = 战斗值(箭术模拟, 散兵, SimComponents.RangeMax);
        long 骑射手射程 = 战斗值(箭术模拟, 骑射手, SimComponents.RangeMax);
        long[] 建筑基础伤害 = new long[防御建筑列表.Length];
        long[] 建筑基础射程 = new long[防御建筑列表.Length];
        for (int 编号 = 0; 编号 < 防御建筑列表.Length; 编号++)
        {
            建筑基础伤害[编号] = 战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.Damage);
            建筑基础射程[编号] = 战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.RangeMax);
        }

        Expect(failures, 箭术模拟.Research(0, TechCatalog.TechFletching), "arrow line: fletching starts");
        AdvanceTicks(箭术模拟, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechFletching) + 5);
        Expect(failures,
            战斗值(箭术模拟, 弓兵, SimComponents.Damage) == 弓兵伤害 + 1
            && 战斗值(箭术模拟, 散兵, SimComponents.Damage) == 散兵伤害 + 1
            && 战斗值(箭术模拟, 骑射手, SimComponents.Damage) == 骑射手伤害 + 1
            && 战斗值(箭术模拟, 弓兵, SimComponents.RangeMax) == 弓兵射程 + 1
            && 战斗值(箭术模拟, 散兵, SimComponents.RangeMax) == 散兵射程 + 1
            && 战斗值(箭术模拟, 骑射手, SimComponents.RangeMax) == 骑射手射程 + 1,
            "arrow line: fletching adds damage and range to archers, skirmishers and cavalry archers");
        Expect(failures,
            战斗值(箭术模拟, 剑士, SimComponents.Damage) == 剑士伤害,
            "arrow line: fletching leaves melee unchanged");

        for (int 编号 = 0; 编号 < 3; 编号++)
        {
            Expect(failures,
                战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.Damage)
                    == 建筑基础伤害[编号] + 1
                && 战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.RangeMax)
                    == 建筑基础射程[编号],
                $"arrow line: fletching adds building damage without range ({编号})");
        }

        int 阶数 = 1;
        long[] 箭术攻击科技列表 = { TechCatalog.TechBodkinArrow, TechCatalog.TechBracer };
        foreach (long 科技 in 箭术攻击科技列表)
        {
            Expect(failures, 箭术模拟.Research(0, 科技), $"arrow line: tech {科技} starts");
            AdvanceTicks(箭术模拟, (int)TechCatalog.TechResearchTicksFor(科技) + 5);
            Expect(failures,
                战斗值(箭术模拟, 弓兵, SimComponents.Damage) == 弓兵伤害 + 1 + 阶数
                && 战斗值(箭术模拟, 散兵, SimComponents.Damage) == 散兵伤害 + 1 + 阶数
                && 战斗值(箭术模拟, 骑射手, SimComponents.Damage)
                    == 骑射手伤害 + 1 + 阶数
                && 战斗值(箭术模拟, 弓兵, SimComponents.RangeMax) == 弓兵射程 + 1
                && 战斗值(箭术模拟, 散兵, SimComponents.RangeMax) == 散兵射程 + 1
                && 战斗值(箭术模拟, 骑射手, SimComponents.RangeMax)
                    == 骑射手射程 + 1,
                $"arrow line: tech {科技} adds damage only to ranged units");
            for (int 编号 = 0; 编号 < 3; 编号++)
            {
                Expect(failures,
                    战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.Damage)
                        == 建筑基础伤害[编号] + 1 + 阶数
                    && 战斗值(箭术模拟, 防御建筑列表[编号], SimComponents.RangeMax)
                        == 建筑基础射程[编号],
                    $"arrow line: tech {科技} adds building damage without range ({编号})");
            }
            阶数++;
        }
        Expect(failures,
            战斗值(箭术模拟, 剑士, SimComponents.Damage) == 剑士伤害
            && TechCatalog.TechBonus(
                箭术模拟.PlayerResearch(0), TechCatalog.StatArmorPierce,
                TechCatalog.TargetCavalryArcher) == 0
            && TechCatalog.TechBonus(
                箭术模拟.PlayerResearch(0), TechCatalog.StatArmorPierce,
                TechCatalog.TargetBuilding) == 0,
            "arrow line: ranged attack techs do not leak into melee or armor bonuses");
    }

    private static long 战斗值(GameSim 模拟, long 实体, string 列名) =>
        模拟.World.GetValue(实体, SimComponents.Combat, 列名);

    /// <summary>大学科技对齐原作：炮塔以化学为前置解锁火炮塔、城镇瞭望只加建筑视野、加热射击只对船只加伤。</summary>
    private static void CheckUniversityTechs(List<string> failures)
    {
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBombardTower)
            && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechBombardTower)
            && TechCatalog.PrerequisiteTech(TechCatalog.TechBombardTower) == TechCatalog.TechChemistry,
            "bombard tower tech is researchable after chemistry for every civ");

        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechTownWatch) == TechCatalog.StatSightRange
            && TechCatalog.EffectStatOf(TechCatalog.TechTownWatch) != TechCatalog.StatRangeMax,
            "town watch boosts sight instead of attack range");
        Expect(failures,
            TechCatalog.EffectTargetOf(TechCatalog.TechTownWatch) == TechCatalog.TargetBuilding
            && TechCatalog.EffectAmountOf(TechCatalog.TechTownWatch) == Fixed.FromFloat(4),
            "town watch grants buildings four sight tiles");

        var sightSim = new GameSim(new NavGrid(16, 16), 521, 2, 6);
        sightSim.SpawnBuilding(8, 8, 0, 100);
        sightSim.SimulateTick();
        Expect(failures,
            !sightSim.VisionFor(0)!.VisibleAt(8, 15),
            "building base sight stops before far tile");
        sightSim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTownWatch);
        sightSim.SimulateTick();
        Expect(failures,
            sightSim.VisionFor(0)!.VisibleAt(8, 15),
            "town watch extends building sight");

        var unitSightSim = new GameSim(new NavGrid(16, 16), 522, 2, 6);
        unitSightSim.SpawnUnit(8, 8, 0, 40, 0, 0.0, 0.0, 0.0);
        unitSightSim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTownWatch);
        unitSightSim.SimulateTick();
        Expect(failures,
            !unitSightSim.VisionFor(0)!.VisibleAt(8, 15),
            "town watch leaves unit sight unchanged");

        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechHeatedShot) == TechCatalog.StatDamageVsShip
            && TechCatalog.EffectTargetOf(TechCatalog.TechHeatedShot) == TechCatalog.TargetBuilding
            && TechCatalog.EffectAmountOf(TechCatalog.TechHeatedShot) == 2,
            "heated shot adds building damage versus ships only");
        long shipBase = TowerDamageAgainst(shipTarget: true, heatedShot: false);
        long shipHeated = TowerDamageAgainst(shipTarget: true, heatedShot: true);
        Expect(failures, shipHeated - shipBase == 2,
            $"heated shot raises damage against ships (base={shipBase}, heated={shipHeated})");
        long landBase = TowerDamageAgainst(shipTarget: false, heatedShot: false);
        long landHeated = TowerDamageAgainst(shipTarget: false, heatedShot: true);
        Expect(failures, landBase == landHeated, "heated shot leaves land targets unchanged");
    }

    /// <summary>
    /// 帝王时代门槛（AOE-382）：戟兵/作物轮作/城镇巡逻/重装骑射手/中型投石车/帕提亚战术、
    /// 六项精锐独特单位升级、蒙古操练/条顿铁壁/拜占庭后勤学，城堡时代均不可研究，帝王时代方可研究。
    /// </summary>
    private static void 检查帝王门槛科技(List<string> failures)
    {
        var 门槛科技 = new (long 科技, long 文明, long 前置)[]
        {
            (TechCatalog.TechHalberdier, CivilizationCatalog.Generic, -1),
            (TechCatalog.TechCropRotation, CivilizationCatalog.Generic, -1),
            (TechCatalog.TechTownPatrol, CivilizationCatalog.Generic, TechCatalog.TechTownWatch),
            (TechCatalog.TechHeavyCavalryArcher, CivilizationCatalog.Generic, -1),
            (TechCatalog.TechOnager, CivilizationCatalog.Generic, -1),
            (TechCatalog.TechParthianTactics, CivilizationCatalog.Generic, TechCatalog.TechThumbRing),
            (TechCatalog.TechEliteLongbowman, CivilizationCatalog.Longbow, -1),
            (TechCatalog.TechEliteThrowingAxeman, CivilizationCatalog.Franks, -1),
            (TechCatalog.TechEliteHuskarl, CivilizationCatalog.Goths, -1),
            (TechCatalog.TechEliteMangudai, CivilizationCatalog.Mongols, -1),
            (TechCatalog.TechEliteTeutonicKnight, CivilizationCatalog.Teutons, -1),
            (TechCatalog.TechEliteCataphract, CivilizationCatalog.Byzantines, -1),
            (TechCatalog.TechCivMongolsDrill, CivilizationCatalog.Mongols, -1),
            (TechCatalog.TechCivTeutonsIronclad, CivilizationCatalog.Teutons, -1),
            (TechCatalog.TechCivByzantinesLogistica, CivilizationCatalog.Byzantines, -1),
        };

        long 种子 = 9500;
        foreach ((long 科技, long 文明, long 前置) in 门槛科技)
        {
            Expect(failures, TechCatalog.RequiredAge(科技) == TechCatalog.AgeImperial,
                $"{TechCatalog.TechName(科技)} is an imperial age tech");

            var sim = new GameSim(
                new NavGrid(24, 24), 种子++, 2, 6, null, null,
                GameSim.DefaultFieldCacheCapacity, new[] { 文明, 文明 });
            for (long kind = 0; kind < 4; kind++)
            {
                sim.AddResource(0, kind, 50000);
            }
            SpawnCompleteBuilding(sim, TechCatalog.RequiredBuilding(科技), 10, 10, 0);
            if (前置 >= 0)
            {
                sim.Progress(0).Research = TechCatalog.ResearchBit(前置);
            }

            sim.Progress(0).Age = TechCatalog.AgeCastle;
            Expect(failures, !sim.Research(0, 科技),
                $"{TechCatalog.TechName(科技)} is blocked in the castle age");

            sim.Progress(0).Age = TechCatalog.AgeImperial;
            Expect(failures, sim.Research(0, 科技),
                $"{TechCatalog.TechName(科技)} is researchable in the imperial age");
        }
    }

    /// <summary>大学补充科技（AOE-237）：城镇巡逻续阶视野、射击孔解除贴身盲区、踏轮起重机加快施工。</summary>
    private static void 检查大学补充科技(List<string> failures)
    {
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechTownPatrol) == BuildingTypes.University
            && TechCatalog.RequiredBuilding(TechCatalog.TechMurderHoles) == BuildingTypes.University
            && TechCatalog.RequiredBuilding(TechCatalog.TechTreadmillCrane) == BuildingTypes.University,
            "new university techs are researched at the university");
        Expect(failures,
            TechCatalog.PrerequisiteTech(TechCatalog.TechTownPatrol) == TechCatalog.TechTownWatch,
            "town patrol requires town watch");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechTownPatrol) == TechCatalog.StatSightRange
            && TechCatalog.EffectTargetOf(TechCatalog.TechTownPatrol) == TechCatalog.TargetBuilding
            && TechCatalog.EffectAmountOf(TechCatalog.TechTownPatrol) == Fixed.FromFloat(4),
            "town patrol adds building sight");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechMurderHoles) == TechCatalog.StatMinRange
            && TechCatalog.EffectTargetOf(TechCatalog.TechMurderHoles) == TechCatalog.TargetBuilding
            && TechCatalog.EffectAmountOf(TechCatalog.TechMurderHoles) == -1,
            "murder holes lowers building minimum range");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechTreadmillCrane) == TechCatalog.StatBuildSpeed
            && TechCatalog.EffectTargetOf(TechCatalog.TechTreadmillCrane) == TechCatalog.TargetBuilding
            && TechCatalog.EffectAmountOf(TechCatalog.TechTreadmillCrane) == Fixed.FromFloat(0.2),
            "treadmill crane adds construction speed");

        // 城镇巡逻是城镇瞭望的续阶：研究后建筑视野在瞭望基础上继续扩大。
        var sight = new GameSim(new NavGrid(32, 32), 730, 2, 6);
        sight.Progress(0).Age = TechCatalog.AgeImperial;
        sight.AddResource(0, GameSim.ResourceFood, 3000);
        sight.AddResource(0, GameSim.ResourceGold, 3000);
        sight.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTownWatch);
        SpawnCompleteBuilding(sight, BuildingTypes.University, 24, 24, 0);
        sight.SpawnBuilding(8, 8, 0, 100);
        sight.SimulateTick();
        Expect(failures,
            !sight.VisionFor(0)!.VisibleAt(8, 19),
            "town watch alone stops before the far tile");
        Expect(failures, sight.Research(0, TechCatalog.TechTownPatrol), "town patrol research starts");
        AdvanceTicks(sight, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechTownPatrol) + 5);
        Expect(failures, sight.IsResearched(0, TechCatalog.TechTownPatrol), "town patrol completes");
        sight.SimulateTick();
        Expect(failures,
            sight.VisionFor(0)!.VisibleAt(8, 19),
            "town patrol extends building sight beyond town watch");

        // 射击孔：可驻军建筑默认存在贴边盲区（最小射程 2），研究后降为 1，新塔同样生效。
        var holes = new GameSim(new NavGrid(24, 24), 731, 2, 6);
        holes.Progress(0).Age = TechCatalog.AgeCastle;
        holes.AddResource(0, GameSim.ResourceFood, 3000);
        holes.AddResource(0, GameSim.ResourceGold, 3000);
        long tower = holes.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.Tower);
        long castle = holes.SpawnCompletedBuilding(10, 10, 0, BuildingTypes.Castle);
        long townCenter = holes.SpawnCompletedBuilding(4, 14, 0, BuildingTypes.TownCenter);
        Expect(failures,
            holes.World.GetValue(tower, SimComponents.Combat, SimComponents.RangeMin) == 2
            && holes.World.GetValue(castle, SimComponents.Combat, SimComponents.RangeMin) == 2
            && holes.World.GetValue(townCenter, SimComponents.Combat, SimComponents.RangeMin) == 2,
            "garrisonable buildings default to a minimum range of two");
        SpawnCompleteBuilding(holes, BuildingTypes.University, 18, 4, 0);
        Expect(failures, holes.Research(0, TechCatalog.TechMurderHoles), "murder holes research starts");
        AdvanceTicks(holes, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechMurderHoles) + 5);
        Expect(failures, holes.IsResearched(0, TechCatalog.TechMurderHoles), "murder holes completes");
        Expect(failures,
            holes.World.GetValue(tower, SimComponents.Combat, SimComponents.RangeMin) == 1
            && holes.World.GetValue(castle, SimComponents.Combat, SimComponents.RangeMin) == 1
            && holes.World.GetValue(townCenter, SimComponents.Combat, SimComponents.RangeMin) == 1,
            "murder holes removes the adjacent blind spot on existing buildings");
        long freshTower = holes.SpawnCompletedBuilding(20, 10, 0, BuildingTypes.Tower);
        Expect(failures,
            holes.World.GetValue(freshTower, SimComponents.Combat, SimComponents.RangeMin) == 1,
            "murder holes applies to newly built towers");

        // 踏轮起重机：相同 tick 数下施工进度更快；同时验证可从大学正常研究。
        var speed = new GameSim(new NavGrid(24, 24), 732, 2, 6);
        speed.Progress(0).Age = TechCatalog.AgeCastle;
        speed.AddResource(0, GameSim.ResourceFood, 3000);
        speed.AddResource(0, GameSim.ResourceGold, 3000);
        SpawnCompleteBuilding(speed, BuildingTypes.University, 18, 18, 0);
        Expect(failures, speed.Research(0, TechCatalog.TechTreadmillCrane), "treadmill crane research starts");
        AdvanceTicks(speed, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechTreadmillCrane) + 5);
        Expect(failures, speed.IsResearched(0, TechCatalog.TechTreadmillCrane), "treadmill crane completes");
        long fast = ConstructionProgressAfter(40, true);
        long plain = ConstructionProgressAfter(40, false);
        Expect(failures, fast > plain && plain > 0, "treadmill crane accelerates construction progress");

        // 三项新科技随研究位图进入快照与校验和。
        研究位图 newBits = TechCatalog.ResearchBit(TechCatalog.TechTownPatrol)
            | TechCatalog.ResearchBit(TechCatalog.TechMurderHoles)
            | TechCatalog.ResearchBit(TechCatalog.TechTreadmillCrane);
        var snap = new GameSim(new NavGrid(12, 12), 733, 2, 6, MatchConfig.Standard);
        snap.Progress(0).Research = newBits;
        SnapshotFrame frame = SnapshotFrame.Build(snap.World, snap.Lockstep.Turn, snap.Match);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            decoded.Players[0].Research == newBits.低段
            && decoded.Players[0].ResearchHigh == newBits.高段,
            "new university techs survive snapshot roundtrip");
        Expect(failures,
            NewTechChecksum(newBits) == NewTechChecksum(newBits)
            && NewTechChecksum(newBits) != NewTechChecksum(研究位图.空),
            "new university techs participate in checksum deterministically");
    }

    /// <summary>城堡通用科技（AOE-236）：征兵/纵火/工兵/加固工事/间谍的承载、效果与快照校验和。</summary>
    private static void CheckCastleTechs(List<string> failures)
    {
        long[] castleTechs =
        {
            TechCatalog.TechConscription, TechCatalog.TechArson, TechCatalog.TechSappers,
            TechCatalog.TechHoardings, TechCatalog.TechSpies,
        };
        foreach (long tech in castleTechs)
        {
            Expect(failures,
                TechCatalog.RequiredBuilding(tech) == BuildingTypes.Castle
                && TechCatalog.RequiredCiv(tech) < 0
                && TechCatalog.IsAvailable(CivilizationCatalog.Generic, tech)
                && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, tech),
                "castle tech is a generic castle-carried research");
        }
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechConscription) == TechCatalog.StatTrainingSpeed
            && TechCatalog.EffectStatOf(TechCatalog.TechArson) == TechCatalog.StatBonusVsBuilding
            && TechCatalog.EffectTargetOf(TechCatalog.TechArson) == TechCatalog.TargetInfantry
            && TechCatalog.EffectAmountOf(TechCatalog.TechArson) == 2,
            "conscription and arson carry their stat effects");
        Expect(failures,
            TechCatalog.EffectTargetOf(TechCatalog.TechSappers) == TechCatalog.TargetVillager
            && TechCatalog.EffectAmountOf(TechCatalog.TechSappers) == 15,
            "sappers adds villager building damage");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechHoardings) == TechCatalog.StatMaxHp
            && TechCatalog.EffectTargetOf(TechCatalog.TechHoardings) == TechCatalog.TargetCastle
            && TechCatalog.EffectAmountOf(TechCatalog.TechHoardings) == 1000,
            "hoardings adds castle max hp only");

        // 征兵：研究后军事单位耗时下降，村民保持原值；生产队列写入缩短后的总 tick。
        var conscription = NewCastleTechSim(801);
        Expect(failures,
            conscription.Research(0, TechCatalog.TechConscription),
            "conscription starts at the castle");
        AdvanceTicks(conscription, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechConscription) + 5);
        Expect(failures, conscription.IsResearched(0, TechCatalog.TechConscription), "conscription completes");
        long soldierTicks = ProductionSystem.有效训练耗时(
            conscription.PlayerResearch(0), UnitDefs.Swordsman);
        long villagerTicks = ProductionSystem.有效训练耗时(
            conscription.PlayerResearch(0), UnitDefs.Villager);
        Expect(failures,
            soldierTicks < UnitCatalog.Ticks(UnitDefs.Swordsman)
            && villagerTicks == UnitCatalog.Ticks(UnitDefs.Villager),
            "conscription shortens military but not villager training");
        long barracks = SpawnCompleteBuilding(conscription, BuildingTypes.Barracks, 2, 2, 0);
        Expect(failures, conscription.Train(barracks, UnitDefs.Swordsman), "conscription training starts");
        Expect(failures,
            conscription.World.GetValue(barracks, SimComponents.Production, SimComponents.ProdTicksTotal)
                == soldierTicks,
            "production queue stores the shortened total ticks");

        // 纵火：步兵攻击建筑多出 2 点，非步兵目标不吃该加成。
        long arsonBase = MeleeBuildingDamage(802, TechCatalog.TechArson, false);
        long arsonBoost = MeleeBuildingDamage(802, TechCatalog.TechArson, true);
        Expect(failures, arsonBoost - arsonBase == 2,
            $"arson adds two damage against buildings (base={arsonBase}, boosted={arsonBoost})");
        Expect(failures,
            TechCatalog.TechBonus(
                TechCatalog.ResearchBit(TechCatalog.TechArson), TechCatalog.StatBonusVsBuilding,
                TechCatalog.TargetArcher) == 0,
            "arson leaves archers unchanged");
        long sappersBase = VillagerBuildingDamage(803, false);
        long sappersBoost = VillagerBuildingDamage(803, true);
        Expect(failures, sappersBoost - sappersBase == 15,
            $"sappers adds fifteen villager damage against buildings (base={sappersBase}, boost={sappersBoost})");

        // 加固工事：研究后全体现存城堡 +1000 生命，新建城堡同样抬升，其它建筑不变。
        var hoardings = NewCastleTechSim(804);
        long castle = SpawnCompleteBuilding(hoardings, BuildingTypes.Castle, 17, 17, 0);
        long house = hoardings.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.House);
        long houseMax = hoardings.World.GetValue(house, SimComponents.Health, SimComponents.MaxHp);
        long castleMax = hoardings.World.GetValue(castle, SimComponents.Health, SimComponents.MaxHp);
        Expect(failures,
            hoardings.Research(0, TechCatalog.TechHoardings),
            "hoardings starts at the castle");
        AdvanceTicks(hoardings, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHoardings) + 5);
        Expect(failures,
            hoardings.World.GetValue(castle, SimComponents.Health, SimComponents.MaxHp) == castleMax + 1000,
            "hoardings raises existing castle max hp");
        long freshCastle = hoardings.SpawnCompletedBuilding(2, 17, 0, BuildingTypes.Castle);
        Expect(failures,
            hoardings.World.GetValue(freshCastle, SimComponents.Health, SimComponents.MaxHp)
                == BuildingTypes.MaxHp(BuildingTypes.Castle) + 1000,
            "hoardings applies to newly built castles");
        Expect(failures,
            hoardings.World.GetValue(house, SimComponents.Health, SimComponents.MaxHp) == houseMax,
            "hoardings leaves other buildings unchanged");

        // 间谍：研究后对本方揭示远处敌方单位与建筑。
        var spies = new GameSim(new NavGrid(32, 32), 805, 2, 6);
        spies.Progress(0).Age = TechCatalog.AgeCastle;
        long enemySoldier = spies.SpawnUnit(28, 28, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long enemyHouse = spies.SpawnCompletedBuilding(24, 24, 1, BuildingTypes.House);
        spies.SimulateTick();
        Expect(failures,
            !spies.VisionFor(0)!.VisibleAt(28, 28)
            && !spies.VisionFor(0)!.IsExplored(24, 24),
            "enemies stay hidden without spies");
        spies.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechSpies);
        spies.SimulateTick();
        Expect(failures,
            spies.VisionFor(0)!.VisibleAt(28, 28)
            && spies.VisionFor(0)!.IsExplored(24, 24),
            "spies reveal enemy units and buildings");

        // 五项科技都进入高段研究位图，随快照往返与校验和稳定。
        研究位图 castleBits = 研究位图.空;
        foreach (long tech in castleTechs)
        {
            castleBits |= TechCatalog.ResearchBit(tech);
        }
        var snapshotSim = new GameSim(new NavGrid(12, 12), 806, 2, 6, MatchConfig.Standard);
        snapshotSim.Progress(0).Research = castleBits;
        SnapshotFrame frame = SnapshotFrame.Build(
            snapshotSim.World, snapshotSim.Lockstep.Turn, snapshotSim.Match);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            decoded.Players[0].ResearchHigh == castleBits.高段
            && decoded.Players[0].Research == castleBits.低段,
            "castle techs survive snapshot roundtrip in the high segment");
        Expect(failures,
            CastleTechChecksum(true) == CastleTechChecksum(true)
            && CastleTechChecksum(true) != CastleTechChecksum(false),
            "castle techs participate in checksum deterministically");
    }

    private static GameSim NewCastleTechSim(long seed)
    {
        var sim = new GameSim(new NavGrid(24, 24), seed, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 20000);
        }
        SpawnCompleteBuilding(sim, BuildingTypes.Castle, 10, 10, 0);
        return sim;
    }

    /// <summary>步兵攻击己方无护甲建筑一次造成的伤害；可切换是否已研究纵火。</summary>
    private static long MeleeBuildingDamage(long seed, long tech, bool researched)
    {
        var sim = new GameSim(new NavGrid(16, 16), seed, 2, 6);
        if (researched)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(tech);
        }
        long target = sim.SpawnCompletedBuilding(6, 5, 1, BuildingTypes.House);
        long attacker = sim.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        return FirstBuildingHitDamage(sim, attacker, target);
    }

    /// <summary>村民（测试手工挂载战斗组件）攻击建筑一次造成的伤害；可切换是否研究工兵。</summary>
    private static long VillagerBuildingDamage(long seed, bool sappers)
    {
        var sim = new GameSim(new NavGrid(16, 16), seed, 2, 6);
        if (sappers)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechSappers);
        }
        long target = sim.SpawnCompletedBuilding(6, 5, 1, BuildingTypes.House);
        long villager = sim.生成村民(5, 5, 0, 0.09, 10, 0.45);
        AttachVillagerCombat(sim, villager);
        return FirstBuildingHitDamage(sim, villager, target);
    }

    private static long FirstBuildingHitDamage(GameSim sim, long attacker, long target)
    {
        long fullHp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(attacker, target);
        long after = fullHp;
        for (int tick = 0; tick < 60 && after == fullHp; tick++)
        {
            sim.SimulateTick();
            after = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        }
        return fullHp - after;
    }

    private static void AttachVillagerCombat(GameSim sim, long villager)
    {
        sim.World.Attach(villager, SimComponents.Combat);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.UnitType, UnitDefs.Villager);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.AttackClass, UnitAttackClass.Melee);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.Infantry);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.IsRanged, 0L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.RangeMin, 1L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.RangeMax, 1L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.Cooldown, 6L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.CooldownLeft, 0L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.Damage, 3L);
        sim.World.SetValue(villager, SimComponents.Combat, SimComponents.Stance, CombatStance.Aggressive);
    }

    private static long CastleTechChecksum(bool withTechs)
    {
        var sim = new GameSim(new NavGrid(16, 16), 807, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        if (withTechs)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechConscription)
                | TechCatalog.ResearchBit(TechCatalog.TechArson)
                | TechCatalog.ResearchBit(TechCatalog.TechSappers)
                | TechCatalog.ResearchBit(TechCatalog.TechHoardings)
                | TechCatalog.ResearchBit(TechCatalog.TechSpies);
        }
        SpawnCompleteBuilding(sim, BuildingTypes.Castle, 8, 8, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long ConstructionProgressAfter(int ticks, bool withTreadmillCrane)
    {
        var sim = new GameSim(new NavGrid(16, 16), 734, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceWood, 200);
        if (withTreadmillCrane)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechTreadmillCrane);
        }
        long building = sim.IssuePlaceBuilding(BuildingTypes.House, 5, 5, 0);
        long builder = sim.生成村民(6, 7, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, building);
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.GetValue(building, SimComponents.Building, SimComponents.Progress);
    }

    private static long NewTechChecksum(研究位图 research)
    {
        var sim = new GameSim(new NavGrid(12, 12), 735, 2, 6);
        sim.Progress(0).Research = research;
        sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        for (int tick = 0; tick < 3; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long TowerDamageAgainst(bool shipTarget, bool heatedShot)
    {
        var sim = new GameSim(new NavGrid(16, 16), 523, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        long tower = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.Tower);
        long target = shipTarget
            ? sim.SpawnWarship(9, 4, 1, popCost: 0)
            : sim.SpawnUnit(9, 4, 1, UnitDefs.Swordsman);
        if (heatedShot)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechHeatedShot);
        }
        long fullHp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(tower, target);
        long after = fullHp;
        // 建筑为远程攻击，箭矢需数 tick 才命中；只取第一次命中的伤害差值。
        for (int tick = 0; tick < 200 && after == fullHp; tick++)
        {
            sim.SimulateTick();
            after = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        }
        return fullHp - after;
    }

    private static long 科技效果校验和()
    {
        var sim = new GameSim(new NavGrid(16, 16), 504, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceFood, 2000);
        sim.AddResource(0, GameSim.ResourceGold, 2000);
        sim.SpawnUnit(3, 3, 0, UnitDefs.Swordsman);
        sim.生成村民(5, 5, 0, 0.10, 10, 0.45);
        SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 8, 8, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.Mill, 2, 8, 0);
        sim.Research(0, TechCatalog.TechMailArmor);
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechMailArmor) + 5);
        sim.Research(0, TechCatalog.TechHorseCollar);
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHorseCollar) + 5);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>铁匠铺护甲线：步/弓/骑三线各三阶，同时提升近战与远程护甲，逐级前置且确定性。</summary>
    private static void 检查铁匠铺护甲线科技(List<string> failures)
    {
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechPaddedArcherArmor) == BuildingTypes.Blacksmith
            && TechCatalog.RequiredBuilding(TechCatalog.TechLeatherArcherArmor) == BuildingTypes.Blacksmith
            && TechCatalog.RequiredBuilding(TechCatalog.TechRingArcherArmor) == BuildingTypes.Blacksmith
            && TechCatalog.RequiredBuilding(TechCatalog.TechScaleBardingArmor) == BuildingTypes.Blacksmith
            && TechCatalog.RequiredBuilding(TechCatalog.TechChainBardingArmor) == BuildingTypes.Blacksmith
            && TechCatalog.RequiredBuilding(TechCatalog.TechPlateBardingArmor) == BuildingTypes.Blacksmith,
            "armor: all six armor techs are researched at the blacksmith");
        Expect(failures,
            TechCatalog.RequiredAge(TechCatalog.TechPaddedArcherArmor) == TechCatalog.AgeFeudal
            && TechCatalog.RequiredAge(TechCatalog.TechLeatherArcherArmor) == TechCatalog.AgeCastle
            && TechCatalog.RequiredAge(TechCatalog.TechRingArcherArmor) == TechCatalog.AgeImperial
            && TechCatalog.RequiredAge(TechCatalog.TechScaleBardingArmor) == TechCatalog.AgeFeudal
            && TechCatalog.RequiredAge(TechCatalog.TechChainBardingArmor) == TechCatalog.AgeCastle
            && TechCatalog.RequiredAge(TechCatalog.TechPlateBardingArmor) == TechCatalog.AgeImperial,
            "armor: each line advances feudal, castle, imperial");
        Expect(failures,
            TechCatalog.PrerequisiteTech(TechCatalog.TechLeatherArcherArmor) == TechCatalog.TechPaddedArcherArmor
            && TechCatalog.PrerequisiteTech(TechCatalog.TechRingArcherArmor)
                == TechCatalog.TechLeatherArcherArmor
            && TechCatalog.PrerequisiteTech(TechCatalog.TechChainBardingArmor)
                == TechCatalog.TechScaleBardingArmor
            && TechCatalog.PrerequisiteTech(TechCatalog.TechPlateBardingArmor)
                == TechCatalog.TechChainBardingArmor,
            "armor: each line gates on its previous tier");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechRingArcherArmor) == TechCatalog.StatArmorPierce
            && TechCatalog.EffectTargetOf(TechCatalog.TechRingArcherArmor) == TechCatalog.TargetArcher
            && TechCatalog.EffectAmountOf(TechCatalog.TechRingArcherArmor) == 2
            && TechCatalog.EffectStatOf(TechCatalog.TechChainBardingArmor) == TechCatalog.StatArmorMelee
            && TechCatalog.EffectTargetOf(TechCatalog.TechChainBardingArmor) == TechCatalog.TargetCavalry
            && TechCatalog.EffectCountOf(TechCatalog.TechRingArcherArmor) == 2
            && TechCatalog.EffectCountOf(TechCatalog.TechChainBardingArmor) == 2,
            "armor: new tiers feed both armor columns");

        var 护甲模拟 = new GameSim(new NavGrid(16, 16), 641, 2, 6);
        护甲模拟.Progress(0).Age = TechCatalog.AgeImperial;
        护甲模拟.AddResource(0, GameSim.ResourceFood, 20000);
        护甲模拟.AddResource(0, GameSim.ResourceGold, 20000);
        SpawnCompleteBuilding(护甲模拟, BuildingTypes.Blacksmith, 8, 8, 0);
        long 弓兵 = 护甲模拟.SpawnUnit(2, 2, 0, UnitDefs.Archer);
        long 骑兵 = 护甲模拟.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        long 步兵 = 护甲模拟.SpawnUnit(4, 2, 0, UnitDefs.Swordsman);
        long 弓兵近战护甲 = 护甲模拟.World.GetValue(弓兵, SimComponents.Combat, SimComponents.ArmorMelee);
        long 弓兵远程护甲 = 护甲模拟.World.GetValue(弓兵, SimComponents.Combat, SimComponents.ArmorPierce);
        long 骑兵近战护甲 = 护甲模拟.World.GetValue(骑兵, SimComponents.Combat, SimComponents.ArmorMelee);
        long 骑兵远程护甲 = 护甲模拟.World.GetValue(骑兵, SimComponents.Combat, SimComponents.ArmorPierce);
        long 步兵近战护甲 = 护甲模拟.World.GetValue(步兵, SimComponents.Combat, SimComponents.ArmorMelee);
        long 步兵远程护甲 = 护甲模拟.World.GetValue(步兵, SimComponents.Combat, SimComponents.ArmorPierce);

        Expect(failures, !护甲模拟.Research(0, TechCatalog.TechRingArcherArmor),
            "armor: ring archer armor needs leather first");
        Expect(failures, !护甲模拟.Research(0, TechCatalog.TechPlateBardingArmor),
            "armor: plate barding needs chain first");

        foreach (long 科技 in new[]
        {
            TechCatalog.TechPaddedArcherArmor,
            TechCatalog.TechLeatherArcherArmor,
            TechCatalog.TechRingArcherArmor,
        })
        {
            Expect(failures, 护甲模拟.Research(0, 科技), $"armor: archer tier {科技} starts");
            AdvanceTicks(护甲模拟, (int)TechCatalog.TechResearchTicksFor(科技) + 5);
            弓兵近战护甲 += 1;
            弓兵远程护甲 += 科技 == TechCatalog.TechRingArcherArmor ? 2 : 1;
            Expect(failures,
                护甲模拟.World.GetValue(弓兵, SimComponents.Combat, SimComponents.ArmorMelee) == 弓兵近战护甲
                && 护甲模拟.World.GetValue(弓兵, SimComponents.Combat, SimComponents.ArmorPierce) == 弓兵远程护甲,
                $"armor: archer armor reaches {弓兵近战护甲}/{弓兵远程护甲}");
        }
        foreach (long 科技 in new[]
        {
            TechCatalog.TechScaleBardingArmor,
            TechCatalog.TechChainBardingArmor,
            TechCatalog.TechPlateBardingArmor,
        })
        {
            Expect(failures, 护甲模拟.Research(0, 科技), $"armor: cavalry tier {科技} starts");
            AdvanceTicks(护甲模拟, (int)TechCatalog.TechResearchTicksFor(科技) + 5);
            骑兵近战护甲 += 1;
            骑兵远程护甲 += 科技 == TechCatalog.TechPlateBardingArmor ? 2 : 1;
            Expect(failures,
                护甲模拟.World.GetValue(骑兵, SimComponents.Combat, SimComponents.ArmorMelee) == 骑兵近战护甲
                && 护甲模拟.World.GetValue(骑兵, SimComponents.Combat, SimComponents.ArmorPierce) == 骑兵远程护甲,
                $"armor: cavalry armor reaches {骑兵近战护甲}/{骑兵远程护甲}");
        }
        foreach (long 科技 in new[]
        {
            TechCatalog.TechScaleMail,
            TechCatalog.TechMailArmor,
            TechCatalog.TechPlateArmor,
        })
        {
            Expect(failures, 护甲模拟.Research(0, 科技), $"armor: infantry tier {科技} starts");
            AdvanceTicks(护甲模拟, (int)TechCatalog.TechResearchTicksFor(科技) + 5);
            步兵近战护甲 += 1;
            步兵远程护甲 += 科技 == TechCatalog.TechPlateArmor ? 2 : 1;
            Expect(failures,
                护甲模拟.World.GetValue(步兵, SimComponents.Combat, SimComponents.ArmorMelee) == 步兵近战护甲
                && 护甲模拟.World.GetValue(步兵, SimComponents.Combat, SimComponents.ArmorPierce) == 步兵远程护甲,
                $"armor: infantry armor reaches {步兵近战护甲}/{步兵远程护甲}");
        }
        Expect(failures,
            TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorMelee, 0, TechCatalog.TargetArcher) == 3
            && TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorPierce, 0, TechCatalog.TargetArcher) == 4,
            "armor: three archer tiers total +3 melee and +4 pierce");
        Expect(failures,
            TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorMelee, 0, TechCatalog.TargetCavalry) == 3
            && TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorPierce, 0, TechCatalog.TargetCavalry) == 4,
            "armor: three cavalry tiers total +3 melee and +4 pierce");
        Expect(failures,
            TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorMelee, 0, TechCatalog.TargetInfantry) == 3
            && TechCatalog.EffectiveStatFor(
                护甲模拟.PlayerResearch(0), TechCatalog.StatArmorPierce, 0, TechCatalog.TargetInfantry) == 4,
            "armor: three infantry tiers total +3 melee and +4 pierce");
        Expect(failures, ArmorLineChecksum() == ArmorLineChecksum(),
            "armor: three-tier research deterministic and checksum-stable");
    }

    private static long ArmorLineChecksum()
    {
        var sim = new GameSim(new NavGrid(16, 16), 642, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        sim.AddResource(0, GameSim.ResourceFood, 20000);
        sim.AddResource(0, GameSim.ResourceGold, 20000);
        SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 8, 8, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Archer);
        sim.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        foreach (long tech in new[]
        {
            TechCatalog.TechPaddedArcherArmor,
            TechCatalog.TechLeatherArcherArmor,
            TechCatalog.TechRingArcherArmor,
            TechCatalog.TechScaleBardingArmor,
            TechCatalog.TechChainBardingArmor,
            TechCatalog.TechPlateBardingArmor,
        })
        {
            sim.Research(0, tech);
            AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(tech) + 5);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long SpawnCompleteBuilding(GameSim sim, long type, int cellX, int cellY, long team)
    {
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(team, resourceKind, cost.AmountOf(resourceKind));
        }
        long id = sim.IssuePlaceBuilding(type, cellX, cellY, team);
        sim.World.SetValue(id, SimComponents.Building, SimComponents.Progress, BuildingTypes.BuildTicks(type));
        sim.World.SetValue(id, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        return id;
    }

    private static long ToRangeCellsForTest(double tiles) =>
        (long)System.Math.Round(tiles, System.MidpointRounding.AwayFromZero);

    /// <summary>塔升级链：逐级前置、扣费耗时、现存塔同比提升、新塔按等级出生、快照与校验和一致。</summary>
    private static void CheckTowerUpgrades(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 601, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeCastle;
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        long university = SpawnCompleteBuilding(sim, BuildingTypes.University, 4, 4, 0);
        long tower = sim.SpawnCompletedBuilding(12, 12, 0, BuildingTypes.Tower);
        Expect(failures, university >= 0 && tower >= 0, "tower upgrade: carriers placed");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.TowerLevel) == 0
            && sim.World.GetValue(tower, SimComponents.Health, SimComponents.MaxHp)
                == BuildingTypes.TowerMaxHp(0)
            && sim.World.GetValue(tower, SimComponents.Combat, SimComponents.Damage)
                == BuildingTypes.TowerAttackDamage(0),
            "tower upgrade: base tower starts at level 0");

        // 血量按上限同比缩放：先打到一半，升级后应保持一半比例。
        long halfHp = BuildingTypes.TowerMaxHp(0) / 2;
        sim.World.SetValue(tower, SimComponents.Health, SimComponents.Hp, halfHp);
        long foodBefore = sim.Resource(0, GameSim.ResourceFood);
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        Expect(failures, sim.Research(0, TechCatalog.TechWatchTower), "tower upgrade: watch tower research starts");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceFood) == foodBefore - TechCatalog.TechFoodCostOf(TechCatalog.TechWatchTower)
            && sim.Resource(0, GameSim.ResourceGold) == goldBefore - TechCatalog.TechGoldCostOf(TechCatalog.TechWatchTower),
            "tower upgrade: research deducts food and gold");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechWatchTower) + 5);
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.TowerLevel) == 1,
            "tower upgrade: watch tower sets level 1");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Health, SimComponents.MaxHp)
                == BuildingTypes.TowerMaxHp(1)
            && sim.World.GetValue(tower, SimComponents.Health, SimComponents.Hp)
                == BuildingTypes.TowerMaxHp(1) / 2,
            "tower upgrade: existing tower hp scales with new maximum");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Combat, SimComponents.Damage)
                == BuildingTypes.TowerAttackDamage(1),
            "tower upgrade: existing tower damage improves");

        // 越级研究拒绝：帝王时代但未研大型箭塔时不能直接研究要塞。
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        Expect(failures,
            !sim.Research(0, TechCatalog.TechKeep),
            "tower upgrade: keep requires large tower prerequisite");
        Expect(failures, sim.Research(0, TechCatalog.TechLargeTower), "tower upgrade: large tower research starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechLargeTower) + 5);
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.TowerLevel) == 2
            && sim.World.GetValue(tower, SimComponents.Combat, SimComponents.RangeMax)
                == BuildingTypes.TowerAttackRange(2)
            && sim.World.GetValue(tower, SimComponents.Health, SimComponents.MaxHp)
                == BuildingTypes.TowerMaxHp(2),
            "tower upgrade: large tower raises level, range and hp");
        Expect(failures, sim.Research(0, TechCatalog.TechKeep), "tower upgrade: keep research starts after prerequisite");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechKeep) + 5);
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.TowerLevel) == 3
            && sim.World.GetValue(tower, SimComponents.Garrison, SimComponents.Capacity)
                == BuildingTypes.TowerGarrisonCapacity(3),
            "tower upgrade: keep reaches max level and garrison capacity");

        // 升级后新建的塔直接按当前最高等级出生。
        long freshTower = sim.SpawnCompletedBuilding(18, 12, 0, BuildingTypes.Tower);
        Expect(failures,
            sim.World.GetValue(freshTower, SimComponents.Building, SimComponents.TowerLevel) == 3
            && sim.World.GetValue(freshTower, SimComponents.Health, SimComponents.MaxHp)
                == BuildingTypes.TowerMaxHp(3)
            && sim.World.GetValue(freshTower, SimComponents.Combat, SimComponents.RangeMax)
                == BuildingTypes.TowerAttackRange(3),
            "tower upgrade: new tower spawns at current level");

        // 快照携带塔等级，且校验和随等级变化。
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        long snapshotLevel = -1;
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == tower)
            {
                snapshotLevel = entity.TowerLevel;
            }
        }
        Expect(failures, snapshotLevel == 3, "tower upgrade: snapshot carries tower level");
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        long decodedLevel = -1;
        foreach (EntitySnapshot entity in decoded.Entities)
        {
            if (entity.Id == tower)
            {
                decodedLevel = entity.TowerLevel;
            }
        }
        Expect(failures, decodedLevel == 3, "tower upgrade: snapshot roundtrip keeps tower level");

        var noTech = new GameSim(new NavGrid(24, 24), 602, 2, 6);
        noTech.Progress(0).Age = TechCatalog.AgeCastle;
        noTech.AddResource(0, GameSim.ResourceFood, 5000);
        noTech.AddResource(0, GameSim.ResourceGold, 5000);
        Expect(failures,
            !noTech.Research(0, TechCatalog.TechWatchTower),
            "tower upgrade: university is required");
    }

    private static long WideResearchChecksum(bool withHigh)
    {
        var sim = new GameSim(new NavGrid(16, 16), 412, 2, 6);
        sim.SpawnUnit(2, 2, 0, 50, 5, 1.0, 1.0, 0.1);
        if (withHigh)
        {
            sim.Progress(0).Research = 研究位图.位(TechCatalog.TechDockGillnets);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long TechProgressionChecksum(bool advanced)
    {
        var sim = new GameSim(new NavGrid(16, 16), 408, 2, 6);
        sim.SpawnUnit(2, 2, 0, 50, 5, 1.0, 1.0, 0.1);
        if (advanced)
        {
            sim.AddResource(0, GameSim.ResourceFood, 5000);
            sim.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 10, 6, 0);
            SpawnCompleteBuilding(sim, BuildingTypes.Mill, 2, 6, 0);
            sim.AgeUp(0, TechCatalog.AgeFeudal);
            AdvanceTicks(sim, 220);
            SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 6, 6, 0);
            sim.Research(0, TechCatalog.TechForging);
            AdvanceTicks(sim, 120);
        }
        sim.SpawnUnit(4, 2, 0, 50, 5, 1.0, 2.0, 0.1);
        for (int tick = 0; tick < 30; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>
    /// 核心军事科技（AOE-277）：血统/育种/步兵操练/拇指环/帕提亚战术/攻城工程师/追踪。
    /// 校验承载建筑、时代、效果目标与数值，并验证研究完成后对现存与新造单位的实时影响。
    /// </summary>
    private static void CheckCoreMilitaryTechs(List<string> failures)
    {
        Expect(failures, TechCatalog.TechCount == 114,
            "second castle unique techs extend catalog to 114");
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechBloodlines) == BuildingTypes.Stable
            && TechCatalog.RequiredBuilding(TechCatalog.TechHusbandry) == BuildingTypes.Stable
            && TechCatalog.RequiredBuilding(TechCatalog.TechSquires) == BuildingTypes.Barracks
            && TechCatalog.RequiredBuilding(TechCatalog.TechTracking) == BuildingTypes.Barracks
            && TechCatalog.RequiredBuilding(TechCatalog.TechThumbRing) == BuildingTypes.ArcheryRange
            && TechCatalog.RequiredBuilding(TechCatalog.TechParthianTactics) == BuildingTypes.ArcheryRange
            && TechCatalog.RequiredBuilding(TechCatalog.TechSiegeEngineers) == BuildingTypes.University,
            "core military techs carry their original buildings");
        Expect(failures,
            TechCatalog.RequiredAge(TechCatalog.TechBloodlines) == TechCatalog.AgeFeudal
            && TechCatalog.RequiredAge(TechCatalog.TechThumbRing) == TechCatalog.AgeCastle
            && TechCatalog.RequiredAge(TechCatalog.TechSiegeEngineers) == TechCatalog.AgeImperial,
            "core military techs carry their original ages");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechBloodlines) == TechCatalog.StatMaxHp
            && TechCatalog.EffectTargetOf(TechCatalog.TechBloodlines) == TechCatalog.TargetCavalry
            && TechCatalog.EffectAmountOf(TechCatalog.TechBloodlines) == 20,
            "bloodlines adds 20 max hp to cavalry");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechHusbandry) == TechCatalog.StatSpeedPercent
            && TechCatalog.EffectTargetOf(TechCatalog.TechHusbandry) == TechCatalog.TargetCavalry
            && TechCatalog.EffectStatOf(TechCatalog.TechSquires) == TechCatalog.StatSpeedPercent
            && TechCatalog.EffectTargetOf(TechCatalog.TechSquires) == TechCatalog.TargetInfantry,
            "husbandry and squires use proportional speed");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechThumbRing) == TechCatalog.StatCooldown
            && TechCatalog.EffectTargetOf(TechCatalog.TechThumbRing) == TechCatalog.TargetArcher
            && TechCatalog.EffectCountOf(TechCatalog.TechThumbRing) == 2,
            "thumb ring speeds up archers and cavalry archers");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechParthianTactics) == TechCatalog.StatArmorMelee
            && TechCatalog.EffectTargetOf(TechCatalog.TechParthianTactics)
                == TechCatalog.TargetCavalryArcher
            && TechCatalog.EffectCountOf(TechCatalog.TechParthianTactics) == 3,
            "parthian tactics carries armor and anti-spear effects");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechSiegeEngineers) == TechCatalog.StatRangeMax
            && TechCatalog.EffectTargetOf(TechCatalog.TechSiegeEngineers) == TechCatalog.TargetSiege
            && TechCatalog.EffectCountOf(TechCatalog.TechSiegeEngineers) == 2,
            "siege engineers carries range and anti-building effects");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechTracking) == TechCatalog.StatSightRange
            && TechCatalog.EffectTargetOf(TechCatalog.TechTracking)
                == TechCatalog.TargetInfantryCavalry
            && TechCatalog.EffectAmountOf(TechCatalog.TechTracking) == Fixed.FromFloat(2),
            "tracking adds two sight to infantry and cavalry");
        Expect(failures,
            TechCatalog.PrerequisiteTech(TechCatalog.TechParthianTactics)
                == TechCatalog.TechThumbRing,
            "parthian tactics is gated behind thumb ring");

        var sim = new GameSim(new NavGrid(30, 30), 9101, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 50000);
        }
        SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 10, 6, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 14, 6, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.University, 18, 6, 0);

        long knight = sim.SpawnUnit(2, 2, 0, UnitDefs.Knight);
        long swordsman = sim.SpawnUnit(2, 4, 0, UnitDefs.Swordsman);
        long archer = sim.SpawnUnit(2, 6, 0, UnitDefs.Archer);
        long cavalryArcher = sim.SpawnUnit(2, 8, 0, UnitDefs.CavalryArcher);
        long ram = sim.SpawnUnit(2, 10, 0, UnitDefs.BatteringRam);

        long knightMaxHp = sim.World.GetValue(knight, SimComponents.Health, SimComponents.MaxHp);
        long swordsmanMaxHp = sim.World.GetValue(swordsman, SimComponents.Health, SimComponents.MaxHp);
        ResearchTech(sim, TechCatalog.TechBloodlines);
        Expect(failures,
            sim.World.GetValue(knight, SimComponents.Health, SimComponents.MaxHp) == knightMaxHp + 20
            && sim.World.GetValue(cavalryArcher, SimComponents.Health, SimComponents.MaxHp)
                == UnitDefs.Get(UnitDefs.CavalryArcher).MaxHp + 20
            && sim.World.GetValue(swordsman, SimComponents.Health, SimComponents.MaxHp)
                == swordsmanMaxHp,
            "bloodlines raises existing cavalry hp and leaves infantry unchanged");

        long knightSpeed = sim.World.GetValue(knight, SimComponents.Move, SimComponents.Speed);
        long knightBaseSpeed = Fixed.FromFloat(UnitDefs.Get(UnitDefs.Knight).SpeedTilesPerTick);
        ResearchTech(sim, TechCatalog.TechHusbandry);
        long expectedKnightSpeed = knightBaseSpeed
            + Fixed.Mul(knightBaseSpeed, TechCatalog.EffectAmountOf(TechCatalog.TechHusbandry));
        Expect(failures,
            sim.World.GetValue(knight, SimComponents.Move, SimComponents.Speed) == expectedKnightSpeed
            && sim.World.GetValue(knight, SimComponents.Move, SimComponents.Speed) > knightSpeed,
            "husbandry scales cavalry speed by base move speed");
        long freshKnight = sim.SpawnUnit(4, 2, 0, UnitDefs.Knight);
        Expect(failures,
            sim.World.GetValue(freshKnight, SimComponents.Move, SimComponents.Speed)
                == expectedKnightSpeed,
            "husbandry applies to newly spawned cavalry");

        long swordsmanSpeed = sim.World.GetValue(
            swordsman, SimComponents.Move, SimComponents.Speed);
        long swordsmanBaseSpeed = Fixed.FromFloat(
            UnitDefs.Get(UnitDefs.Swordsman).SpeedTilesPerTick);
        ResearchTech(sim, TechCatalog.TechSquires);
        long expectedSwordsmanSpeed = swordsmanBaseSpeed
            + Fixed.Mul(swordsmanBaseSpeed, TechCatalog.EffectAmountOf(TechCatalog.TechSquires));
        Expect(failures,
            sim.World.GetValue(swordsman, SimComponents.Move, SimComponents.Speed)
                == expectedSwordsmanSpeed
            && sim.World.GetValue(knight, SimComponents.Move, SimComponents.Speed)
                == expectedKnightSpeed,
            "squires scales infantry speed and leaves cavalry unchanged");

        long archerCooldown = sim.World.GetValue(archer, SimComponents.Combat, SimComponents.Cooldown);
        long cavalryArcherCooldown = sim.World.GetValue(
            cavalryArcher, SimComponents.Combat, SimComponents.Cooldown);
        Expect(failures,
            !sim.Research(0, TechCatalog.TechParthianTactics),
            "parthian tactics cannot start before thumb ring");
        ResearchTech(sim, TechCatalog.TechThumbRing);
        Expect(failures,
            sim.World.GetValue(archer, SimComponents.Combat, SimComponents.Cooldown)
                == archerCooldown - 1
            && sim.World.GetValue(cavalryArcher, SimComponents.Combat, SimComponents.Cooldown)
                == cavalryArcherCooldown - 1,
            "thumb ring shortens archer and cavalry archer cooldown");

        long cavalryArcherMelee = sim.World.GetValue(
            cavalryArcher, SimComponents.Combat, SimComponents.ArmorMelee);
        long cavalryArcherPierce = sim.World.GetValue(
            cavalryArcher, SimComponents.Combat, SimComponents.ArmorPierce);
        ResearchTech(sim, TechCatalog.TechParthianTactics);
        Expect(failures,
            sim.World.GetValue(cavalryArcher, SimComponents.Combat, SimComponents.ArmorMelee)
                == cavalryArcherMelee + 1
            && sim.World.GetValue(cavalryArcher, SimComponents.Combat, SimComponents.ArmorPierce)
                == cavalryArcherPierce + 2,
            "parthian tactics raises cavalry archer armor");
        Expect(failures,
            TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatBonusVsSpear,
                TechCatalog.TargetCavalryArcher) == 2
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatBonusVsSpear,
                TechCatalog.TargetInfantry) == 0,
            "parthian tactics adds anti-spear damage only to cavalry archers");

        long ramRange = sim.World.GetValue(ram, SimComponents.Combat, SimComponents.RangeMax);
        ResearchTech(sim, TechCatalog.TechSiegeEngineers);
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Combat, SimComponents.RangeMax) == ramRange + 1,
            "siege engineers adds a range cell to existing siege");
        Expect(failures,
            TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatBonusVsBuilding,
                TechCatalog.TargetSiege) == 20,
            "siege engineers adds anti-building damage to siege");

        ResearchTech(sim, TechCatalog.TechTracking);
        Expect(failures,
            TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatSightRange,
                TechCatalog.TargetInfantry) == Fixed.FromFloat(2)
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatSightRange,
                TechCatalog.TargetCavalry) == Fixed.FromFloat(2)
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatSightRange,
                TechCatalog.TargetArcher) == 0
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatSightRange,
                TechCatalog.TargetBuilding) == 0,
            "tracking adds unit sight without leaking into archers or buildings");

        Expect(failures,
            CoreMilitaryTechChecksum(true) == CoreMilitaryTechChecksum(true)
            && CoreMilitaryTechChecksum(true) != CoreMilitaryTechChecksum(false),
            "core military techs participate in the checksum deterministically");
    }

    private static void ResearchTech(GameSim sim, long tech)
    {
        sim.Research(0, tech);
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(tech) + 5);
    }

    /// <summary>
    /// 索引化后的 TechBonus 必须与逐项全表扫描逐值相等：覆盖多种研究位图与全部 stat/target 组合。
    /// </summary>
    private static void CheckTechBonus索引对拍(List<string> failures)
    {
        var masks = new List<研究位图> { 研究位图.空 };
        研究位图 全量 = 研究位图.空;
        for (long 编号 = 0; 编号 < TechCatalog.TechCount; 编号++)
        {
            全量 = 全量 | TechCatalog.ResearchBit(编号);
        }
        masks.Add(全量);
        var 随机 = new System.Random(12345);
        for (int 组 = 0; 组 < 8; 组++)
        {
            研究位图 位图 = 研究位图.空;
            for (long 编号 = 0; 编号 < TechCatalog.TechCount; 编号++)
            {
                if (随机.Next(3) == 0)
                {
                    位图 = 位图 | TechCatalog.ResearchBit(编号);
                }
            }
            masks.Add(位图);
        }
        bool 全相等 = true;
        foreach (研究位图 位图 in masks)
        {
            for (long 属性 = 0; 属性 < TechCatalog.StatCount; 属性++)
            {
                for (long 目标 = 0; 目标 < TechCatalog.效果目标总数; 目标++)
                {
                    if (TechCatalog.TechBonus(位图, 属性, 目标)
                        != TechCatalog.逐项累计科技加成(位图, 属性, 目标))
                    {
                        全相等 = false;
                    }
                }
            }
        }
        Expect(failures, 全相等,
            "indexed TechBonus equals the linear full-table scan for every stat/target/mask");
    }

    private static long CoreMilitaryTechChecksum(bool withTechs)
    {
        var sim = new GameSim(new NavGrid(16, 16), 9110, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        if (withTechs)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechBloodlines)
                | TechCatalog.ResearchBit(TechCatalog.TechHusbandry)
                | TechCatalog.ResearchBit(TechCatalog.TechSquires)
                | TechCatalog.ResearchBit(TechCatalog.TechThumbRing)
                | TechCatalog.ResearchBit(TechCatalog.TechParthianTactics)
                | TechCatalog.ResearchBit(TechCatalog.TechSiegeEngineers)
                | TechCatalog.ResearchBit(TechCatalog.TechTracking);
        }
        sim.SpawnUnit(2, 2, 0, UnitDefs.Knight);
        sim.SpawnUnit(3, 2, 0, UnitDefs.CavalryArcher);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>
    /// 化学（AOE-411）：只强化火药兵种攻击，不扩散到冷兵器、攻城武器与建筑；
    /// 火药兵种保留原有护甲/攻城归类，火枪手仍吃弓兵护甲科技、火炮仍吃攻城工程师。
    /// </summary>
    private static void 检查化学科技(List<string> failures)
    {
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechChemistry) == TechCatalog.StatDamage
            && TechCatalog.EffectTargetOf(TechCatalog.TechChemistry) == TechCatalog.目标火药
            && TechCatalog.EffectAmountOf(TechCatalog.TechChemistry) == 1
            && TechCatalog.效果对象名称(TechCatalog.目标火药) == "火药单位",
            "chemistry adds one damage to the gunpowder target");
        Expect(failures,
            TechCatalog.兵种效果对象(UnitDefs.HandCannoneer, UnitArmorClass.Archer)
                == TechCatalog.TargetArcher
            && TechCatalog.兵种效果对象(UnitDefs.BombardCannon, UnitArmorClass.Infantry)
                == TechCatalog.TargetSiege
            && TechCatalog.兵种效果对象(UnitDefs.CannonGalleon, UnitArmorClass.Ship)
                == TechCatalog.TargetShip
            && TechCatalog.是否火药兵种(UnitDefs.HandCannoneer)
            && TechCatalog.是否火药兵种(UnitDefs.BombardCannon)
            && TechCatalog.是否火药兵种(UnitDefs.CannonGalleon)
            && !TechCatalog.是否火药兵种(UnitDefs.Swordsman),
            "gunpowder units keep their original archer/siege/ship classification");

        var sim = new GameSim(new NavGrid(30, 30), 9111, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 50000);
        }
        sim.SpawnCompletedBuilding(24, 24, 0, BuildingTypes.University);
        sim.SpawnCompletedBuilding(24, 4, 0, BuildingTypes.Blacksmith);
        long townCenter = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long tower = sim.SpawnCompletedBuilding(12, 4, 0, BuildingTypes.Tower);
        long castle = sim.SpawnCompletedBuilding(16, 12, 0, BuildingTypes.Castle);

        long handCannoneer = sim.SpawnUnit(2, 8, 0, UnitDefs.HandCannoneer);
        long bombardCannon = sim.SpawnUnit(4, 8, 0, UnitDefs.BombardCannon);
        long cannonGalleon = sim.SpawnUnit(6, 8, 0, UnitDefs.CannonGalleon);
        long swordsman = sim.SpawnUnit(8, 8, 0, UnitDefs.Swordsman);
        long archer = sim.SpawnUnit(10, 8, 0, UnitDefs.Archer);
        long knight = sim.SpawnUnit(12, 8, 0, UnitDefs.Knight);
        long ram = sim.SpawnUnit(14, 8, 0, UnitDefs.BatteringRam);
        long mangonel = sim.SpawnUnit(16, 8, 0, UnitDefs.Mangonel);

        long UnitDamage(long id) =>
            sim.World.GetValue(id, SimComponents.Combat, SimComponents.Damage);
        long[] 冷兵器 = { swordsman, archer, knight, ram, mangonel };
        long[] 冷兵器攻击 = new long[冷兵器.Length];
        for (int 下标 = 0; 下标 < 冷兵器.Length; 下标++)
        {
            冷兵器攻击[下标] = UnitDamage(冷兵器[下标]);
        }
        long[] 建筑 = { townCenter, tower, castle };
        long[] 建筑BaseDamage = new long[建筑.Length];
        for (int 下标 = 0; 下标 < 建筑.Length; 下标++)
        {
            Expect(failures,
                sim.World.HasComponent(建筑[下标], SimComponents.Garrison)
                && sim.World.HasComponent(建筑[下标], SimComponents.Building),
                "defensive buildings carry a garrison damage ledger");
            建筑BaseDamage[下标] = sim.World.GetValue(
                建筑[下标], SimComponents.Garrison, SimComponents.BaseDamage);
        }
        long handCannoneerDamage = UnitDamage(handCannoneer);
        long bombardCannonDamage = UnitDamage(bombardCannon);
        long cannonGalleonDamage = UnitDamage(cannonGalleon);

        ResearchTech(sim, TechCatalog.TechChemistry);
        Expect(failures,
            UnitDamage(handCannoneer) == handCannoneerDamage + 1
            && UnitDamage(bombardCannon) == bombardCannonDamage + 1
            && UnitDamage(cannonGalleon) == cannonGalleonDamage + 1,
            "chemistry raises existing gunpowder unit damage by one");

        bool 冷兵器不变 = true;
        for (int 下标 = 0; 下标 < 冷兵器.Length; 下标++)
        {
            if (UnitDamage(冷兵器[下标]) != 冷兵器攻击[下标])
            {
                冷兵器不变 = false;
            }
        }
        Expect(failures, 冷兵器不变,
            "chemistry leaves infantry, archers, cavalry and siege weapons unchanged");

        bool 建筑不变 = true;
        for (int 下标 = 0; 下标 < 建筑.Length; 下标++)
        {
            if (sim.World.GetValue(
                    建筑[下标], SimComponents.Garrison, SimComponents.BaseDamage)
                != 建筑BaseDamage[下标])
            {
                建筑不变 = false;
            }
        }
        Expect(failures, 建筑不变,
            "chemistry leaves town center, tower and castle attack unchanged");

        long handCannoneerPierce = sim.World.GetValue(
            handCannoneer, SimComponents.Combat, SimComponents.ArmorPierce);
        ResearchTech(sim, TechCatalog.TechPaddedArcherArmor);
        Expect(failures,
            sim.World.GetValue(handCannoneer, SimComponents.Combat, SimComponents.ArmorPierce)
                == handCannoneerPierce + 1,
            "hand cannoneer still benefits from archer armor techs after chemistry");

        long bombardCannonRange = sim.World.GetValue(
            bombardCannon, SimComponents.Combat, SimComponents.RangeMax);
        ResearchTech(sim, TechCatalog.TechSiegeEngineers);
        Expect(failures,
            sim.World.GetValue(bombardCannon, SimComponents.Combat, SimComponents.RangeMax)
                == bombardCannonRange + 1
            && TechCatalog.兵种科技加成(
                sim.PlayerResearch(0), TechCatalog.StatBonusVsBuilding,
                UnitDefs.BombardCannon, UnitDefs.Get(UnitDefs.BombardCannon).ArmorClass) == 20,
            "bombard cannon still benefits from siege engineers after chemistry");

        long freshHandCannoneer = sim.SpawnUnit(20, 8, 0, UnitDefs.HandCannoneer);
        Expect(failures,
            UnitDamage(freshHandCannoneer) == handCannoneerDamage + 1,
            "newly spawned gunpowder units inherit the chemistry bonus");
        Expect(failures,
            TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatDamage, TechCatalog.目标火药) == 1
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatDamage, TechCatalog.TargetInfantry) == 0
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatDamage, TechCatalog.TargetBuilding) == 0
            && TechCatalog.TechBonus(
                sim.PlayerResearch(0), TechCatalog.StatDamage, TechCatalog.TargetCastle) == 0,
            "chemistry damage bonus resolves only for the gunpowder target");
        Expect(failures,
            UnitCatalog.RequiresChemistry(UnitDefs.HandCannoneer)
            && UnitCatalog.RequiresChemistry(UnitDefs.BombardCannon)
            && UnitCatalog.RequiresChemistry(UnitDefs.CannonGalleon)
            && UnitCatalog.IsUnlocked(sim, 0, UnitDefs.HandCannoneer),
            "chemistry remains the gunpowder unlock prerequisite");

        ResearchTech(sim, TechCatalog.TechConscription);
        研究位图 conscriptResearch = sim.PlayerResearch(0);
        long 征兵单次加成 = TechCatalog.TechBonus(
            conscriptResearch, TechCatalog.StatTrainingSpeed, TechCatalog.TargetAll);
        Expect(failures,
            征兵单次加成 > 0
            && TechCatalog.兵种科技加成(
                conscriptResearch, TechCatalog.StatTrainingSpeed,
                UnitDefs.HandCannoneer, UnitDefs.Get(UnitDefs.HandCannoneer).ArmorClass)
                == 征兵单次加成,
            "conscription training speed applies only once to gunpowder units");
        long 基础训练耗时 = UnitCatalog.Ticks(UnitDefs.HandCannoneer);
        long 训练总加成 = 征兵单次加成 + CivilizationCatalog.StatBonus(
            sim.Civ(0), TechCatalog.StatTrainingSpeed, TechCatalog.TargetArcher);
        long 期望训练耗时 = System.Math.Max(
            1, 基础训练耗时 * (Fixed.Scale - 训练总加成) / Fixed.Scale);
        Expect(failures,
            ProductionSystem.有效训练耗时(
                sim.Civ(0), conscriptResearch, UnitDefs.HandCannoneer) == 期望训练耗时
            && 期望训练耗时 > 1,
            "gunpowder unit training time is not double-shortened by conscription");
    }

    /// <summary>
    /// 织布机（AOE-190）：城镇中心黑暗时代研究，村民获得生命、近战/远程护甲；
    /// 同时对现存与新生村民生效，村民可被击杀，护甲降低所受伤害，校验和确定。
    /// </summary>
    private static void 检查织布机(List<string> failures)
    {
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技织布机) == TechCatalog.StatMaxHp
            && TechCatalog.EffectTargetOf(TechCatalog.科技织布机) == TechCatalog.TargetVillager
            && TechCatalog.EffectAmountOf(TechCatalog.科技织布机) == 15
            && TechCatalog.EffectCountOf(TechCatalog.科技织布机) == 3,
            "loom carries hp + melee/pierce armor for villagers");
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.科技织布机) == BuildingTypes.TownCenter
            && TechCatalog.RequiredAge(TechCatalog.科技织布机) == TechCatalog.AgeDark,
            "loom is a dark age town center tech");

        var sim = new GameSim(new NavGrid(16, 16), 902, 2, 6);
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        SpawnCompleteBuilding(sim, BuildingTypes.TownCenter, 8, 8, 0);
        long existing = sim.生成村民(2, 2, 0, 0.09, 20, 0.5, 1);
        Expect(failures,
            sim.World.GetValue(existing, SimComponents.Health, SimComponents.MaxHp)
                == UnitDefs.村民基础最大生命
            && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.ArmorMelee) == 0
            && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.RangeMax) == 0
            && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.Stance)
                == CombatStance.NoAttack,
            "villager starts with base hp, no armor and no attack");

        Expect(failures, sim.Research(0, TechCatalog.科技织布机), "loom research starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.科技织布机) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.科技织布机), "loom research completes");
        Expect(failures,
            sim.World.GetValue(existing, SimComponents.Health, SimComponents.MaxHp)
                == UnitDefs.村民基础最大生命 + 15
            && sim.World.GetValue(existing, SimComponents.Health, SimComponents.Hp)
                == UnitDefs.村民基础最大生命 + 15
            && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.ArmorMelee) == 1
            && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.ArmorPierce) == 1,
            "loom buffs the existing villager");

        long fresh = sim.生成村民(3, 2, 0, 0.09, 20, 0.5, 1);
        Expect(failures,
            sim.World.GetValue(fresh, SimComponents.Health, SimComponents.MaxHp)
                == UnitDefs.村民基础最大生命 + 15
            && sim.World.GetValue(fresh, SimComponents.Combat, SimComponents.ArmorMelee) == 1
            && sim.World.GetValue(fresh, SimComponents.Combat, SimComponents.ArmorPierce) == 1,
            "loom buffs newly trained villagers");

        Expect(failures,
            村民单次近战掉血(loom: false) == 村民单次近战掉血(loom: false),
            "villager damage run is deterministic");
        Expect(failures,
            村民单次近战掉血(loom: true) < 村民单次近战掉血(loom: false),
            "loom armor reduces melee damage taken by villagers");

        var combat = new GameSim(new NavGrid(16, 16), 903, 2, 6);
        long victim = combat.生成村民(5, 5, 1, 0.09, 20, 0.5, 1);
        long attacker = combat.SpawnUnit(4, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        combat.IssueAttack(attacker, victim);
        for (int tick = 0; tick < 600 && combat.World.IsAlive(victim); tick++)
        {
            combat.SimulateTick();
        }
        Expect(failures, !combat.World.IsAlive(victim), "villager can be killed by enemies");

        Expect(failures,
            织布机运行校验和(true) == 织布机运行校验和(true)
            && 织布机运行校验和(true) != 0
            && 织布机运行校验和(true) != 织布机运行校验和(false),
            "loom run is deterministic and enters the checksum");
    }

    /// <summary>村民受一次近战攻击的掉血；可切换该队伍是否已研究织布机。</summary>
    private static long 村民单次近战掉血(bool loom)
    {
        var sim = new GameSim(new NavGrid(16, 16), 904, 2, 6);
        if (loom)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.科技织布机);
        }
        long villager = sim.生成村民(5, 5, 0, 0.09, 20, 0.5, 1);
        long attacker = sim.SpawnUnit(4, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long before = sim.World.GetValue(villager, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(attacker, villager);
        long after = before;
        for (int tick = 0; tick < 60 && after == before; tick++)
        {
            sim.SimulateTick();
            after = sim.World.GetValue(villager, SimComponents.Health, SimComponents.Hp);
        }
        return before - after;
    }

    private static long 织布机运行校验和(bool withLoom)
    {
        var sim = new GameSim(new NavGrid(16, 16), 905, 2, 6);
        if (withLoom)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.科技织布机);
        }
        sim.生成村民(3, 3, 0, 0.09, 20, 0.5, 1);
        sim.生成村民(4, 3, 0, 0.09, 20, 0.5, 1);
        AdvanceTicks(sim, 10);
        return sim.World.Checksum();
    }

    /// <summary>
    /// 五文明第二门城堡独特科技（AOE-408）：归属/时代/承载建筑/效果数值与实战效果。
    /// 骑士精神按马厩区分、灌注按兵营区分；游牧让房屋不再影响人口上限；城垛与希腊火只强化对应目标。
    /// </summary>
    private static void 检查五文明第二城堡独特科技(List<string> failures)
    {
        (long 文明, long 科技, long 时代)[] 表 =
        {
            (CivilizationCatalog.Franks, TechCatalog.科技法兰克骑士精神, TechCatalog.AgeImperial),
            (CivilizationCatalog.Goths, TechCatalog.科技哥特灌注, TechCatalog.AgeImperial),
            (CivilizationCatalog.Mongols, TechCatalog.科技蒙古游牧, TechCatalog.AgeImperial),
            (CivilizationCatalog.Teutons, TechCatalog.科技条顿城垛, TechCatalog.AgeImperial),
            (CivilizationCatalog.Byzantines, TechCatalog.科技拜占庭希腊火, TechCatalog.AgeCastle),
        };
        foreach ((long 文明, long 科技, long 时代) in 表)
        {
            Expect(failures,
                TechCatalog.IsCivUnique(科技)
                && TechCatalog.RequiredCiv(科技) == 文明
                && TechCatalog.RequiredBuilding(科技) == BuildingTypes.Castle
                && TechCatalog.RequiredAge(科技) == 时代,
                $"{TechCatalog.TechName(科技)} belongs to its 文明, 城堡 and 时代");
            for (long 其他 = 0; 其他 < CivilizationCatalog.Count; 其他++)
            {
                if (其他 != 文明)
                {
                    Expect(failures,
                        !TechCatalog.IsAvailable(其他, 科技),
                        $"{CivilizationCatalog.Name(其他)} cannot research {TechCatalog.TechName(科技)}");
                }
            }
        }
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技法兰克骑士精神)
                == TechCatalog.属性训练速度百分比
            && TechCatalog.EffectTargetOf(TechCatalog.科技法兰克骑士精神)
                == TechCatalog.目标马厩训练
            && TechCatalog.EffectAmountOf(TechCatalog.科技法兰克骑士精神) == 26214,
            "骑士精神对局 adds 40 percent 马厩 training speed");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技哥特灌注)
                == TechCatalog.属性训练速度百分比
            && TechCatalog.EffectTargetOf(TechCatalog.科技哥特灌注)
                == TechCatalog.目标兵营训练
            && TechCatalog.EffectAmountOf(TechCatalog.科技哥特灌注) == Fixed.Scale,
            "灌注对局 doubles 兵营 training speed");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技蒙古游牧) == TechCatalog.StatNone,
            "游牧对局 is a marker 科技 handled by population system");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技条顿城垛)
                == TechCatalog.StatRangeMax
            && TechCatalog.EffectTargetOf(TechCatalog.科技条顿城垛)
                == TechCatalog.TargetCastle
            && TechCatalog.EffectAmountOf(TechCatalog.科技条顿城垛) == 3,
            "城垛对局 adds 3 城堡 range");
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.科技拜占庭希腊火)
                == TechCatalog.StatRangeMax
            && TechCatalog.EffectTargetOf(TechCatalog.科技拜占庭希腊火)
                == TechCatalog.目标火船
            && TechCatalog.EffectAmountOf(TechCatalog.科技拜占庭希腊火) == 1,
            "greek fire adds 1 fire ship range");
        Expect(failures,
            TechCatalog.兵种效果对象(UnitDefs.FireShip, UnitArmorClass.Ship)
                == TechCatalog.目标火船
            && TechCatalog.兵种效果对象(UnitDefs.FastFireShip, UnitArmorClass.Ship)
                == TechCatalog.目标火船
            && TechCatalog.兵种效果对象(UnitDefs.Warship, UnitArmorClass.Ship)
                == TechCatalog.TargetShip
            && TechCatalog.科技目标匹配(TechCatalog.TargetShip, TechCatalog.目标火船)
            && !TechCatalog.科技目标匹配(TechCatalog.目标火船, TechCatalog.TargetShip),
            "fire ships get their own target while keeping generic ship bonuses");

        // 骑士精神：法兰克马厩训练 +40%，兵营与靶场不受影响。
        var 骑士精神对局 = 新建文明对局(941, CivilizationCatalog.Franks);
        骑士精神对局.Progress(0).Age = TechCatalog.AgeImperial;
        补足资源(骑士精神对局);
        long 马厩 = 骑士精神对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Stable);
        long 兵营 = 骑士精神对局.SpawnCompletedBuilding(8, 2, 0, BuildingTypes.Barracks);
        long 靶场 = 骑士精神对局.SpawnCompletedBuilding(14, 2, 0, BuildingTypes.ArcheryRange);
        Expect(failures, 骑士精神对局.SpawnCompletedBuilding(2, 10, 0, BuildingTypes.Castle) >= 0,
            "骑士精神对局 research 城堡 placed");
        long 基础骑士耗时 = UnitCatalog.Ticks(UnitDefs.Knight);
        long 基础剑士耗时 = UnitCatalog.Ticks(UnitDefs.Swordsman);
        long 基础弓手耗时 = UnitCatalog.Ticks(UnitDefs.Archer);
        Expect(failures,
            ProductionSystem.有效训练耗时(
                CivilizationCatalog.Franks, 研究位图.空, UnitDefs.Knight, BuildingTypes.Stable)
                == 基础骑士耗时,
            "franks knight starts at base training ticks");
        ResearchTech(骑士精神对局, TechCatalog.科技法兰克骑士精神);
        long 预期骑士耗时 = System.Math.Max(
            1, 基础骑士耗时 * Fixed.Scale / (Fixed.Scale + 26214));
        Expect(failures,
            ProductionSystem.有效训练耗时(
                CivilizationCatalog.Franks, 骑士精神对局.PlayerResearch(0),
                UnitDefs.Knight, BuildingTypes.Stable) == 预期骑士耗时,
            "骑士精神对局 speeds up 马厩 training by forty percent");
        Expect(failures,
            ProductionSystem.有效训练耗时(
                CivilizationCatalog.Franks, 骑士精神对局.PlayerResearch(0),
                UnitDefs.Swordsman, BuildingTypes.Barracks) == 基础剑士耗时
            && ProductionSystem.有效训练耗时(
                CivilizationCatalog.Franks, 骑士精神对局.PlayerResearch(0),
                UnitDefs.Archer, BuildingTypes.ArcheryRange) == 基础弓手耗时,
            "骑士精神对局 leaves 兵营 and 靶场 range training unchanged");
        Expect(failures, 骑士精神对局.Train(马厩, UnitDefs.Knight), "骑士精神对局 knight training starts");
        Expect(failures,
            骑士精神对局.World.GetValue(马厩, SimComponents.Production, SimComponents.ProdTicksTotal)
                == 预期骑士耗时,
            "骑士精神对局 shortens the 马厩 production queue total ticks");

        // 灌注：哥特兵营训练速度 +100% 使耗时减半，马厩不受影响。
        var 灌注对局 = 新建文明对局(942, CivilizationCatalog.Goths);
        灌注对局.Progress(0).Age = TechCatalog.AgeImperial;
        补足资源(灌注对局);
        long 哥特城堡 = 灌注对局.SpawnCompletedBuilding(14, 2, 0, BuildingTypes.Castle);
        long 哥特兵营 = 灌注对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Barracks);
        long 哥特马厩 = 灌注对局.SpawnCompletedBuilding(8, 2, 0, BuildingTypes.Stable);
        long 灌注前兵营耗时 = ProductionSystem.有效训练耗时(
            CivilizationCatalog.Goths, 研究位图.空, UnitDefs.Swordsman, BuildingTypes.Barracks);
        long 灌注前马厩耗时 = ProductionSystem.有效训练耗时(
            CivilizationCatalog.Goths, 研究位图.空, UnitDefs.Knight, BuildingTypes.Stable);
        ResearchTech(灌注对局, TechCatalog.科技哥特灌注);
        long 灌注后兵营耗时 = ProductionSystem.有效训练耗时(
            CivilizationCatalog.Goths, 灌注对局.PlayerResearch(0),
            UnitDefs.Swordsman, BuildingTypes.Barracks);
        long 灌注后马厩耗时 = ProductionSystem.有效训练耗时(
            CivilizationCatalog.Goths, 灌注对局.PlayerResearch(0),
            UnitDefs.Knight, BuildingTypes.Stable);
        Expect(failures,
            灌注后兵营耗时 == System.Math.Max(1, 灌注前兵营耗时 / 2)
            && 灌注后兵营耗时 < 灌注前兵营耗时,
            "灌注对局 halves 兵营 training ticks");
        Expect(failures, 灌注后马厩耗时 == 灌注前马厩耗时, "灌注对局 leaves 马厩 training unchanged");
        Expect(failures, 灌注对局.Train(哥特兵营, UnitDefs.Swordsman), "灌注对局 training starts");
        Expect(failures,
            灌注对局.World.GetValue(哥特兵营, SimComponents.Production, SimComponents.ProdTicksTotal)
                == 灌注后兵营耗时,
            "灌注对局 shortens the 兵营 production queue total ticks");

        // 游牧：研究后人口上限直接达到对局上限，毁房/新建房/易主都不再改变研究方上限。
        var 游牧对局 = 新建文明对局(943, CivilizationCatalog.Mongols);
        游牧对局.Progress(0).Age = TechCatalog.AgeImperial;
        补足资源(游牧对局);
        long 房屋 = 游牧对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.House);
        long 游牧城堡 = 游牧对局.SpawnCompletedBuilding(10, 10, 0, BuildingTypes.Castle);
        Expect(failures, 游牧对局.PopulationCap(0) == 5, "房屋 caps mongols before 游牧对局");
        ResearchTech(游牧对局, TechCatalog.科技蒙古游牧);
        long 人口上限 = PopulationSystem.CapMax(游牧对局.World, 0);
        Expect(failures,
            游牧对局.PopulationCap(0) == 人口上限
            && 游牧对局.CanSpawnPopulation(0, 人口上限),
            "游牧对局 raises population cap to the match limit");
        建筑系统.Ruin(游牧对局.World, 游牧对局.Grid, 房屋);
        Expect(failures, 游牧对局.PopulationCap(0) == 人口上限, "ruining a 房屋 never lowers 游牧对局 cap");
        long 新房屋 = 游牧对局.SpawnCompletedBuilding(2, 10, 0, BuildingTypes.House);
        Expect(failures, 游牧对局.PopulationCap(0) == 人口上限, "new houses do not change 游牧对局 cap");
        Expect(failures, 建筑易主结算.Transfer(游牧对局, 新房屋, 1), "房屋 transfers away after 游牧对局");
        Expect(failures,
            游牧对局.PopulationCap(0) == 人口上限 && 游牧对局.PopulationCap(1) == 5,
            "游牧对局 keeps its cap while the new owner gets the 房屋 cap");
        MatchState 快照对局状态 = MatchState.Create(游牧对局.World, 2, MatchConfig.Standard);
        SnapshotFrame 游牧快照 = SnapshotFrame.Build(
            游牧对局.World, 游牧对局.Lockstep.Turn, 快照对局状态);
        Expect(failures,
            游牧快照.Players[0].PopulationCap == 人口上限,
            "游牧对局 population cap survives snapshot projection");

        // 城垛：条顿城堡射程 +3，现存与新建城堡都生效，其它建筑不变。
        var 城垛对局 = 新建文明对局(944, CivilizationCatalog.Teutons);
        城垛对局.Progress(0).Age = TechCatalog.AgeImperial;
        补足资源(城垛对局);
        long 城堡 = 城垛对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Castle);
        long 箭塔 = 城垛对局.SpawnCompletedBuilding(12, 2, 0, BuildingTypes.Tower);
        long 基础城堡射程 = BuildingTypes.AttackRange(BuildingTypes.Castle);
        long 基础箭塔射程 = BuildingTypes.AttackRange(BuildingTypes.Tower);
        Expect(failures,
            城垛对局.World.GetValue(城堡, SimComponents.Combat, SimComponents.RangeMax)
                == 基础城堡射程,
            "城堡 starts at base range");
        ResearchTech(城垛对局, TechCatalog.科技条顿城垛);
        Expect(failures,
            城垛对局.World.GetValue(城堡, SimComponents.Combat, SimComponents.RangeMax)
                == 基础城堡射程 + 3,
            "城垛对局 adds three range to existing castles");
        long 新建城堡 = 城垛对局.SpawnCompletedBuilding(10, 10, 0, BuildingTypes.Castle);
        Expect(failures,
            城垛对局.World.GetValue(新建城堡, SimComponents.Combat, SimComponents.RangeMax)
                == 基础城堡射程 + 3,
            "城垛对局 applies to newly built castles");
        Expect(failures,
            城垛对局.World.GetValue(箭塔, SimComponents.Combat, SimComponents.RangeMax)
                == 基础箭塔射程,
            "城垛对局 leaves 箭塔 range unchanged");

        // 希腊火：拜占庭火船与快速火船射程 +1，其它作战舰不变。
        var 希腊火对局 = 新建文明对局(945, CivilizationCatalog.Byzantines);
        希腊火对局.Progress(0).Age = TechCatalog.AgeCastle;
        补足资源(希腊火对局);
        希腊火对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Castle);
        long 火船 = 希腊火对局.SpawnFireShip(12, 12, 0);
        long 战舰 = 希腊火对局.SpawnWarship(14, 12, 0);
        long 基础火船射程 = 希腊火对局.World.GetValue(
            火船, SimComponents.Combat, SimComponents.RangeMax);
        long 基础战舰射程 = 希腊火对局.World.GetValue(
            战舰, SimComponents.Combat, SimComponents.RangeMax);
        ResearchTech(希腊火对局, TechCatalog.科技拜占庭希腊火);
        Expect(failures,
            希腊火对局.World.GetValue(火船, SimComponents.Combat, SimComponents.RangeMax)
                == 基础火船射程 + 1,
            "greek fire adds one range to existing fire ships");
        long 新建火船 = 希腊火对局.SpawnFireShip(16, 12, 0);
        Expect(failures,
            希腊火对局.World.GetValue(新建火船, SimComponents.Combat, SimComponents.RangeMax)
                == 基础火船射程 + 1,
            "greek fire applies to newly spawned fire ships");
        Expect(failures,
            希腊火对局.World.GetValue(战舰, SimComponents.Combat, SimComponents.RangeMax)
                == 基础战舰射程,
            "greek fire leaves 战舰 range unchanged");

        var 快速火船对局 = 新建文明对局(946, CivilizationCatalog.Byzantines);
        快速火船对局.Progress(0).Age = TechCatalog.AgeCastle;
        快速火船对局.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechNavalHullUpgrade1);
        补足资源(快速火船对局);
        快速火船对局.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.Castle);
        long 快速火船单位 = 快速火船对局.SpawnFireShip(12, 12, 0);
        Expect(failures,
            快速火船对局.World.GetValue(快速火船单位, SimComponents.Combat, SimComponents.UnitType)
                == UnitDefs.FastFireShip,
            "hull upgrade resolves fire ship to fast fire ship");
        long 基础快速火船射程 = 快速火船对局.World.GetValue(
            快速火船单位, SimComponents.Combat, SimComponents.RangeMax);
        ResearchTech(快速火船对局, TechCatalog.科技拜占庭希腊火);
        Expect(failures,
            快速火船对局.World.GetValue(快速火船单位, SimComponents.Combat, SimComponents.RangeMax)
                == 基础快速火船射程 + 1,
            "greek fire adds one range to fast fire ships");

        // 五项新科技位图随快照往返一致。
        研究位图 新科技位图 = TechCatalog.ResearchBit(TechCatalog.科技法兰克骑士精神)
            | TechCatalog.ResearchBit(TechCatalog.科技哥特灌注)
            | TechCatalog.ResearchBit(TechCatalog.科技蒙古游牧)
            | TechCatalog.ResearchBit(TechCatalog.科技条顿城垛)
            | TechCatalog.ResearchBit(TechCatalog.科技拜占庭希腊火);
        var 快照对局 = new GameSim(new NavGrid(12, 12), 947, 2, 6, MatchConfig.Standard);
        快照对局.Progress(0).Research = 新科技位图;
        SnapshotFrame 快照 = SnapshotFrame.Build(
            快照对局.World, 快照对局.Lockstep.Turn, 快照对局.Match);
        SnapshotFrame 解码快照 = SnapshotFrame.Decode(快照.Encode());
        Expect(failures,
            解码快照.Players[0].Research == 新科技位图.低段
            && 解码快照.Players[0].ResearchHigh == 新科技位图.高段,
            "second unique 城堡 techs survive snapshot roundtrip");
    }

    private static GameSim 新建文明对局(long 种子, long 文明) =>
        new(
            new NavGrid(24, 24), 种子, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, new[] { 文明, 文明 });

    private static void 补足资源(GameSim 对局)
    {
        for (long 种类 = 0; 种类 < 4; 种类++)
        {
            对局.AddResource(0, 种类, 50000);
            对局.AddResource(1, 种类, 50000);
        }
    }

    /// <summary>构造指定文明的双人对局并给玩家 0 备足资源。</summary>
    private static GameSim 创建文明对局(long civ, long seed)
    {
        var sim = new GameSim(
            new NavGrid(32, 32), seed, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, new[] { civ, civ });
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 50000);
        }
        return sim;
    }

    private static bool 是否已生成单位类型(GameSim sim, long team, long unitType)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType) == unitType)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 七项文明独特科技按原作修正：自耕农、狼牙棒、胡须斧、无政府状态、操练、铁壁、后勤学。
    /// 逐项校验效果对象、数值与对现存/新生单位的影响，确保不误伤其它兵种与建筑。
    /// </summary>
    private static void 检查文明独特科技效果(List<string> failures)
    {
        // 自耕农：步弓射程 +1，箭塔与城堡攻击 +2，不影响骑射手与城镇中心。
        var yeomen = 创建文明对局(CivilizationCatalog.Longbow, 9601);
        SpawnCompleteBuilding(yeomen, BuildingTypes.Castle, 26, 26, 0);
        long archer = yeomen.SpawnUnit(2, 2, 0, UnitDefs.Archer);
        long longbow = yeomen.SpawnUnit(3, 2, 0, UnitDefs.Longbowman);
        long horseArcher = yeomen.SpawnUnit(4, 2, 0, UnitDefs.CavalryArcher);
        long tower = yeomen.SpawnCompletedBuilding(10, 20, 0, BuildingTypes.Tower);
        long castle = yeomen.SpawnCompletedBuilding(14, 20, 0, BuildingTypes.Castle);
        long townCenter = yeomen.SpawnCompletedBuilding(18, 20, 0, BuildingTypes.TownCenter);
        long archerRange = yeomen.World.GetValue(archer, SimComponents.Combat, SimComponents.RangeMax);
        long longbowRange = yeomen.World.GetValue(longbow, SimComponents.Combat, SimComponents.RangeMax);
        long horseRange = yeomen.World.GetValue(horseArcher, SimComponents.Combat, SimComponents.RangeMax);
        long towerDamage = yeomen.World.GetValue(tower, SimComponents.Combat, SimComponents.Damage);
        long castleDamage = yeomen.World.GetValue(castle, SimComponents.Combat, SimComponents.Damage);
        long townCenterDamage = yeomen.World.GetValue(townCenter, SimComponents.Combat, SimComponents.Damage);
        long towerGarrison = yeomen.World.GetValue(tower, SimComponents.Garrison, SimComponents.BaseDamage);
        long castleGarrison = yeomen.World.GetValue(castle, SimComponents.Garrison, SimComponents.BaseDamage);
        ResearchTech(yeomen, TechCatalog.TechCivBritonsYeomen);
        Expect(failures,
            yeomen.World.GetValue(archer, SimComponents.Combat, SimComponents.RangeMax) == archerRange + 1
            && yeomen.World.GetValue(longbow, SimComponents.Combat, SimComponents.RangeMax) == longbowRange + 1
            && yeomen.World.GetValue(horseArcher, SimComponents.Combat, SimComponents.RangeMax) == horseRange,
            "yeomen adds range to foot archers only");
        Expect(failures,
            yeomen.World.GetValue(tower, SimComponents.Combat, SimComponents.Damage) == towerDamage + 2
            && yeomen.World.GetValue(castle, SimComponents.Combat, SimComponents.Damage) == castleDamage + 2
            && yeomen.World.GetValue(townCenter, SimComponents.Combat, SimComponents.Damage) == townCenterDamage
            && yeomen.World.GetValue(tower, SimComponents.Garrison, SimComponents.BaseDamage) == towerGarrison + 2
            && yeomen.World.GetValue(castle, SimComponents.Garrison, SimComponents.BaseDamage) == castleGarrison + 2,
            "yeomen adds tower and castle attack only");

        // 狼牙棒：投石机未研究前散布偏离，研究后命中归零并获得范围伤害，不再加弓兵攻击。
        Expect(failures,
            TechCatalog.EffectStatOf(TechCatalog.TechCivBritonsWarwolf) == TechCatalog.StatNone
            && TechCatalog.TechBonus(
                TechCatalog.ResearchBit(TechCatalog.TechCivBritonsWarwolf),
                TechCatalog.StatDamage, TechCatalog.TargetArcher) == 0,
            "warwolf no longer grants archer attack");
        var warwolf = 创建文明对局(CivilizationCatalog.Longbow, 9602);
        long firstTrebuchet = warwolf.SpawnUnit(2, 5, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        long firstHall = warwolf.SpawnBuilding(12, 5, 1, 2000);
        warwolf.IssueAttack(firstTrebuchet, firstHall);
        AdvanceTicks(warwolf, (int)TrebuchetSystem.SetupTicks + 20);
        Expect(failures,
            warwolf.World.GetValue(firstHall, SimComponents.Health, SimComponents.Hp) == 2000,
            "trebuchet scatters before warwolf research");
        warwolf.Progress(0).Research = warwolf.Progress(0).Research
            .置位(TechCatalog.TechCivBritonsWarwolf);
        long secondTrebuchet = warwolf.SpawnUnit(2, 9, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        long secondHall = warwolf.SpawnBuilding(12, 9, 1, 2000);
        warwolf.IssueAttack(secondTrebuchet, secondHall);
        AdvanceTicks(warwolf, (int)TrebuchetSystem.SetupTicks + 20);
        Expect(failures,
            warwolf.World.GetValue(secondHall, SimComponents.Health, SimComponents.Hp) < 2000,
            "warwolf makes trebuchet shots land on target");

        // 胡须斧：只给掷斧兵与精锐掷斧兵射程 +1，不扩散到其它步兵与弓兵。
        var axe = 创建文明对局(CivilizationCatalog.Franks, 9603);
        SpawnCompleteBuilding(axe, BuildingTypes.Castle, 26, 26, 0);
        long throwingAxeman = axe.SpawnUnit(2, 2, 0, UnitDefs.ThrowingAxeman);
        long axeSwordsman = axe.SpawnUnit(4, 2, 0, UnitDefs.Swordsman);
        long axeArcher = axe.SpawnUnit(5, 2, 0, UnitDefs.Archer);
        long axemanRange = axe.World.GetValue(throwingAxeman, SimComponents.Combat, SimComponents.RangeMax);
        long swordRange = axe.World.GetValue(axeSwordsman, SimComponents.Combat, SimComponents.RangeMax);
        long axeArcherRange = axe.World.GetValue(axeArcher, SimComponents.Combat, SimComponents.RangeMax);
        var axeElite = 创建文明对局(CivilizationCatalog.Franks, 9613);
        SpawnCompleteBuilding(axeElite, BuildingTypes.Castle, 26, 26, 0);
        axeElite.Progress(0).Research = axeElite.Progress(0).Research
            .置位(TechCatalog.TechEliteThrowingAxeman);
        long eliteAxeman = axeElite.SpawnUnit(3, 2, 0, UnitDefs.EliteThrowingAxeman);
        long eliteAxemanRange = axeElite.World.GetValue(eliteAxeman, SimComponents.Combat, SimComponents.RangeMax);
        ResearchTech(axe, TechCatalog.TechCivFranksBeardedAxe);
        ResearchTech(axeElite, TechCatalog.TechCivFranksBeardedAxe);
        Expect(failures,
            axe.World.GetValue(throwingAxeman, SimComponents.Combat, SimComponents.RangeMax) == axemanRange + 1
            && axeElite.World.GetValue(eliteAxeman, SimComponents.Combat, SimComponents.RangeMax) == eliteAxemanRange + 1
            && axe.World.GetValue(axeSwordsman, SimComponents.Combat, SimComponents.RangeMax) == swordRange
            && axe.World.GetValue(axeArcher, SimComponents.Combat, SimComponents.RangeMax) == axeArcherRange,
            "bearded axe adds range to throwing axemen only");

        // 无政府状态：哥特研究后兵营可训练近卫军，精锐沿用现有升级解析。
        var anarchy = 创建文明对局(CivilizationCatalog.Goths, 9604);
        SpawnCompleteBuilding(anarchy, BuildingTypes.Castle, 26, 26, 0);
        long barracks = SpawnCompleteBuilding(anarchy, BuildingTypes.Barracks, 8, 8, 0);
        Expect(failures,
            !UnitCatalog.是否可训练(anarchy, 0, BuildingTypes.Barracks, UnitDefs.Huskarl)
            && System.Array.IndexOf(
                UnitCatalog.建筑可训练单位(
                    BuildingTypes.Barracks, CivilizationCatalog.Goths, anarchy.PlayerResearch(0)),
                UnitDefs.Huskarl) < 0,
            "anarchy is required to train huskarls at the barracks");
        ResearchTech(anarchy, TechCatalog.TechCivGothsAnarchy);
        Expect(failures,
            UnitCatalog.是否可训练(anarchy, 0, BuildingTypes.Barracks, UnitDefs.Huskarl)
            && System.Array.IndexOf(
                UnitCatalog.建筑可训练单位(
                    BuildingTypes.Barracks, CivilizationCatalog.Goths, anarchy.PlayerResearch(0)),
                UnitDefs.Huskarl) >= 0,
            "anarchy unlocks huskarl training at the barracks");
        Expect(failures, anarchy.Train(barracks, UnitDefs.Huskarl), "barracks accepts huskarl after anarchy");
        AdvanceTicks(anarchy, (int)UnitCatalog.Ticks(UnitDefs.Huskarl) + 5);
        Expect(failures,
            是否已生成单位类型(anarchy, 0, UnitDefs.Huskarl),
            "barracks trains huskarl after anarchy");
        anarchy.Progress(0).Research = anarchy.Progress(0).Research
            .置位(TechCatalog.TechEliteHuskarl);
        Expect(failures, anarchy.Train(barracks, UnitDefs.Huskarl), "barracks accepts elite huskarl upgrade");
        AdvanceTicks(anarchy, (int)UnitCatalog.Ticks(UnitDefs.Huskarl) + 5);
        Expect(failures,
            是否已生成单位类型(anarchy, 0, UnitDefs.EliteHuskarl),
            "huskarl training resolves to elite huskarl when upgraded");
        var genericAnarchy = 创建文明对局(CivilizationCatalog.Generic, 9605);
        genericAnarchy.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechCivGothsAnarchy);
        Expect(failures,
            !UnitCatalog.是否可训练(genericAnarchy, 0, BuildingTypes.Barracks, UnitDefs.Huskarl),
            "non-goths cannot train huskarls at the barracks");

        // 操练：攻城武器移动速度 +50%，不作用于骑兵与步兵。
        var drill = 创建文明对局(CivilizationCatalog.Mongols, 9606);
        SpawnCompleteBuilding(drill, BuildingTypes.Castle, 26, 26, 0);
        long ram = drill.SpawnUnit(2, 2, 0, UnitDefs.BatteringRam);
        long mangonel = drill.SpawnUnit(3, 2, 0, UnitDefs.Mangonel);
        long scorpion = drill.SpawnUnit(4, 2, 0, UnitDefs.Scorpion);
        long drillTrebuchet = drill.SpawnUnit(5, 2, 0, UnitDefs.Trebuchet);
        long drillKnight = drill.SpawnUnit(6, 2, 0, UnitDefs.Knight);
        long ramSpeed = drill.World.GetValue(ram, SimComponents.Move, SimComponents.Speed);
        long mangonelSpeed = drill.World.GetValue(mangonel, SimComponents.Move, SimComponents.Speed);
        long scorpionSpeed = drill.World.GetValue(scorpion, SimComponents.Move, SimComponents.Speed);
        long drillTrebuchetSpeed = drill.World.GetValue(drillTrebuchet, SimComponents.Move, SimComponents.Speed);
        long knightSpeed = drill.World.GetValue(drillKnight, SimComponents.Move, SimComponents.Speed);
        ResearchTech(drill, TechCatalog.TechCivMongolsDrill);
        long ramBase = Fixed.FromFloat(UnitDefs.Get(UnitDefs.BatteringRam).SpeedTilesPerTick);
        long mangonelBase = Fixed.FromFloat(UnitDefs.Get(UnitDefs.Mangonel).SpeedTilesPerTick);
        long scorpionBase = Fixed.FromFloat(UnitDefs.Get(UnitDefs.Scorpion).SpeedTilesPerTick);
        long trebuchetBase = Fixed.FromFloat(UnitDefs.Get(UnitDefs.Trebuchet).SpeedTilesPerTick);
        long halfPercent = TechCatalog.EffectAmountOf(TechCatalog.TechCivMongolsDrill);
        Expect(failures,
            drill.World.GetValue(ram, SimComponents.Move, SimComponents.Speed)
                == ramSpeed + Fixed.Mul(ramBase, halfPercent)
            && drill.World.GetValue(mangonel, SimComponents.Move, SimComponents.Speed)
                == mangonelSpeed + Fixed.Mul(mangonelBase, halfPercent)
            && drill.World.GetValue(scorpion, SimComponents.Move, SimComponents.Speed)
                == scorpionSpeed + Fixed.Mul(scorpionBase, halfPercent)
            && drill.World.GetValue(drillTrebuchet, SimComponents.Move, SimComponents.Speed)
                == drillTrebuchetSpeed + Fixed.Mul(trebuchetBase, halfPercent)
            && drill.World.GetValue(drillKnight, SimComponents.Move, SimComponents.Speed) == knightSpeed,
            "drill raises siege speed by half and leaves cavalry unchanged");
        long freshRam = drill.SpawnUnit(2, 6, 0, UnitDefs.BatteringRam);
        Expect(failures,
            drill.World.GetValue(freshRam, SimComponents.Move, SimComponents.Speed)
                == ramBase + Fixed.Mul(ramBase, halfPercent),
            "drill applies to newly spawned siege");

        // 铁壁：步兵与攻城武器近战护甲 +2，不影响骑兵与弓兵。
        var ironclad = 创建文明对局(CivilizationCatalog.Teutons, 9607);
        SpawnCompleteBuilding(ironclad, BuildingTypes.Castle, 26, 26, 0);
        long ironSwordsman = ironclad.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long ironKnight = ironclad.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        long ironArcher = ironclad.SpawnUnit(4, 2, 0, UnitDefs.Archer);
        long ironRam = ironclad.SpawnUnit(5, 2, 0, UnitDefs.BatteringRam);
        long ironMangonel = ironclad.SpawnUnit(6, 2, 0, UnitDefs.Mangonel);
        long ironTrebuchet = ironclad.SpawnUnit(7, 2, 0, UnitDefs.Trebuchet);
        long ironSwordsmanArmor = ironclad.World.GetValue(
            ironSwordsman, SimComponents.Combat, SimComponents.ArmorMelee);
        long ironKnightArmor = ironclad.World.GetValue(
            ironKnight, SimComponents.Combat, SimComponents.ArmorMelee);
        long ironArcherArmor = ironclad.World.GetValue(
            ironArcher, SimComponents.Combat, SimComponents.ArmorMelee);
        long ironRamArmor = ironclad.World.GetValue(ironRam, SimComponents.Combat, SimComponents.ArmorMelee);
        long ironMangonelArmor = ironclad.World.GetValue(
            ironMangonel, SimComponents.Combat, SimComponents.ArmorMelee);
        long ironTrebuchetArmor = ironclad.World.GetValue(
            ironTrebuchet, SimComponents.Combat, SimComponents.ArmorMelee);
        ResearchTech(ironclad, TechCatalog.TechCivTeutonsIronclad);
        Expect(failures,
            ironclad.World.GetValue(ironSwordsman, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironSwordsmanArmor + 2
            && ironclad.World.GetValue(ironRam, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironRamArmor + 2
            && ironclad.World.GetValue(ironMangonel, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironMangonelArmor + 2
            && ironclad.World.GetValue(ironTrebuchet, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironTrebuchetArmor + 2
            && ironclad.World.GetValue(ironKnight, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironKnightArmor
            && ironclad.World.GetValue(ironArcher, SimComponents.Combat, SimComponents.ArmorMelee)
                == ironArcherArmor,
            "ironclad adds melee armor to infantry and siege only");

        // 后勤学：甲胄骑兵对步兵额外伤害 +6，近战践踏只伤周围敌方地面单位。
        var logisticaData = 创建文明对局(CivilizationCatalog.Byzantines, 9608);
        SpawnCompleteBuilding(logisticaData, BuildingTypes.Castle, 26, 26, 0);
        ResearchTech(logisticaData, TechCatalog.TechCivByzantinesLogistica);
        Expect(failures,
            TechCatalog.TechBonus(
                logisticaData.PlayerResearch(0), TechCatalog.属性对步兵额外伤害,
                TechCatalog.目标甲胄骑兵) == 6
            && TechCatalog.TechBonus(
                logisticaData.PlayerResearch(0), TechCatalog.属性对步兵额外伤害,
                TechCatalog.TargetCavalry) == 0
            && TechCatalog.TechBonus(
                logisticaData.PlayerResearch(0), TechCatalog.属性对步兵额外伤害,
                TechCatalog.TargetInfantry) == 0,
            "logistica bonus applies to cataphracts only");
        Expect(failures,
            UnitDefs.是否甲胄骑兵(UnitDefs.Cataphract)
            && UnitDefs.是否甲胄骑兵(UnitDefs.EliteCataphract)
            && UnitDefs.是否甲胄骑兵(UnitDefs.Knight) == false,
            "cataphract family detection is scoped");

        long withoutLogistica = 后勤学单次攻击(false, out long withoutBystander, out long withoutFar,
            out long withoutAlly, out long withoutBuilding);
        long withLogistica = 后勤学单次攻击(true, out long withBystander, out long withFar,
            out long withAlly, out long withBuilding);
        Expect(failures,
            withLogistica == withoutLogistica + 6,
            "logistica adds bonus damage against infantry");
        Expect(failures,
            withBystander == UnitDefs.践踏伤害 && withoutBystander == 0
            && withFar == 0 && withoutFar == 0
            && withAlly == 0 && withoutAlly == 0
            && withBuilding == 0 && withoutBuilding == 0,
            "logistica trample damages nearby enemy ground units only");

        Expect(failures,
            文明独特科技校验和(true) == 文明独特科技校验和(true)
            && 文明独特科技校验和(true) != 文明独特科技校验和(false),
            "civilization unique tech effects are deterministic");
    }

    private static long 后勤学单次攻击(
        bool withLogistica,
        out long bystanderDrop, out long farDrop, out long allyDrop, out long buildingDrop)
    {
        var sim = new GameSim(new NavGrid(18, 18), 9609, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity,
            new[] { CivilizationCatalog.Byzantines, CivilizationCatalog.Byzantines });
        if (withLogistica)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechCivByzantinesLogistica);
        }
        long cataphract = sim.SpawnUnit(4, 5, 0, UnitDefs.Cataphract, CombatStance.NoAttack);
        long primary = sim.SpawnUnit(5, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long bystander = sim.SpawnUnit(5, 6, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long far = sim.SpawnUnit(7, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long ally = sim.SpawnUnit(6, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long building = sim.SpawnBuilding(5, 4, 1, 1000);
        long primaryBefore = sim.World.GetValue(primary, SimComponents.Health, SimComponents.Hp);
        long bystanderBefore = sim.World.GetValue(bystander, SimComponents.Health, SimComponents.Hp);
        long farBefore = sim.World.GetValue(far, SimComponents.Health, SimComponents.Hp);
        long allyBefore = sim.World.GetValue(ally, SimComponents.Health, SimComponents.Hp);
        long buildingBefore = sim.World.GetValue(building, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(cataphract, primary);
        sim.SimulateTick();
        long primaryDrop = primaryBefore
            - sim.World.GetValue(primary, SimComponents.Health, SimComponents.Hp);
        bystanderDrop = bystanderBefore
            - sim.World.GetValue(bystander, SimComponents.Health, SimComponents.Hp);
        farDrop = farBefore - sim.World.GetValue(far, SimComponents.Health, SimComponents.Hp);
        allyDrop = allyBefore - sim.World.GetValue(ally, SimComponents.Health, SimComponents.Hp);
        buildingDrop = buildingBefore
            - sim.World.GetValue(building, SimComponents.Health, SimComponents.Hp);
        return primaryDrop;
    }

    private static long 文明独特科技校验和(bool withEffects)
    {
        var sim = new GameSim(new NavGrid(20, 20), 9610, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity,
            new[] { CivilizationCatalog.Byzantines, CivilizationCatalog.Byzantines });
        if (withEffects)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechCivByzantinesLogistica);
        }
        sim.SpawnUnit(4, 5, 0, UnitDefs.Cataphract, CombatStance.NoAttack);
        sim.SpawnUnit(5, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.SpawnUnit(5, 6, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        AdvanceTicks(sim, 10);
        return sim.World.Checksum();
    }
}
