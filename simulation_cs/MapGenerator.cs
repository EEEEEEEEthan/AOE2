using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>地图类型脚本枚举：各图按同一 <see cref="IMapGenerator"/> 接口扩展。</summary>
public enum MapType
{
    Arabia = 0,
    Islands = 1,
    黑森林 = 2,
    竞技场 = 3,
}

public interface IMapGenerator
{
    MapType Type { get; }

    MapData Generate(long seed, int playerCount);
}

public static class MapGenerator
{
    /// <summary>标准局可容纳的最大玩家数，与大厅人数上限、单人设置人数档位一致。</summary>
    public const int MaxPlayers = 8;

    public static IMapGenerator For(
        MapType type,
        int width = ArabiaMapGenerator.DefaultWidth,
        int height = ArabiaMapGenerator.DefaultHeight) => type switch
        {
            MapType.Arabia => new ArabiaMapGenerator(width, height),
            MapType.Islands => new IslandsMapGenerator(width, height),
            MapType.黑森林 => new 黑森林地图生成器(width, height),
            MapType.竞技场 => new 竞技场地图生成器(width, height),
            _ => throw new ArgumentException($"unknown map type {type}"),
        };

    public static MapData Generate(MapType type, long seed, int playerCount) =>
        For(type).Generate(seed, playerCount);
}

/// <summary>
/// 出生点布局的唯一来源：2~4 人沿用左右/上下中位，5~8 人补到四角，
/// 让标准局最多 8 名玩家沿地图四周均匀落位。各生成器共用，避免多份坐标漂移。
/// </summary>
internal static class MapStarts
{
    public const int TownCenterSize = 4;

    private static readonly (int X, int Y)[] Anchors =
    {
        (0, 1), // 左中：与右中沿中轴镜像
        (2, 1), // 右中
        (1, 0), // 上中
        (1, 2), // 下中
        (0, 0), // 左上
        (2, 2), // 右下
        (0, 2), // 左下
        (2, 0), // 右上
    };

    public static List<PlayerStart> Compute(int width, int height, int playerCount)
    {
        int half = TownCenterSize / 2;
        int leftX = Math.Max(3, width / 4) - half;
        int rightX = (width - 1 - (width / 4)) - half;
        int midX = (width / 2) - half;
        int topY = Math.Max(3, height / 4) - half;
        int bottomY = (height - 1 - (height / 4)) - half;
        int middleY = (height / 2) - half;
        int[] xs = { leftX, midX, rightX };
        int[] ys = { topY, middleY, bottomY };
        var starts = new List<PlayerStart>(playerCount);
        for (int index = 0; index < playerCount && index < Anchors.Length; index++)
        {
            (int x, int y) = Anchors[index];
            starts.Add(new PlayerStart(index, xs[x], ys[y]));
        }
        return starts;
    }
}

/// <summary>
/// 资源占格的统一口径：陆地资源（树木/矿脉/浆果等）仍存有资源时计入
/// <see cref="NavGrid.ResourceBlocked"/>，同时阻挡陆地通行与建筑放置；水面鱼群不阻挡水面通行。
/// 各生成器与 <see cref="MapSetup"/> 共用，避免各处漏标或多标。
/// </summary>
internal static class ResourceBlocking
{
    /// <summary>该资源点是否应占格阻挡：水面鱼群不阻挡水面通行，其余陆地资源一律阻挡。</summary>
    public static bool BlocksMovement(TerrainGrid terrain, int x, int y, long subtype) =>
        !terrain.IsWater(x, y) && subtype != ResourceSubtype.Fish;

    public static void Mark(NavGrid nav, TerrainGrid terrain, int x, int y, long subtype)
    {
        if (BlocksMovement(terrain, x, y, subtype))
        {
            nav.SetResourceBlocked(x, y, true);
        }
    }

    public static void Mark(NavGrid nav, TerrainGrid terrain, IEnumerable<ResourcePoint> points)
    {
        foreach (ResourcePoint point in points)
        {
            Mark(nav, terrain, point.X, point.Y, point.Subtype);
        }
    }
}

