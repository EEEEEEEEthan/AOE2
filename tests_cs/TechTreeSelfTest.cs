using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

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
        Expect(failures, TechCatalog.TechCount >= 68, "tech catalog exceeds the single long mask");
        Expect(failures,
            TechCatalog.IsValidTech(64) && TechCatalog.IsValidTech(65),
            "tech ids 64 and 65 are valid high-segment entries");
        CheckWideBitmap(failures);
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

    /// <summary>研究位图扩容：编号 ≥64 落在高段，与低段互不冲突，32 位以上移位不回绕。</summary>
    private static void CheckWideBitmap(List<string> failures)
    {
        研究位图 低段位 = 研究位图.位(63);
        研究位图 高段位 = 研究位图.位(64);
        Expect(failures, 低段位 != 高段位, "bit 63 and bit 64 do not collide");
        Expect(failures, 低段位.含(63) && !低段位.含(64), "low segment reads bit 63");
        Expect(failures, 高段位.含(64) && !高段位.含(63), "high segment reads bit 64");
        Expect(failures, 低段位.低段 != 0 && 低段位.高段 == 0, "bit 63 stays in low segment");
        Expect(failures, 高段位.低段 == 0 && 高段位.高段 != 0, "bit 64 stays in high segment");
        Expect(failures, (低段位 | 高段位).计数 == 2, "both segments count independently");
        Expect(failures, 研究位图.位(127).含(127), "bit 127 is representable");
        Expect(failures,
            (低段位 | 高段位) == 研究位图.空.置位(63).置位(64),
            "setting bits 63 and 64 composes the same bitmap");

        // 真实科技编号 64/65 通过 TechCatalog 入口读写，验证 catalog 与位图联合边界。
        研究位图 科技64 = TechCatalog.ResearchBit(64);
        研究位图 科技65 = TechCatalog.ResearchBit(65);
        Expect(failures,
            TechCatalog.IsResearched(科技64, 64) && !TechCatalog.IsResearched(科技64, 65),
            "catalog reads tech 64 from the high segment");
        Expect(failures,
            科技65.低段 == 0 && 科技65.高段 != 0,
            "tech 65 stays in the high segment");
        Expect(failures,
            !TechCatalog.GloballyDisabledTechMask.含(64)
            && !TechCatalog.GloballyDisabledTechMask.含(67)
            && TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechDockGillnets),
            "dock techs are researchable after effects landed");
    }

    private static void CheckAvailability(List<string> failures)
    {
        for (long techId = 0; techId < TechCatalog.TechCount; techId++)
        {
            bool globallyDisabled = TechCatalog.GloballyDisabledTechMask.含(techId);
            long requiredCiv = TechCatalog.RequiredCiv(techId);
            bool expectedForGeneric = !globallyDisabled
                && (requiredCiv < 0 || requiredCiv == CivilizationCatalog.Generic);
            Expect(failures,
                TechCatalog.IsAvailable(CivilizationCatalog.Generic, techId) == expectedForGeneric,
                "generic civ keeps every non-disabled common tech");
        }
        // 文明独特科技归属：58/59 保留编号占位但全局禁用，不列颠专属只对不列颠开放。
        Expect(failures,
            TechCatalog.IsCivUnique(TechCatalog.TechCivGenericMilitiaDrill)
            && TechCatalog.RequiredCiv(TechCatalog.TechCivGenericMilitiaDrill) == CivilizationCatalog.Generic
            && TechCatalog.是否全局禁用(TechCatalog.TechCivGenericMilitiaDrill)
            && TechCatalog.是否全局禁用(TechCatalog.TechCivGenericFortifiedVillage),
            "generic unique techs stay as globally disabled placeholders");
        Expect(failures,
            TechCatalog.IsCivUnique(TechCatalog.TechCivBritonsYeomen)
            && TechCatalog.RequiredCiv(TechCatalog.TechCivBritonsYeomen) == CivilizationCatalog.Longbow,
            "britons unique tech belongs to longbow civ");
        for (long civ = 0; civ < CivilizationCatalog.Count; civ++)
        {
            Expect(failures,
                !TechCatalog.IsAvailable(civ, TechCatalog.TechCivGenericMilitiaDrill)
                    && !TechCatalog.IsAvailable(civ, TechCatalog.TechCivGenericFortifiedVillage),
                "generic fictional unique techs are unavailable to every civ");
        }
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
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBombardTower)
            && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechBombardTower)
            && TechCatalog.PrerequisiteTech(TechCatalog.TechBombardTower) == TechCatalog.TechChemistry
            && TechCatalog.RequiredAge(TechCatalog.TechBombardTower) == TechCatalog.AgeImperial
            && TechCatalog.RequiredBuilding(TechCatalog.TechBombardTower) == BuildingTypes.University,
            "bombard tower tech is available with chemistry, imperial age and university prerequisites");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechSiegeRam)
            && TechCatalog.PrerequisiteTech(TechCatalog.TechSiegeRam) == TechCatalog.TechCappedRam
            && TechCatalog.PrerequisiteTech(TechCatalog.TechSiegeOnager) == TechCatalog.TechOnager,
            "siege upgrades are common techs gated behind their previous tier");
        Expect(failures,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechCoinage)
            && TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBanking)
            && TechCatalog.PrerequisiteTech(TechCatalog.TechBanking) == TechCatalog.TechCoinage,
            "coinage/banking are common market techs with banking gated behind coinage");
        Expect(failures,
            TechCatalog.RequiredBuilding(TechCatalog.TechCoinage) == BuildingTypes.Market
            && TechCatalog.RequiredBuilding(TechCatalog.TechBanking) == BuildingTypes.Market
            && TechCatalog.RequiredAge(TechCatalog.TechCoinage) == TechCatalog.AgeCastle
            && TechCatalog.RequiredAge(TechCatalog.TechBanking) == TechCatalog.AgeImperial,
            "coinage/banking require the market and the correct age");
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
