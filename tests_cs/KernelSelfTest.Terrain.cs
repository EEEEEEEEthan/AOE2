using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>地形高度、悬崖对寻路、建筑放置与地图序列化的影响。</summary>
public static partial class KernelSelfTest
{
    private static void CheckTerrain(List<string> failures)
    {
        var terrain = new TerrainGrid(8, 8);
        Expect(failures, terrain.CanTraverse(2, 3, 3, 3), "flat terrain traversable");
        terrain.SetVertexHeight(3, 3, 1);
        Expect(failures, terrain.CanTraverse(2, 3, 3, 3), "gentle vertex slope traversable");
        terrain.SetVertexHeight(3, 3, 8);
        Expect(failures, !terrain.CanTraverse(2, 3, 3, 3), "steep vertex slope blocks traversal");
        Expect(failures, terrain.IsSteep(3, 3), "cell spanning a cliff is steep");

        var buildingTerrain = TerrainGrid.Flat(8, 8);
        buildingTerrain.SetVertexHeight(3, 3, 8);
        Expect(failures,
            !BuildingSystem.CanPlace(
                new NavGrid(8, 8), buildingTerrain, BuildingTypes.House, 3, 3),
            "building cannot straddle a cliff");
        var gentleTerrain = TerrainGrid.Flat(8, 8);
        gentleTerrain.SetVertexHeight(3, 3, 1);
        Expect(failures,
            BuildingSystem.CanPlace(
                new NavGrid(8, 8), gentleTerrain, BuildingTypes.House, 3, 3),
            "building fits on a gentle slope");

        terrain.Set(4, 4, TerrainGrid.TypeWater, 0);
        Expect(failures, !terrain.CanTraverse(4, 3, 4, 4), "water blocks traversal");
        terrain.Set(5, 4, TerrainGrid.TypeCliff, 0);
        Expect(failures, !terrain.CanTraverse(4, 4, 5, 4), "cliff type blocks traversal");
        Expect(failures, terrain.Checksum() == terrain.Clone().Checksum(), "terrain checksum clone stable");

        var nav = new NavGrid(8, 8);
        var wall = new TerrainGrid(8, 8);
        for (int y = 0; y < 8; y++)
        {
            wall.Set(3, y, TerrainGrid.TypeCliff, 3);
        }
        var field = new FlowField(nav, wall);
        Expect(failures,
            field.Compute(nav, 6, 3) && !field.Reachable(1, 3),
            "flow field respects cliff wall");
        var flatField = new FlowField(nav, TerrainGrid.Flat(8, 8));
        Expect(failures, flatField.Compute(nav, 6, 3) && flatField.Reachable(1, 3),
            "flat terrain leaves flow field open");

        var sim = new GameSim(new NavGrid(8, 8), 9, 1, 6, null, wall);
        long id = sim.SpawnUnit(1, 4, 0, 10, 0, 0.0, 0.0, 0.5);
        sim.IssueMove(id, 6, 4);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        int cellX = (int)Fixed.ToInt(sim.World.GetValue(
            id, SimComponents.Position, SimComponents.X));
        Expect(failures, cellX < 3, "unit cannot path across cliff wall");

        var map = new MapData("test", 5, wall.Clone(), nav.Clone());
        MapData restored = MapData.FromJson(map.ToJson());
        Expect(failures,
            restored.Width == 8
            && restored.Height == 8
            && restored.Terrain.HeightAt(3, 3) == 3
            && restored.Nav.Width == 8,
            "map json roundtrip keeps terrain and nav");
        Expect(failures,
            restored.Terrain.Checksum() == wall.Checksum(),
            "map json roundtrip keeps terrain checksum");
    }

