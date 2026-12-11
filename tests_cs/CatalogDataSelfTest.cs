using System;
using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 数据驱动目录的完整性校验与校验和快照：
/// 加载期各目录已做 id/非负/枚举范围校验，这里再对整表求确定性校验和，
/// 任何数值改动都会让快照失败，提醒显式更新，避免内容漂移而不被察觉。
/// </summary>
public static class CatalogDataSelfTest
{
    /// <summary>整表校验和快照；数据表任何值变化都必须在此显式更新。</summary>
    private const long 期望校验和 = -3905474663511846163;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckPrerequisites(failures);
        long 校验和 = 计算校验和();
        Expect(failures, 校验和 == 期望校验和, $"目录校验和漂移：{校验和} != {期望校验和}");
        return failures;
    }

    /// <summary>跨表引用完整性：科技前置必须落在有效 id 内。</summary>
    private static void CheckPrerequisites(List<string> failures)
    {
        for (long 科技 = 0; 科技 < TechCatalog.TechCount; 科技++)
        {
            long 前置 = TechCatalog.PrerequisiteTech(科技);
            Expect(failures, 前置 < 0 || TechCatalog.IsValidTech(前置), "科技前置有效");
        }
        for (long 文明 = 0; 文明 < CivilizationCatalog.Count; 文明++)
        {
            long 独特 = CivilizationCatalog.UniqueUnit(文明);
            Expect(failures, 独特 < 0 || 独特 >= 0 && 独特 < UnitDefs.Count, "独特兵种有效");
        }
    }

    private static long 计算校验和()
    {
        ulong 哈希 = 14695981039346656037UL;
        for (long 编号 = BuildingTypes.TownCenter; 编号 <= BuildingTypes.MaxKnown; 编号++)
        {
            哈希 = 混合(哈希, 编号);
            哈希 = 混合(哈希, BuildingTypes.AgeOf(编号));
            哈希 = 混合(哈希, BuildingTypes.SizeWidth(编号));
            哈希 = 混合(哈希, BuildingTypes.SizeHeight(编号));
            哈希 = 混合(哈希, BuildingTypes.MaxHp(编号));
            哈希 = 混合(哈希, BuildingTypes.BuildTicks(编号));
            哈希 = 混合(哈希, BuildingTypes.PopulationCap(编号));
            ResourceCost 造价 = BuildingTypes.Cost(编号);
            哈希 = 混合(哈希, 造价.Wood);
            哈希 = 混合(哈希, 造价.Food);
            哈希 = 混合(哈希, 造价.Gold);
            哈希 = 混合(哈希, 造价.Stone);
            哈希 = 混合(哈希, BitConverter.DoubleToInt64Bits(BuildingTypes.SightTiles(编号)));
            哈希 = 混合(哈希, BuildingTypes.DropMask(编号));
            哈希 = 混合(哈希, BuildingTypes.GarrisonCapacity(编号));
            哈希 = 混合(哈希, BuildingTypes.AttackRange(编号));
            哈希 = 混合(哈希, BuildingTypes.AttackDamage(编号));
            哈希 = 混合(哈希, BuildingTypes.AttackCooldown(编号));
            哈希 = 混合(哈希, BuildingTypes.Armor(编号, UnitAttackClass.Melee));
            哈希 = 混合(哈希, BuildingTypes.Armor(编号, UnitAttackClass.Pierce));
            哈希 = 混合(哈希, BuildingTypes.Armor(编号, UnitAttackClass.Siege));
            哈希 = 混合(哈希, BuildingTypes.DisplayName(编号));
        }

        for (long 编号 = -9; 编号 < UnitDefs.Count; 编号++)
        {
            UnitDef 定义 = UnitDefs.Get(编号);
            哈希 = 混合(哈希, 编号);
            哈希 = 混合(哈希, 定义.MaxHp);
            哈希 = 混合(哈希, 定义.AttackDamage);
            哈希 = 混合(哈希, 定义.AttackClass);
            哈希 = 混合(哈希, 定义.ArmorClass);
            哈希 = 混合(哈希, 定义.IsRanged ? 1 : 0);
            哈希 = 混合(哈希, BitConverter.DoubleToInt64Bits(定义.MinRangeTiles));
            哈希 = 混合(哈希, BitConverter.DoubleToInt64Bits(定义.MaxRangeTiles));
            哈希 = 混合(哈希, BitConverter.DoubleToInt64Bits(定义.SpeedTilesPerTick));
            哈希 = 混合(哈希, BitConverter.DoubleToInt64Bits(定义.SightTiles));
            哈希 = 混合(哈希, 定义.Cooldown);
            哈希 = 混合(哈希, 定义.ArmorMelee);
            哈希 = 混合(哈希, 定义.ArmorPierce);
            哈希 = 混合(哈希, 定义.ArmorSiege);
        }

        for (long 科技 = 0; 科技 < TechCatalog.TechCount; 科技++)
        {
            哈希 = 混合(哈希, 科技);
            哈希 = 混合(哈希, TechCatalog.RequiredAge(科技));
            哈希 = 混合(哈希, TechCatalog.RequiredCiv(科技));
            哈希 = 混合(哈希, TechCatalog.EffectStatOf(科技));
            哈希 = 混合(哈希, TechCatalog.EffectTargetOf(科技));
            哈希 = 混合(哈希, TechCatalog.EffectAmountOf(科技));
            哈希 = 混合(哈希, TechCatalog.RequiredBuilding(科技));
            哈希 = 混合(哈希, TechCatalog.TechFoodCostOf(科技));
            哈希 = 混合(哈希, TechCatalog.TechGoldCostOf(科技));
            哈希 = 混合(哈希, TechCatalog.TechResearchTicksFor(科技));
            哈希 = 混合(哈希, TechCatalog.TechName(科技));
            哈希 = 混合(哈希, TechCatalog.TechDescription(科技));
            TechCatalog.ExtraEffect[] 附加 = TechCatalog.TechExtraEffects[(int)科技];
            foreach (TechCatalog.ExtraEffect 效果 in 附加)
            {
                哈希 = 混合(哈希, 效果.Stat);
                哈希 = 混合(哈希, 效果.Target);
                哈希 = 混合(哈希, 效果.Amount);
            }
        }

        for (long 文明 = 0; 文明 < CivilizationCatalog.Count; 文明++)
        {
            CivilizationDef 定义 = CivilizationCatalog.Get(文明);
            哈希 = 混合(哈希, 定义.Id);
            哈希 = 混合(哈希, 定义.UniqueUnit);
            哈希 = 混合(哈希, 定义.Name);
            哈希 = 混合(哈希, 定义.TeamBonus);
            哈希 = 混合(哈希, 定义.TeamBonusImplemented ? 1 : 0);
            哈希 = 混合(哈希, 定义.History);
            哈希 = 混合(哈希, 定义.CheapUnitPercent);
            foreach (long 兵种 in 定义.CheapUnitTypes)
            {
                哈希 = 混合(哈希, 兵种);
            }
            foreach (CivilizationBonus 加成 in 定义.Bonuses)
            {
                哈希 = 混合(哈希, 加成.Stat);
                哈希 = 混合(哈希, 加成.Target);
                哈希 = 混合(哈希, 加成.Amount);
            }
            for (long 科技 = 0; 科技 < TechCatalog.TechCount; 科技++)
            {
                if (定义.DisabledTechMask.含(科技))
                {
                    哈希 = 混合(哈希, 科技);
                }
            }
        }
        return unchecked((long)哈希);
    }

    private static ulong 混合(ulong 哈希, long 值)
    {
        unchecked
        {
            哈希 ^= (ulong)值;
            哈希 *= 1099511628211UL;
        }
        return 哈希;
    }

    private static ulong 混合(ulong 哈希, string 文本)
    {
        foreach (char 字 in 文本)
        {
            哈希 = 混合(哈希, 字);
        }
        return 混合(哈希, 文本.Length);
    }
}
