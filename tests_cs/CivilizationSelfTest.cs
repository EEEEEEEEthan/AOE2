using System.Collections.Generic;
using AoeSim;

using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>文明差异、独特单位与科技树裁剪的语义断言；返回空列表表示全过。</summary>
public static class CivilizationSelfTest
{
    private static readonly long[] GenericCivs = { CivilizationCatalog.Generic, CivilizationCatalog.Generic };

    private static readonly long[] LongbowCivs = { CivilizationCatalog.Longbow, CivilizationCatalog.Longbow };

    private static readonly long[] FranksCivs = { CivilizationCatalog.Franks, CivilizationCatalog.Franks };

    private static readonly long[] GothsCivs = { CivilizationCatalog.Goths, CivilizationCatalog.Goths };

    private static readonly long[] MongolsCivs = { CivilizationCatalog.Mongols, CivilizationCatalog.Mongols };

    private static readonly long[] TeutonsCivs = { CivilizationCatalog.Teutons, CivilizationCatalog.Teutons };

    private static readonly long[] ByzantinesCivs = { CivilizationCatalog.Byzantines, CivilizationCatalog.Byzantines };

    /// <summary>本 issue 新增的五个经典文明及其独特单位，供目录、独特单位与加成断言遍历。</summary>
    private static readonly (long Civ, long UniqueUnit, string Name)[] NewCivs =
    {
        (CivilizationCatalog.Franks, UnitDefs.ThrowingAxeman, "法兰克"),
        (CivilizationCatalog.Goths, UnitDefs.Huskarl, "哥特"),
        (CivilizationCatalog.Mongols, UnitDefs.Mangudai, "蒙古"),
        (CivilizationCatalog.Teutons, UnitDefs.TeutonicKnight, "条顿"),
        (CivilizationCatalog.Byzantines, UnitDefs.Cataphract, "拜占庭"),
    };

    /// <summary>五文明各一门城堡独特科技，用于归属、承载与对局研究断言。</summary>
    private static readonly (long Civ, long Tech, string Name)[] NewCivUniqueTechs =
    {
        (CivilizationCatalog.Franks, TechCatalog.TechCivFranksBeardedAxe, "法兰克"),
        (CivilizationCatalog.Goths, TechCatalog.TechCivGothsAnarchy, "哥特"),
        (CivilizationCatalog.Mongols, TechCatalog.TechCivMongolsDrill, "蒙古"),
        (CivilizationCatalog.Teutons, TechCatalog.TechCivTeutonsIronclad, "条顿"),
        (CivilizationCatalog.Byzantines, TechCatalog.TechCivByzantinesLogistica, "拜占庭"),
    };

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckCatalog(failures);
        CheckUniqueUnits(failures);
        CheckStatBonus(failures);
        CheckNewCivBonuses(failures);
        CheckTechClipping(failures);
        CheckUniqueTechs(failures);
        CheckNewCivUniqueTechs(failures);
        CheckCivilopediaMetadata(failures);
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
        Expect(failures, CivilizationCatalog.Count == 7, "seven civilizations in the roster");
        Expect(failures, UnitDefs.Count == 52, "unit table grew with petard, siege upgrades, hussar and elite unique units");
        foreach ((long civ, long uniqueUnit, string name) in NewCivs)
        {
            Expect(failures, CivilizationCatalog.IsValid(civ), $"{name} civ valid");
            Expect(failures, CivilizationCatalog.Name(civ) == name, $"{name} keeps display name");
            Expect(failures,
                CivilizationCatalog.UniqueUnit(civ) == uniqueUnit,
                $"{name} maps its unique unit");
            Expect(failures, UnitDefs.DisplayName(uniqueUnit) != "单位", $"{name} unique unit has name");
        }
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

        foreach ((long civ, long uniqueUnit, string name) in NewCivs)
        {
            long[] civs = { civ, civ };
            GameSim sim = Build(611, civs);
            Expect(failures, sim.SpawnUnit(2, 2, 0, uniqueUnit) >= 0,
                $"{name} can build its unique unit");
            Expect(failures, generic.SpawnUnit(2, 2, 0, uniqueUnit) == -1,
                $"generic cannot build {name} unique unit");
        }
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

