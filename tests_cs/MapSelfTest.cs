using System;
using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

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
        CheckRelics(failures);
        CheckRelicVictoryOnGeneratedMap(failures);
        CheckStartingScouts(failures);
        CheckPlayerSettings(failures);
        检查玩家外交队伍(failures);
        CheckConfigurableMatch(failures);
        CheckAdditionalMapVariants(failures);
        CheckEightPlayerSupport(failures);
        return failures;
    }

    /// <summary>8 人标准局：四种地图都能生成 8 个出生点并建起可运行的 8 人对局。</summary>
    private static void CheckEightPlayerSupport(List<string> failures)
    {
        const int 大图 = 64;
        foreach (MapType 类型 in new[]
        {
            MapType.Arabia, MapType.Islands, MapType.黑森林, MapType.竞技场,
        })
        {
            MapData 地图 = MapGenerator.For(类型, 大图, 大图).Generate(Seed, MapGenerator.MaxPlayers);
            Expect(failures, 地图.Starts.Count == MapGenerator.MaxPlayers,
                $"{类型} 生成 8 名玩家出生点");
            bool 均可建 = true;
            foreach (PlayerStart 起点 in 地图.Starts)
            {
                均可建 &= 建筑系统.CanPlace(
                    地图.Nav, 地图.Terrain, BuildingTypes.TownCenter, 起点.X, 起点.Y);
            }
            Expect(failures, 均可建, $"{类型} 8 个出生点均可建城镇中心");

            var 队伍 = new long[MapGenerator.MaxPlayers];
            for (int index = 0; index < 队伍.Length; index++)
            {
                队伍[index] = index;
            }
            GameSim 对局 = MapSetup.BuildGeneratedMatch(
                地图, Seed, MapGenerator.MaxPlayers, 6, MatchConfig.Standard, null, 队伍);
            Expect(failures, 对局.Lockstep.PlayerCount == MapGenerator.MaxPlayers,
                $"{类型} 8 人对局按 8 名玩家创建锁步");
            int 城镇中心 = 0;
            foreach (long id in 对局.World.Entities())
            {
                if (对局.World.IsAlive(id)
                    && 对局.World.HasComponent(id, SimComponents.Building)
                    && 对局.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType)
                        == BuildingTypes.TownCenter)
                {
                    城镇中心++;
                }
            }
            Expect(failures, 城镇中心 == MapGenerator.MaxPlayers,
                $"{类型} 8 人对局为每名玩家放置城镇中心");
        }
    }

    /// <summary>黑森林与竞技场：枚举编号、生成器分发、确定性、对称性、资源合法性、JSON 往返与 1~4 人开局。</summary>
    private static void CheckAdditionalMapVariants(List<string> failures)
    {
        Expect(failures, MapGenerator.For(MapType.黑森林, Size, Size).Type == MapType.黑森林,
            "black forest generator dispatch matches enum");
        Expect(failures, MapGenerator.For(MapType.竞技场, Size, Size).Type == MapType.竞技场,
            "arena generator dispatch matches enum");
        Expect(failures, LobbyRules.MapNameOf(MapType.黑森林) == "黑森林", "black forest lobby name");
        Expect(failures, LobbyRules.MapNameOf(MapType.竞技场) == "竞技场", "arena lobby name");

        foreach (MapType 类型 in new[] { MapType.黑森林, MapType.竞技场 })
        {
            CheckMapVariant(failures, 类型);
        }
        CheckBlackForestWoodRich(failures);
        CheckArenaCentralGold(failures);
    }

    private static void CheckMapVariant(List<string> failures, MapType 类型)
    {
        MapData 第一份 = MapGenerator.For(类型, Size, Size).Generate(Seed, 2);
        MapData 第二份 = MapGenerator.For(类型, Size, Size).Generate(Seed, 2);
        Expect(failures, 第一份.Checksum() == 第二份.Checksum(), $"{类型} 同种子校验和一致");
        Expect(failures, 第一份.ToJson() == 第二份.ToJson(), $"{类型} 同种子 JSON 一致");
        MapData 异种 = MapGenerator.For(类型, Size, Size).Generate(Seed + 1, 2);
        Expect(failures, 第一份.Checksum() != 异种.Checksum(), $"{类型} 不同种子地图不同");

        var 资源集合 = new HashSet<(long, int, int, long)>();
        foreach (ResourcePoint 点 in 第一份.Resources)
        {
            资源集合.Add((点.Type, 点.X, 点.Y, 点.Amount));
        }
        bool 镜像 = 第一份.Resources.Count > 0;
        foreach (ResourcePoint 点 in 第一份.Resources)
        {
            镜像 &= 资源集合.Contains((点.Type, 第一份.Width - 1 - 点.X, 点.Y, 点.Amount));
        }
        Expect(failures, 镜像, $"{类型} 双方资源沿中轴镜像");

        var 动物集合 = new HashSet<(long, int, int)>();
        foreach (AnimalSpawn 动物 in 第一份.Animals)
        {
            动物集合.Add((动物.Species, 动物.X, 动物.Y));
        }
        bool 动物镜像 = true;
        foreach (AnimalSpawn 动物 in 第一份.Animals)
        {
            动物镜像 &= 动物集合.Contains((动物.Species, 第一份.Width - 1 - 动物.X, 动物.Y));
        }
        Expect(failures, 动物镜像, $"{类型} 动物沿中轴镜像");

        foreach (PlayerStart 起点 in 第一份.Starts)
        {
            Expect(failures, 建筑系统.CanPlace(
                第一份.Nav, 第一份.Terrain, BuildingTypes.TownCenter, 起点.X, 起点.Y),
                $"{类型} 起点 {起点.Team} 可建城镇中心");
        }

        bool 资源合法 = true;
        foreach (ResourcePoint 点 in 第一份.Resources)
        {
            byte 地形 = 第一份.Terrain.TypeAt(点.X, 点.Y);
            资源合法 &= 地形 != TerrainGrid.TypeWater && 地形 != TerrainGrid.TypeCliff;
            资源合法 &= !第一份.Nav.IsTerrainBlocked(点.X, 点.Y);
            资源合法 &= !InsideTownCenter(第一份, 点);
        }
        Expect(failures, 资源合法, $"{类型} 资源点落在可建造地面");

        MapData 还原 = MapData.FromJson(第一份.ToJson());
        Expect(failures, 还原.Checksum() == 第一份.Checksum(), $"{类型} JSON 往返校验和不变");

        for (int 玩家数 = 1; 玩家数 <= MapGenerator.MaxPlayers; 玩家数++)
        {
            MapData 多人 = MapGenerator.For(类型, Size, Size).Generate(Seed, 玩家数);
            Expect(failures, 多人.Starts.Count == 玩家数, $"{类型} 支持 {玩家数} 名玩家");
        }
    }

    private static void CheckBlackForestWoodRich(List<string> failures)
    {
        MapData 黑森林 = MapGenerator.For(MapType.黑森林, Size, Size).Generate(Seed, 2);
        MapData 阿拉伯 = MapGenerator.For(MapType.Arabia, Size, Size).Generate(Seed, 2);
        int 黑森林木材 = CountWoodPoints(黑森林);
        int 阿拉伯木材 = CountWoodPoints(阿拉伯);
        Expect(failures, 黑森林木材 > 阿拉伯木材, "黑森林木材点远多于阿拉伯");
    }

    private static void CheckArenaCentralGold(List<string> failures)
    {
        MapData 竞技场 = MapGenerator.For(MapType.竞技场, Size, Size).Generate(Seed, 2);
        int 中心X = 竞技场.Width / 2;
        int 中心Y = 竞技场.Height / 2;
        int 半径 = Size / 6;
        bool 有中心金矿 = false;
        foreach (ResourcePoint 点 in 竞技场.Resources)
        {
            if (点.Type == GameSim.ResourceGold
                && Math.Max(Math.Abs(点.X - 中心X), Math.Abs(点.Y - 中心Y)) <= 半径)
            {
                有中心金矿 = true;
                break;
            }
        }
        Expect(failures, 有中心金矿, "竞技场中央有争夺金矿");
    }

    private static int CountWoodPoints(MapData map)
    {
        int 数量 = 0;
        foreach (ResourcePoint 点 in map.Resources)
        {
            if (点.Type == GameSim.ResourceWood)
            {
                数量++;
            }
        }
        return 数量;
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
                建筑系统.CanPlace(map.Nav, map.Terrain, townCenter, start.X, start.Y),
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
                        id, SimComponents.Building, SimComponents.State) == 建筑系统.StateComplete;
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
        Expect(
            failures,
            MapSetup.StartingWood == 200 && MapSetup.StartingFood == 200
                && MapSetup.StartingGold == 100 && MapSetup.StartingStone == 200,
            "standard starting resources match the original game");
        for (int team = 0; team < 2; team++)
        {
            Expect(
                failures,
                sim.Resource(team, GameSim.ResourceWood) == 200
                    && sim.Resource(team, GameSim.ResourceFood) == 200
                    && sim.Resource(team, GameSim.ResourceGold) == 100
                    && sim.Resource(team, GameSim.ResourceStone) == 200,
                "standard match starts with 200/200/100/200 resources");
        }
    }

    /// <summary>四张随机地图都按原作规则生成固定数量、合法、可达且确定性的圣物，并纳入存读与校验和。</summary>
    private static void CheckRelics(List<string> failures)
    {
        foreach (MapType 类型 in new[] { MapType.Arabia, MapType.Islands, MapType.黑森林, MapType.竞技场 })
        {
            int 边长 = 类型 == MapType.Islands ? 64 : Size;
            MapData 第一份 = MapGenerator.For(类型, 边长, 边长).Generate(Seed, 2);
            MapData 第二份 = MapGenerator.For(类型, 边长, 边长).Generate(Seed, 2);
            Expect(failures, 第一份.Relics.Count == 圣物落点布置.标准数量,
                $"{类型} 生成固定数量圣物");
            Expect(failures,
                第一份.Checksum() == 第二份.Checksum() && 第一份.ToJson() == 第二份.ToJson(),
                $"{类型} 圣物同种子确定性一致");
            MapData 异种 = MapGenerator.For(类型, 边长, 边长).Generate(Seed + 1, 2);
            Expect(failures, !圣物位置相同(第一份, 异种), $"{类型} 不同种子圣物位置不同");

            var 位置集合 = new HashSet<(int, int)>();
            bool 落点合法 = true;
            foreach (RelicSpawn 圣物 in 第一份.Relics)
            {
                位置集合.Add((圣物.X, 圣物.Y));
                byte 地形 = 第一份.Terrain.TypeAt(圣物.X, 圣物.Y);
                落点合法 &= 地形 != TerrainGrid.TypeWater && 地形 != TerrainGrid.TypeCliff;
                落点合法 &= !第一份.Nav.IsTerrainBlocked(圣物.X, 圣物.Y);
                落点合法 &= !第一份.Nav.IsBuildingBlocked(圣物.X, 圣物.Y);
                落点合法 &= !InsideTownCenter(第一份, new ResourcePoint(0, 圣物.X, 圣物.Y, 0));
            }
            Expect(failures, 落点合法 && 位置集合.Count == 第一份.Relics.Count,
                $"{类型} 圣物落点合法且互不重叠");

            int 无镜像数 = 0;
            bool 中央合法 = true;
            foreach (RelicSpawn 圣物 in 第一份.Relics)
            {
                if (位置集合.Contains((第一份.Width - 1 - 圣物.X, 圣物.Y)))
                {
                    continue;
                }
                无镜像数++;
                int 到中心 = Math.Max(
                    Math.Abs(圣物.X - 第一份.Width / 2), Math.Abs(圣物.Y - 第一份.Height / 2));
                中央合法 &= 到中心 <= 8;
            }
            Expect(failures, 无镜像数 <= 1 && 中央合法, $"{类型} 圣物沿中轴成对镜像、奇数时中央单点");

            if (类型 == MapType.Islands)
            {
                Expect(failures, 圣物彼此陆地连通(第一份), "群岛圣物落在同一座可通行陆块上");
            }
            else
            {
                bool[] 陆地可达 = 圣物落点布置.计算陆地可达(
                    第一份.Terrain, 第一份.Nav, 第一份.Starts);
                bool 可达 = true;
                foreach (RelicSpawn 圣物 in 第一份.Relics)
                {
                    可达 &= 陆地可达[圣物.Y * 第一份.Width + 圣物.X];
                }
                Expect(failures, 可达, $"{类型} 圣物从玩家出生点可达");
            }

            MapData 还原 = MapData.FromJson(第一份.ToJson());
            Expect(failures, 还原.Relics.Count == 第一份.Relics.Count
                && 还原.Checksum() == 第一份.Checksum(), $"{类型} 圣物 JSON 往返与校验和不变");

            GameSim 对局 = MapSetup.BuildGeneratedMatch(第一份, Seed, 2);
            int 圣物实体 = 0;
            foreach (long id in 对局.World.Entities())
            {
                if (对局.World.IsAlive(id) && 对局.World.HasComponent(id, SimComponents.Relic))
                {
                    圣物实体++;
                }
            }
            Expect(failures, 圣物实体 == 第一份.Relics.Count, $"{类型} 开局生成地图上的全部圣物");
        }

        MapData 单人 = new ArabiaMapGenerator(Size, Size).Generate(Seed, 1);
        Expect(failures, 单人.Relics.Count == 圣物落点布置.标准数量, "单人对局同样生成固定数量圣物");
    }

    private static bool 圣物彼此陆地连通(MapData 地图)
    {
        if (地图.Relics.Count == 0)
        {
            return false;
        }
        var 已访 = new bool[地图.Width * 地图.Height];
        var 队列 = new Queue<int>();
        int 起点 = 地图.Relics[0].Y * 地图.Width + 地图.Relics[0].X;
        已访[起点] = true;
        队列.Enqueue(起点);
        int[] 横向 = { 1, -1, 0, 0 };
        int[] 纵向 = { 0, 0, 1, -1 };
        while (队列.Count > 0)
        {
            int 当前 = 队列.Dequeue();
            int 当前X = 当前 % 地图.Width;
            int 当前Y = 当前 / 地图.Width;
            for (int 方向 = 0; 方向 < 4; 方向++)
            {
                int 邻X = 当前X + 横向[方向];
                int 邻Y = 当前Y + 纵向[方向];
                if (!地图.Terrain.InBounds(邻X, 邻Y))
                {
                    continue;
                }
                byte 地形 = 地图.Terrain.TypeAt(邻X, 邻Y);
                if (地形 == TerrainGrid.TypeWater || 地形 == TerrainGrid.TypeCliff)
                {
                    continue;
                }
                if (地图.Nav.IsBlocked(邻X, 邻Y))
                {
                    continue;
                }
                int 邻索引 = 邻Y * 地图.Width + 邻X;
                if (已访[邻索引])
                {
                    continue;
                }
                已访[邻索引] = true;
                队列.Enqueue(邻索引);
            }
        }
        foreach (RelicSpawn 圣物 in 地图.Relics)
        {
            if (!已访[圣物.Y * 地图.Width + 圣物.X])
            {
                return false;
            }
        }
        return true;
    }

    private static bool 圣物位置相同(MapData 甲, MapData 乙)
    {
        if (甲.Relics.Count != 乙.Relics.Count)
        {
            return false;
        }
        for (int 索引 = 0; 索引 < 甲.Relics.Count; 索引++)
        {
            if (甲.Relics[索引].X != 乙.Relics[索引].X
                || 甲.Relics[索引].Y != 乙.Relics[索引].Y)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>标准对局生成的圣物可被僧侣拾取、送进修道院，集齐后按守时触发圣物胜利。</summary>
    private static void CheckRelicVictoryOnGeneratedMap(List<string> failures)
    {
        MapData 地图 = new ArabiaMapGenerator(48, 48).Generate(Seed, 2);
        var 配置 = new MatchConfig
        {
            Rules = VictoryCondition.Relic,
            RelicHoldTicks = 8,
        };
        GameSim 对局 = MapSetup.BuildGeneratedMatch(地图, Seed, 2, 6, 配置);
        var 圣物列表 = new List<long>();
        foreach (long id in 对局.World.Entities())
        {
            if (对局.World.IsAlive(id) && 对局.World.HasComponent(id, SimComponents.Relic))
            {
                圣物列表.Add(id);
            }
        }
        Expect(failures, 圣物列表.Count == 圣物落点布置.标准数量, "圣物胜利对局开局生成圣物");
        if (圣物列表.Count == 0)
        {
            return;
        }
        long 目标圣物 = 圣物列表[0];
        int 圣物X = (int)Fixed.ToInt(
            对局.World.GetValue(目标圣物, SimComponents.Position, SimComponents.X));
        int 圣物Y = (int)Fixed.ToInt(
            对局.World.GetValue(目标圣物, SimComponents.Position, SimComponents.Y));
        long 僧侣 = 对局.SpawnMonk(圣物X, 圣物Y, 0, 60, 0.2, 0, 0, 0, 4.0, 0);
        对局.IssuePickupRelic(僧侣, 目标圣物);
        for (int tick = 0; tick < 10; tick++)
        {
            对局.SimulateTick();
        }
        Expect(failures,
            对局.World.GetValue(目标圣物, SimComponents.Relic, SimComponents.Carrier) == 僧侣,
            "标准对局圣物可被僧侣拾取");

        long 修道院 = -1;
        for (int 半径 = 1; 半径 <= 8 && 修道院 < 0; 半径++)
        {
            for (int dy = -半径; dy <= 半径 && 修道院 < 0; dy++)
            {
                for (int dx = -半径; dx <= 半径 && 修道院 < 0; dx++)
                {
                    if (Math.Max(Math.Abs(dx), Math.Abs(dy)) != 半径)
                    {
                        continue;
                    }
                    long 建筑 = 对局.SpawnCompletedBuilding(
                        圣物X + dx, 圣物Y + dy, 0, BuildingTypes.Monastery);
                    if (建筑 >= 0)
                    {
                        修道院 = 建筑;
                    }
                }
            }
        }
        Expect(failures, 修道院 >= 0, "圣物附近可落成修道院作为存放点");
        if (修道院 < 0)
        {
            return;
        }
        对局.IssueDepositRelic(僧侣, 修道院);
        for (int tick = 0; tick < 30; tick++)
        {
            对局.SimulateTick();
            if (对局.World.GetValue(目标圣物, SimComponents.Relic, SimComponents.StoredIn) == 修道院)
            {
                break;
            }
        }
        Expect(failures,
            对局.World.GetValue(目标圣物, SimComponents.Relic, SimComponents.StoredIn) == 修道院,
            "标准对局圣物可存入修道院");

        foreach (long 圣物 in 圣物列表)
        {
            对局.SetRelicHolder(圣物, 0);
        }
        for (int tick = 0; tick < 配置.RelicHoldTicks + 3 && 对局.Match != null && !对局.Match.Ended; tick++)
        {
            对局.SimulateTick();
        }
        Expect(failures,
            对局.Match != null && 对局.Match.Ended
                && 对局.Match.WinnerTeam == 0
                && 对局.Match.Reason == VictoryReason.Relic,
            "标准对局集齐全部圣物触发圣物胜利");
    }

    /// <summary>标准开局每名玩家 3 村民 + 1 侦察骑兵，出生点相对城镇中心偏移一致，可移动并进入快照。</summary>
    private static void CheckStartingScouts(List<string> failures)
    {
        MapData map = Generate();
        GameSim sim = MapSetup.BuildGeneratedMatch(map, Seed, 2);

        var scoutIds = new List<long>();
        var scoutOffsets = new List<(long X, long Y)>();
        for (int team = 0; team < 2; team++)
        {
            int villagers = 0;
            int scouts = 0;
            foreach (long id in sim.World.Entities())
            {
                if (!sim.World.IsAlive(id)
                    || sim.World.HasComponent(id, SimComponents.Building)
                    || !sim.World.HasComponent(id, SimComponents.Team)
                    || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
                {
                    continue;
                }
                if (sim.World.HasComponent(id, SimComponents.Gather))
                {
                    villagers++;
                    continue;
                }
                if (!sim.World.HasComponent(id, SimComponents.Combat)
                    || sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType)
                        != UnitDefs.Scout)
                {
                    continue;
                }
                scouts++;
                scoutIds.Add(id);
                long positionX = Fixed.ToInt(
                    sim.World.GetValue(id, SimComponents.Position, SimComponents.X));
                long positionY = Fixed.ToInt(
                    sim.World.GetValue(id, SimComponents.Position, SimComponents.Y));
                PlayerStart start = map.Starts[team];
                scoutOffsets.Add((positionX - start.X, positionY - start.Y));
            }
            Expect(failures, villagers == MapSetup.StartingVillagers,
                $"team {team} starts with {MapSetup.StartingVillagers} villagers (got {villagers})");
            Expect(failures, scouts == MapSetup.StartingScouts,
                $"team {team} starts with {MapSetup.StartingScouts} scout cavalry (got {scouts})");
        }

        Expect(failures, scoutIds.Count == 2 * MapSetup.StartingScouts, "each player has a starting scout");
        bool mirrored = scoutOffsets.Count >= 2;
        for (int index = 1; index < scoutOffsets.Count; index++)
        {
            mirrored &= scoutOffsets[index] == scoutOffsets[0];
        }
        Expect(failures, mirrored, "starting scouts keep the same offset from each town center");

        long scout = scoutIds.Count > 0 ? scoutIds[0] : -1;
        if (scout >= 0)
        {
            long beforeX = Fixed.ToInt(sim.World.GetValue(scout, SimComponents.Position, SimComponents.X));
            long beforeY = Fixed.ToInt(sim.World.GetValue(scout, SimComponents.Position, SimComponents.Y));
            sim.IssueMove(scout, map.Width / 2, map.Height / 2);
            Expect(failures,
                sim.World.GetValue(scout, SimComponents.Move, SimComponents.Active) != 0,
                "starting scout accepts a move order");
            for (int tick = 0; tick < 20; tick++)
            {
                sim.SimulateTick();
            }
            long afterX = Fixed.ToInt(sim.World.GetValue(scout, SimComponents.Position, SimComponents.X));
            long afterY = Fixed.ToInt(sim.World.GetValue(scout, SimComponents.Position, SimComponents.Y));
            Expect(failures, afterX != beforeX || afterY != beforeY, "starting scout moves on its order");

            SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
            Expect(failures, ContainsEntity(frame, scout), "starting scout is included in the snapshot");
        }

        GameSim first = MapSetup.BuildGeneratedMatch(map, Seed, 2);
        GameSim second = MapSetup.BuildGeneratedMatch(map, Seed, 2);
        Expect(failures,
            first.World.Checksum() == second.World.Checksum(),
            "starting scouts keep the match checksum deterministic");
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

    /// <summary>玩家外交队伍：同队同盟、异队敌对，随 JSON 存读，并驱动开局外交关系。</summary>
    private static void 检查玩家外交队伍(List<string> failures)
    {
        MapData baseMap = Generate();
        var players = new List<PlayerSetting>
        {
            new(0, 0, 200, 200, 100, 200, 0),
            new(1, 0, 200, 200, 100, 200, 0),
            new(2, 0, 200, 200, 100, 200, 1),
        };
        var map = new MapData(
            baseMap.Name, baseMap.Seed, baseMap.Terrain, baseMap.Nav,
            baseMap.Placements, baseMap.Resources, baseMap.Starts, baseMap.Animals, players);
        Expect(failures, map.开局队伍(3)[0] == 0 && map.开局队伍(3)[1] == 0
            && map.开局队伍(3)[2] == 1, "map exposes alliance teams per player");

        MapData restored = MapData.FromJson(map.ToJson());
        Expect(failures, restored.Checksum() == map.Checksum(), "alliance survives json roundtrip");
        Expect(failures, restored.PlayerSettingFor(1)?.队伍 == 0,
            "restored map keeps shared alliance team");
        Expect(failures, restored.PlayerSettingFor(2)?.队伍 == 1,
            "restored map keeps separate alliance team");

        GameSim sim = MapSetup.BuildGeneratedMatch(
            restored, restored.Seed, 3, 6, MatchConfig.Standard, null, restored.开局队伍(3));
        Expect(failures, sim.Teams.SameTeam(0, 1) && !sim.Teams.SameTeam(0, 2),
            "saved alliance teams drive starting diplomacy");

        var legacy = new MapData(
            baseMap.Name, baseMap.Seed, baseMap.Terrain, baseMap.Nav,
            baseMap.Placements, baseMap.Resources, baseMap.Starts, baseMap.Animals);
        long[] 旧队伍 = legacy.开局队伍(2);
        Expect(failures, 旧队伍[0] == 0 && 旧队伍[1] == 1,
            "legacy map defaults to one team per player");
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
