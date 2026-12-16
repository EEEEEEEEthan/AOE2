using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AoeSim;

/// <summary>地图上的一处资源点：类型沿用 GameSim 的资源常量，坐标是格子中心所在格。</summary>
public sealed class ResourcePoint
{
    public ResourcePoint(long type, int x, int y, long amount, long subtype = 0)
    {
        Type = type;
        X = x;
        Y = y;
        Amount = amount;
        Subtype = subtype;
    }

    public long Type { get; }
    public int X { get; }
    public int Y { get; }
    public long Amount { get; }
    public long Subtype { get; }
}

/// <summary>地图上的一处野生动物出生点：Subtype 是 <see cref="AnimalSpecies"/> 物种。</summary>
public sealed class AnimalSpawn
{
    public AnimalSpawn(long species, int x, int y)
    {
        Species = species;
        X = x;
        Y = y;
    }

    public long Species { get; }
    public int X { get; }
    public int Y { get; }
}

/// <summary>地图上的一处圣物落点：坐标为圣物所在格中心。</summary>
public sealed class 圣物落点
{
    public 圣物落点(int 横坐标, int 纵坐标)
    {
        this.横坐标 = 横坐标;
        this.纵坐标 = 纵坐标;
    }

    public int 横坐标 { get; }
    public int 纵坐标 { get; }
}

/// <summary>一个玩家的起始位置：X/Y 是城镇中心 4×4 占地的左上角格。</summary>
public sealed class PlayerStart
{
    public PlayerStart(int team, int x, int y)
    {
        Team = team;
        X = x;
        Y = y;
    }

    public int Team { get; }
    public int X { get; }
    public int Y { get; }
}

/// <summary>
/// 一名玩家的开局配置：文明、四项起始资源与外交队伍，按 team（玩家编号）索引。
/// <see cref="队伍"/> 是同队分组编号：同值即同盟、异值即敌对；缺省时（旧地图或未设置）
/// 退回玩家编号，即各自成队、互为敌对，保持原有行为。
/// </summary>
public sealed class PlayerSetting
{
    public PlayerSetting(
        int team, int civ, long wood, long food, long gold, long stone, int 队伍 = -1)
    {
        Team = team;
        Civ = civ;
        Wood = wood;
        Food = food;
        Gold = gold;
        Stone = stone;
        this.队伍 = 队伍 < 0 ? team : 队伍;
    }

    public int Team { get; }
    public int Civ { get; }
    public long Wood { get; }
    public long Food { get; }
    public long Gold { get; }
    public long Stone { get; }
    /// <summary>外交队伍编号：同值同盟、异值敌对，缺省时等于玩家编号。</summary>
    public int 队伍 { get; }

    public static PlayerSetting Default(int team) => new(
        team, 0, MapSetup.StartingWood, MapSetup.StartingFood,
        MapSetup.StartingGold, MapSetup.StartingStone);
}

/// <summary>
/// 地图数据：把 TerrainGrid（高度/类型）与 NavGrid（建筑与障碍占位）打包成可存读的格式，
/// 并附带生成器产出、由起始布置系统消费的资源点与玩家起始位置。
/// JSON 里 types / blocked 是按行优先的逐格数组，vertexHeights 是 (宽 + 1) × (高 + 1)
/// 的共享顶点高度场；heights 为逐格最高角高度，用于兼容旧地图与外部读取。
/// 一份地图既有渲染用的顶点高度，也有模拟用的可走性，但两个网格仍然互相独立。
/// placements 是出生点/资源点/建筑等编辑器放置元数据，缺省为空且向后兼容。
/// players 是各玩家的文明与起始资源；旧地图没有该字段时按出生点补默认值。
/// </summary>
public sealed class MapData
{
    public string Name { get; private set; }
    public long Seed { get; private set; }
    public TerrainGrid Terrain { get; }
    public NavGrid Nav { get; }
    public IReadOnlyList<MapPlacement> Placements => _placements;
    public IReadOnlyList<ResourcePoint> Resources { get; private set; }
    public IReadOnlyList<AnimalSpawn> Animals { get; private set; }
    public IReadOnlyList<圣物落点> 圣物落点列表 { get; private set; }
    public IReadOnlyList<PlayerStart> Starts { get; private set; }
    public IReadOnlyList<PlayerSetting> Players { get; private set; }