/// <summary>
/// 阿拉伯（Arabia）：平整草地打底、四周悬崖封边，双方以地图中轴镜像对称。
/// 每位玩家在城镇中心周围得到木材、浆果/羊、金、石资源簇；同种子逐格一致。
/// 只用整数与 <see cref="SimRng"/>，不引入任何表现层依赖。
/// </summary>
public sealed class ArabiaMapGenerator : IMapGenerator
{
    public const int DefaultWidth = 64;
    public const int DefaultHeight = 64;

    private const int MinSize = 24;
    private const int TownCenterSize = 4;
    private const int StartPadRadius = 3;
    /// <summary>出生点广场半径（切比雪夫，按城镇中心中心计算）：广场内不放资源，留出开阔活动区。</summary>
    private const int TownResourceClearRadius = 6;
    private const int PlacementAttempts = 320;
    /// <summary>标准地图最小边长：只有足够开阔的地图才成对投放敌对狼群，避免小图出生点被狼群堵死。</summary>
    private const int WolfPackMinMapSize = 48;
    private const int WolfPackCount = 2;
    private const int WolfMinRadius = 12;
    private const int WolfMaxRadius = 18;
    private const long WolfSeedSalt = 0x7F4A7C15L;

    private static readonly (long Subtype, long Type, int Count, long Amount, int MinR, int MaxR)[] Clusters =
    {
        (ResourceSubtype.Tree, GameSim.ResourceWood, 12, 100, 6, 14),
        (ResourceSubtype.BerryBush, GameSim.ResourceFood, 4, 125, 4, 10),
        (ResourceSubtype.BerryBush, GameSim.ResourceFood, 3, 100, 5, 12),
        (ResourceSubtype.GoldMine, GameSim.ResourceGold, 3, 800, 6, 13),
        (ResourceSubtype.StoneMine, GameSim.ResourceStone, 2, 350, 6, 13),
    };

    private static readonly (long Species, int Count, int MinR, int MaxR)[] Animals =
    {
        (AnimalSpecies.Sheep, 4, 4, 7),
        (AnimalSpecies.Deer, 2, 8, 12),
        (AnimalSpecies.Boar, 1, 7, 11),
    };

    private readonly int _width;
    private readonly int _height;

    public ArabiaMapGenerator(int width = DefaultWidth, int height = DefaultHeight)
    {
        if (width < MinSize || height < MinSize)
        {
            throw new ArgumentException($"map size must be at least {MinSize}x{MinSize}");
        }
        _width = width;
        _height = height;
    }

    public MapType Type => MapType.Arabia;

    public MapData Generate(long seed, int playerCount)
    {
        if (playerCount < 1 || playerCount > MapGenerator.MaxPlayers)
        {
            throw new ArgumentException($"playerCount must be between 1 and {MapGenerator.MaxPlayers}");
        }
        var rng = new SimRng(MixSeed(seed));
        var terrain = new TerrainGrid(_width, _height);
        var nav = new NavGrid(_width, _height);
        PaintBorder(terrain, nav);

        List<PlayerStart> starts = BuildStarts(playerCount);
        var occupied = new HashSet<long>();
        foreach (PlayerStart start in starts)
        {
            FlattenStartPad(terrain, nav, start);
            MarkTownCenter(occupied, start);
        }

        var resources = new List<ResourcePoint>();
        var animals = new List<AnimalSpawn>();
        for (int index = 0; index < starts.Count; index++)
        {
            if (IsMirrorTarget(index))
            {
                continue;
            }
            int beforeResources = resources.Count;
            int beforeAnimals = animals.Count;
            AddStartResources(resources, animals, occupied, terrain, nav, rng, starts[index]);
            int mirror = MirrorOf(index);
            if (mirror >= 0 && mirror < starts.Count)
            {
                MirrorRange(resources, beforeResources, occupied, terrain, nav, starts[mirror]);
                MirrorAnimalRange(animals, beforeAnimals, occupied, terrain, nav, starts[mirror]);
            }
        }

        SyncNavWithTerrain(terrain, nav);
        PushResourcesOutOfTownPlaza(resources, occupied, terrain, nav, starts);
        ResourceBlocking.Mark(nav, terrain, resources);
        if (_width >= WolfPackMinMapSize && _height >= WolfPackMinMapSize)
        {
            AddWolfPacks(animals, occupied, terrain, nav, seed, starts);
        }
        bool[] 可达 = 圣物落点布置.计算陆地可达(terrain, nav, starts);
        var 圣物 = 圣物落点布置.生成(
            _width, _height, new SimRng(MixSeed(seed) ^ 圣物落点布置.圣物种子盐),
            圣物落点布置.标准数量,
            (格X, 格Y) => 可达[格Y * _width + 格X] && IsFreeSpot(occupied, terrain, nav, 格X, 格Y),
            starts, playerCount > 1);
        return new MapData(
            "arabia", seed, terrain, nav, resources: resources, starts: starts, animals: animals,
            圣物落点列表: 圣物);
    }