    /// <summary>五个新增文明的全局加成分别落在生命/攻击/攻击间隔/射程，按目录值作用于出生单位。</summary>
    private static void CheckNewCivBonuses(List<string> failures)
    {
        GameSim generic = Build(617, GenericCivs);
        long[] civs = { CivilizationCatalog.Franks, CivilizationCatalog.Goths, CivilizationCatalog.Mongols,
            CivilizationCatalog.Teutons, CivilizationCatalog.Byzantines };
        foreach (long civ in civs)
        {
            GameSim sim = Build(617, new[] { civ, civ });
            long swordsman = sim.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
            long plain = generic.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
            long expectedHp = generic.World.GetValue(plain, SimComponents.Health, SimComponents.MaxHp)
                + CivilizationCatalog.StatBonus(civ, TechCatalog.StatMaxHp);
            long expectedDamage = generic.World.GetValue(plain, SimComponents.Combat, SimComponents.Damage)
                + CivilizationCatalog.StatBonus(civ, TechCatalog.StatDamage);
            Expect(failures,
                sim.World.GetValue(swordsman, SimComponents.Health, SimComponents.MaxHp) == expectedHp,
                $"{CivilizationCatalog.Name(civ)} hp bonus applies");
            Expect(failures,
                sim.World.GetValue(swordsman, SimComponents.Combat, SimComponents.Damage) == expectedDamage,
                $"{CivilizationCatalog.Name(civ)} damage bonus applies");
        }

        GameSim mongols = Build(617, MongolsCivs);
        long horse = mongols.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        long plainHorse = generic.SpawnUnit(3, 2, 0, UnitDefs.Knight);
        Expect(failures,
            mongols.World.GetValue(horse, SimComponents.Combat, SimComponents.Cooldown)
                == generic.World.GetValue(plainHorse, SimComponents.Combat, SimComponents.Cooldown) - 1,
            "mongols cooldown bonus speeds up attacks");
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
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Franks, TechCatalog.TechBracer)
            && TechCatalog.IsAvailable(CivilizationCatalog.Franks, TechCatalog.TechBodkinArrow),
            "franks lack bracer but keep bodkin arrow");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Goths, TechCatalog.TechPlateArmor)
            && TechCatalog.IsAvailable(CivilizationCatalog.Goths, TechCatalog.TechMailArmor),
            "goths lack plate armor but keep mail armor");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Mongols, TechCatalog.TechMasonry),
            "mongols lack masonry");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Teutons, TechCatalog.TechBracer),
            "teutons lack bracer");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Byzantines, TechCatalog.TechBlastFurnace),
            "byzantines lack blast furnace");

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

    /// <summary>新五文明城堡独特科技：各文明只能研究自己的那门，其他文明不可研究，且城堡承载。</summary>
    private static void CheckNewCivUniqueTechs(List<string> failures)
    {
        foreach ((long civ, long tech, string name) in NewCivUniqueTechs)
        {
            Expect(failures,
                TechCatalog.IsCivUnique(tech) && TechCatalog.RequiredCiv(tech) == civ,
                $"{name} unique tech belongs to its civ");
            Expect(failures,
                TechCatalog.RequiredBuilding(tech) == BuildingTypes.Castle,
                $"{name} unique tech is researched at the castle");
            Expect(failures,
                TechCatalog.IsAvailable(civ, tech),
                $"{name} can research its own unique tech");

            foreach ((long otherCiv, long _, string otherName) in NewCivUniqueTechs)
            {
                if (otherCiv == civ)
                {
                    continue;
                }
                Expect(failures,
                    !TechCatalog.IsAvailable(otherCiv, tech),
                    $"{otherName} cannot research {name} unique tech");
            }

            GameSim own = Build(618, new[] { civ, civ });
            own.Progress(0).Age = TechCatalog.AgeCastle;
            own.AddResource(0, GameSim.ResourceFood, 5000);
            own.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(own, BuildingTypes.Castle, 8, 8, 0);
            Expect(failures, own.Research(0, tech), $"{name} starts its unique tech in-game");

            GameSim generic = Build(618, GenericCivs);
            generic.Progress(0).Age = TechCatalog.AgeCastle;
            generic.AddResource(0, GameSim.ResourceFood, 5000);
            generic.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(generic, BuildingTypes.Castle, 8, 8, 0);
            Expect(failures, !generic.Research(0, tech), $"generic cannot research {name} unique tech");
        }
    }

    /// <summary>文明百科元数据：每个文明都有可读队伍加成，历史正文与「暂无」状态一致。</summary>
    private static void CheckCivilopediaMetadata(List<string> failures)
    {
        for (long civ = 0; civ < CivilizationCatalog.Count; civ++)
        {
            CivilizationDef def = CivilizationCatalog.Get(civ);
            Expect(failures, !string.IsNullOrWhiteSpace(def.TeamBonus),
                $"{def.Name} has readable team bonus");
            if (civ == CivilizationCatalog.Generic)
            {
                Expect(failures, def.History.Length == 0,
                    "generic civ carries no history text");
                continue;
            }
            Expect(failures, def.History.Length > 0,
                $"{def.Name} carries real history text");
        }
    }

    private static void CheckChecksum(List<string> failures)
    {
        long first = RunChecksum(GenericCivs);
        long second = RunChecksum(GenericCivs);
        long other = RunChecksum(LongbowCivs);
        long franks = RunChecksum(FranksCivs);
        Expect(failures, first == second, "same civ setup reproducible");
        Expect(failures, first != other, "different civ changes checksum");
        Expect(failures, first != franks, "new civ changes checksum");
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
