using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>驻守语义：城镇中心/箭塔容量、驻军加成与城镇警钟。</summary>
public static partial class KernelSelfTest
{
    private static void CheckGarrison(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 601, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 2000);
        sim.AddResource(0, GameSim.ResourceStone, 2000);
        long tc = sim.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(sim.World, tc);
        Expect(failures,
            sim.World.HasComponent(tc, SimComponents.Combat),
            "completed town center gains combat");
        Expect(failures,
            sim.World.HasComponent(tc, SimComponents.Garrison),
            "completed town center gains garrison ledger");
        Expect(failures,
            sim.World.GetValue(tc, SimComponents.Garrison, SimComponents.Capacity)
                == BuildingTypes.GarrisonCapacity(BuildingTypes.TownCenter),
            "town center garrison capacity by type");

        long archer = sim.SpawnUnit(8, 3, 0, UnitDefs.Archer);
        Expect(failures, sim.IssueGarrison(archer, tc), "own unit can garrison");
        Expect(failures,
            !sim.World.HasComponent(archer, SimComponents.Position),
            "garrisoned unit leaves world position");
        Expect(failures,
            sim.World.HasComponent(archer, SimComponents.Garrisoned),
            "garrisoned marker attached");
        Expect(failures,
            sim.World.GetValue(tc, SimComponents.Garrison, SimComponents.Count) == 1,
            "garrison count increments");