    /// <summary>
    /// 标准地图成对投放敌对狼群：独立随机流在远离出生点的环形区域取点，
    /// 同时占用其镜像格，保证双方狼群沿中轴严格镜像、同种子可复现。
    /// </summary>
    private void AddWolfPacks(
        List<AnimalSpawn> animals,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        long seed,
        List<PlayerStart> starts)
    {
        var rng = new SimRng(MixSeed(seed) ^ WolfSeedSalt);
        for (int index = 0; index < starts.Count; index++)
        {
            if (IsMirrorTarget(index))
            {
                continue;
            }
            int centerX = starts[index].X + TownCenterSize / 2;
            int centerY = starts[index].Y + TownCenterSize / 2;
            int placed = 0;
            for (int attempt = 0; attempt < PlacementAttempts && placed < WolfPackCount; attempt++)
            {
                int dx = (int)rng.NextIntRange(-WolfMaxRadius, WolfMaxRadius);
                int dy = (int)rng.NextIntRange(-WolfMaxRadius, WolfMaxRadius);
                int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
                if (distance < WolfMinRadius)
                {
                    continue;
                }
                int candidateX = centerX + dx;
                int candidateY = centerY + dy;
                int mirrorX = _width - 1 - candidateX;
                if (!IsFreeSpot(occupied, terrain, nav, candidateX, candidateY)
                    || !IsFreeSpot(occupied, terrain, nav, mirrorX, candidateY))
                {
                    continue;
                }
                occupied.Add(CellKey(candidateX, candidateY));
                animals.Add(new AnimalSpawn(AnimalSpecies.Wolf, candidateX, candidateY));
                if (mirrorX != candidateX)
                {
                    occupied.Add(CellKey(mirrorX, candidateY));
                    animals.Add(new AnimalSpawn(AnimalSpecies.Wolf, mirrorX, candidateY));
                }
                placed++;
            }
        }
    }

    private static long MixSeed(long seed) => seed ^ 0x5DEECE66DL;

    private List<PlayerStart> BuildStarts(int playerCount) =>
        MapStarts.Compute(_width, _height, playerCount);

    private static bool IsMirrorTarget(int index) => index == 1;

    private static int MirrorOf(int index) => index == 0 ? 1 : -1;

    private void PaintBorder(TerrainGrid terrain, NavGrid nav)
    {
        for (int x = 0; x < _width; x++)
        {
            terrain.Set(x, 0, TerrainGrid.TypeCliff, 4);
            terrain.Set(x, _height - 1, TerrainGrid.TypeCliff, 4);
            nav.SetBlocked(x, 0, true);
            nav.SetBlocked(x, _height - 1, true);
        }
        for (int y = 0; y < _height; y++)
        {
            terrain.Set(0, y, TerrainGrid.TypeCliff, 4);
            terrain.Set(_width - 1, y, TerrainGrid.TypeCliff, 4);
            nav.SetBlocked(0, y, true);
            nav.SetBlocked(_width - 1, y, true);
        }
    }