    /// <summary>存档是否显式记录了玩家配置；旧地图为 false，开局时沿用调用方的文明参数。</summary>
    public bool HasPlayerSettings { get; }

    public int Width => Terrain.Width;
    public int Height => Terrain.Height;

    private readonly List<MapPlacement> _placements;

    public MapData(
        string name,
        long seed,
        TerrainGrid terrain,
        NavGrid nav,
        IEnumerable<MapPlacement>? placements = null,
        IReadOnlyList<ResourcePoint>? resources = null,
        IReadOnlyList<PlayerStart>? starts = null,
        IReadOnlyList<AnimalSpawn>? animals = null,
        IReadOnlyList<PlayerSetting>? players = null,
        IReadOnlyList<圣物落点>? 圣物落点列表 = null)
    {
        if (terrain.Width != nav.Width || terrain.Height != nav.Height)
        {
            throw new ArgumentException("terrain and nav dimensions must match");
        }
        Name = name;
        Seed = seed;
        Terrain = terrain;
        Nav = nav;
        _placements = placements == null
            ? new List<MapPlacement>()
            : new List<MapPlacement>(placements);
        Resources = resources ?? Array.Empty<ResourcePoint>();
        Animals = animals ?? Array.Empty<AnimalSpawn>();
        this.圣物落点列表 = 圣物落点列表 ?? Array.Empty<圣物落点>();
        Starts = starts ?? Array.Empty<PlayerStart>();
        HasPlayerSettings = players != null;
        Players = NormalizePlayers(players, Starts);
    }

    /// <summary>取某玩家的开局配置；未记录该 team 时返回 null。</summary>
    public PlayerSetting? PlayerSettingFor(int team)
    {
        foreach (PlayerSetting setting in Players)
        {
            if (setting.Team == team)
            {
                return setting;
            }
        }
        return null;
    }

    /// <summary>按 team 顺序产出开局文明数组，供 GameSim 的 civIds 入口使用。</summary>
    public long[] CivIdsForMatch(int playerCount)
    {
        var civIds = new long[playerCount];
        for (int team = 0; team < playerCount; team++)
        {
            civIds[team] = PlayerSettingFor(team)?.Civ ?? 0;
        }
        return civIds;
    }

    /// <summary>
    /// 按 team 顺序产出外交队伍数组，供 GameSim 的 playerTeams 入口使用。
    /// 地图未记录玩家配置时按玩家编号各自成队，等价于旧地图的默认行为。
    /// </summary>
    public long[] 开局队伍(int playerCount)
    {
        var teams = new long[playerCount];
        for (int team = 0; team < playerCount; team++)
        {
            teams[team] = PlayerSettingFor(team)?.队伍 ?? team;
        }
        return teams;
    }

    /// <summary>保留显式配置的玩家，并为缺少配置的出生点补默认值，保证每名玩家都有开局数据。</summary>
    private static List<PlayerSetting> NormalizePlayers(
        IReadOnlyList<PlayerSetting>? players, IReadOnlyList<PlayerStart> starts)
    {
        var result = new List<PlayerSetting>();
        var seenTeams = new HashSet<int>();
        if (players != null)
        {
            foreach (PlayerSetting setting in players)
            {
                if (seenTeams.Add(setting.Team))
                {
                    result.Add(setting);
                }
            }
        }
        foreach (PlayerStart start in starts)
        {
            if (seenTeams.Add(start.Team))
            {
                result.Add(PlayerSetting.Default(start.Team));
            }
        }
        return result;
    }

