using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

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

    /// <summary>五文明各两门城堡独特科技，用于归属、承载与对局研究断言。</summary>
    private static readonly (long Civ, long Tech, string Name)[] NewCivUniqueTechs =
    {
        (CivilizationCatalog.Franks, TechCatalog.TechCivFranksBeardedAxe, "法兰克"),
        (CivilizationCatalog.Goths, TechCatalog.TechCivGothsAnarchy, "哥特"),
        (CivilizationCatalog.Mongols, TechCatalog.TechCivMongolsDrill, "蒙古"),
        (CivilizationCatalog.Teutons, TechCatalog.TechCivTeutonsIronclad, "条顿"),
        (CivilizationCatalog.Byzantines, TechCatalog.TechCivByzantinesLogistica, "拜占庭"),
        (CivilizationCatalog.Franks, TechCatalog.科技法兰克骑士精神, "法兰克·骑士精神"),
        (CivilizationCatalog.Goths, TechCatalog.科技哥特灌注, "哥特·灌注"),
        (CivilizationCatalog.Mongols, TechCatalog.科技蒙古游牧, "蒙古·游牧"),
        (CivilizationCatalog.Teutons, TechCatalog.科技条顿城垛, "条顿·城垛"),
        (CivilizationCatalog.Byzantines, TechCatalog.科技拜占庭希腊火, "拜占庭·希腊火"),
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
        检查新文明独特科技(failures);
        CheckCivilopediaMetadata(failures);
        CheckEntryPoints(failures);
        检查随机文明解析(failures);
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

    /// <summary>随机文明：哨兵解析成具体文明，显式文明不变，同一 seed 可复现，开局入口落到模拟层。</summary>
    private static void 检查随机文明解析(List<string> failures)
    {
        var 混合文明 = new[] { CivilizationCatalog.随机文明, CivilizationCatalog.Longbow };
        long[] 首次 = CivilizationCatalog.解析随机文明(混合文明, 2, 4242);
        long[] 再次 = CivilizationCatalog.解析随机文明(混合文明, 2, 4242);
        Expect(failures,
            CivilizationCatalog.IsValid(首次[0]),
            "random civ sentinel resolves to a concrete civilization");
        Expect(failures,
            首次[0] == 再次[0] && 首次[1] == 再次[1],
            "same seed reproduces the random civilization assignment");
        Expect(failures,
            首次[1] == CivilizationCatalog.Longbow,
            "explicit civilization survives random resolution");

        // 随机池只含六个可选文明，旧存档里的显式通用 0 仍原样保留。
        Expect(failures,
            CivilizationCatalog.是否可选文明(首次[0]),
            "random civ draws from the selectable pool only");
        long[] 旧档组合 = { CivilizationCatalog.Generic, CivilizationCatalog.Longbow };
        long[] 旧档结果 = CivilizationCatalog.解析随机文明(旧档组合, 2, 4242);
        Expect(failures,
            旧档结果[0] == CivilizationCatalog.Generic && 旧档结果[1] == CivilizationCatalog.Longbow,
            "old saves keeping explicit generic civ still load");
        for (long 种子 = 1; 种子 <= 64; 种子++)
        {
            long[] 随机结果 = CivilizationCatalog.解析随机文明(
                new[] { CivilizationCatalog.随机文明, CivilizationCatalog.随机文明 }, 2, 种子);
            Expect(failures,
                CivilizationCatalog.是否可选文明(随机结果[0])
                    && CivilizationCatalog.是否可选文明(随机结果[1]),
                $"random civ pool never yields generic (seed {种子})");
        }

        MapData 地图 = MapGenerator.Generate(MapType.Arabia, 619, 2);
        var 随机组合 = new[] { CivilizationCatalog.随机文明, CivilizationCatalog.随机文明 };
        GameSim 甲 = MapSetup.BuildGeneratedMatch(地图, 619, 2, 随机组合);
        GameSim 乙 = MapSetup.BuildGeneratedMatch(地图, 619, 2, 随机组合);
        Expect(failures,
            CivilizationCatalog.是否可选文明(甲.Civ(0)) && CivilizationCatalog.是否可选文明(甲.Civ(1)),
            "build match resolves random civilizations to concrete selectable ones");
        Expect(failures,
            甲.Civ(0) == 乙.Civ(0) && 甲.Civ(1) == 乙.Civ(1),
            "build match random civilizations are reproducible by seed");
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
        Expect(failures, CivilizationCatalog.Count == 7, "seven civilization records including internal generic");
        Expect(failures,
            CivilizationCatalog.可选文明数量 == 6 && CivilizationCatalog.可选文明编号列表.Count == 6,
            "six selectable civilizations in the player roster");
        Expect(failures,
            !CivilizationCatalog.是否可选文明(CivilizationCatalog.Generic),
            "generic civ stays valid internally but hidden from the player roster");
        foreach (long civ in CivilizationCatalog.可选文明编号列表)
        {
            Expect(failures,
                CivilizationCatalog.是否可选文明(civ) && civ != CivilizationCatalog.Generic,
                "selectable roster contains only original civilizations");
        }
        Expect(failures, UnitDefs.Count == 54, "unit table grew with petard, siege upgrades, hussar, elite unique units, heavy camel and siege tower");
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

    /// <summary>文明加成按目标分类生效：不列颠只加弓兵射程，不再给全民发攻击加成。</summary>
    private static void CheckStatBonus(List<string> failures)
    {
        GameSim generic = Build(612, GenericCivs);
        GameSim longbow = Build(612, LongbowCivs);
        long plain = generic.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long boosted = longbow.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        Expect(failures,
            generic.World.GetValue(plain, SimComponents.Combat, SimComponents.Damage)
                == longbow.World.GetValue(boosted, SimComponents.Combat, SimComponents.Damage),
            "britons damage no longer leaks onto infantry");
        Expect(failures,
            generic.World.GetValue(plain, SimComponents.Health, SimComponents.MaxHp)
                == longbow.World.GetValue(boosted, SimComponents.Health, SimComponents.MaxHp),
            "britons leave infantry hp at base");

        long plainArcher = generic.SpawnUnit(4, 2, 0, UnitDefs.Archer);
        long boostedArcher = longbow.SpawnUnit(4, 2, 0, UnitDefs.Archer);
        long rangeDelta = longbow.World.GetValue(boostedArcher, SimComponents.Combat, SimComponents.RangeMax)
            - generic.World.GetValue(plainArcher, SimComponents.Combat, SimComponents.RangeMax);
        Expect(failures, rangeDelta == 1, "britons archer range +1 only");

        long unique = longbow.SpawnUnit(3, 2, 0, UnitDefs.Longbowman);
        long uniqueBaseRange = (long)System.Math.Round(
            UnitDefs.Get(UnitDefs.Longbowman).MaxRangeTiles, System.MidpointRounding.AwayFromZero);
        Expect(failures,
            longbow.World.GetValue(unique, SimComponents.Combat, SimComponents.RangeMax)
                == uniqueBaseRange + 1,
            "unique unit spawns with civ-effective stats");
    }

    /// <summary>五个新增文明的定向加成分别落在骑兵生命、步兵造价/训练、骑射手射速、步兵护甲、建筑生命。</summary>
    private static void CheckNewCivBonuses(List<string> failures)
    {
        GameSim generic = Build(617, GenericCivs);

        GameSim franks = Build(617, FranksCivs);
        long frankKnight = franks.SpawnUnit(2, 2, 0, UnitDefs.Knight);
        long plainKnight = generic.SpawnUnit(2, 2, 0, UnitDefs.Knight);
        Expect(failures,
            franks.World.GetValue(frankKnight, SimComponents.Health, SimComponents.MaxHp)
                == generic.World.GetValue(plainKnight, SimComponents.Health, SimComponents.MaxHp) + 20,
            "franks cavalry hp +20");
        long frankSword = franks.SpawnUnit(3, 2, 0, UnitDefs.Swordsman);
        long plainSword = generic.SpawnUnit(3, 2, 0, UnitDefs.Swordsman);
        Expect(failures,
            franks.World.GetValue(frankSword, SimComponents.Health, SimComponents.MaxHp)
                == generic.World.GetValue(plainSword, SimComponents.Health, SimComponents.MaxHp),
            "franks hp bonus skips infantry");

        GameSim goths = Build(617, GothsCivs);
        Expect(failures,
            TechCatalog.UnitCostAmount(CivilizationCatalog.Goths, UnitDefs.Swordsman,
                GameSim.ResourceFood, AoeSim.研究位图.空)
                == TechCatalog.UnitCostAmount(UnitDefs.Swordsman, GameSim.ResourceFood, AoeSim.研究位图.空) * 65 / 100,
            "goths infantry costs 35% less");
        Expect(failures,
            ProductionSystem.有效训练耗时(CivilizationCatalog.Goths, AoeSim.研究位图.空, UnitDefs.Swordsman)
                < ProductionSystem.有效训练耗时(AoeSim.研究位图.空, UnitDefs.Swordsman),
            "goths infantry trains faster");

        GameSim mongols = Build(617, MongolsCivs);
        long horseArcher = mongols.SpawnUnit(3, 2, 0, UnitDefs.CavalryArcher);
        long plainHorseArcher = generic.SpawnUnit(3, 2, 0, UnitDefs.CavalryArcher);
        Expect(failures,
            mongols.World.GetValue(horseArcher, SimComponents.Combat, SimComponents.Cooldown)
                == generic.World.GetValue(plainHorseArcher, SimComponents.Combat, SimComponents.Cooldown) - 1,
            "mongols cavalry archer cooldown speeds up attacks");

        GameSim teutons = Build(617, TeutonsCivs);
        long teutonSword = teutons.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        long plainMelee = generic.SpawnUnit(2, 2, 0, UnitDefs.Swordsman);
        Expect(failures,
            teutons.World.GetValue(teutonSword, SimComponents.Combat, SimComponents.ArmorMelee)
                == generic.World.GetValue(plainMelee, SimComponents.Combat, SimComponents.ArmorMelee) + 2,
            "teutons infantry melee armor +2");

        GameSim byz = Build(617, ByzantinesCivs);
        long byzHouse = SpawnCompleteBuilding(byz, BuildingTypes.House, 8, 8, 0);
        long plainHouse = SpawnCompleteBuilding(generic, BuildingTypes.House, 8, 8, 0);
        Expect(failures,
            byz.World.GetValue(byzHouse, SimComponents.Health, SimComponents.MaxHp)
                == generic.World.GetValue(plainHouse, SimComponents.Health, SimComponents.MaxHp) + 200,
            "byzantines building hp +200");
        Expect(failures,
            TechCatalog.UnitCostAmount(CivilizationCatalog.Byzantines, UnitDefs.Skirmisher,
                GameSim.ResourceFood, AoeSim.研究位图.空)
                == TechCatalog.UnitCostAmount(UnitDefs.Skirmisher, GameSim.ResourceFood, AoeSim.研究位图.空) * 75 / 100,
            "byzantines skirmisher costs 25% less");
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

    /// <summary>文明独特科技：仅所属文明可研究，且在城堡承载、完成即生效；通用虚构独特科技全局禁用。</summary>
    private static void CheckUniqueTechs(List<string> failures)
    {
        Expect(failures,
            TechCatalog.IsCivUnique(TechCatalog.TechCivGenericMilitiaDrill)
                && TechCatalog.IsCivUnique(TechCatalog.TechCivGenericFortifiedVillage)
                && TechCatalog.是否全局禁用(TechCatalog.TechCivGenericMilitiaDrill)
                && TechCatalog.是否全局禁用(TechCatalog.TechCivGenericFortifiedVillage),
            "generic fictional unique techs keep ids as globally disabled placeholders");
        for (long civ = 0; civ < CivilizationCatalog.Count; civ++)
        {
            Expect(failures,
                !TechCatalog.IsAvailable(civ, TechCatalog.TechCivGenericMilitiaDrill)
                    && !TechCatalog.IsAvailable(civ, TechCatalog.TechCivGenericFortifiedVillage),
                "no civilization can research generic fictional unique techs");
        }
        for (long techId = 0; techId < TechCatalog.TechCount; techId++)
        {
            if (TechCatalog.RequiredCiv(techId) == CivilizationCatalog.Generic)
            {
                Expect(failures,
                    TechCatalog.是否全局禁用(techId),
                    "generic civilization exposes no researchable unique tech");
            }
        }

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
            !generic.Research(0, TechCatalog.TechCivGenericMilitiaDrill)
                && !generic.Research(0, TechCatalog.TechCivGenericFortifiedVillage),
            "generic cannot start its removed fictional unique techs");
        Expect(failures,
            !longbow.Research(0, TechCatalog.TechCivGenericMilitiaDrill),
            "foreign civ cannot research generic unique tech");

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
    private static void 检查新文明独特科技(List<string> failures)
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
            own.Progress(0).Age = TechCatalog.AgeImperial;
            own.AddResource(0, GameSim.ResourceFood, 5000);
            own.AddResource(0, GameSim.ResourceGold, 5000);
            SpawnCompleteBuilding(own, BuildingTypes.Castle, 8, 8, 0);
            Expect(failures, own.Research(0, tech), $"{name} starts its unique tech in-game");

            GameSim generic = Build(618, GenericCivs);
            generic.Progress(0).Age = TechCatalog.AgeImperial;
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
        sim.World.SetValue(id, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        return id;
    }
}