    private void FlattenStartPad(TerrainGrid terrain, NavGrid nav, PlayerStart start)
    {
        int centerX = start.X + TownCenterSize / 2;
        int centerY = start.Y + TownCenterSize / 2;
        for (int y = centerY - StartPadRadius; y <= centerY + StartPadRadius; y++)
        {
            for (int x = centerX - StartPadRadius; x <= centerX + StartPadRadius; x++)
            {
                if (!terrain.InBounds(x, y))
                {
                    continue;
                }
                terrain.Set(x, y, TerrainGrid.TypeGrass, 0);
                nav.SetBlocked(x, y, false);
            }
        }
    }

    private static void MarkTownCenter(HashSet<long> occupied, PlayerStart start)
    {
        for (int y = start.Y; y < start.Y + TownCenterSize; y++)
        {
            for (int x = start.X; x < start.X + TownCenterSize; x++)
            {
                occupied.Add(CellKey(x, y));
            }
        }
    }

    private void AddStartResources(
        List<ResourcePoint> resources,
        List<AnimalSpawn> animals,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        SimRng rng,
        PlayerStart start)
    {
        int centerX = start.X + TownCenterSize / 2;
        int centerY = start.Y + TownCenterSize / 2;
        foreach ((long subtype, long type, int count, long amount, int minR, int maxR) in Clusters)
        {
            for (int index = 0; index < count; index++)
            {
                if (TryPlaceSpot(
                    rng, occupied, terrain, nav, centerX, centerY, minR, maxR,
                    out int x, out int y))
                {
                    resources.Add(new ResourcePoint(type, x, y, amount, subtype));
                }
            }
        }
        foreach ((long species, int count, int minR, int maxR) in Animals)
        {
            for (int index = 0; index < count; index++)
            {
                if (TryPlaceSpot(
                    rng, occupied, terrain, nav, centerX, centerY, minR, maxR,
                    out int x, out int y))
                {
                    animals.Add(new AnimalSpawn(species, x, y));
                }
            }
        }
    }

    private bool TryPlaceSpot(
        SimRng rng,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        int centerX,
        int centerY,
        int minR,
        int maxR,
        out int x,
        out int y)
    {
        for (int attempt = 0; attempt < PlacementAttempts; attempt++)
        {
            int dx = (int)rng.NextIntRange(-maxR, maxR);
            int dy = (int)rng.NextIntRange(-maxR, maxR);
            int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (distance < minR)
            {
                continue;
            }
            int candidateX = centerX + dx;
            int candidateY = centerY + dy;
            if (IsFreeSpot(occupied, terrain, nav, candidateX, candidateY))
            {
                occupied.Add(CellKey(candidateX, candidateY));
                x = candidateX;
                y = candidateY;
                return true;
            }
        }
        return TryFallbackSpot(rng, occupied, terrain, nav, centerX, centerY, minR, maxR, out x, out y);
    }

    private bool TryFallbackSpot(
        SimRng rng,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        int centerX,
        int centerY,
        int minR,
        int maxR,
        out int x,
        out int y)
    {
        int offset = (int)rng.NextIntRange(0, _width * _height - 1);
        for (int step = 0; step < _width * _height; step++)
        {
            int cell = (offset + step) % (_width * _height);
            int candidateX = cell % _width;
            int candidateY = cell / _width;
            int distance = Math.Max(Math.Abs(candidateX - centerX), Math.Abs(candidateY - centerY));
            if (distance < minR || distance > maxR)
            {
                continue;
            }
            if (IsFreeSpot(occupied, terrain, nav, candidateX, candidateY))
            {
                occupied.Add(CellKey(candidateX, candidateY));
                x = candidateX;
                y = candidateY;
                return true;
            }
        }
        x = 0;
        y = 0;
        return false;
    }

