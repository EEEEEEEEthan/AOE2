using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>兵种升级线与克制矩阵：扣费耗时、现存/队列/新造单位替换、附加伤害与决定性。</summary>
public static partial class KernelSelfTest
{
    private static void CheckUnitUpgrades(List<string> failures)
    {
        CheckInfantryUpgrade(failures);
        CheckArcherUpgrade(failures);
        CheckCavalryUpgrade(failures);
        CheckCamelLine(failures);
        CheckScoutLine(failures);
        CheckTrainingMapping(failures);
        CheckCounterMatrix(failures);
        CheckGunpowderUnits(failures);
        CheckScorpionLine(failures);
        CheckCavalryArcherLine(failures);
        CheckRamLine(failures);
        CheckMangonelLine(failures);
        CheckUniqueEliteUpgrades(failures);
        CheckUpgradeSnapshotAndChecksum(failures);
    }

    private static readonly (long Civ, long Base, long Elite, long Tech, string Name)[] UniqueEliteUpgrades =
    {
        (CivilizationCatalog.Longbow, UnitDefs.Longbowman, UnitDefs.EliteLongbowman,
            TechCatalog.TechEliteLongbowman, "不列颠"),
        (CivilizationCatalog.Franks, UnitDefs.ThrowingAxeman, UnitDefs.EliteThrowingAxeman,
            TechCatalog.TechEliteThrowingAxeman, "法兰克"),
        (CivilizationCatalog.Goths, UnitDefs.Huskarl, UnitDefs.EliteHuskarl,
            TechCatalog.TechEliteHuskarl, "哥特"),
        (CivilizationCatalog.Mongols, UnitDefs.Mangudai, UnitDefs.EliteMangudai,
            TechCatalog.TechEliteMangudai, "蒙古"),
        (CivilizationCatalog.Teutons, UnitDefs.TeutonicKnight, UnitDefs.EliteTeutonicKnight,
            TechCatalog.TechEliteTeutonicKnight, "条顿"),
        (CivilizationCatalog.Byzantines, UnitDefs.Cataphract, UnitDefs.EliteCataphract,
            TechCatalog.TechEliteCataphract, "拜占庭"),
    };

    private static void CheckUniqueEliteUpgrades(List<string> failures)
    {
        foreach ((long civ, long baseUnit, long eliteUnit, long tech, string name) in UniqueEliteUpgrades)
        {
            Expect(failures, TechCatalog.RequiredCiv(tech) == civ,
                $"{name} elite unique tech belongs to its civ");
            Expect(failures, TechCatalog.RequiredBuilding(tech) == BuildingTypes.Castle,
                $"{name} elite unique tech is researched at the castle");
            Expect(failures, TechCatalog.RequiredAge(tech) == TechCatalog.AgeImperial,
                $"{name} elite unique tech is an imperial age tech");
            Expect(failures, TechCatalog.IsAvailable(civ, tech),
                $"{name} can research its elite unique tech");
            Expect(failures, !TechCatalog.IsAvailable(CivilizationCatalog.Generic, tech),
                $"generic cannot research {name} elite unique tech");
            Expect(failures,
                UnitFamilies.FamilyOf(baseUnit) == UnitFamilies.FamilyOf(eliteUnit),
                $"{name} base and elite unique unit share a family");
            Expect(failures,
                UnitFamilies.LevelOf(baseUnit) == 0 && UnitFamilies.LevelOf(eliteUnit) == 1,
                $"{name} elite unique unit is the second family level");
            Expect(failures,
                UnitDefs.Get(eliteUnit).MaxHp > UnitDefs.Get(baseUnit).MaxHp
                && UnitDefs.Get(eliteUnit).AttackDamage > UnitDefs.Get(baseUnit).AttackDamage,
                $"{name} elite unique unit out-stats its base form");

            var sim = NewCivUpgradeSim(720 + civ, civ);
            long castle = SpawnCompleteBuilding(sim, BuildingTypes.Castle, 8, 2, 0);
            Expect(failures, UnitCatalog.IsProducible(sim, 0, BuildingTypes.Castle, baseUnit),
                $"{name} castle trains base unique unit");
            Expect(failures, !UnitCatalog.IsProducible(sim, 0, BuildingTypes.Castle, eliteUnit),
                $"{name} elite unique unit is not directly trainable");

            long existing = sim.SpawnUnit(2, 2, 0, baseUnit);
            Expect(failures, existing >= 0, $"{name} spawns base unique unit");
            Expect(failures, sim.Research(0, tech),
                $"{name} elite unique upgrade starts");
            AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(tech) + 1);
            Expect(failures, sim.IsResearched(0, tech),
                $"{name} elite unique upgrade completes");
            Expect(failures,
                existing >= 0
                    && sim.World.GetValue(existing, SimComponents.Combat, SimComponents.UnitType) == eliteUnit,
                $"{name} existing unique unit upgrades in place");

            long eliteBefore = CountUnitType(sim, 0, eliteUnit);
            Expect(failures, sim.Train(castle, baseUnit),
                $"{name} castle still queues base unique unit");
            AdvanceTicks(sim, (int)UnitCatalog.Ticks(baseUnit) + 1);
            Expect(failures, CountUnitType(sim, 0, eliteUnit) == eliteBefore + 1,
                $"{name} trained unique unit spawns at elite level");
            Expect(failures, CountUnitType(sim, 0, baseUnit) == 0,
                $"{name} no base unique unit remains after upgrade");

            Expect(failures, EliteChecksum(civ, baseUnit, tech) == EliteChecksum(civ, baseUnit, tech),
                $"{name} elite unique upgrade run deterministic");
        }