    public string ToJson()
    {
        int cells = Width * Height;
        int vertexCells = Terrain.VertexWidth * Terrain.VertexHeight;
        var types = new int[cells];
        var heights = new int[cells];
        var vertexHeights = new int[vertexCells];
        var blocked = new int[cells];
        var resourceBlocked = new int[cells];
        for (int index = 0; index < cells; index++)
        {
            types[index] = Terrain.Types[index];
            heights[index] = Terrain.HeightAt(index % Width, index / Width);
            blocked[index] = Nav.Blocked[index] == NavGrid.CostBlocked ? 1 : 0;
            resourceBlocked[index] = Nav.ResourceBlocked[index] == NavGrid.CostBlocked ? 1 : 0;
        }
        for (int index = 0; index < vertexCells; index++)
        {
            vertexHeights[index] = Terrain.VertexHeights[index];
        }
        var resources = new ResourceDto[Resources.Count];
        for (int index = 0; index < Resources.Count; index++)
        {
            ResourcePoint point = Resources[index];
            resources[index] = new ResourceDto
            {
                Type = point.Type,
                X = point.X,
                Y = point.Y,
                Amount = point.Amount,
                Subtype = point.Subtype,
            };
        }
        var animals = new AnimalDto[Animals.Count];
        for (int index = 0; index < Animals.Count; index++)
        {
            AnimalSpawn animal = Animals[index];
            animals[index] = new AnimalDto
            {
                Species = animal.Species,
                X = animal.X,
                Y = animal.Y,
            };
        }
        var 圣物存档 = new 圣物落点存档项[圣物落点列表.Count];
        for (int 序号 = 0; 序号 < 圣物落点列表.Count; 序号++)
        {
            圣物落点 落点 = 圣物落点列表[序号];
            圣物存档[序号] = new 圣物落点存档项
            {
                横坐标 = 落点.横坐标,
                纵坐标 = 落点.纵坐标,
            };
        }
        var starts = new StartDto[Starts.Count];
        for (int index = 0; index < Starts.Count; index++)
        {
            PlayerStart start = Starts[index];
            starts[index] = new StartDto { Team = start.Team, X = start.X, Y = start.Y };
        }
        PlayerDto[]? players = null;
        if (HasPlayerSettings)
        {
            players = new PlayerDto[Players.Count];
            for (int index = 0; index < Players.Count; index++)
            {
                PlayerSetting player = Players[index];
                players[index] = new PlayerDto
                {
                    Team = player.Team,
                    Civ = player.Civ,
                    Wood = player.Wood,
                    Food = player.Food,
                    Gold = player.Gold,
                    Stone = player.Stone,
                    队伍 = player.队伍,
                };
            }
        }
        var dto = new MapDto
        {
            Name = Name,
            Seed = Seed,
            Width = Width,
            Height = Height,
            Types = types,
            Heights = heights,
            VertexHeights = vertexHeights,
            Blocked = blocked,
            ResourceBlocked = resourceBlocked,
            Placements = _placements.ConvertAll(placement => placement.Clone()).ToArray(),
            Resources = resources,
            Animals = animals,
            圣物落点列表 = 圣物存档,
            Starts = starts,
            Players = players,
        };
        return JsonSerializer.Serialize(dto, JsonOptions);
    }