    private bool IsFreeSpot(
        HashSet<long> occupied, TerrainGrid terrain, NavGrid nav, int x, int y)
    {
        if (x < 1 || y < 1 || x >= _width - 1 || y >= _height - 1)
        {
            return false;
        }
        byte type = terrain.TypeAt(x, y);
        if (type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff)
        {
            return false;
        }
        if (nav.IsTerrainBlocked(x, y) || nav.IsBuildingBlocked(x, y))
        {
            return false;
        }
        return !occupied.Contains(CellKey(x, y));
    }

    private void MirrorRange(
        List<ResourcePoint> resources,
        int fromIndex,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        PlayerStart mirrorStart)
    {
        int count = resources.Count;
        for (int index = fromIndex; index < count; index++)
        {
            ResourcePoint source = resources[index];
            int mirroredX = _width - 1 - source.X;
            if (IsFreeSpot(occupied, terrain, nav, mirroredX, source.Y))
            {
                occupied.Add(CellKey(mirroredX, source.Y));
                resources.Add(new ResourcePoint(source.Type, mirroredX, source.Y, source.Amount, source.Subtype));
                continue;
            }
            int centerX = mirrorStart.X + TownCenterSize / 2;
            int centerY = mirrorStart.Y + TownCenterSize / 2;
            if (TryFallbackSpot(
                new SimRng(source.Amount + source.Type * 131 + source.Y),
                occupied, terrain, nav, centerX, centerY, 4, 14,
                out int fallbackX, out int fallbackY))
            {
                resources.Add(new ResourcePoint(source.Type, fallbackX, fallbackY, source.Amount, source.Subtype));
            }
        }
    }

    private void MirrorAnimalRange(
        List<AnimalSpawn> animals,
        int fromIndex,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        PlayerStart mirrorStart)
    {
        int count = animals.Count;
        for (int index = fromIndex; index < count; index++)
        {
            AnimalSpawn source = animals[index];
            int mirroredX = _width - 1 - source.X;
            if (IsFreeSpot(occupied, terrain, nav, mirroredX, source.Y))
            {
                occupied.Add(CellKey(mirroredX, source.Y));
                animals.Add(new AnimalSpawn(source.Species, mirroredX, source.Y));
                continue;
            }
            int centerX = mirrorStart.X + TownCenterSize / 2;
            int centerY = mirrorStart.Y + TownCenterSize / 2;
            if (TryFallbackSpot(
                new SimRng(source.Species + source.Y * 131 + 17),
                occupied, terrain, nav, centerX, centerY, 4, 14,
                out int fallbackX, out int fallbackY))
            {
                animals.Add(new AnimalSpawn(source.Species, fallbackX, fallbackY));
            }
        }
    }