        var generic = NewCivUpgradeSim(739, CivilizationCatalog.Generic);
        Expect(failures, generic.SpawnUnit(2, 2, 0, UnitDefs.EliteLongbowman) == -1,
            "generic cannot spawn a foreign elite unique unit");
    }

    private static GameSim NewCivUpgradeSim(long seed, long civ)
    {
        var sim = new GameSim(
            new NavGrid(24, 24), seed, 2, 6, null, null,
            GameSim.DefaultFieldCacheCapacity, new[] { civ, civ });
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        sim.AddResource(0, GameSim.ResourceStone, 5000);
        sim.AddPopulationCap(0, 50);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        return sim;
    }

    private static long EliteChecksum(long civ, long baseUnit, long tech)
    {
        var sim = NewCivUpgradeSim(750 + civ, civ);
        SpawnCompleteBuilding(sim, BuildingTypes.Castle, 8, 2, 0);
        sim.SpawnUnit(2, 2, 0, baseUnit);
        sim.Research(0, tech);
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(tech) + 1);
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckRamLine(List<string> failures)
    {
        var sim = NewUpgradeSim(713, TechCatalog.AgeImperial);
        long siege = SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);

        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.BatteringRam),
            "siege workshop trains battering ram");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.CappedRam),
            "capped ram is not directly trainable");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.CappedRam, UnitArmorClass.Building)
                > UnitDefs.BonusDamage(UnitDefs.BatteringRam, UnitArmorClass.Building),
            "capped ram out-damages battering ram against buildings");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.SiegeRam, UnitArmorClass.Building)
                > UnitDefs.BonusDamage(UnitDefs.CappedRam, UnitArmorClass.Building),
            "siege ram out-damages capped ram against buildings");

        Expect(failures, sim.Train(siege, UnitDefs.BatteringRam), "battering ram training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.BatteringRam) + 1);
        long ram = FindUnitType(sim, 0, UnitDefs.BatteringRam);
        Expect(failures, ram >= 0, "battering ram spawns after training");

        Expect(failures, sim.Research(0, TechCatalog.TechCappedRam), "capped ram upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechCappedRam) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechCappedRam), "capped ram upgrade completes");
        Expect(failures,
            ram >= 0
                && sim.World.GetValue(ram, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.CappedRam,
            "existing battering ram upgraded to capped ram in place");

        Expect(failures, sim.Research(0, TechCatalog.TechSiegeRam), "siege ram upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechSiegeRam) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechSiegeRam), "siege ram upgrade completes");
        Expect(failures,
            ram >= 0
                && sim.World.GetValue(ram, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.SiegeRam,
            "existing capped ram upgraded to siege ram in place");

        long siegeBefore = CountUnitType(sim, 0, UnitDefs.SiegeRam);
        Expect(failures, sim.Train(siege, UnitDefs.BatteringRam), "siege workshop still queues base ram");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.BatteringRam) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.SiegeRam) == siegeBefore + 1,
            "trained ram spawns at current siege ram level");

        Expect(failures, RamChecksum(true) == RamChecksum(true), "ram upgrade run deterministic");
    }

    private static long RamChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(714, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.BatteringRam);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechCappedRam);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechCappedRam) + 1);
            sim.Research(0, TechCatalog.TechSiegeRam);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechSiegeRam) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckMangonelLine(List<string> failures)
    {
        var sim = NewUpgradeSim(715, TechCatalog.AgeImperial);
        long siege = SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);

        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.Mangonel),
            "siege workshop trains mangonel");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.Onager),
            "onager is not directly trainable");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Onager, UnitArmorClass.Building)
                > UnitDefs.BonusDamage(UnitDefs.Mangonel, UnitArmorClass.Building),
            "onager out-damages mangonel against buildings");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.SiegeOnager, UnitArmorClass.Building)
                > UnitDefs.BonusDamage(UnitDefs.Onager, UnitArmorClass.Building),
            "siege onager out-damages onager against buildings");
        Expect(failures,
            UnitDefs.SplashRadiusCells(UnitDefs.Onager) > 0
            && UnitDefs.SplashRadiusCells(UnitDefs.SiegeOnager) > 0,
            "upgraded mangonel line keeps splash damage");

        Expect(failures, sim.Train(siege, UnitDefs.Mangonel), "mangonel training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Mangonel) + 1);
        long mangonel = FindUnitType(sim, 0, UnitDefs.Mangonel);
        Expect(failures, mangonel >= 0, "mangonel spawns after training");

        Expect(failures, sim.Research(0, TechCatalog.TechOnager), "onager upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechOnager) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechOnager), "onager upgrade completes");
        Expect(failures,
            mangonel >= 0
                && sim.World.GetValue(mangonel, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.Onager,
            "existing mangonel upgraded to onager in place");

        Expect(failures, sim.Research(0, TechCatalog.TechSiegeOnager), "siege onager upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechSiegeOnager) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechSiegeOnager),
            "siege onager upgrade completes");
        Expect(failures,
            mangonel >= 0
                && sim.World.GetValue(mangonel, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.SiegeOnager,
            "existing onager upgraded to siege onager in place");

        long upgradedBefore = CountUnitType(sim, 0, UnitDefs.SiegeOnager);
        Expect(failures, sim.Train(siege, UnitDefs.Mangonel),
            "siege workshop still queues base mangonel");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Mangonel) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.SiegeOnager) == upgradedBefore + 1,
            "trained mangonel spawns at current siege onager level");

        Expect(failures, MangonelChecksum(true) == MangonelChecksum(true),
            "mangonel upgrade run deterministic");
    }

    private static long MangonelChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(716, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Mangonel);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechOnager);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechOnager) + 1);
            sim.Research(0, TechCatalog.TechSiegeOnager);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechSiegeOnager) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static long FindUnitType(GameSim sim, long team, long unitType)
    {
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id)
                && sim.World.HasComponent(id, SimComponents.Combat)
                && sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) == team
                && sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType) == unitType)
            {
                return id;
            }
        }
        return -1;
    }

    private static void CheckCavalryArcherLine(List<string> failures)
    {
        var sim = NewUpgradeSim(711, TechCatalog.AgeImperial);
        long archery = SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 8, 2, 0);

        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.CavalryArcher),
            "archery range trains cavalry archer");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.HeavyCavalryArcher),
            "heavy cavalry archer is not directly trainable");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.CavalryArcher, UnitArmorClass.Infantry) > 0,
            "cavalry archer has an anti-infantry bonus");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.HeavyCavalryArcher, UnitArmorClass.Infantry)
                > UnitDefs.BonusDamage(UnitDefs.CavalryArcher, UnitArmorClass.Infantry),
            "heavy cavalry archer out-damages cavalry archer against infantry");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Skirmisher, UnitArmorClass.CavalryArcher) > 0,
            "skirmisher counters cavalry archer");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Pikeman, UnitArmorClass.CavalryArcher) > 0,
            "pikeman counters cavalry archer");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Skirmisher, UnitArmorClass.Cavalry) == 0,
            "skirmisher does not counter plain cavalry");

        Expect(failures, sim.Train(archery, UnitDefs.CavalryArcher), "cavalry archer training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.CavalryArcher) + 1);
        Expect(failures, CountUnitType(sim, 0, UnitDefs.CavalryArcher) == 1,
            "cavalry archer spawns after training");

        long archerId = -1;
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id)
                && sim.World.HasComponent(id, SimComponents.Combat)
                && sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.CavalryArcher)
            {
                archerId = id;
                break;
            }
        }
        Expect(failures,
            sim.Research(0, TechCatalog.TechHeavyCavalryArcher),
            "heavy cavalry archer upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyCavalryArcher) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechHeavyCavalryArcher),
            "heavy cavalry archer upgrade completes");
        Expect(failures,
            archerId >= 0
                && sim.World.GetValue(archerId, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.HeavyCavalryArcher,
            "existing cavalry archer upgraded in place");

        long heavyBefore = CountUnitType(sim, 0, UnitDefs.HeavyCavalryArcher);
        Expect(failures, sim.Train(archery, UnitDefs.CavalryArcher),
            "archery range still queues base cavalry archer");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.CavalryArcher) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.HeavyCavalryArcher) == heavyBefore + 1,
            "trained cavalry archer spawns at current heavy level");

        Expect(failures,
            CavalryArcherChecksum(true) == CavalryArcherChecksum(true),
            "cavalry archer upgrade run deterministic");
    }

    private static long CavalryArcherChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(712, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 8, 2, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.CavalryArcher);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechHeavyCavalryArcher);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyCavalryArcher) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckScorpionLine(List<string> failures)
    {
        var sim = NewUpgradeSim(709, TechCatalog.AgeImperial);
        long siege = SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);

        Expect(failures, UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.Scorpion),
            "siege workshop trains scorpion");
        Expect(failures, !UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.HeavyScorpion),
            "heavy scorpion is not directly trainable");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Scorpion, UnitArmorClass.Infantry)
                > UnitDefs.BonusDamage(UnitDefs.Scorpion, UnitArmorClass.Building),
            "scorpion hits infantry harder than buildings");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Scorpion, UnitArmorClass.Infantry) > 0,
            "scorpion has an anti-infantry bonus");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.HeavyScorpion, UnitArmorClass.Infantry)
                > UnitDefs.BonusDamage(UnitDefs.Scorpion, UnitArmorClass.Infantry),
            "heavy scorpion out-damages scorpion against infantry");

        Expect(failures, sim.Train(siege, UnitDefs.Scorpion), "scorpion training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Scorpion) + 1);
        Expect(failures, CountUnitType(sim, 0, UnitDefs.Scorpion) == 1,
            "scorpion spawns after training");

        long scorpion = -1;
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id)
                && sim.World.HasComponent(id, SimComponents.Combat)
                && sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType) == UnitDefs.Scorpion)
            {
                scorpion = id;
                break;
            }
        }
        Expect(failures,
            sim.Research(0, TechCatalog.TechHeavyScorpion), "heavy scorpion upgrade starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyScorpion) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechHeavyScorpion), "heavy scorpion completes");
        Expect(failures,
            scorpion >= 0
                && sim.World.GetValue(scorpion, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.HeavyScorpion,
            "existing scorpion upgraded in place");

        long heavyBefore = CountUnitType(sim, 0, UnitDefs.HeavyScorpion);
        Expect(failures, sim.Train(siege, UnitDefs.Scorpion), "siege workshop still queues base scorpion");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Scorpion) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.HeavyScorpion) == heavyBefore + 1,
            "trained scorpion spawns at current heavy level");

        Expect(failures,
            ScorpionChecksum(true) == ScorpionChecksum(true),
            "scorpion upgrade run deterministic");
    }

    private static long ScorpionChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(710, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Scorpion);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechHeavyScorpion);
            AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyScorpion) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckGunpowderUnits(List<string> failures)
    {
        var sim = NewUpgradeSim(708, TechCatalog.AgeImperial);
        long archery = SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 2, 2, 0);
        long siege = SpawnCompleteBuilding(sim, BuildingTypes.SiegeWorkshop, 8, 2, 0);
        SpawnCompleteBuilding(sim, BuildingTypes.University, 14, 2, 0);

        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.HandCannoneer),
            "hand cannoneer locked before chemistry");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.BombardCannon),
            "bombard cannon locked before chemistry");

        Expect(failures, sim.Research(0, TechCatalog.TechChemistry), "chemistry research starts");
        AdvanceTicks(sim, 130);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechChemistry), "chemistry completes");

        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.HandCannoneer),
            "archery range trains hand cannoneer after chemistry");
        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.SiegeWorkshop, UnitDefs.BombardCannon),
            "siege workshop trains bombard cannon after chemistry");
        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.Dock, UnitDefs.CannonGalleon),
            "dock trains cannon galleon after chemistry");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.BombardCannon),
            "archery range cannot train bombard cannon");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.HandCannoneer, UnitArmorClass.Infantry)
                > UnitDefs.BonusDamage(UnitDefs.Archer, UnitArmorClass.Infantry),
            "hand cannoneer out-damages archer against infantry");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.BombardCannon, UnitArmorClass.Building)
                > UnitDefs.BonusDamage(UnitDefs.HandCannoneer, UnitArmorClass.Building),
            "bombard cannon out-damages hand cannoneer against buildings");

        Expect(failures, sim.Train(archery, UnitDefs.HandCannoneer), "hand cannoneer training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.HandCannoneer) + 1);
        Expect(failures, CountUnitType(sim, 0, UnitDefs.HandCannoneer) == 1,
            "hand cannoneer spawns after training");

        Expect(failures, sim.Train(siege, UnitDefs.BombardCannon), "bombard cannon training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.BombardCannon) + 1);
        Expect(failures, CountUnitType(sim, 0, UnitDefs.BombardCannon) == 1,
            "bombard cannon spawns after training");
    }

    private static void CheckInfantryUpgrade(List<string> failures)
    {
        var sim = NewUpgradeSim(701, TechCatalog.AgeFeudal);
        long barracks = SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 6, 6, 0);
        long swordsman = sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long foodBefore = sim.Resource(0, GameSim.ResourceFood);
        Expect(failures, sim.Research(0, TechCatalog.TechArmoredInfantry), "infantry upgrade starts");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceFood)
                == foodBefore - TechCatalog.TechFoodCostOf(TechCatalog.TechArmoredInfantry),
            "infantry upgrade deducts food");
        Expect(failures,
            !sim.IsResearched(0, TechCatalog.TechArmoredInfantry),
            "infantry upgrade is not instant");
        AdvanceTicks(sim, 110);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechArmoredInfantry), "infantry upgrade completes");
        Expect(failures,
            sim.World.GetValue(swordsman, SimComponents.Combat, SimComponents.UnitType)
                == UnitDefs.ArmoredInfantry,
            "existing swordsman upgraded in place");
        long expectedMax = TechCatalog.EffectiveStat(
            sim.Civ(0), sim.PlayerResearch(0),
            TechCatalog.StatMaxHp, UnitDefs.Get(UnitDefs.ArmoredInfantry).MaxHp);
        Expect(failures,
            sim.World.GetValue(swordsman, SimComponents.Health, SimComponents.MaxHp) == expectedMax,
            "upgraded unit adopts new hp cap");
        Expect(failures,
            sim.World.GetValue(swordsman, SimComponents.Health, SimComponents.Hp) <= expectedMax,
            "upgraded unit hp stays capped");

        long before = CountUnitType(sim, 0, UnitDefs.ArmoredInfantry);
        Expect(failures, sim.Train(barracks, UnitDefs.Swordsman), "barracks still queues base swordsman");
        AdvanceTicks(sim, 40);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.ArmoredInfantry) == before + 1,
            "trained unit spawns at current level");
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.Swordsman) == 0,
            "no base swordsman remains after upgrade");
    }

    private static void CheckArcherUpgrade(List<string> failures)
    {
        var sim = NewUpgradeSim(702, TechCatalog.AgeCastle);
        SpawnCompleteBuilding(sim, BuildingTypes.ArcheryRange, 6, 6, 0);
        long archer = sim.SpawnUnit(2, 2, 0, UnitDefs.Archer);
        Expect(failures, sim.Research(0, TechCatalog.TechCrossbowman), "archer upgrade starts");
        AdvanceTicks(sim, 130);
        Expect(failures,
            sim.World.GetValue(archer, SimComponents.Combat, SimComponents.UnitType)
                == UnitDefs.Crossbowman,
            "archer upgraded to crossbowman");
    }

    private static void CheckCavalryUpgrade(List<string> failures)
    {
        var sim = NewUpgradeSim(703, TechCatalog.AgeCastle);
        SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        long knight = sim.SpawnUnit(2, 2, 0, UnitDefs.Knight);
        Expect(failures, sim.Research(0, TechCatalog.TechCavalier), "cavalry upgrade starts");
        AdvanceTicks(sim, 160);
        Expect(failures,
            sim.World.GetValue(knight, SimComponents.Combat, SimComponents.UnitType)
                == UnitDefs.Cavalier,
            "knight upgraded to cavalier");
    }

    private static void CheckCamelLine(List<string> failures)
    {
        var sim = NewUpgradeSim(719, TechCatalog.AgeImperial);
        long stable = SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        long camel = sim.SpawnUnit(2, 2, 0, UnitDefs.Camel);

        Expect(failures,
            TechCatalog.RequiredAge(TechCatalog.TechHeavyCamel) == TechCatalog.AgeImperial,
            "heavy camel is an imperial age tech");
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechHeavyCamel) == BuildingTypes.Stable,
            "heavy camel is researched at the stable");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.Stable, UnitDefs.HeavyCamel),
            "heavy camel is not directly trainable");

        Expect(failures, sim.Research(0, TechCatalog.TechHeavyCamel), "heavy camel upgrade starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyCamel) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechHeavyCamel), "heavy camel upgrade completes");
        Expect(failures,
            camel >= 0
                && sim.World.GetValue(camel, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.HeavyCamel,
            "existing camel upgraded to heavy camel in place");
        Expect(failures,
            UnitDefs.Get(UnitDefs.HeavyCamel).MaxHp > UnitDefs.Get(UnitDefs.Camel).MaxHp
            && UnitDefs.Get(UnitDefs.HeavyCamel).AttackDamage > UnitDefs.Get(UnitDefs.Camel).AttackDamage,
            "heavy camel out-stats camel");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.HeavyCamel, UnitArmorClass.Cavalry)
                > UnitDefs.BonusDamage(UnitDefs.Camel, UnitArmorClass.Cavalry),
            "heavy camel counters cavalry harder than camel");
        Expect(failures,
            UnitFamilies.FamilyOf(UnitDefs.Camel) == UnitFamilies.FamilyOf(UnitDefs.HeavyCamel)
            && UnitFamilies.LevelOf(UnitDefs.HeavyCamel) == 1,
            "heavy camel is the second camel family level");

        long before = CountUnitType(sim, 0, UnitDefs.HeavyCamel);
        Expect(failures, sim.Train(stable, UnitDefs.Camel), "stable still queues base camel");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Camel) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.HeavyCamel) == before + 1,
            "trained camel spawns at current heavy camel level");

        Expect(failures, CamelLineChecksum(true) == CamelLineChecksum(true),
            "heavy camel upgrade run deterministic");
    }

    private static long CamelLineChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(719, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Camel);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechHeavyCamel);
            AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHeavyCamel) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckScoutLine(List<string> failures)
    {
        var sim = NewUpgradeSim(717, TechCatalog.AgeImperial);
        long stable = SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        long scout = sim.SpawnUnit(2, 2, 0, UnitDefs.Scout);

        Expect(failures,
            TechCatalog.PrerequisiteTech(TechCatalog.TechHussar) == TechCatalog.TechLightCavalry,
            "hussar upgrade is gated behind light cavalry");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.Stable, UnitDefs.Hussar),
            "hussar is not directly trainable");

        Expect(failures, sim.Research(0, TechCatalog.TechLightCavalry), "light cavalry upgrade starts");
        AdvanceTicks(sim,
            (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechLightCavalry) + 1);
        Expect(failures,
            scout >= 0
                && sim.World.GetValue(scout, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.LightCavalry,
            "existing scout upgraded to light cavalry");

        Expect(failures, sim.Research(0, TechCatalog.TechHussar), "hussar upgrade starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHussar) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechHussar), "hussar upgrade completes");
        Expect(failures,
            scout >= 0
                && sim.World.GetValue(scout, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.Hussar,
            "existing light cavalry upgraded to hussar in place");
        Expect(failures,
            UnitDefs.Get(UnitDefs.Hussar).MaxHp > UnitDefs.Get(UnitDefs.LightCavalry).MaxHp,
            "hussar has higher hp than light cavalry");

        long before = CountUnitType(sim, 0, UnitDefs.Hussar);
        Expect(failures, sim.Train(stable, UnitDefs.Scout), "stable still queues base scout");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.Scout) + 1);
        Expect(failures,
            CountUnitType(sim, 0, UnitDefs.Hussar) == before + 1,
            "trained scout spawns at current hussar level");

        Expect(failures, ScoutLineChecksum(true) == ScoutLineChecksum(true),
            "hussar upgrade run deterministic");
    }

    private static long ScoutLineChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(718, TechCatalog.AgeImperial);
        SpawnCompleteBuilding(sim, BuildingTypes.Stable, 6, 6, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Scout);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechLightCavalry);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechLightCavalry) + 1);
            sim.Research(0, TechCatalog.TechHussar);
            AdvanceTicks(sim,
                (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechHussar) + 1);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }

    private static void CheckTrainingMapping(List<string> failures)
    {
        var sim = NewUpgradeSim(704, TechCatalog.AgeCastle);
        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.Barracks, UnitDefs.Spearman),
            "barracks trains spearman");
        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.Skirmisher),
            "archery range trains skirmisher");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.ArcheryRange, UnitDefs.Knight),
            "archery range cannot train cavalry");
        Expect(failures,
            UnitCatalog.IsProducible(sim, 0, BuildingTypes.Stable, UnitDefs.Scout)
            && UnitCatalog.IsProducible(sim, 0, BuildingTypes.Stable, UnitDefs.Camel),
            "stable trains scout and camel");
        Expect(failures,
            !UnitCatalog.IsProducible(sim, 0, BuildingTypes.Barracks, UnitDefs.ArmoredInfantry),
            "upgraded units are not directly trainable");
    }

    private static void CheckCounterMatrix(List<string> failures)
    {
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Pikeman, UnitArmorClass.Cavalry) == 22,
            "pikeman bonus vs cavalry");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Halberdier, UnitArmorClass.Cavalry) == 29,
            "halberdier bonus vs cavalry");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Camel, UnitArmorClass.Cavalry) == 18,
            "camel bonus vs cavalry");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Skirmisher, UnitArmorClass.Archer) == 3
            && UnitDefs.BonusDamage(UnitDefs.EliteSkirmisher, UnitArmorClass.Archer) == 5,
            "skirmisher bonus vs archers");
        Expect(failures,
            UnitDefs.BonusDamage(UnitDefs.Swordsman, UnitArmorClass.Cavalry) == 0,
            "plain infantry has no cavalry bonus");

        var sim = NewUpgradeSim(705, TechCatalog.AgeDark);
        long pikeman = sim.SpawnUnit(5, 5, 0, UnitDefs.Pikeman, CombatStance.NoAttack);
        long knight = sim.SpawnUnit(6, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        sim.IssueAttack(pikeman, knight);
        sim.SimulateTick();
        long dealt = 100 - sim.World.GetValue(knight, SimComponents.Health, SimComponents.Hp);
        Expect(failures, dealt == 27, "pikeman deals counter damage in combat");
    }

    private static void CheckUpgradeSnapshotAndChecksum(List<string> failures)
    {
        var sim = NewUpgradeSim(706, TechCatalog.AgeFeudal, withMatch: true);
        SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 6, 6, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        sim.SpawnUnit(20, 20, 1, UnitDefs.Swordsman);
        sim.Research(0, TechCatalog.TechArmoredInfantry);
        AdvanceTicks(sim, 110);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        Expect(failures,
            frame.Players[0].Research == TechCatalog.ResearchBit(TechCatalog.TechArmoredInfantry),
            "snapshot carries upgrade research bit");

        Expect(failures, UpgradeChecksum(true) == UpgradeChecksum(true), "upgrade run deterministic");
        Expect(failures, UpgradeChecksum(true) != UpgradeChecksum(false), "upgrade participates in checksum");
    }

    private static GameSim NewUpgradeSim(long seed, long age, bool withMatch = false)
    {
        var sim = new GameSim(
            new NavGrid(24, 24), seed, 2, 6, withMatch ? MatchConfig.Standard : null);
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        sim.AddPopulationCap(0, 50);
        sim.Progress(0).Age = age;
        return sim;
    }

    private static long CountUnitType(GameSim sim, long team, long unitType)
    {
        long count = 0;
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
                count += 1;
            }
        }
        return count;
    }

    private static long UpgradeChecksum(bool upgrade)
    {
        var sim = NewUpgradeSim(707, TechCatalog.AgeFeudal);
        SpawnCompleteBuilding(sim, BuildingTypes.Barracks, 6, 6, 0);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        if (upgrade)
        {
            sim.Research(0, TechCatalog.TechArmoredInfantry);
            AdvanceTicks(sim, 110);
        }
        AdvanceTicks(sim, 20);
        return sim.World.Checksum();
    }
}