    /// <summary>
    /// 高地战斗（本作刻意差异，原作无）：居高增伤、居低减伤、等高不变；远程居高额外射程；
    /// 同一场景两次运行校验和一致。此用例同时用于守护该规则不被当成回归删改。
    /// 单位零速且不移动，站位高度直接用 SetCellHeight 构造，避免表现层参与。
    /// </summary>
    private static void CheckHighlandCombat(List<string> failures)
    {
        long 等高 = 高地远程一次伤害(0, 0);
        long 居高 = 高地远程一次伤害(8, 0);
        long 居低 = 高地远程一次伤害(0, 8);
        Expect(failures, 等高 > 0, "highland baseline deals damage");
        Expect(failures, 居高 == 等高 + 2, $"high ground adds two damage (high={居高}, equal={等高})");
        Expect(failures, 居低 == 等高 - 2, $"low ground cuts two damage (low={居低}, equal={等高})");

        long 等高四格 = 高地远程一次伤害(0, 0, 4, 3.0);
        long 居高四格 = 高地远程一次伤害(8, 0, 4, 3.0);
        Expect(failures, 等高四格 == 0, "flat terrain cannot reach four cells with base range three");
        Expect(failures, 居高四格 > 0, "high ground extends ranged reach to four cells");

        Expect(failures, 高地战斗校验和() == 高地战斗校验和(),
            "highland combat lockstep deterministic");
    }

    /// <summary>两个等高、相距 3 格的远程单位之间的一次攻击伤害；高度可单独抬高攻方或目标。</summary>
    private static long 高地远程一次伤害(
        int 攻方高度层, int 目标高度层, int 距离 = 3, double 基础射程 = 3.0)
    {
        var terrain = TerrainGrid.Flat(20, 20);
        const int 攻方格X = 3;
        const int 攻方格Y = 5;
        int 目标格X = 攻方格X + 距离;
        if (攻方高度层 > 0)
        {
            terrain.SetCellHeight(攻方格X, 攻方格Y, (byte)攻方高度层);
        }
        if (目标高度层 > 0)
        {
            terrain.SetCellHeight(目标格X, 攻方格Y, (byte)目标高度层);
        }
        var sim = new GameSim(new NavGrid(20, 20), 700, 2, 6, null, terrain);
        long 攻方 = sim.SpawnUnit(攻方格X, 攻方格Y, 0, 100, 10, 0.0, 基础射程, 0.0, CombatStance.NoAttack);
        long 目标 = sim.SpawnUnit(目标格X, 攻方格Y, 1, 100, 0, 0.0, 0.0, 0.0, CombatStance.NoAttack);
        SetStat(sim, 攻方, SimComponents.Damage, 10);
        SetStat(sim, 攻方, SimComponents.AttackClass, UnitAttackClass.Melee);
        SetStat(sim, 攻方, SimComponents.Cooldown, 1000);
        SetStat(sim, 目标, SimComponents.ArmorMelee, 0);
        long 满血 = sim.World.GetValue(目标, SimComponents.Health, SimComponents.Hp);
        sim.IssueAttack(攻方, 目标);
        AdvanceTicks(sim, 8);
        return 满血 - sim.World.GetValue(目标, SimComponents.Health, SimComponents.Hp);
    }

    /// <summary>含高地的攻防场景校验和，用于断言纯整数高度修正不破坏锁步确定性。</summary>
    private static long 高地战斗校验和()
    {
        var terrain = TerrainGrid.Flat(20, 20);
        for (int y = 4; y <= 7; y++)
        {
            terrain.SetCellHeight(6, y, 3);
        }
        var sim = new GameSim(new NavGrid(20, 20), 701, 2, 6, null, terrain);
        for (int index = 0; index < 4; index++)
        {
            long 攻方 = sim.SpawnUnit(3, 5 + index, 0, 60, 8, 1.0, 3.0, 0.2, CombatStance.Aggressive);
            long 守方 = sim.SpawnUnit(12, 5 + index, 1, 60, 8, 1.0, 1.0, 0.0, CombatStance.NoAttack);
            sim.IssueAttack(攻方, 守方);
        }
        AdvanceTicks(sim, 120);
        return sim.World.Checksum();
    }
}