    private void SyncNavWithTerrain(TerrainGrid terrain, NavGrid nav)
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                byte type = terrain.TypeAt(x, y);
                if (type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff)
                {
                    nav.SetBlocked(x, y, true);
                }
            }
        }
    }

    /// <summary>
    /// 城镇中心周边预留开阔广场：把落在出生点广场内的资源簇挪到广场外最近的可放置格。
    /// 资源挪走后仍照常阻挡通行与建造，只是不再贴着城镇中心形成单格窄道，
    /// 避免多单位在出生点因硬占位互锁而永久卡死（资源点本身不消失、不被删除）。
    /// </summary>
    private void PushResourcesOutOfTownPlaza(
        List<ResourcePoint> resources,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        List<PlayerStart> starts)
    {
        for (int index = 0; index < resources.Count; index++)
        {
            ResourcePoint point = resources[index];
            if (!InsideTownPlaza(point.X, point.Y, starts))
            {
                continue;
            }
            if (!TryFindSpotOutsideTownPlaza(
                point.X, point.Y, occupied, terrain, nav, starts, out int x, out int y))
            {
                continue;
            }
            occupied.Add(CellKey(x, y));
            resources[index] = new ResourcePoint(point.Type, x, y, point.Amount, point.Subtype);
        }
    }

    private static bool InsideTownPlaza(int x, int y, List<PlayerStart> starts)
    {
        foreach (PlayerStart start in starts)
        {
            int centerX = start.X + TownCenterSize / 2;
            int centerY = start.Y + TownCenterSize / 2;
            if (Math.Max(Math.Abs(x - centerX), Math.Abs(y - centerY)) < TownResourceClearRadius)
            {
                return true;
            }
        }
        return false;
    }

    private bool TryFindSpotOutsideTownPlaza(
        int fromX,
        int fromY,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        List<PlayerStart> starts,
        out int x,
        out int y)
    {
        x = fromX;
        y = fromY;
        int bestDistance = int.MaxValue;
        bool found = false;
        for (int cellY = 1; cellY < _height - 1; cellY++)
        {
            for (int cellX = 1; cellX < _width - 1; cellX++)
            {
                if (InsideTownPlaza(cellX, cellY, starts)
                    || !IsFreeSpot(occupied, terrain, nav, cellX, cellY))
                {
                    continue;
                }
                int distance = Math.Max(Math.Abs(cellX - fromX), Math.Abs(cellY - fromY));
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    x = cellX;
                    y = cellY;
                    found = true;
                }
            }
        }
        return found;
    }

    private static long CellKey(int x, int y) => ((long)x << 32) ^ (y & 0xFFFF_FFFFL);
}

/// <summary>
/// 群岛（Islands）：整图水面打底，每位玩家在一片草地小岛上出生。
/// 岛上产出木/食/金/石，近岸水面成簇生成鱼群，供渔船采集；码头须临水才能放置。
/// 与阿拉伯共用整数与 <see cref="SimRng"/>，同种子逐格一致、可确定性对拍。
/// </summary>
public sealed class IslandsMapGenerator : IMapGenerator
{
    public const int DefaultWidth = 64;
    public const int DefaultHeight = 64;

    private const int MinSize = 24;
    private const int TownCenterSize = 4;
    private const int IslandRadius = 7;
    private const int PlacementAttempts = 240;
    private const int FishCount = 7;
    private const long FishAmount = 400;

    private static readonly (long Subtype, long Type, int Count, long Amount, int MinR, int MaxR)[] LandClusters =
    {
        (ResourceSubtype.Tree, GameSim.ResourceWood, 8, 100, 3, 6),
        (ResourceSubtype.BerryBush, GameSim.ResourceFood, 3, 120, 3, 6),
        (ResourceSubtype.GoldMine, GameSim.ResourceGold, 3, 700, 4, 7),
        (ResourceSubtype.StoneMine, GameSim.ResourceStone, 2, 350, 4, 7),
    };

    private readonly int _width;
    private readonly int _height;

    public IslandsMapGenerator(int width = DefaultWidth, int height = DefaultHeight)
    {
        if (width < MinSize || height < MinSize)
        {
            throw new ArgumentException($"map size must be at least {MinSize}x{MinSize}");
        }
        _width = width;
        _height = height;
    }

    public MapType Type => MapType.Islands;