    public static MapData FromJson(string json)
    {
        MapDto? dto = JsonSerializer.Deserialize<MapDto>(json, JsonOptions);
        if (dto == null || dto.Width <= 0 || dto.Height <= 0)
        {
            throw new ArgumentException("invalid map json");
        }
        int cells = dto.Width * dto.Height;
        int vertexCells = (dto.Width + 1) * (dto.Height + 1);
        if (dto.Types.Length != cells)
        {
            throw new ArgumentException("terrain array size mismatch");
        }
        var terrain = new TerrainGrid(dto.Width, dto.Height);
        var nav = new NavGrid(dto.Width, dto.Height);
        if (dto.VertexHeights.Length == vertexCells)
        {
            for (int index = 0; index < vertexCells; index++)
            {
                terrain.VertexHeights[index] = (byte)dto.VertexHeights[index];
            }
        }
        else if (dto.Heights.Length == cells)
        {
            terrain.ExpandCellHeights(dto.Heights);
        }
        else
        {
            throw new ArgumentException("terrain height array size mismatch");
        }
        for (int index = 0; index < cells; index++)
        {
            terrain.Types[index] = (byte)dto.Types[index];
            if (dto.Blocked.Length == cells)
            {
                nav.Blocked[index] = dto.Blocked[index] != 0 ? NavGrid.CostBlocked : (byte)0;
            }
            if (dto.ResourceBlocked != null && dto.ResourceBlocked.Length == cells)
            {
                nav.ResourceBlocked[index] = dto.ResourceBlocked[index] != 0 ? NavGrid.CostBlocked : (byte)0;
            }
        }
        var placements = new List<MapPlacement>();
        foreach (MapPlacement placement in dto.Placements ?? Array.Empty<MapPlacement>())
        {
            placements.Add(placement.Clone());
        }
        var resources = new List<ResourcePoint>();
        if (dto.Resources != null)
        {
            foreach (ResourceDto point in dto.Resources)
            {
                resources.Add(new ResourcePoint(point.Type, point.X, point.Y, point.Amount, point.Subtype));
            }
        }
        var animals = new List<AnimalSpawn>();
        if (dto.Animals != null)
        {
            foreach (AnimalDto animal in dto.Animals)
            {
                animals.Add(new AnimalSpawn(animal.Species, animal.X, animal.Y));
            }
        }
        var 圣物落点集 = new List<圣物落点>();
        if (dto.圣物落点列表 != null)
        {
            foreach (圣物落点存档项 存档项 in dto.圣物落点列表)
            {
                圣物落点集.Add(new 圣物落点(存档项.横坐标, 存档项.纵坐标));
            }
        }
        var starts = new List<PlayerStart>();
        if (dto.Starts != null)
        {
            foreach (StartDto start in dto.Starts)
            {
                starts.Add(new PlayerStart(start.Team, start.X, start.Y));
            }
        }
        else if (dto.Resources == null && placements.Count > 0)
        {
            MapScenario scenario = MapScenarioBuilder.FromPlacements(placements, terrain);
            resources = scenario.Resources;
            starts = scenario.Starts;
            animals = scenario.Animals;
        }
        List<PlayerSetting>? players = null;
        if (dto.Players != null)
        {
            players = new List<PlayerSetting>();
            foreach (PlayerDto player in dto.Players)
            {
                players.Add(new PlayerSetting(
                    player.Team, player.Civ, player.Wood, player.Food, player.Gold,
                    player.Stone, player.队伍 ?? -1));
            }
        }
        return new MapData(
            dto.Name, dto.Seed, terrain, nav, placements, resources, starts, animals, players, 圣物落点集);
    }

