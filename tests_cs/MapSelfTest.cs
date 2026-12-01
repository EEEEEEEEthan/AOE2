using System.Collections.Generic;
using AoeSim;

using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

/// <summary>地图生成器的确定性、对称性、可建性与落地驱动自测。</summary>
public static class MapSelfTest
{
    private const int Size = 32;

    private const long Seed = 20261127;

    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckDeterminism(failures);
        CheckSymmetry(failures);
        CheckTerrainMatchesNav(failures);
        CheckStartsAndResources(failures);
        CheckJsonRoundtrip(failures);
        CheckSpawnedMatch(failures);
        CheckPlayerSettings(failures);
        CheckConfigurableMatch(failures);
        return failures;
    }

    private static MapData Generate(long seed = Seed, int players = 2) =>
        new ArabiaMapGenerator(Size, Size).Generate(seed, players);

    private static void CheckDeterminism(List<string> failures)
    {
        MapData first = Generate();
        MapData second = Generate();
        Expect(failures, first.Checksum() == second.Checksum(), "same seed same map checksum");
        Expect(failures, first.ToJson() == second.ToJson(), "same seed same map json");

        MapData other = Generate(Seed + 1);
        Expect(failures, first.Checksum() != other.Checksum(), "different seed different map");
    }

    private static void CheckSymmetry(List<string> failures)
    {
        MapData map = Generate();
        var cells = new HashSet<(long, int, int, long)>();
        foreach (ResourcePoint point in map.Resources)
        {
            cells.Add((point.Type, point.X, point.Y, point.Amount));
        }
        bool mirrored = map.Resources.Count > 0;
        foreach (ResourcePoint point in map.Resources)
        {
            int mirrorX = map.Width - 1 - point.X;
            mirrored &= cells.Contains((point.Type, mirrorX, point.Y, point.Amount));
        }
        Expect(failures, mirrored, "two player resources mirror across the map axis");

        var animalCells = new HashSet<(long, int, int)>();
        foreach (AnimalSpawn animal in map.Animals)
        {
            animalCells.Add((animal.Species, animal.X, animal.Y));
        }
        bool animalsMirrored = map.Animals.Count > 0;
        foreach (AnimalSpawn animal in map.Animals)
        {
            animalsMirrored &= animalCells.Contains((animal.Species, map.Width - 1 - animal.X, animal.Y));
        }
        Expect(failures, animalsMirrored, "two player animals mirror across the map axis");
        Expect(failures, map.Animals.Count > 0, "map generator places hunting animals");

        MapData four = Generate(Seed, 4);
        Expect(failures, four.Starts.Count == 4, "four player map has four starts");
    }

    private static void CheckTerrainMatchesNav(List<string> failures)
    {
        MapData map = Generate();
        bool matches = true;
        for (int y = 0; y < map.Height; y++)
        {
            for (int x = 0; x < map.Width; x++)
            {
                byte type = map.Terrain.TypeAt(x, y);
                bool impassable = type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff;
                matches &= !impassable || map.Nav.IsTerrainBlocked(x, y);
            }
        }
        Expect(failures, matches, "water and cliff cells are blocked in nav grid");
        Expect(failures, map.Nav.IsTerrainBlocked(0, 0), "map border is blocked");
    }

    private static void CheckStartsAndResources(List<string> failures)
    {
        MapData map = Generate();
        long townCenter = BuildingTypes.TownCenter;
        foreach (PlayerStart start in map.Starts)
        {
            Expect(
                failures,
                BuildingSystem.CanPlace(map.Nav, map.Terrain, townCenter, start.X, start.Y),
                $"start {start.Team} town center can be placed");
        }

        bool resourcesValid = true;
        foreach (ResourcePoint point in map.Resources)
        {
            byte type = map.Terrain.TypeAt(point.X, point.Y);
            bool onGround = type != TerrainGrid.TypeWater && type != TerrainGrid.TypeCliff;
            resourcesValid &= onGround;
            resourcesValid &= !map.Nav.IsTerrainBlocked(point.X, point.Y);
            resourcesValid &= !InsideTownCenter(map, point);
        }
        Expect(failures, resourcesValid, "all resource points sit on free buildable ground");
        Expect(failures, map.Resources.Count > 0, "map generator places resources");
    }

    private static bool InsideTownCenter(MapData map, ResourcePoint point)
    {
        foreach (PlayerStart start in map.Starts)
        {
            if (point.X >= start.X && point.X < start.X + BuildingTypes.SizeWidth(BuildingTypes.TownCenter)
                && point.Y >= start.Y && point.Y < start.Y + BuildingTypes.SizeHeight(BuildingTypes.TownCenter))
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckJsonRoundtrip(List<string> failures)
    {
        MapData original = Generate();
        MapData restored = MapData.FromJson(original.ToJson());
        Expect(failures, restored.Checksum() == original.Checksum(), "map json roundtrip keeps checksum");
        Expect(
            failures,
            restored.Resources.Count == original.Resources.Count,
            "map json roundtrip keeps resource points");
        Expect(
            failures,
            restored.Starts.Count == original.Starts.Count,
            "map json roundtrip keeps player starts");
    }

    private static void CheckSpawnedMatch(List<string> failures)
    {
        MapData map = Generate();
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed, 2);

        int townCenters = 0;
        int villagers = 0;
        int resourceNodes = 0;
        int animals = 0;
        bool allComplete = true;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id))
            {
                continue;
            }
            if (sim.World.HasComponent(id, SimComponents.Building))
            {
                if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType)
                    == BuildingTypes.TownCenter)
                {
                    townCenters += 1;
                    allComplete &= sim.World.GetValue(
                        id, SimComponents.Building, SimComponents.State) == BuildingSystem.StateComplete;
                }
            }
            if (sim.World.HasComponent(id, SimComponents.Gather))
            {
                villagers += 1;
            }
            if (sim.World.HasComponent(id, SimComponents.ResourceNode))
            {
                resourceNodes += 1;
            }
            if (sim.World.HasComponent(id, SimComponents.HuntingAnimal))
            {
                animals += 1;
            }
        }
        Expect(failures, townCenters == 2, "generated match places one town center per player");
        Expect(failures, allComplete, "starting town centers are complete");
        Expect(
            failures,
            villagers == 2 * MapSetup.StartingVillagers,
            "generated match places starting villagers");
        Expect(failures, resourceNodes == map.Resources.Count, "generated match spawns every resource point");
        Expect(failures, animals == map.Animals.Count, "generated match spawns every hunting animal");
        Expect(failures, sim.Grid.Width == Size && sim.Grid.Height == Size, "generated match uses map grid");
    }

    private static void CheckPlayerSettings(List<string> failures)
    {
        MapData baseMap = Generate();
        var players = new List<PlayerSetting>
        {
            new(0, 1, 777, 311, 42, 66),
            new(1, 0, 5, 6, 7, 8),
        };
        var map = new MapData(
            baseMap.Name, baseMap.Seed, baseMap.Terrain, baseMap.Nav,
            baseMap.Placements, baseMap.Resources, baseMap.Starts, baseMap.Animals, players);
        Expect(failures, map.HasPlayerSettings, "explicit player settings are marked recorded");
        Expect(failures, map.Players.Count == 2, "explicit player settings keep every player");

        MapData restored = MapData.FromJson(map.ToJson());
        Expect(failures, restored.Checksum() == map.Checksum(), "player settings survive json roundtrip");
        Expect(failures, restored.HasPlayerSettings, "restored map keeps player settings flag");
        PlayerSetting? woodPlayer = restored.PlayerSettingFor(0);
        Expect(
            failures,
            woodPlayer != null && woodPlayer.Civ == 1 && woodPlayer.Wood == 777,
            "player settings roundtrip civ and resources");

        GameSim custom = MapSetup.BuildGeneratedMatch(map, map.Seed, 2, map.CivIdsForMatch(2));
        Expect(failures, custom.Civ(0) == 1, "map civ applies to first player");
        Expect(failures, custom.Civ(1) == 0, "map civ applies to second player");
        Expect(failures, custom.Resource(0, GameSim.ResourceWood) == 777, "map wood applies to first player");
        Expect(failures, custom.Resource(0, GameSim.ResourceFood) == 311, "map food applies to first player");
        Expect(failures, custom.Resource(1, GameSim.ResourceStone) == 8, "map stone applies to second player");

        var legacy = new MapData(
            baseMap.Name, baseMap.Seed, baseMap.Terrain, baseMap.Nav,
            baseMap.Placements, baseMap.Resources, baseMap.Starts, baseMap.Animals);
        Expect(failures, !legacy.HasPlayerSettings, "map without players is treated as legacy");
        Expect(failures, legacy.Players.Count == legacy.Starts.Count, "legacy map fills one player per start");
        Expect(
            failures,
            legacy.PlayerSettingFor(0)?.Wood == MapSetup.StartingWood,
            "legacy map falls back to default starting resources");
    }

    private static void CheckConfigurableMatch(List<string> failures)
    {
        MapData defaults = MapGenerator.For(MapType.Arabia, Size, Size).Generate(Seed, 3);
        MapData enlarged = MapGenerator.For(MapType.Arabia, Size * 2, Size + 16).Generate(Seed, 3);
        Expect(failures, enlarged.Width == Size * 2 && enlarged.Height == Size + 16,
            "map generator honors the requested dimensions");
        Expect(failures, defaults.Checksum() != enlarged.Checksum(),
            "different map dimensions produce a different map");
        Expect(failures, enlarged.Starts.Count == 3, "requested player count is generated");

        var config = new MatchConfig { Rules = VictoryCondition.Wonder | VictoryCondition.Relic };
        long[] teams = { 0, 0, 1 };
        long[] resources = { 1000, 500, 300, 400 };
        GameSim sim = MapSetup.BuildGeneratedMatch(
            defaults, Seed, 3, 6, config, null, teams, resources, (int)TechCatalog.AgeCastle);
        Expect(failures, sim.Match != null && sim.Match.Config.Rules == config.Rules,
            "victory rules reach the running match");
        Expect(failures, sim.PlayerAge(0) == TechCatalog.AgeCastle,
            "starting age reaches every player");
        Expect(failures, sim.Resource(2, GameSim.ResourceGold) == 300,
            "starting resources reach every player");
        Expect(failures, sim.Teams.SameTeam(0, 1) && !sim.Teams.SameTeam(0, 2),
            "player team assignment drives alliances");
    }
}
