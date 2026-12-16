using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 把原 GDScript 用例的语义断言移植到 C# 内核；返回空列表表示全过。
/// 按系统拆分到 KernelSelfTest.*.cs 各 partial 分片，这里只保留聚合入口。
/// </summary>
public static partial class KernelSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckFixed(failures);
        CheckRng(failures);
        CheckEcs(failures);
        CheckColumnBinding(failures);
        CheckSimulationTickAllocation(failures);
        CheckMovingCombatTickAllocation(failures);
        检查热点系统候选集规模(failures);
        检查对局每Tick玩家缓冲(failures);
        CheckChaseFieldChurn(failures);
        检查大单位规模Tick耗时(failures);
        CheckSnapshotPathCost(failures);
        CheckPathfinding(failures);
        CheckFlowFieldStaleDirections(failures);
        CheckFlowFieldCache(failures);
        CheckFlowFieldPassabilityCache(failures);
        检查多观察者通行性缓存(failures);
        CheckFlowFieldMemoryBounds(failures);
        CheckFormationMove(failures);
        CheckCombat(failures);
        CheckAcquireThrottle(failures);
        检查攻击移动节流(failures);
        CheckUnitTypes(failures);
        CheckSnapshotCombatStats(failures);
        CheckSiege(failures);
        CheckBuildingArmor(failures);
        CheckSiegeSplash(failures);
        CheckTrebuchet(failures);
        CheckOccupancy(failures);
        CheckIncrementalSpatial(failures);
        CheckGridRange(failures);
        CheckProjectile(failures);
        CheckProjectileBallistics(failures);
        CheckScorpionPierce(failures);
        CheckAttack(failures);
        CheckStance(failures);
        CheckGather(failures);
        CheckSnapshotBusyFlags(failures);
        CheckIdleMilitarySnapshot(failures);
        CheckRallySnapshot(failures);
        CheckGarrison(failures);
        CheckRamGarrison(failures);
        检查攻城塔(failures);
        CheckMonk(failures);
        CheckRelic(failures);
        CheckMonkCommands(failures);
        CheckRedemption(failures);
        CheckHeresy(failures);
        检查赎罪前置(failures);
        检查印刷术射程(failures);
        CheckLockstep(failures);
        CheckVision(failures);
        检查快照视野懒物化复用(failures);
        CheckVisionIncremental(failures);
        检查视野脏集完整性(failures);
        CheckSnapshotSight(failures);
        CheckTeams(failures);
        检查升时代与科技研究(failures);
        检查多建筑并行研究(failures);
        检查科技效果(failures);
        检查文明独特科技效果(failures);
        CheckTechBonus索引对拍(failures);
        CheckDockTechs(failures);
        检查铁匠铺基础科技(failures);
        检查铁匠铺护甲线科技(failures);
        CheckUniversityTechs(failures);
        检查化学科技(failures);
        检查大学补充科技(failures);
        检查帝王门槛科技(failures);
        CheckCastleTechs(failures);
        CheckCoreMilitaryTechs(failures);
        CheckTowerUpgrades(failures);
        检查单位升级(failures);
        检查织布机(failures);
        检查五文明第二城堡独特科技(failures);
        CheckTerrain(failures);
        CheckResourceBlocking(failures);
        CheckHighlandCombat(failures);
        return failures;
    }
}