    /// <summary>种子与最终布局的确定性摘要：同种子同地图必须逐项一致。</summary>
    public long Checksum()
    {
        long hash = SimWorld.FnvOffset;
        hash = SimWorld.HashText(hash, Name);
        hash = SimWorld.HashInt(hash, Seed);
        hash = SimWorld.HashInt(hash, Width);
        hash = SimWorld.HashInt(hash, Height);
        hash = SimWorld.HashInt(hash, Terrain.Checksum());
        foreach (byte value in Nav.Blocked)
        {
            hash = ((hash ^ value) * SimWorld.FnvPrime) & SimWorld.Mask32;
        }
        foreach (byte value in Nav.ResourceBlocked)
        {
            hash = ((hash ^ value) * SimWorld.FnvPrime) & SimWorld.Mask32;
        }
        foreach (MapPlacement placement in _placements)
        {
            hash = SimWorld.HashText(hash, placement.Kind);
            hash = SimWorld.HashInt(hash, placement.X);
            hash = SimWorld.HashInt(hash, placement.Y);
            hash = SimWorld.HashInt(hash, placement.Team);
            hash = SimWorld.HashInt(hash, placement.NodeType);
            hash = SimWorld.HashInt(hash, placement.Subtype);
            hash = SimWorld.HashInt(hash, placement.Amount);
            hash = SimWorld.HashInt(hash, placement.BuildingType);
            hash = SimWorld.HashInt(hash, placement.UnitType);
        }
        foreach (ResourcePoint point in Resources)
        {
            hash = SimWorld.HashInt(hash, point.Type);
            hash = SimWorld.HashInt(hash, point.X);
            hash = SimWorld.HashInt(hash, point.Y);
            hash = SimWorld.HashInt(hash, point.Amount);
            hash = SimWorld.HashInt(hash, point.Subtype);
        }
        foreach (AnimalSpawn animal in Animals)
        {
            hash = SimWorld.HashInt(hash, animal.Species);
            hash = SimWorld.HashInt(hash, animal.X);
            hash = SimWorld.HashInt(hash, animal.Y);
        }
        foreach (圣物落点 落点 in 圣物落点列表)
        {
            hash = SimWorld.HashInt(hash, 落点.横坐标);
            hash = SimWorld.HashInt(hash, 落点.纵坐标);
        }
        foreach (PlayerStart start in Starts)
        {
            hash = SimWorld.HashInt(hash, start.Team);
            hash = SimWorld.HashInt(hash, start.X);
            hash = SimWorld.HashInt(hash, start.Y);
        }
        foreach (PlayerSetting player in Players)
        {
            hash = SimWorld.HashInt(hash, player.Team);
            hash = SimWorld.HashInt(hash, player.Civ);
            hash = SimWorld.HashInt(hash, player.Wood);
            hash = SimWorld.HashInt(hash, player.Food);
            hash = SimWorld.HashInt(hash, player.Gold);
            hash = SimWorld.HashInt(hash, player.Stone);
            hash = SimWorld.HashInt(hash, player.队伍);
        }
        return hash;
    }

    public static MapData Load(string path) => FromJson(File.ReadAllText(path));

    public void Save(string path) => File.WriteAllText(path, ToJson());

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private sealed class MapDto
    {
        public string Name { get; set; } = "";
        public long Seed { get; set; }
        public int Width { get; set; }
        public int Height { get; set; }
        public int[] Types { get; set; } = Array.Empty<int>();
        public int[] Heights { get; set; } = Array.Empty<int>();
        public int[] VertexHeights { get; set; } = Array.Empty<int>();
        public int[] Blocked { get; set; } = Array.Empty<int>();
        public int[]? ResourceBlocked { get; set; } = Array.Empty<int>();
        public MapPlacement[]? Placements { get; set; } = Array.Empty<MapPlacement>();
        public ResourceDto[]? Resources { get; set; }
        public AnimalDto[]? Animals { get; set; }
        [JsonPropertyName("relics")]
        public 圣物落点存档项[]? 圣物落点列表 { get; set; }
        public StartDto[]? Starts { get; set; }
        public PlayerDto[]? Players { get; set; }
    }

    private sealed class ResourceDto
    {
        public long Type { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
        public long Amount { get; set; }
        public long Subtype { get; set; }
    }

    private sealed class AnimalDto
    {
        public long Species { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private sealed class 圣物落点存档项
    {
        [JsonPropertyName("x")]
        public int 横坐标 { get; set; }

        [JsonPropertyName("y")]
        public int 纵坐标 { get; set; }
    }

    private sealed class StartDto
    {
        public int Team { get; set; }
        public int X { get; set; }
        public int Y { get; set; }
    }

    private sealed class PlayerDto
    {
        public int Team { get; set; }
        public int Civ { get; set; }
        public long Wood { get; set; }
        public long Food { get; set; }
        public long Gold { get; set; }
        public long Stone { get; set; }
        [JsonPropertyName("alliance")]
        public int? 队伍 { get; set; }
    }
}
