using System.Collections.Generic;
using AoeSim;

using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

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
        CheckCorpseStopsMoving(failures);
        CheckDriveDeterminism(failures);
        CheckDeterminism(failures);
        return failures;
    }

    private static void CheckMapSubtypes(List<string> failures)
    {
        MapData map = new ArabiaMapGenerator(32, 32).Generate(Seed, 2);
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
        long villager = sim.SpawnVillager(5, 6, 0, 0.3, 10, 1.0);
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
        long villager = sim.SpawnVillager(16, 12, 0, 0.3, 10, 1.0);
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
        long villagerA = sim.SpawnVillager(16, 12, 0, 0.3, 10, 1.0);
        long villagerB = sim.SpawnVillager(15, 15, 1, 0.3, 10, 1.0);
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
        long villager = sim.SpawnVillager(16, 12, 0, 0.3, 10, 1.0);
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

    private static void CheckCorpseStopsMoving(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 24), Seed, 2);
        sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.TownCenter);
        long villager = sim.SpawnVillager(20, 12, 0, 0.3, 10, 1.0);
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
        long villager = sim.SpawnVillager(16, 12, 0, 0.3, 10, 1.0);
        long sheep = sim.SpawnHuntingAnimal(20, 12, AnimalSpecies.Sheep);
        long boar = sim.SpawnHuntingAnimal(18, 16, AnimalSpecies.Boar);
        long lurer = sim.SpawnVillager(15, 16, 0, 0.3, 10, 1.0);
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
        long villager = sim.SpawnVillager(5, 8, 0, 0.25, 8, 1.0);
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
