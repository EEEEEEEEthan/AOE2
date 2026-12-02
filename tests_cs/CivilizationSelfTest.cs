using System.Collections.Generic;
using AoeSim;

using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>文明差异、独特单位与科技树裁剪的语义断言；返回空列表表示全过。</summary>
public static class CivilizationSelfTest
{
    private static readonly long[] GenericCivs = { CivilizationCatalog.Generic, CivilizationCatalog.Generic };

    private static readonly long[] LongbowCivs = { CivilizationCatalog.Longbow, CivilizationCatalog.Longbow };

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckCatalog(failures);
        CheckUniqueUnits(failures);
        CheckStatBonus(failures);
        CheckTechClipping(failures);
        CheckUniqueTechs(failures);
        CheckEntryPoints(failures);
        CheckChecksum(failures);
        return failures;
    }

    private static void CheckEntryPoints(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Arabia, 615, 2);
        GameSim custom = MapSetup.BuildGeneratedMatch(
            map, 615, 2, new[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        Expect(failures, custom.Civ(0) == CivilizationCatalog.Longbow, "entry applies player civ");
        Expect(failures, custom.Civ(1) == CivilizationCatalog.Generic, "entry keeps per-player civ");
        Expect(failures,
            custom.Progress(0).Civ == CivilizationCatalog.Longbow,
            "entry civ persisted to progress");

        GameSim invalid = MapSetup.BuildGeneratedMatch(
            map, 615, 2, new[] { CivilizationCatalog.Count, CivilizationCatalog.Longbow });
        Expect(failures, invalid.Civ(0) == CivilizationCatalog.Generic, "invalid civ falls back generic");
        Expect(failures, invalid.Civ(1) == CivilizationCatalog.Longbow, "valid civ survives fallback");

        GameSim defaults = MapSetup.BuildGeneratedMatch(map, 615, 2);
        Expect(failures, defaults.Civ(0) == CivilizationCatalog.Generic, "default civ is generic");

        custom.Progress(0).Civ = CivilizationCatalog.Generic;
        Expect(failures, custom.Civ(0) == CivilizationCatalog.Generic, "civ reads progress as source");
    }

    private static GameSim Build(long seed, long[] civs) =>
        new(new NavGrid(16, 16), seed, (int)civs.Length, 6, null, null, GameSim.DefaultFieldCacheCapacity, civs);

    private static void CheckCatalog(List<string> failures)
    {
        Expect(failures, CivilizationCatalog.IsValid(CivilizationCatalog.Generic), "generic civ valid");
        Expect(failures, CivilizationCatalog.IsValid(CivilizationCatalog.Longbow), "longbow civ valid");
        Expect(failures, !CivilizationCatalog.IsValid(CivilizationCatalog.Count), "unknown civ invalid");
        Expect(failures, CivilizationCatalog.UniqueUnit(CivilizationCatalog.Generic) == -1, "generic has no unique unit");
        Expect(failures,
            CivilizationCatalog.UniqueUnit(CivilizationCatalog.Longbow) == UnitDefs.Longbowman,
            "longbow maps its unique unit");
        Expect(failures, UnitDefs.BaseUnitCount == 4, "four baseline unit types");
    }

    private static void CheckUniqueUnits(List<string> failures)
    {
        GameSim generic = Build(611, GenericCivs);
        GameSim longbow = Build(611, LongbowCivs);
        Expect(failures, generic.SpawnUnit(2, 2, 0, UnitDefs.Longbowman) == -1,
            "generic cannot build foreign unique unit");
        long unique = longbow.SpawnUnit(2, 2, 0, UnitDefs.Longbowman);
        Expect(failures, unique >= 0, "owning civ can build unique unit");
        Expect(failures, longbow.Progress(0).Civ == CivilizationCatalog.Longbow, "civ id persisted");
        Expect(failures, generic.SpawnUnit(2, 2, 0, UnitDefs.Swordsman) >= 0,
            "generic can build baseline unit");
        Expect(failures, longbow.SpawnUnit(3, 2, 0, UnitDefs.Swordsman) >= 0,
            "civ can build baseline unit");
    }

    private static void CheckStatBonus(List<string> failures)
    {
        GameSim generic = Build(612, GenericCivs);
        GameSim longbow = Build(612, LongbowCivs);
        long plain = generic.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long boosted = longbow.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long plainDamage = generic.World.GetValue(plain, SimComponents.Combat, SimComponents.Damage);
        long boostedDamage = longbow.World.GetValue(boosted, SimComponents.Combat, SimComponents.Damage);
        Expect(failures, boostedDamage == plainDamage + 1, "civ bonus raises same unit damage");
        Expect(failures,
            generic.World.GetValue(plain, SimComponents.Health, SimComponents.MaxHp)
                == longbow.World.GetValue(boosted, SimComponents.Health, SimComponents.MaxHp),
            "civ bonus leaves untouched stat at base");
        long unique = longbow.SpawnUnit(3, 2, 0, UnitDefs.Longbowman);
        long expected = TechCatalog.EffectiveStat(
            CivilizationCatalog.Longbow, 0, TechCatalog.StatDamage, 7);
        Expect(failures,
            longbow.World.GetValue(unique, SimComponents.Combat, SimComponents.Damage) == expected,
            "unique unit spawns with civ-effective stats");
    }

    private static void CheckTechClipping(List<string> failures)
    {
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechScaleMail),
            "generic can research scale mail");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail),
            "longbow lacks scale mail");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechForging),
            "longbow keeps forging");

        GameSim generic = Build(613, GenericCivs);
        GameSim longbow = Build(613, LongbowCivs);
        foreach (GameSim sim in new[] { generic, longbow })
        {
            sim.Progress(0).Age = TechCatalog.AgeFeudal;
            sim.AddResource(0, GameSim.ResourceFood, 5000);
            sim.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 8, 8, 0);
        }
        Expect(failures, generic.Research(0, TechCatalog.TechScaleMail),
            "generic scale mail research starts");
        Expect(failures, !longbow.Research(0, TechCatalog.TechScaleMail),
            "longbow scale mail research rejected");
    }

    /// <summary>文明独特科技：仅所属文明可研究，且在城堡承载、完成即生效。</summary>
    private static void CheckUniqueTechs(List<string> failures)
    {
        GameSim generic = Build(616, GenericCivs);
        GameSim longbow = Build(616, LongbowCivs);
        foreach (GameSim sim in new[] { generic, longbow })
        {
            sim.Progress(0).Age = TechCatalog.AgeCastle;
            sim.AddResource(0, GameSim.ResourceFood, 5000);
            sim.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(sim, BuildingTypes.Castle, 8, 8, 0);
        }

        Expect(failures,
            generic.Research(0, TechCatalog.TechCivGenericMilitiaDrill),
            "generic starts its own unique tech");
        Expect(failures,
            !longbow.Research(0, TechCatalog.TechCivGenericMilitiaDrill),
            "foreign civ cannot research generic unique tech");
        AdvanceTicks(generic, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechCivGenericMilitiaDrill) + 5);
        Expect(failures,
            generic.IsResearched(0, TechCatalog.TechCivGenericMilitiaDrill),
            "generic unique tech completes");

        Expect(failures,
            !generic.Research(0, TechCatalog.TechCivBritonsYeomen),
            "generic civ cannot research britons unique tech");
        long archer = longbow.SpawnUnit(3, 2, 0, UnitDefs.Archer);
        long baseRange = longbow.World.GetValue(archer, SimComponents.Combat, SimComponents.RangeMax);
        Expect(failures,
            longbow.Research(0, TechCatalog.TechCivBritonsYeomen),
            "longbow starts its own unique tech");
        AdvanceTicks(longbow, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechCivBritonsYeomen) + 5);
        Expect(failures,
            longbow.IsResearched(0, TechCatalog.TechCivBritonsYeomen),
            "longbow unique tech completes");
        Expect(failures,
            longbow.World.GetValue(archer, SimComponents.Combat, SimComponents.RangeMax)
                == baseRange + TechCatalog.EffectAmountOf(TechCatalog.TechCivBritonsYeomen),
            "longbow unique tech boosts archer range");
    }

    private static void CheckChecksum(List<string> failures)
    {
        long first = RunChecksum(GenericCivs);
        long second = RunChecksum(GenericCivs);
        long other = RunChecksum(LongbowCivs);
        Expect(failures, first == second, "same civ setup reproducible");
        Expect(failures, first != other, "different civ changes checksum");
    }

    private static long RunChecksum(long[] civs)
    {
        GameSim sim = Build(614, civs);
        sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        sim.SpawnUnit(12, 12, 1, UnitDefs.Archer);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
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
        sim.World.SetValue(id, SimComponents.Building, SimComponents.State, BuildingSystem.StateComplete);
        return id;
    }
}