    public MapData Generate(long seed, int playerCount)
    {
        if (playerCount < 1 || playerCount > MapGenerator.MaxPlayers)
        {
            throw new ArgumentException($"playerCount must be between 1 and {MapGenerator.MaxPlayers}");
        }
        var rng = new SimRng(MixSeed(seed));
        var terrain = new TerrainGrid(_width, _height);
        Array.Fill(terrain.Types, TerrainGrid.TypeWater);
        var nav = new NavGrid(_width, _height);

        List<PlayerStart> starts = BuildStarts(playerCount);
        var occupied = new HashSet<long>();
        foreach (PlayerStart start in starts)
        {
            CarveIsland(terrain, nav, start);
            MarkTownCenter(occupied, start);
        }
        挖中性岛(terrain, nav);

        var resources = new List<ResourcePoint>();
        for (int index = 0; index < starts.Count; index++)
        {
            if (IsMirrorTarget(index))
            {
                continue;
            }
            int before = resources.Count;
            AddIslandResources(resources, occupied, terrain, nav, rng, starts[index]);
            int mirror = MirrorOf(index);
            if (mirror >= 0 && mirror < starts.Count)
            {
                MirrorRange(resources, before, occupied, terrain, nav, starts[mirror]);
            }
        }

        SyncNavWithTerrain(terrain, nav);
        ResourceBlocking.Mark(nav, terrain, resources);
        bool[] 可达 = 圣物落点布置.计算区域可达(terrain, nav, 属于中性岛);
        var 圣物 = 圣物落点布置.生成(
            _width, _height, new SimRng(MixSeed(seed) ^ 圣物落点布置.圣物种子盐),
            圣物落点布置.标准数量,
            (格X, 格Y) => 属于中性岛(格X, 格Y) && 可达[格Y * _width + 格X]
                && IsFreeSpot(occupied, terrain, nav, 格X, 格Y, false),
            Array.Empty<PlayerStart>(), playerCount > 1);
        return new MapData(
            "islands", seed, terrain, nav, resources: resources, starts: starts,
            圣物落点列表: 圣物);
    }

    private static long MixSeed(long seed) => seed ^ 0x2545F4914F6CDD1DL;

    private List<PlayerStart> BuildStarts(int playerCount) =>
        MapStarts.Compute(_width, _height, playerCount);

    private static bool IsMirrorTarget(int index) => index == 1;

    private static int MirrorOf(int index) => index == 0 ? 1 : -1;

    /// <summary>在起始点周围挖出一片圆形草地小岛，并把岛内格子从水面阻塞中放通。</summary>
    private void CarveIsland(TerrainGrid terrain, NavGrid nav, PlayerStart start)
    {
        int centerX = start.X + TownCenterSize / 2;
        int centerY = start.Y + TownCenterSize / 2;
        int radiusSq = IslandRadius * IslandRadius;
        for (int y = centerY - IslandRadius; y <= centerY + IslandRadius; y++)
        {
            for (int x = centerX - IslandRadius; x <= centerX + IslandRadius; x++)
            {
                if (!terrain.InBounds(x, y))
                {
                    continue;
                }
                int dx = x - centerX;
                int dy = y - centerY;
                if (dx * dx + dy * dy > radiusSq)
                {
                    continue;
                }
                terrain.Set(x, y, TerrainGrid.TypeGrass, 0);
                nav.SetBlocked(x, y, false);
            }
        }
    }

    /// <summary>中性岛半径：随地图尺寸缩放，供圣物在公共中立岛上投放，玩家须渡海争夺。</summary>
    private int 中性岛半径 => Math.Max(2, Math.Min(5, Math.Min(_width, _height) / 12));

    /// <summary>判定某格是否落在中央中性岛内；用半格双倍坐标保证偶数边长地图也沿中轴严格对称。</summary>
    private bool 属于中性岛(int x, int y)
    {
        int 半径 = 中性岛半径;
        int dx = Math.Abs(2 * x + 1 - _width);
        int dy = Math.Abs(2 * y + 1 - _height);
        return dx * dx + dy * dy <= 4 * 半径 * 半径;
    }

