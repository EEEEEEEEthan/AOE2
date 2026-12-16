namespace AoeSim;

/// <summary>
/// 把一份 <see cref="MapData"/> 落进模拟层：静态阻塞已随地图进入 NavGrid，
/// 这里生成资源实体，并用建筑/经济系统摆出每位玩家的城镇中心与初始村民；
/// 城镇中心完工后自带全资源投放能力，村民就近回送到它。
/// </summary>
public static class MapSetup
{
    public const int StartingVillagers = 3;
    /// <summary>标准开局每名玩家附带的侦察骑兵数量，与原作一致。</summary>
    public const int StartingScouts = 1;
    public const long StartingScoutPopulation = 1;
    public const long StartingWood = 200;
    public const long StartingFood = 200;
    public const long StartingGold = 100;
    public const long StartingStone = 200;
    public const double VillagerSpeed = 0.09;
    public const long VillagerCarryCapacity = 20;
    public const double VillagerGatherRate = 0.5;
    /// <summary>弑君模式开局国王属性常量：独立战斗身份，不吃训练与科技加成。</summary>
    public const long 国王生命上限 = 75;
    public const long 国王攻击力 = 4;
    public const double 国王最小射程格 = 1.0;
    public const double 国王最大射程格 = 1.0;
    public const double 国王移速 = 0.09;

    public static GameSim BuildGeneratedMatch(
        MapType type, long seed, int playerCount, long[]? civIds = null, long[]? playerTeams = null) =>
        BuildGeneratedMatch(MapGenerator.Generate(type, seed, playerCount), seed, playerCount, civIds, playerTeams);

    /// <summary>带对局节奏与胜利条件的地图类型入口，供大厅按房主设置开局。</summary>
    public static GameSim BuildGeneratedMatch(
        MapType type, long seed, int playerCount, int ticksPerTurn, MatchConfig config,
        long[]? civIds = null, long[]? playerTeams = null) =>
        BuildGeneratedMatch(
            MapGenerator.Generate(type, seed, playerCount), seed, playerCount, ticksPerTurn, config,
            civIds, playerTeams);

    /// <summary>按房主选定的地图宽高生成地图，并套用起始资源与起始时代。</summary>
    public static GameSim BuildGeneratedMatch(
        MapType type, long seed, int playerCount, int ticksPerTurn, MatchConfig config,
        int width, int height, long[]? civIds, long[]? playerTeams,
        long[]? startingResources, int startingAge) =>
        BuildGeneratedMatch(
            MapGenerator.For(type, width, height).Generate(seed, playerCount),
            seed, playerCount, ticksPerTurn, config, civIds, playerTeams,
            startingResources, startingAge);

    public static GameSim BuildGeneratedMatch(
        MapData map, long seed, int playerCount, long[]? civIds = null, long[]? playerTeams = null) =>
        BuildGeneratedMatch(map, seed, playerCount, 6, MatchConfig.Standard, civIds, playerTeams);

    public static GameSim BuildGeneratedMatch(
        MapData map, long seed, int playerCount, int ticksPerTurn, MatchConfig config,
        long[]? civIds = null, long[]? playerTeams = null) =>
        BuildGeneratedMatch(
            map, seed, playerCount, ticksPerTurn, config, civIds, playerTeams,
            null, (int)TechCatalog.AgeDark);

    /// <summary>按对局设置落图：地图自带玩家配置时沿用其起始资源，否则套用本局的统一起始资源。</summary>
    public static GameSim BuildGeneratedMatch(
        MapData map, long seed, int playerCount, int ticksPerTurn, MatchConfig config,
        long[]? civIds, long[]? playerTeams, long[]? startingResources, int startingAge)
    {
        // 「随机文明」哨兵在此解析成具体文明：所有开局入口（单人/多人/录像重建）都会经过这里，
        // 以对局种子驱动确定性随机，保证主机与各端、存档与回放拿到同一份文明。
        long[]? 解析后文明 = civIds is { Length: > 0 }
            ? CivilizationCatalog.解析随机文明(civIds, playerCount, seed)
            : civIds;
        var sim = new GameSim(
            map.Nav, seed, playerCount, ticksPerTurn, config, map.Terrain,
            GameSim.DefaultFieldCacheCapacity, 解析后文明, playerTeams);
        int age = TechCatalog.IsValidAge(startingAge) ? startingAge : (int)TechCatalog.AgeDark;
        for (int team = 0; team < playerCount; team++)
        {
            sim.Progress(team).Age = age;
        }
        Apply(sim, map, startingResources);
        if (!string.IsNullOrEmpty(config.战役任务编号))
        {
            sim.战役 = 战役剧本.挂载(sim, config.战役任务编号);
        }
        return sim;
    }

