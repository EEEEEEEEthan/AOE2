using System.Collections.Generic;
using AoeSim;

using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>科技树只读数据的语义断言：目录完整性、文明裁剪与造价来源。</summary>
public static class TechTreeSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckCatalog(failures);
        CheckAvailability(failures);
        CheckCosts(failures);
        return failures;
    }

    private static void CheckCatalog(List<string> failures)
    {
        Expect(failures, TechCatalog.TechCount >= 40, "tech catalog expanded beyond unit upgrades");
        Expect(failures,
            TechCatalog.TechCount <= 128,
            "tech bits fit inside the two-word research mask");
        Expect(failures,
            TechCatalog.TechBombardTower == 43
            && TechCatalog.TechCivGenericMilitiaDrill == 58
            && TechCatalog.TechCivGenericFortifiedVillage == 59
            && TechCatalog.TechCivBritonsYeomen == 60
            && TechCatalog.TechCivBritonsWarwolf == 61,
            "existing tech ids keep their bitmap meaning");
        Expect(failures,
            TechCatalog.ResearchBit(TechCatalog.TechCappedRam) == 0
            && TechCatalog.ResearchBitHigh(TechCatalog.TechCappedRam) != 0,
            "new siege techs live in the second research word");
        for (long techId = 0; techId < TechCatalog.TechCount; techId++)
        {
            Expect(failures, TechCatalog.IsValidTech(techId), "tech id valid");
            Expect(failures, TechCatalog.TechName(techId).Length > 0, "tech has display name");
            Expect(failures, TechCatalog.TechDescription(techId).Length > 0, "tech has description");
            long requiredAge = TechCatalog.RequiredAge(techId);
            Expect(failures, TechCatalog.IsValidAge(requiredAge), "tech requires a valid age");
            Expect(failures,
                TechCatalog.AgeName(requiredAge).Length > 0,
                "required age has display name");
            long building = TechCatalog.RequiredBuilding(techId);
            Expect(failures, BuildingTypes.IsKnown(building), "tech requires a known building");
            Expect(failures,
                BuildingTypes.DisplayName(building).Length > 0,
                "required building has display name");
        }
    }

    private static void CheckAvailability(List<string> failures)
    {
        for (long techId = 0; techId < TechCatalog.TechCount; techId++)
        {
            bool globallyDisabled =
                (TechCatalog.GloballyDisabledTechMask & TechCatalog.ResearchBit(techId)) != 0;
            Expect(failures,
                TechCatalog.ResearchBit(techId) != 0 || TechCatalog.ResearchBitHigh(techId) != 0,
                "tech id maps to a research bit");
            long requiredCiv = TechCatalog.RequiredCiv(techId);
            bool expectedForGeneric = !globallyDisabled
                && (requiredCiv < 0 || requiredCiv == CivilizationCatalog.Generic);
            Expect(failures,
                TechCatalog.IsAvailable(CivilizationCatalog.Generic, techId) == expectedForGeneric,
                "generic civ keeps every non-disabled common tech");
        }
        // 文明独特科技归属：不列颠专属只对不列颠开放。
        Expect(failures,
            TechCatalog.IsCivUnique(TechCatalog.TechCivBritonsYeomen)
            && TechCatalog.RequiredCiv(TechCatalog.TechCivBritonsYeomen) == CivilizationCatalog.Longbow,
            "britons unique tech belongs to longbow civ");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechCivBritonsYeomen)
            && !TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechCivBritonsYeomen),
            "britons unique tech is exclusive to longbow civ");
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechCivBritonsYeomen) == BuildingTypes.Castle,
            "unique tech is researched at the castle");
        Expect(failures,
            !TechCatalog.IsCivUnique(TechCatalog.TechForging),
            "common tech has no civ owner");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBombardTower)
            && !TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechBombardTower),
            "bombard tower is disabled for every civ");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechSiegeRam)
            && TechCatalog.PrerequisiteTech(TechCatalog.TechSiegeRam) == TechCatalog.TechCappedRam,
            "siege ram is a common tech gated behind capped ram");
        Expect(failures,
            !TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail),
            "longbow civ lacks scale mail");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechForging)
            && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechFletching),
            "longbow civ keeps its other techs");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Count, TechCatalog.TechForging),
            "unknown civ falls back to generic table");
    }

    private static void CheckCosts(List<string> failures)
    {
        for (long techId = 0; techId < TechCatalog.TechCount; techId++)
        {
            Expect(failures, TechCatalog.TechFoodCostOf(techId) >= 0, "food cost non-negative");
            Expect(failures, TechCatalog.TechGoldCostOf(techId) >= 0, "gold cost non-negative");
            Expect(failures, TechCatalog.TechResearchTicksFor(techId) > 0, "research ticks positive");
        }
        Expect(failures,
            TechCatalog.TechResearchTicksFor(TechCatalog.TechFletching)
                > TechCatalog.TechResearchTicksFor(TechCatalog.TechForging),
            "later tech takes longer than an earlier one");
    }
}
