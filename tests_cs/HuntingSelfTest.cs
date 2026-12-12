using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 陆地自然资源与狩猎竖切自测：地图子类型与动物成簇、击杀转尸体、
/// 尸体可采集并腐烂消失、gaia 不参与自动索敌、全流程确定性。
/// </summary>
public static class HuntingSelfTest
{
    private const long Seed = 20261127;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckMapSubtypes(failures);
        CheckKillBecomesCorpse(failures);
        CheckCorpseGather(failures);
        CheckCorpseRot(failures);
        CheckGaiaNotAutoTargeted(failures);
        CheckDriveSheepToTownCenter(failures);
        CheckDriveOwnership(failures);
        CheckLureBoar(failures);
        CheckBoarRetaliates(failures);
        CheckWolfActivelyAttacks(failures);
        CheckWolfRetaliatedByUnit(failures);
        CheckTownCenterShootsWolf(failures);
        CheckWolfIgnoresBuildings(failures);
        CheckWolfKillBecomesCorpse(failures);
        CheckWolfMapSymmetry(failures);
        检查鹿受击逃跑(failures);
        检查鹿冷静后可驱赶(failures);
        CheckCorpseStopsMoving(failures);
        CheckDriveDeterminism(failures);
        CheckDeterminism(failures);
        return failures;
    }

    private static void CheckMapSubtypes(List<string> failures)
    {
        MapData map = new ArabiaMapGenerator(64, 64).Generate(Seed, 2);
        var subtypes = new HashSet<long>();
        foreach (ResourcePoint point in map.Resources)
        {
            subtypes.Add(point.Subtype);
        }
        Expect(failures, subtypes.Contains(ResourceSubtype.Tree), "map has tree nodes");
        Expect(failures, subtypes.Contains(ResourceSubtype.BerryBush), "map has berry bushes");
        Expect(failures, subtypes.Contains(ResourceSubtype.GoldMine), "map has gold mines");
        Expect(failures, subtypes.Contains(ResourceSubtype.StoneMine), "map has stone mines");

        var species = new HashSet<long>();
        foreach (AnimalSpawn animal in map.Animals)
        {
            species.Add(animal.Species);
        }
        Expect(failures, species.Contains(AnimalSpecies.Sheep), "map has sheep herds");
        Expect(failures, species.Contains(AnimalSpecies.Wolf), "map has hostile wolf packs");
        Expect(failures, map.Animals.Count > 0, "map places hunting animals");
    }

    private static void CheckKillBecomesCorpse(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), Seed, 2);
        long animal = sim.SpawnHuntingAnimal(5, 5, AnimalSpecies.Sheep);
        Expect(failures, animal >= 0, "sheep spawned");
        long hunter = sim.SpawnUnit(4, 5, 0, 100, 20, 1.0, 1.0, 0.2);
        sim.IssueAttack(hunter, animal);
        Run(sim, 12);

        Expect(failures, sim.World.IsAlive(animal), "corpse keeps the animal entity id");
        Expect(failures, !sim.World.HasComponent(animal, SimComponents.HuntingAnimal), "animal component removed");
        Expect(failures, sim.World.HasComponent(animal, SimComponents.ResourceNode), "animal becomes resource node");
        Expect(failures, !sim.World.HasComponent(animal, SimComponents.Health), "corpse is no longer attackable");
        Expect(
            failures,
            sim.World.GetValue(animal, SimComponents.ResourceNode, SimComponents.Subtype) == ResourceSubtype.Corpse,
            "corpse carries corpse subtype");
        Expect(
            failures,
            sim.World.GetValue(animal, SimComponents.ResourceNode, SimComponents.NodeType) == GameSim.ResourceFood,
            "corpse yields food");
        Expect(
            failures,
            sim.World.GetValue(animal, SimComponents.ResourceNode, SimComponents.Remaining) == AnimalSpecies.Meat(AnimalSpecies.Sheep),
            "corpse keeps species meat amount");
    }

    private static void CheckCorpseGather(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), Seed, 2);
        long animal = sim.SpawnHuntingAnimal(6, 5, AnimalSpecies.Deer);
        long hunter = sim.SpawnUnit(5, 5, 0, 100, 40, 1.0, 1.0, 0.2);
        sim.IssueAttack(hunter, animal);
        Run(sim, 12);
        long drop = sim.SpawnDropSite(5, 8, 0b1111);
        long villager = sim.生成村民(5, 6, 0, 0.3, 10, 1.0);
        Run(sim, 2);
        sim.IssueGather(villager, animal, drop);
        Run(sim, 120);
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) > 0, "villager gathers food from corpse");
    }

    private static void CheckCorpseRot(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), Seed, 2);
        long animal = sim.SpawnHuntingAnimal(5, 5, AnimalSpecies.Boar);
        long killer = sim.SpawnUnit(4, 5, 0, 100, 100, 1.0, 1.0, 0.2);
        sim.IssueAttack(killer, animal);
        Run(sim, 12);
        Expect(failures, sim.World.HasComponent(animal, SimComponents.Corpse), "boar leaves a corpse");
        if (sim.World.IsAlive(animal))
        {
            sim.World.SetValue(animal, SimComponents.Corpse, SimComponents.RotTicks, 3);
        }
        Run(sim, 6);
        Expect(failures, !sim.World.IsAlive(animal), "rotted corpse disappears");
    }

    private static void CheckDriveSheepToTownCenter(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        long townCenter = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long villager = sim.生成村民(16, 12, 0, 0.3, 10, 1.0);
        long sheep = sim.SpawnHuntingAnimal(20, 12, AnimalSpecies.Sheep);
        long startX = sim.World.GetValue(sheep, SimComponents.Position, SimComponents.X);
        sim.IssueDrive(villager, sheep, -1, -1);
        Run(sim, 40);
        Expect(failures, townCenter >= 0, "town center for drive test");
        Expect(
            failures,
            sim.World.GetValue(sheep, SimComponents.Position, SimComponents.X) < startX,
            "herded sheep moves toward town center");
        Expect(
            failures,
            sim.World.GetValue(sheep, SimComponents.Beast, SimComponents.HerdOwner) == 1,
            "first player claims the herd");
        Run(sim, 360);
        long gathered = sim.Resource(0, GameSim.ResourceFood);
        Expect(failures, gathered > 0, "driven sheep is auto-gathered");
        Expect(
            failures,
            gathered <= AnimalSpecies.Meat(AnimalSpecies.Sheep),
            "live animal never yields more food than its meat");
    }

    private static void CheckDriveOwnership(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        long villagerA = sim.生成村民(16, 12, 0, 0.3, 10, 1.0);
        long villagerB = sim.生成村民(15, 15, 1, 0.3, 10, 1.0);
        long sheep = sim.SpawnHuntingAnimal(20, 12, AnimalSpecies.Sheep);
        sim.IssueDrive(villagerA, sheep, -1, -1);
        sim.IssueDrive(villagerB, sheep, -1, -1);
        Expect(
            failures,
            sim.World.GetValue(sheep, SimComponents.Beast, SimComponents.HerdOwner) == 1,
            "second player cannot steal an owned herd");
    }

    private static void CheckLureBoar(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long villager = sim.生成村民(16, 12, 0, 0.3, 10, 1.0);
        long boar = sim.SpawnHuntingAnimal(19, 12, AnimalSpecies.Boar);
        long startX = sim.World.GetValue(boar, SimComponents.Position, SimComponents.X);
        sim.IssueDrive(villager, boar, -1, -1);
        Run(sim, 60);

        Expect(
            failures,
            sim.World.GetValue(boar, SimComponents.Beast, SimComponents.BeastRoused) == 1,
            "lured boar is roused");
        Expect(
            failures,
            sim.World.GetValue(boar, SimComponents.Beast, SimComponents.HerdOwner) == 1,
            "luring player claims the boar");
        Expect(
            failures,
            sim.World.GetValue(boar, SimComponents.Position, SimComponents.X) < startX,
            "lured boar follows the villager toward town center");
    }

    private static void CheckBoarRetaliates(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 20), Seed, 2);
        long boar = sim.SpawnHuntingAnimal(10, 10, AnimalSpecies.Boar);
        long hunter = sim.SpawnUnit(9, 10, 0, 200, 1, 1.0, 1.0, 0.2);
        sim.IssueAttack(hunter, boar);
        Run(sim, 20);
        long hp = sim.World.GetValue(hunter, SimComponents.Health, SimComponents.Hp);
        Expect(failures, hp < 200, "provoked boar fights back");
    }

    private static void CheckWolfActivelyAttacks(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 20), Seed, 2);
        long wolf = sim.SpawnHuntingAnimal(10, 10, AnimalSpecies.Wolf);
        long target = sim.SpawnUnit(13, 10, 0, 100, 0, 1.0, 1.0, 0.2);
        long startHp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        Run(sim, 40);
        long hp = sim.World.GetValue(target, SimComponents.Health, SimComponents.Hp);
        Expect(failures, hp < startHp, "wolf attacks a nearby unit without being provoked");
        Expect(
            failures,
            sim.World.GetValue(wolf, SimComponents.Beast, SimComponents.BeastRoused) == 1,
            "wolf becomes roused on its own");
    }

    private static void CheckWolfRetaliatedByUnit(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 20), Seed, 2);
        long wolf = sim.SpawnHuntingAnimal(10, 10, AnimalSpecies.Wolf);
        long soldier = sim.SpawnUnit(9, 10, 0, 200, 10, 1.0, 1.0, 0.2);
        long wolfMaxHp = sim.World.GetValue(wolf, SimComponents.Health, SimComponents.MaxHp);
        Run(sim, 40);
        long wolfHp = sim.World.GetValue(wolf, SimComponents.Health, SimComponents.Hp);
        Expect(failures, sim.World.IsAlive(soldier), "soldier survives the wolf fight");
        Expect(failures, wolfHp < wolfMaxHp, "unit automatically retaliates against a hostile wolf");
    }

    private static void CheckTownCenterShootsWolf(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long wolf = sim.SpawnHuntingAnimal(9, 6, AnimalSpecies.Wolf);
        long wolfMaxHp = sim.World.GetValue(wolf, SimComponents.Health, SimComponents.MaxHp);
        Run(sim, 60);
        long wolfHp = sim.World.GetValue(wolf, SimComponents.Health, SimComponents.Hp);
        Expect(failures, wolfHp < wolfMaxHp, "town center auto-fires at a hostile wolf in range");
    }

    private static void CheckWolfIgnoresBuildings(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 20), Seed, 2);
        sim.SpawnCompletedBuilding(10, 9, 0, BuildingTypes.House);
        long wolf = sim.SpawnHuntingAnimal(12, 10, AnimalSpecies.Wolf);
        long hpBefore = sim.World.GetValue(wolf, SimComponents.Health, SimComponents.Hp);
        Run(sim, 40);
        Expect(
            failures,
            !sim.World.HasComponent(wolf, SimComponents.AttackTarget)
            && sim.World.GetValue(wolf, SimComponents.Health, SimComponents.Hp) == hpBefore,
            "wolf does not wander off to chew on buildings");
    }

    private static void CheckWolfKillBecomesCorpse(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 20), Seed, 2);
        long wolf = sim.SpawnHuntingAnimal(10, 10, AnimalSpecies.Wolf);
        long hunter = sim.SpawnUnit(9, 10, 0, 500, 500, 1.0, 1.0, 0.2);
        sim.IssueAttack(hunter, wolf);
        Run(sim, 20);
        Expect(failures, sim.World.IsAlive(wolf), "slain wolf leaves a corpse entity");
        Expect(
            failures,
            sim.World.GetValue(wolf, SimComponents.ResourceNode, SimComponents.Subtype) == ResourceSubtype.Corpse,
            "wolf corpse is gather-able food");
        Expect(
            failures,
            sim.World.GetValue(wolf, SimComponents.ResourceNode, SimComponents.Remaining) == AnimalSpecies.Meat(AnimalSpecies.Wolf),
            "wolf corpse carries wolf meat");
    }

    private static void CheckWolfMapSymmetry(List<string> failures)
    {
        MapData map = new ArabiaMapGenerator(64, 64).Generate(Seed, 2);
        var wolves = new List<AnimalSpawn>();
        foreach (AnimalSpawn animal in map.Animals)
        {
            if (animal.Species == AnimalSpecies.Wolf)
            {
                wolves.Add(animal);
            }
        }
        Expect(failures, wolves.Count >= 2, "standard map places a wolf pack");
        Expect(failures, wolves.Count % 2 == 0, "wolf pack is mirrored per player");
        int mirroredPairs = 0;
        foreach (AnimalSpawn wolf in wolves)
        {
            int mirrorX = map.Width - 1 - wolf.X;
            foreach (AnimalSpawn other in wolves)
            {
                if (other != wolf && other.X == mirrorX && other.Y == wolf.Y)
                {
                    mirroredPairs++;
                    break;
                }
            }
        }
        Expect(failures, mirroredPairs == wolves.Count, "each wolf has a mirrored counterpart");

        MapData first = new ArabiaMapGenerator(64, 64).Generate(Seed, 2);
        MapData second = new ArabiaMapGenerator(64, 64).Generate(Seed, 2);
        Expect(failures, first.Checksum() == second.Checksum(), "wolf map is deterministic");
    }

    private static void 检查鹿受击逃跑(List<string> failures)
    {
        long 第一次校验和 = 运行鹿逃跑场景();
        long 第二次校验和 = 运行鹿逃跑场景();
        Expect(failures, 第一次校验和 == 第二次校验和, "deer flee scenario is deterministic");

        var 模拟 = new GameSim(new NavGrid(32, 24), Seed, 2);
        long 鹿 = 模拟.SpawnHuntingAnimal(10, 12, AnimalSpecies.Deer);
        long 猎人 = 模拟.SpawnUnit(9, 12, 0, 50, 1, 1.0, 1.0, 0.2);
        long 起始X = WorldX(模拟, 鹿);
        模拟.IssueAttack(猎人, 鹿);
        Run(模拟, 10);
        Expect(
            failures,
            模拟.World.GetValue(鹿, SimComponents.Beast, SimComponents.BeastFleeTicks) > 0,
            "deer keeps fleeing after being hit");
        Expect(failures, WorldX(模拟, 鹿) > 起始X, "hit deer runs away from the attacker");
    }

    private static long 运行鹿逃跑场景()
    {
        var 模拟 = new GameSim(new NavGrid(32, 24), Seed, 2);
        long 鹿 = 模拟.SpawnHuntingAnimal(16, 12, AnimalSpecies.Deer);
        long 猎人 = 模拟.SpawnUnit(15, 12, 0, 200, 1, 1.0, 1.0, 0.2);
        模拟.IssueAttack(猎人, 鹿);
        Run(模拟, 40);
        return 模拟.World.Checksum();
    }

    private static void 检查鹿冷静后可驱赶(List<string> failures)
    {
        var 模拟 = new GameSim(new NavGrid(40, 24), Seed, 2);
        模拟.SpawnCompletedBuilding(2, 10, 0, BuildingTypes.TownCenter);
        long 村民 = 模拟.生成村民(20, 12, 0, 0.3, 10, 1.0);
        long 鹿 = 模拟.SpawnHuntingAnimal(20, 12, AnimalSpecies.Deer);
        long 猎人 = 模拟.SpawnUnit(19, 12, 0, 50, 1, 1.0, 1.0, 0.2);
        模拟.IssueAttack(猎人, 鹿);
        Run(模拟, 3);
        模拟.World.Despawn(猎人);
        Run(模拟, 40);
        long 逃跑剩余 = 模拟.World.GetValue(鹿, SimComponents.Beast, SimComponents.BeastFleeTicks);
        Expect(failures, 逃跑剩余 == 0, "deer calms down after fleeing runs out");
        long 驱赶前X = WorldX(模拟, 鹿);
        模拟.IssueDrive(村民, 鹿, -1, -1);
        Run(模拟, 60);
        Expect(
            failures,
            WorldX(模拟, 鹿) < 驱赶前X,
            "villager can still drive the deer back after it calms down");
    }

    private static void CheckCorpseStopsMoving(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long villager = sim.生成村民(20, 12, 0, 0.3, 10, 1.0);
        long boar = sim.SpawnHuntingAnimal(24, 12, AnimalSpecies.Boar);
        sim.IssueDrive(villager, boar, -1, -1);
        Run(sim, 5);
        int cellX = (int)Fixed.ToInt(WorldX(sim, boar));
        int cellY = (int)Fixed.ToInt(WorldY(sim, boar));
        long killer = sim.SpawnUnit(cellX, cellY + 1, 0, 500, 500, 1.0, 1.0, 0.2);
        sim.IssueAttack(killer, boar);
        Run(sim, 8);
        Expect(
            failures,
            sim.World.HasComponent(boar, SimComponents.Corpse),
            "lured boar killed mid-chase leaves a corpse");
        long corpseX = WorldX(sim, boar);
        long corpseY = WorldY(sim, boar);
        Run(sim, 30);
        Expect(
            failures,
            WorldX(sim, boar) == corpseX && WorldY(sim, boar) == corpseY,
            "corpse does not keep moving after animal dies mid-drive");
    }

    private static long WorldX(GameSim sim, long id) =>
        sim.World.GetValue(id, SimComponents.Position, SimComponents.X);

    private static long WorldY(GameSim sim, long id) =>
        sim.World.GetValue(id, SimComponents.Position, SimComponents.Y);

    private static void CheckDriveDeterminism(List<string> failures)
    {
        long first = RunDriveScenario();
        long second = RunDriveScenario();
        Expect(failures, first == second, "animal drive scenario is deterministic");
    }

    private static long RunDriveScenario()
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long villager = sim.生成村民(16, 12, 0, 0.3, 10, 1.0);
        long sheep = sim.SpawnHuntingAnimal(20, 12, AnimalSpecies.Sheep);
        long boar = sim.SpawnHuntingAnimal(18, 16, AnimalSpecies.Boar);
        long lurer = sim.生成村民(15, 16, 0, 0.3, 10, 1.0);
        sim.IssueDrive(villager, sheep, -1, -1);
        sim.IssueDrive(lurer, boar, -1, -1);
        Run(sim, 150);
        return sim.World.Checksum();
    }

    private static void CheckGaiaNotAutoTargeted(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), Seed, 2);
        long animal = sim.SpawnHuntingAnimal(6, 5, AnimalSpecies.Sheep);
        sim.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.2);
        Run(sim, 40);
        long hp = sim.World.GetValue(animal, SimComponents.Health, SimComponents.Hp);
        long maxHp = sim.World.GetValue(animal, SimComponents.Health, SimComponents.MaxHp);
        Expect(failures, hp == maxHp, "gaia animals are not auto-acquired");
    }

    private static void CheckDeterminism(List<string> failures)
    {
        long first = RunScenario();
        long second = RunScenario();
        Expect(failures, first == second, "hunting scenario is deterministic");

        MapData mapFirst = new ArabiaMapGenerator(32, 32).Generate(Seed, 2);
        MapData mapSecond = new ArabiaMapGenerator(32, 32).Generate(Seed, 2);
        Expect(failures, mapFirst.Checksum() == mapSecond.Checksum(), "animal map checksum is deterministic");
        Expect(failures, mapFirst.ToJson() == mapSecond.ToJson(), "animal map json is deterministic");

        MapData restored = MapData.FromJson(mapFirst.ToJson());
        Expect(failures, restored.Checksum() == mapFirst.Checksum(), "animal map json roundtrip keeps checksum");
        Expect(failures, restored.Animals.Count == mapFirst.Animals.Count, "animal map json keeps animals");
    }

    private static long RunScenario()
    {
        var sim = new GameSim(new NavGrid(24, 24), Seed, 2);
        long sheep = sim.SpawnHuntingAnimal(8, 6, AnimalSpecies.Sheep);
        long deer = sim.SpawnHuntingAnimal(9, 9, AnimalSpecies.Deer);
        long hunter = sim.SpawnUnit(7, 6, 0, 100, 15, 1.0, 1.2, 0.3);
        sim.IssueAttack(hunter, sheep);
        Run(sim, 10);
        long drop = sim.SpawnDropSite(5, 10, 0b1111);
        long villager = sim.生成村民(5, 8, 0, 0.25, 8, 1.0);
        sim.IssueGather(villager, sheep, drop);
        Run(sim, 60);
        sim.IssueAttack(hunter, deer);
        Run(sim, 60);
        return sim.World.Checksum();
    }

    private static void Run(GameSim sim, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
    }
}