    public static void Apply(GameSim sim, MapData map) => Apply(sim, map, null);

    public static void Apply(GameSim sim, MapData map, long[]? startingResources)
    {
        long wood = StartingResource(startingResources, 0, StartingWood);
        long food = StartingResource(startingResources, 1, StartingFood);
        long gold = StartingResource(startingResources, 2, StartingGold);
        long stone = StartingResource(startingResources, 3, StartingStone);
        foreach (PlayerStart start in map.Starts)
        {
            PlayerSetting? setting = map.HasPlayerSettings
                ? map.PlayerSettingFor(start.Team)
                : null;
            sim.AddResource(start.Team, GameSim.ResourceWood, setting?.Wood ?? wood);
            sim.AddResource(start.Team, GameSim.ResourceFood, setting?.Food ?? food);
            sim.AddResource(start.Team, GameSim.ResourceGold, setting?.Gold ?? gold);
            sim.AddResource(start.Team, GameSim.ResourceStone, setting?.Stone ?? stone);
            // 起始城镇中心随对局免费落成，与原作一致，不占用玩家起始资源。
            sim.SpawnCompletedBuilding(start.X, start.Y, start.Team, BuildingTypes.TownCenter);
        }

        foreach (MapPlacement placement in map.Placements)
        {
            if (placement.Kind != MapPlacement.KindBuilding
                || !BuildingTypes.IsKnown(placement.BuildingType)
                || placement.BuildingType == BuildingTypes.TownCenter)
            {
                continue;
            }
            sim.SpawnCompletedBuilding(
                placement.X, placement.Y, placement.Team, placement.BuildingType);
        }

        foreach (ResourcePoint point in map.Resources)
        {
            sim.SpawnResourceNode(point.X, point.Y, point.Type, point.Amount, point.Subtype);
            ResourceBlocking.Mark(sim.Grid, sim.Terrain, point.X, point.Y, point.Subtype);
        }

        foreach (AnimalSpawn animal in map.Animals)
        {
            sim.SpawnHuntingAnimal(animal.X, animal.Y, animal.Species);
        }

        foreach (圣物落点 落点 in map.圣物落点列表)
        {
            sim.SpawnRelic(落点.横坐标, 落点.纵坐标);
        }

        foreach (MapPlacement placement in map.Placements)
        {
            if (placement.Kind != MapPlacement.KindUnit)
            {
                continue;
            }
            SpawnPlacedUnit(sim, placement);
        }

        foreach (PlayerStart start in map.Starts)
        {
            SpawnScouts(sim, start);
            SpawnVillagers(sim, map, start);
            if (((sim.Match?.Config.Rules ?? VictoryCondition.None) & VictoryCondition.Regicide) != 0)
            {
                生成国王(sim, start);
            }
        }
    }

    /// <summary>在城镇中心旁为指定玩家生成一名开局国王。</summary>
    private static void 生成国王(GameSim 模拟, PlayerStart 出生点)
    {
        int 中心X = 出生点.X + BuildingTypes.SizeWidth(BuildingTypes.TownCenter) / 2;
        int 中心Y = 出生点.Y + BuildingTypes.SizeHeight(BuildingTypes.TownCenter) / 2;
        if (!TryFindSpawnCell(模拟, 中心X, 中心Y, 3, out int 出生X, out int 出生Y))
        {
            return;
        }
        模拟.生成国王(
            出生X, 出生Y, 出生点.Team,
            国王生命上限, 国王攻击力, 国王最小射程格, 国王最大射程格, 国王移速);
    }

    /// <summary>
    /// 在城镇中心旁生成开局侦察骑兵。出生格沿用村民的搜索逻辑，各玩家相对
    /// 城镇中心的偏移一致，出生点随城镇中心沿中轴对称。
    /// </summary>
    private static void SpawnScouts(GameSim sim, PlayerStart start)
    {
        int centerX = start.X + BuildingTypes.SizeWidth(BuildingTypes.TownCenter) / 2;
        int centerY = start.Y + BuildingTypes.SizeHeight(BuildingTypes.TownCenter) / 2;
        for (int index = 0; index < StartingScouts; index++)
        {
            if (!TryFindSpawnCell(sim, centerX, centerY, 3, out int spawnX, out int spawnY))
            {
                continue;
            }
            sim.SpawnUnit(
                spawnX, spawnY, start.Team, UnitDefs.Scout,
                CombatStance.Aggressive, StartingScoutPopulation);
        }
    }