    /// <summary>在地图中央挖出一座与出生岛分离的中性岛，作为圣物落点。</summary>
    private void 挖中性岛(TerrainGrid terrain, NavGrid nav)
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                if (!属于中性岛(x, y))
                {
                    continue;
                }
                terrain.Set(x, y, TerrainGrid.TypeGrass, 0);
                nav.SetBlocked(x, y, false);
            }
        }
    }

    private static void MarkTownCenter(HashSet<long> occupied, PlayerStart start)
    {
        for (int y = start.Y; y < start.Y + TownCenterSize; y++)
        {
            for (int x = start.X; x < start.X + TownCenterSize; x++)
            {
                occupied.Add(CellKey(x, y));
            }
        }
    }

    private void AddIslandResources(
        List<ResourcePoint> resources,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        SimRng rng,
        PlayerStart start)
    {
        int centerX = start.X + TownCenterSize / 2;
        int centerY = start.Y + TownCenterSize / 2;
        foreach ((long subtype, long type, int count, long amount, int minR, int maxR) in LandClusters)
        {
            for (int index = 0; index < count; index++)
            {
                if (TryPlaceSpot(rng, occupied, terrain, nav, centerX, centerY, minR, maxR, false, out int x, out int y))
                {
                    resources.Add(new ResourcePoint(type, x, y, amount, subtype));
                }
            }
        }
        for (int index = 0; index < FishCount; index++)
        {
            if (TryPlaceSpot(rng, occupied, terrain, nav, centerX, centerY, IslandRadius + 1, IslandRadius + 4, true, out int x, out int y))
            {
                resources.Add(new ResourcePoint(GameSim.ResourceFood, x, y, FishAmount, ResourceSubtype.Fish));
            }
        }
    }

    private bool TryPlaceSpot(
        SimRng rng,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        int centerX,
        int centerY,
        int minR,
        int maxR,
        bool water,
        out int x,
        out int y)
    {
        for (int attempt = 0; attempt < PlacementAttempts; attempt++)
        {
            int dx = (int)rng.NextIntRange(-maxR, maxR);
            int dy = (int)rng.NextIntRange(-maxR, maxR);
            int distance = Math.Max(Math.Abs(dx), Math.Abs(dy));
            if (distance < minR)
            {
                continue;
            }
            int candidateX = centerX + dx;
            int candidateY = centerY + dy;
            if (IsFreeSpot(occupied, terrain, nav, candidateX, candidateY, water))
            {
                occupied.Add(CellKey(candidateX, candidateY));
                x = candidateX;
                y = candidateY;
                return true;
            }
        }
        x = 0;
        y = 0;
        return false;
    }

    private bool IsFreeSpot(
        HashSet<long> occupied, TerrainGrid terrain, NavGrid nav, int x, int y, bool water)
    {
        if (x < 1 || y < 1 || x >= _width - 1 || y >= _height - 1)
        {
            return false;
        }
        if (occupied.Contains(CellKey(x, y)))
        {
            return false;
        }
        if (water)
        {
            return terrain.IsWater(x, y) && !nav.IsBuildingBlocked(x, y);
        }
        byte type = terrain.TypeAt(x, y);
        if (type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff)
        {
            return false;
        }
        if (nav.IsTerrainBlocked(x, y) || nav.IsBuildingBlocked(x, y))
        {
            return false;
        }
        return true;
    }

    private void MirrorRange(
        List<ResourcePoint> resources,
        int fromIndex,
        HashSet<long> occupied,
        TerrainGrid terrain,
        NavGrid nav,
        PlayerStart mirrorStart)
    {
        int count = resources.Count;
        for (int index = fromIndex; index < count; index++)
        {
            ResourcePoint source = resources[index];
            int mirroredX = _width - 1 - source.X;
            bool water = terrain.IsWater(source.X, source.Y);
            if (IsFreeSpot(occupied, terrain, nav, mirroredX, source.Y, water))
            {
                occupied.Add(CellKey(mirroredX, source.Y));
                resources.Add(new ResourcePoint(source.Type, mirroredX, source.Y, source.Amount, source.Subtype));
            }
        }
    }

    private void SyncNavWithTerrain(TerrainGrid terrain, NavGrid nav)
    {
        for (int y = 0; y < _height; y++)
        {
            for (int x = 0; x < _width; x++)
            {
                byte type = terrain.TypeAt(x, y);
                if (type == TerrainGrid.TypeWater || type == TerrainGrid.TypeCliff)
                {
                    nav.SetBlocked(x, y, true);
                }
            }
        }
    }

    private static long CellKey(int x, int y) => ((long)x << 32) ^ (y & 0xFFFF_FFFFL);
}