        long enemy = sim.SpawnUnit(7, 2, 1, UnitDefs.Archer, CombatStance.NoAttack);
        long hpBefore = sim.World.GetValue(enemy, SimComponents.Health, SimComponents.Hp);
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            !sim.World.IsAlive(enemy)
                || sim.World.GetValue(enemy, SimComponents.Health, SimComponents.Hp) < hpBefore,
            "garrisoned town center fires on nearby enemy");

        Expect(failures, sim.IssueUngarrison(archer), "ungarrison succeeds");
        Expect(failures,
            sim.World.HasComponent(archer, SimComponents.Position),
            "ungarrison restores world position");
        Expect(failures,
            sim.World.GetValue(tc, SimComponents.Garrison, SimComponents.Count) == 0,
            "garrison count decrements on release");
        Expect(failures,
            !sim.World.HasComponent(archer, SimComponents.Garrisoned),
            "garrisoned marker clears on release");

        var grouped = new long[3];
        for (int index = 0; index < grouped.Length; index++)
        {
            grouped[index] = sim.SpawnUnit(9 + index, 10, 0, UnitDefs.Swordsman);
            Expect(failures, sim.IssueGarrison(grouped[index], tc), "unit joins town center garrison");
        }
        Expect(failures,
            sim.IssueUngarrisonBuilding(tc) == grouped.Length,
            "release-all empties the building garrison");
        bool allReleased = true;
        foreach (long unit in grouped)
        {
            allReleased &= sim.World.HasComponent(unit, SimComponents.Position)
                && !sim.World.HasComponent(unit, SimComponents.Garrisoned);
        }
        Expect(failures, allReleased, "release-all restores every garrisoned unit");
        Expect(failures,
            sim.World.GetValue(tc, SimComponents.Garrison, SimComponents.Count) == 0,
            "release-all resets garrison count");

        long tower = sim.IssuePlaceBuilding(BuildingTypes.Tower, 15, 2, 0);
        建筑系统.Complete(sim.World, tower);
        long capacity = BuildingTypes.GarrisonCapacity(BuildingTypes.Tower);
        int garrisoned = 0;
        for (int index = 0; index < capacity + 1; index++)
        {
            long unit = sim.SpawnUnit(14, 8 + index, 0, UnitDefs.Swordsman);
            if (sim.IssueGarrison(unit, tower))
            {
                garrisoned += 1;
            }
        }
        Expect(failures, garrisoned == capacity, "tower rejects garrison beyond capacity");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Garrison, SimComponents.Count) == capacity,
            "tower garrison count capped at capacity");

        var bell = new GameSim(new NavGrid(24, 24), 602, 2, 6);
        bell.AddResource(0, GameSim.ResourceWood, 2000);
        bell.AddResource(0, GameSim.ResourceStone, 2000);
        long bellTc = bell.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(bell.World, bellTc);
        long node = bell.SpawnResourceNode(12, 12, GameSim.ResourceWood, 500);
        long drop = bell.SpawnDropSite(10, 10, 0b1111);
        var villagers = new long[3];
        for (int index = 0; index < villagers.Length; index++)
        {
            villagers[index] = bell.生成村民(9 + index, 9, 0, 0.2, 10, 1.0);
            bell.IssueGather(villagers[index], node, drop);
        }
        Expect(failures, bell.IssueTownBell(0, false) == villagers.Length, "town bell summons all villagers");
        Expect(failures,
            bell.World.GetValue(bellTc, SimComponents.Garrison, SimComponents.Count) == villagers.Length,
            "town bell fills the town center");
        bool hidden = true;
        foreach (long villager in villagers)
        {
            hidden &= !bell.World.HasComponent(villager, SimComponents.Position);
        }
        Expect(failures, hidden, "town bell villagers leave the world");
        Expect(failures, bell.IssueTownBell(0, true) == villagers.Length, "town bell dismiss releases villagers");
        bool restored = true;
        foreach (long villager in villagers)
        {
            restored &= bell.World.HasComponent(villager, SimComponents.Position)
                && bell.World.HasComponent(villager, SimComponents.Gather);
        }
        Expect(failures, restored, "town bell dismiss restores position and gather work");
        Expect(failures,
            bell.World.GetValue(bellTc, SimComponents.Garrison, SimComponents.Count) == 0,
            "town bell dismiss empties the town center");

        var heal = new GameSim(new NavGrid(24, 24), 603, 2, 6);
        heal.AddResource(0, GameSim.ResourceWood, 2000);
        heal.AddResource(0, GameSim.ResourceStone, 2000);
        long healTc = heal.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(heal.World, healTc);
        long patient = heal.SpawnUnit(8, 8, 0, UnitDefs.Swordsman);
        long patientMax = heal.World.GetValue(patient, SimComponents.Health, SimComponents.MaxHp);
        heal.World.SetValue(patient, SimComponents.Health, SimComponents.Hp, 10);
        Expect(failures, heal.IssueGarrison(patient, healTc), "damaged unit can garrison");
        for (int tick = 0; tick < 20; tick++)
        {
            heal.SimulateTick();
        }
        long healedHp = heal.World.GetValue(patient, SimComponents.Health, SimComponents.Hp);
        Expect(failures,
            healedHp == 10 + GarrisonSystem.HpPerTick * 20,
            "garrison restores hp each tick");
        Expect(failures, heal.IssueUngarrison(patient), "healed unit ungarrisons");
        Expect(failures,
            heal.World.GetValue(patient, SimComponents.Health, SimComponents.Hp) == healedHp,
            "healed hp is retained after release");
        Expect(failures,
            heal.World.HasComponent(patient, SimComponents.Position),
            "released garrisoned unit regains position");

        long capped = heal.SpawnUnit(10, 10, 0, UnitDefs.Swordsman);
        heal.World.SetValue(capped, SimComponents.Health, SimComponents.Hp, patientMax - 3);
        Expect(failures, heal.IssueGarrison(capped, healTc), "near-full unit can garrison");
        for (int tick = 0; tick < 10; tick++)
        {
            heal.SimulateTick();
        }
        Expect(failures,
            heal.World.GetValue(capped, SimComponents.Health, SimComponents.Hp) == patientMax,
            "garrison heal capped at max hp");

        CheckGarrisonVolley(failures);
        CheckGarrisonDeath(failures);
    }

    /// <summary>建筑被摧毁时驻军随建筑阵亡：废墟外不出现驻军，单位数正确下降；主动放出仍正常（已由上文覆盖）。</summary>
    private static void CheckGarrisonDeath(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 604, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 2000);
        sim.AddResource(0, GameSim.ResourceStone, 2000);
        long tower = sim.IssuePlaceBuilding(BuildingTypes.Tower, 2, 2, 0);
        建筑系统.Complete(sim.World, tower);
        var garrisoned = new long[3];
        for (int index = 0; index < garrisoned.Length; index++)
        {
            garrisoned[index] = sim.SpawnUnit(10 + index, 12, 0, UnitDefs.Swordsman);
            Expect(failures, sim.IssueGarrison(garrisoned[index], tower), "death-test unit joins tower garrison");
        }
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Garrison, SimComponents.Count) == garrisoned.Length,
            "death-test tower holds all garrison");
        // 把塔血量压到 1，贴边的敌方剑士一刀即摧毁，避免依赖长时间围攻。
        sim.World.SetValue(tower, SimComponents.Health, SimComponents.Hp, 1);
        long raider = sim.SpawnUnit(4, 2, 1, 1000, 500, 0.0, 1.0, 0.5);
        int livingBefore = CountLiving(sim);
        sim.IssueAttack(raider, tower);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Building, SimComponents.State) == 建筑系统.StateRuins,
            "raided tower collapses into ruins");
        bool allDead = true;
        foreach (long unit in garrisoned)
        {
            allDead &= !sim.World.IsAlive(unit);
        }
        Expect(failures, allDead, "destroyed building's garrison dies with it");
        Expect(failures,
            CountLiving(sim) == livingBefore - garrisoned.Length,
            "destroyed building removes exactly its garrison units");
    }

    /// <summary>统计当前存活实体数，用于核对驻军随建筑阵亡后的单位数下降。</summary>
    private static int CountLiving(GameSim sim)
    {
        int count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id))
            {
                count += 1;
            }
        }
        return count;
    }

    /// <summary>驻军齐射：箭数按驻军人数逐支追加，0 人单发、N 人 N+1 发，可同时命中多个目标。</summary>
    private static void CheckGarrisonVolley(List<string> failures)
    {
        Expect(failures, 最大同时弹道(0) == 1, $"无驻军时单发齐射（箭数={最大同时弹道(0)}）");
        Expect(failures, 最大同时弹道(1) == 2, $"1 人驻军齐射 2 箭（箭数={最大同时弹道(1)}）");
        Expect(failures, 最大同时弹道(3) == 4, $"3 人驻军齐射 4 箭（箭数={最大同时弹道(3)}）");

        var multi = new GameSim(new NavGrid(32, 32), 710, 2, 6);
        multi.AddResource(0, GameSim.ResourceWood, 2000);
        multi.AddResource(0, GameSim.ResourceStone, 2000);
        long tc = multi.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(multi.World, tc);
        for (int index = 0; index < 3; index++)
        {
            long unit = multi.SpawnUnit(12 + index, 30, 0, UnitDefs.Swordsman);
            Expect(failures, multi.IssueGarrison(unit, tc), "volley garrison unit joins town center");
        }
        var targets = new long[3];
        targets[0] = multi.SpawnUnit(7, 2, 1, UnitDefs.Archer, CombatStance.NoAttack);
        targets[1] = multi.SpawnUnit(7, 3, 1, UnitDefs.Archer, CombatStance.NoAttack);
        targets[2] = multi.SpawnUnit(7, 4, 1, UnitDefs.Archer, CombatStance.NoAttack);
        bool allSpawned = true;
        foreach (long target in targets)
        {
            allSpawned &= target > 0;
        }
        Expect(failures, allSpawned, "volley targets spawn");
        for (int tick = 0; tick < 120; tick++)
        {
            multi.SimulateTick();
        }
        bool allHit = true;
        foreach (long target in targets)
        {
            allHit &= target > 0
                && (!multi.World.IsAlive(target)
                    || multi.World.GetValue(target, SimComponents.Health, SimComponents.Hp) < 100);
        }
        Expect(failures, allHit, "garrisoned town center volley hits multiple targets");
        Expect(failures, 齐射场景校验和() == 齐射场景校验和(), "garrison volley checksum deterministic");
    }

    /// <summary>同一驻军齐射场景跑满固定 tick 后的世界校验和，用于确定性回归。</summary>
    private static long 齐射场景校验和()
    {
        var sim = new GameSim(new NavGrid(32, 32), 711, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 2000);
        sim.AddResource(0, GameSim.ResourceStone, 2000);
        long tc = sim.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(sim.World, tc);
        for (int index = 0; index < 3; index++)
        {
            long unit = sim.SpawnUnit(12 + index, 30, 0, UnitDefs.Swordsman);
            sim.IssueGarrison(unit, tc);
        }
        sim.SpawnUnit(7, 2, 1, UnitDefs.Archer, CombatStance.NoAttack);
        sim.SpawnUnit(7, 3, 1, UnitDefs.Archer, CombatStance.NoAttack);
        sim.SpawnUnit(7, 4, 1, UnitDefs.Archer, CombatStance.NoAttack);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>固定场景下同时存在的最大弹道数，用来反推一次齐射的箭数。</summary>
    private static int 最大同时弹道(long garrison)
    {
        var sim = new GameSim(new NavGrid(32, 32), 700 + (int)garrison, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 2000);
        sim.AddResource(0, GameSim.ResourceStone, 2000);
        long tc = sim.IssuePlaceBuilding(BuildingTypes.TownCenter, 2, 2, 0);
        建筑系统.Complete(sim.World, tc);
        for (long index = 0; index < garrison; index++)
        {
            long unit = sim.SpawnUnit(12 + (int)index, 30, 0, UnitDefs.Swordsman);
            sim.IssueGarrison(unit, tc);
        }
        sim.SpawnUnit(7, 2, 1, UnitDefs.Archer, CombatStance.NoAttack);
        int max = 0;
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
            int current = 0;
            foreach (long id in sim.World.Entities())
            {
                if (sim.World.IsAlive(id) && sim.World.HasComponent(id, SimComponents.Projectile))
                {
                    current += 1;
                }
            }
            if (current > max)
            {
                max = current;
            }
        }
        return max;
    }
}
