using System;
using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 水上玩法竖切自测：群岛地图与鱼群、陆/水通行域、码头临水放置、
/// 渔船往返采集与战船水面作战。
/// </summary>
public static class WaterSelfTest
{
    private const long Seed = 20261127;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckIslandsMap(failures);
        CheckDomainTraversal(failures);
        CheckDockPlacement(failures);
        CheckFishTrapPlacement(failures);
        CheckFishTrapBuildAndGather(failures);
        CheckFishTrapDeterminism(failures);
        CheckFishingShip(failures);
        CheckWarshipCombat(failures);
        CheckShipProduction(failures);
        CheckShipUpgrade(failures);
        CheckFireShipCounter(failures);
        CheckDemolitionShip(failures);
        CheckDemolitionSpatialQuery(failures);
        CheckShipDeterminism(failures);
        CheckCannonGalleonProduction(failures);
        CheckGeneratedIslandsMatch(failures);
        failures.AddRange(TransportSelfTest.Run());
        return failures;
    }

    private static TerrainGrid ShoreTerrain(int width, int height, int waterFromX)
    {
        TerrainGrid terrain = TerrainGrid.Flat(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = waterFromX; x < width; x++)
            {
                terrain.Set(x, y, TerrainGrid.TypeWater, 0);
            }
        }
        return terrain;
    }

    private static NavGrid ShoreNav(int width, int height, int waterFromX)
    {
        var nav = new NavGrid(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = waterFromX; x < width; x++)
            {
                nav.SetBlocked(x, y, true);
            }
        }
        return nav;
    }

    private static int CellX(SimWorld world, long id) =>
        (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));

    private static void CheckIslandsMap(List<string> failures)
    {
        MapData first = MapGenerator.Generate(MapType.Islands, Seed, 2);
        MapData second = MapGenerator.Generate(MapType.Islands, Seed, 2);
        Expect(failures, first.Checksum() == second.Checksum(), "islands same seed same checksum");
        Expect(failures, first.ToJson() == second.ToJson(), "islands same seed same json");

        int waterCells = 0;
        int landCells = 0;
        for (int y = 0; y < first.Height; y++)
        {
            for (int x = 0; x < first.Width; x++)
            {
                if (first.Terrain.IsWater(x, y))
                {
                    waterCells += 1;
                }
                else
                {
                    landCells += 1;
                }
                if (first.Terrain.IsWater(x, y))
                {
                    Expect(failures, first.Nav.IsTerrainBlocked(x, y), "islands water is nav blocked for land");
                }
            }
        }
        Expect(failures, waterCells > landCells, "islands map is mostly water");
        Expect(failures, landCells > 0, "islands map carves land");

        int fish = 0;
        foreach (ResourcePoint point in first.Resources)
        {
            if (point.Type == GameSim.ResourceFood && first.Terrain.IsWater(point.X, point.Y))
            {
                fish += 1;
            }
        }
        Expect(failures, fish > 0, "islands map places fish on water");

        foreach (PlayerStart start in first.Starts)
        {
            Expect(
                failures,
                BuildingSystem.CanPlace(first.Nav, first.Terrain, BuildingTypes.TownCenter, start.X, start.Y),
                $"islands start {start.Team} can place town center");
        }
    }

    private static void CheckDomainTraversal(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        Expect(failures, terrain.CanTraverse(6, 4, 7, 4, MovementDomain.Land), "land step on land");
        Expect(failures, !terrain.CanTraverse(7, 4, 8, 4, MovementDomain.Land), "land cannot enter water");
        Expect(failures, terrain.CanTraverse(9, 4, 10, 4, MovementDomain.Water), "water step on water");
        Expect(failures, !terrain.CanTraverse(8, 4, 7, 4, MovementDomain.Water), "water cannot enter land");

        NavGrid nav = ShoreNav(16, 8, 8);
        var landField = new FlowField(nav, terrain, MovementDomain.Land);
        Expect(failures, landField.Compute(nav, 15, 4) == false, "land field rejects water goal");
        var waterField = new FlowField(nav, terrain, MovementDomain.Water);
        Expect(failures, waterField.Compute(nav, 15, 4) && waterField.Reachable(9, 4),
            "water field reaches across water");
        Expect(failures, !waterField.Reachable(2, 4), "water field cannot reach land");
    }

    private static void CheckDockPlacement(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        Expect(failures,
            BuildingSystem.CanPlace(nav, terrain, BuildingTypes.Dock, 5, 3),
            "dock placed on shore next to water");
        Expect(failures,
            !BuildingSystem.CanPlace(nav, terrain, BuildingTypes.Dock, 1, 3),
            "dock rejected away from water");
        Expect(failures,
            !BuildingSystem.CanPlace(nav, terrain, BuildingTypes.Dock, 9, 3),
            "dock rejected on water");
    }

    private static void CheckFishTrapPlacement(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        Expect(failures,
            BuildingSystem.CanPlace(nav, terrain, BuildingTypes.FishTrap, 10, 4),
            "fish trap can be placed on water");
        Expect(failures,
            !BuildingSystem.CanPlace(nav, terrain, BuildingTypes.FishTrap, 4, 4),
            "fish trap rejected on land");
        Expect(failures,
            !BuildingSystem.CanPlace(nav, terrain, BuildingTypes.Farm, 10, 4),
            "farm rejected on water");
        Expect(failures, BuildingTypes.Cost(BuildingTypes.FishTrap).Wood == 100,
            "fish trap costs wood");
        Expect(failures, BuildingTypes.MaxHp(BuildingTypes.FishTrap) > 0,
            "fish trap has health");
    }

    private static void CheckFishTrapBuildAndGather(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        var sim = new GameSim(nav, Seed + 20, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 1000);
        }
        long dock = sim.SpawnDock(5, 3, 0);
        Expect(failures, dock >= 0, "dock spawned for fish trap test");
        long foundation = sim.IssuePlaceBuilding(BuildingTypes.FishTrap, 10, 4, 0);
        Expect(failures, foundation >= 0, "fish trap foundation placed on water");
        long ship = sim.SpawnFishingShip(9, 4, 0, 0.12, 10, 1.0);
        Expect(failures, ship >= 0, "fishing ship spawned for fish trap test");
        sim.IssueConstruct(ship, foundation);
        AdvanceTicks(sim, (int)BuildingTypes.BuildTicks(BuildingTypes.FishTrap) + 20);
        long state = sim.World.GetValue(
            foundation, SimComponents.Building, SimComponents.State);
        Expect(failures, state == BuildingSystem.StateComplete,
            "fishing ship completes the fish trap");
        Expect(failures, sim.World.HasComponent(foundation, SimComponents.ResourceNode),
            "completed fish trap carries a food node");
        Expect(failures,
            sim.World.GetValue(foundation, SimComponents.ResourceNode, SimComponents.Subtype)
                == ResourceSubtype.Fish,
            "fish trap node uses the fish subtype");
        Expect(failures,
            sim.World.GetValue(foundation, SimComponents.ResourceNode, SimComponents.Remaining)
                == BuildingTypes.FishTrapFoodAmount,
            "fish trap node starts with a full food amount");

        sim.IssueGather(ship, foundation, dock);
        AdvanceTicks(sim, 260);
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) > 0,
            "fishing ship gathers food from the fish trap");
    }

    private static void CheckFishTrapDeterminism(List<string> failures)
    {
        Expect(failures, FishTrapRunChecksum() == FishTrapRunChecksum(),
            "fish trap build and gather run is deterministic");
        Expect(failures, FishTrapRunChecksum() != 0, "fish trap checksum is populated");
    }

    private static long FishTrapRunChecksum()
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        var sim = new GameSim(nav, Seed + 21, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 1000);
        }
        long dock = sim.SpawnDock(5, 3, 0);
        long trap = sim.IssuePlaceBuilding(BuildingTypes.FishTrap, 10, 4, 0);
        long ship = sim.SpawnFishingShip(9, 4, 0, 0.12, 10, 1.0);
        if (dock >= 0 && trap >= 0 && ship >= 0)
        {
            sim.IssueConstruct(ship, trap);
            AdvanceTicks(sim, (int)BuildingTypes.BuildTicks(BuildingTypes.FishTrap) + 20);
            sim.IssueGather(ship, trap, dock);
            AdvanceTicks(sim, 120);
        }
        return sim.Checksum();
    }

    private static void CheckFishingShip(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        var sim = new GameSim(nav, Seed, 2, 6, null, terrain);
        sim.AddResource(0, GameSim.ResourceFood, 0);
        long dock = sim.SpawnDock(5, 3, 0);
        Expect(failures, dock >= 0, "dock spawned on shore");
        long fish = sim.SpawnResourceNode(10, 4, GameSim.ResourceFood, 300);
        long ship = sim.SpawnFishingShip(9, 4, 0, 0.12, 10, 1.0);
        Expect(failures, ship >= 0, "fishing ship spawned");
        sim.IssueGather(ship, fish, dock);
        for (int tick = 0; tick < 260; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) > 0, "fishing ship delivers food to dock");
        Expect(failures, CellX(sim.World, ship) >= 8, "fishing ship stays on water");
    }

    private static void CheckWarshipCombat(List<string> failures)
    {
        TerrainGrid terrain = TerrainGrid.Flat(16, 8, TerrainGrid.TypeWater);
        var nav = new NavGrid(16, 8);
        var sim = new GameSim(nav, Seed + 5, 2, 6, null, terrain);
        long attacker = sim.SpawnWarship(4, 4, 0);
        long defender = sim.SpawnWarship(9, 4, 1);
        Expect(failures, attacker >= 0 && defender >= 0, "warships spawned on water");
        long maxHp = sim.World.GetValue(defender, SimComponents.Health, SimComponents.MaxHp);
        sim.IssueAttack(attacker, defender);
        for (int tick = 0; tick < 30; tick++)
        {
            sim.SimulateTick();
        }
        long hp = sim.World.IsAlive(defender)
            ? sim.World.GetValue(defender, SimComponents.Health, SimComponents.Hp)
            : 0;
        Expect(failures, hp < maxHp, "warship damages enemy ship on water");
    }

    private static long Hp(SimWorld world, long id) =>
        world.IsAlive(id)
            ? world.GetValue(id, SimComponents.Health, SimComponents.Hp)
            : 0;

    private static long MaxHp(SimWorld world, long id) =>
        world.GetValue(id, SimComponents.Health, SimComponents.MaxHp);

    private static long UnitTypeOf(SimWorld world, long id) =>
        world.IsAlive(id) ? world.GetValue(id, SimComponents.Combat, SimComponents.UnitType) : -1;

    private static bool HasType(SimWorld world, long team, long unitType)
    {
        foreach (long id in world.Entities())
        {
            if (world.IsAlive(id)
                && world.HasComponent(id, SimComponents.Combat)
                && world.GetValue(id, SimComponents.Team, SimComponents.TeamId) == team
                && world.GetValue(id, SimComponents.Combat, SimComponents.UnitType) == unitType)
            {
                return true;
            }
        }
        return false;
    }

    private static bool AllCombatUnitsOnWater(SimWorld world)
    {
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Combat))
            {
                continue;
            }
            if (Traversal.DomainOf(world, id) != MovementDomain.Water)
            {
                return false;
            }
        }
        return true;
    }

    private static void CheckShipProduction(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(16, 8, 8);
        NavGrid nav = ShoreNav(16, 8, 8);
        var sim = new GameSim(nav, Seed + 7, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 3000);
        }
        sim.AddPopulationCap(0, 30);
        long dock = sim.SpawnDock(5, 3, 0);
        Expect(failures, dock >= 0, "dock spawned for ship production");
        Expect(failures, sim.Train(dock, UnitDefs.FireShip), "dock queues fire ship");
        Expect(failures, sim.Train(dock, UnitDefs.DemolitionShip), "dock queues demolition ship");
        int ticks = (int)(UnitCatalog.Ticks(UnitDefs.FireShip)
            + UnitCatalog.Ticks(UnitDefs.DemolitionShip) + 5);
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, HasType(sim.World, 0, UnitDefs.FireShip), "fire ship spawned from dock");
        Expect(failures, HasType(sim.World, 0, UnitDefs.DemolitionShip), "demolition ship spawned from dock");
        Expect(failures, AllCombatUnitsOnWater(sim.World), "new warships stay on water domain");
    }

    private static void CheckShipUpgrade(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(24, 12, 12);
        NavGrid nav = ShoreNav(24, 12, 12);
        var sim = new GameSim(nav, Seed + 12, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.AddPopulationCap(0, 30);
        long dock = sim.SpawnDock(9, 4, 0);
        long warship = sim.SpawnWarship(13, 4, 0);
        long fire = sim.SpawnFireShip(14, 4, 0);
        long demolition = sim.SpawnDemolitionShip(15, 4, 0);
        Expect(failures, dock >= 0 && warship >= 0 && fire >= 0 && demolition >= 0,
            "dock and three ships spawned for upgrade test");

        sim.Progress(0).Age = TechCatalog.AgeImperial;
        Expect(failures, !sim.Research(0, TechCatalog.TechNavalHullUpgrade2),
            "second naval upgrade requires the first");

        sim.Progress(0).Age = TechCatalog.AgeCastle;
        Expect(failures, sim.Research(0, TechCatalog.TechNavalHullUpgrade1),
            "first naval upgrade starts at dock");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechNavalHullUpgrade1) + 1);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechNavalHullUpgrade1),
            "first naval upgrade completes");
        Expect(failures, UnitTypeOf(sim.World, warship) == UnitDefs.WarGalley,
            "warship upgrades to war galley");
        Expect(failures, UnitTypeOf(sim.World, fire) == UnitDefs.FastFireShip,
            "fire ship upgrades to fast fire ship");
        Expect(failures, UnitTypeOf(sim.World, demolition) == UnitDefs.DemolitionShipUpgraded,
            "demolition raft upgrades to demolition ship");

        long newWarship = sim.SpawnWarship(16, 4, 0);
        Expect(failures, newWarship >= 0 && UnitTypeOf(sim.World, newWarship) == UnitDefs.WarGalley,
            "newly built warship spawns at current level");

        sim.Progress(0).Age = TechCatalog.AgeImperial;
        Expect(failures, sim.Research(0, TechCatalog.TechNavalHullUpgrade2),
            "second naval upgrade starts at dock");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechNavalHullUpgrade2) + 1);
        Expect(failures, UnitTypeOf(sim.World, warship) == UnitDefs.Galleon,
            "war galley upgrades to galleon");
        Expect(failures, UnitTypeOf(sim.World, demolition) == UnitDefs.HeavyDemolitionShip,
            "demolition ship upgrades to heavy demolition ship");
        Expect(failures, UnitTypeOf(sim.World, fire) == UnitDefs.FastFireShip,
            "fast fire ship stays at the top fire tier");
    }

    private static void CheckFireShipCounter(List<string> failures)
    {
        TerrainGrid terrain = TerrainGrid.Flat(16, 8, TerrainGrid.TypeWater);
        var nav = new NavGrid(16, 8);
        var sim = new GameSim(nav, Seed + 8, 2, 6, null, terrain);
        long fire = sim.SpawnFireShip(4, 4, 0);
        long warship = sim.SpawnWarship(5, 4, 1);
        Expect(failures, fire >= 0 && warship >= 0, "fire ship and warship spawned on water");
        long shipMax = MaxHp(sim.World, warship);
        sim.IssueAttack(fire, warship);
        for (int tick = 0; tick < 4; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, Hp(sim.World, warship) <= shipMax - 30,
            "fire ship deals bonus damage to ship armor class");
    }

    private static void CheckDemolitionShip(List<string> failures)
    {
        TerrainGrid terrain = TerrainGrid.Flat(16, 8, TerrainGrid.TypeWater);
        var nav = new NavGrid(16, 8);
        var sim = new GameSim(nav, Seed + 9, 2, 6, null, terrain);
        long demolition = sim.SpawnDemolitionShip(4, 4, 0);
        long firstWarship = sim.SpawnWarship(5, 4, 1);
        long secondWarship = sim.SpawnWarship(6, 4, 1);
        Expect(
            failures,
            demolition >= 0 && firstWarship >= 0 && secondWarship >= 0,
            "demolition ship and escorts spawned on water");
        sim.IssueAttack(demolition, firstWarship);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.World.IsAlive(demolition), "demolition ship self-destructs on attack");
        Expect(failures, !sim.World.IsAlive(firstWarship) && !sim.World.IsAlive(secondWarship),
            "demolition splash sinks nearby enemy ships");
    }

    private static void CheckDemolitionSpatialQuery(List<string> failures)
    {
        TerrainGrid terrain = TerrainGrid.Flat(64, 64, TerrainGrid.TypeWater);
        var nav = new NavGrid(64, 64);
        var sim = new GameSim(nav, Seed + 11, 2, 6, null, terrain);
        long demolition = sim.SpawnDemolitionShip(4, 4, 0);
        long nearWarship = sim.SpawnWarship(5, 4, 1);
        for (int index = 0; index < 400; index++)
        {
            sim.SpawnWarship(36 + index % 24, 36 + index / 24, 1);
        }
        sim.IssueAttack(demolition, nearWarship);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.World.IsAlive(demolition), "demolition self-destructs amid a sparse crowd");
        Expect(failures, !sim.World.IsAlive(nearWarship), "demolition still sinks the adjacent warship");
        Expect(failures,
            CombatSystem.LastDetonationCandidates < sim.World.Entities().Length / 4,
            "demolition query only scans the spatial-hash neighbourhood");
    }

    private static void CheckShipDeterminism(List<string> failures)
    {
        Expect(failures, ShipRunChecksum() == ShipRunChecksum(), "ship combat run is deterministic");
        Expect(failures, ShipRunChecksum() != 0, "ship combat checksum is populated");
    }

    private static long ShipRunChecksum()
    {
        TerrainGrid terrain = TerrainGrid.Flat(16, 8, TerrainGrid.TypeWater);
        var nav = new NavGrid(16, 8);
        var sim = new GameSim(nav, Seed + 10, 2, 6, null, terrain);
        long fire = sim.SpawnFireShip(3, 4, 0);
        long warship = sim.SpawnWarship(9, 4, 1);
        long demolition = sim.SpawnDemolitionShip(5, 4, 0);
        sim.IssueAttack(fire, warship);
        sim.IssueAttack(demolition, warship);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        return sim.Checksum();
    }

    private static void CheckCannonGalleonProduction(List<string> failures)
    {
        TerrainGrid terrain = ShoreTerrain(24, 12, 12);
        NavGrid nav = ShoreNav(24, 12, 12);
        var sim = new GameSim(nav, Seed + 9, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.AddPopulationCap(0, 30);
        sim.Progress(0).Age = TechCatalog.AgeImperial;
        long university = sim.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.University);
        long dock = sim.SpawnDock(9, 4, 0);
        Expect(failures, university >= 0 && dock >= 0, "university and dock placed for cannon galleon test");
        Expect(failures, !sim.CanTrain(dock, 0, UnitDefs.CannonGalleon),
            "cannon galleon locked before chemistry");

        Expect(failures, sim.Research(0, TechCatalog.TechChemistry), "chemistry research starts for cannon galleon");
        AdvanceTicks(sim, 130);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechChemistry), "chemistry completes for cannon galleon");
        Expect(failures, sim.Train(dock, UnitDefs.CannonGalleon), "cannon galleon training accepted");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.CannonGalleon) + 1);

        long galleon = -1;
        foreach (long id in sim.World.Entities())
        {
            if (sim.World.IsAlive(id)
                && sim.World.HasComponent(id, SimComponents.Combat)
                && sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType)
                    == UnitDefs.CannonGalleon)
            {
                galleon = id;
                break;
            }
        }
        Expect(failures, galleon >= 0, "cannon galleon spawns from dock");
        Expect(failures,
            galleon >= 0 && sim.World.HasComponent(galleon, SimComponents.Domain),
            "cannon galleon carries water domain");
        Expect(failures,
            galleon >= 0
                && sim.World.GetValue(galleon, SimComponents.Domain, SimComponents.DomainId)
                    == MovementDomain.Water,
            "cannon galleon moves on water");
        Expect(failures, galleon >= 0 && CellX(sim.World, galleon) >= 12,
            "cannon galleon spawns on water cells");
    }

    private static void CheckGeneratedIslandsMatch(List<string> failures)
    {
        MapData map = MapGenerator.Generate(MapType.Islands, Seed, 2);
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed, 2);
        int townCenters = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType)
                == BuildingTypes.TownCenter)
            {
                townCenters += 1;
            }
        }
        Expect(failures, townCenters == 2, "generated islands match places town centers");
    }
}