    /// <summary>按编辑器的单位放置项生成单位；村民走采集单位入口，其余走兵种表。</summary>
    private static void SpawnPlacedUnit(GameSim sim, MapPlacement placement)
    {
        if (placement.UnitType == UnitDefs.Villager)
        {
            sim.生成村民(
                placement.X, placement.Y, placement.Team, VillagerSpeed,
                VillagerCarryCapacity, VillagerGatherRate, 0);
            return;
        }
        sim.SpawnUnit(placement.X, placement.Y, placement.Team, placement.UnitType);
    }

    private static void SpawnVillagers(GameSim sim, MapData map, PlayerStart start)
    {
        int centerX = start.X + BuildingTypes.SizeWidth(BuildingTypes.TownCenter) / 2;
        int centerY = start.Y + BuildingTypes.SizeHeight(BuildingTypes.TownCenter) / 2;
        ResourcePoint? wood = NearestLandResource(map, GameSim.ResourceWood, centerX, centerY);
        ResourcePoint? food = NearestLandResource(map, GameSim.ResourceFood, centerX, centerY);
        for (int index = 0; index < StartingVillagers; index++)
        {
            if (!TryFindSpawnCell(sim, centerX, centerY, 3, out int x, out int y))
            {
                continue;
            }
            long villager = sim.生成村民(
                x, y, start.Team, VillagerSpeed, VillagerCarryCapacity, VillagerGatherRate, 1);
            if (villager < 0)
            {
                continue;
            }
            ResourcePoint? target = index == StartingVillagers - 1 ? food : wood;
            if (target != null)
            {
                long node = FindNodeAt(sim, target.X, target.Y);
                if (node >= 0)
                {
                    sim.IssueGather(villager, node, -1);
                }
            }
        }
    }

    /// <summary>只挑陆地资源点：初始村民是陆地单位，不会去采水面的鱼群。</summary>
    private static ResourcePoint? NearestLandResource(MapData map, long type, int x, int y)
    {
        ResourcePoint? nearest = null;
        long best = long.MaxValue;
        foreach (ResourcePoint point in map.Resources)
        {
            if (point.Type != type)
            {
                continue;
            }
            if (map.Terrain.IsWater(point.X, point.Y))
            {
                continue;
            }
            long dx = point.X - x;
            long dy = point.Y - y;
            long distance = dx * dx + dy * dy;
            if (distance < best)
            {
                best = distance;
                nearest = point;
            }
        }
        return nearest;
    }

    private static long FindNodeAt(GameSim sim, int x, int y)
    {
        long targetX = Fixed.Add(Fixed.FromInt(x), Fixed.Half);
        long targetY = Fixed.Add(Fixed.FromInt(y), Fixed.Half);
        ComponentStore nodes = sim.World.Store(SimComponents.ResourceNode);
        foreach (long id in sim.World.Entities())
        {
            if (!nodes.Has(id) || !sim.World.IsAlive(id))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Position, SimComponents.X) == targetX
                && sim.World.GetValue(id, SimComponents.Position, SimComponents.Y) == targetY)
            {
                return id;
            }
        }
        return -1;
    }

    private static long StartingResource(long[]? startingResources, int index, long fallback) =>
        startingResources != null && startingResources.Length > index
            ? startingResources[index]
            : fallback;

    private static bool TryFindSpawnCell(GameSim sim, int centerX, int centerY, int minR, out int x, out int y)
    {
        for (int radius = minR; radius <= minR + 3; radius++)
        {
            for (int dy = -radius; dy <= radius; dy++)
            {
                for (int dx = -radius; dx <= radius; dx++)
                {
                    if (System.Math.Max(System.Math.Abs(dx), System.Math.Abs(dy)) != radius)
                    {
                        continue;
                    }
                    int candidateX = centerX + dx;
                    int candidateY = centerY + dy;
                    if (!sim.Terrain.InBounds(candidateX, candidateY))
                    {
                        continue;
                    }
                    byte type = sim.Terrain.TypeAt(candidateX, candidateY);
                    if (type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff)
                    {
                        continue;
                    }
                    if (sim.Grid.IsBlocked(candidateX, candidateY))
                    {
                        continue;
                    }
                    x = candidateX;
                    y = candidateY;
                    return true;
                }
            }
        }
        x = centerX;
        y = centerY;
        return false;
    }
}
