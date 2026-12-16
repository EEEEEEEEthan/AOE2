using System;
using System.Collections.Generic;
using System.IO;

namespace AoeSim;

/// <summary>
/// 录像记录格式：头部（magic + 格式版本 + 协议版本）+ 初始地图与对局配置 + 按回合的已接受指令序列。
/// 回放时用同一份 <see cref="MapData"/> 与种子重建 <see cref="GameSim"/>，再按回合喂入指令，
/// 确定性保证每一步状态与录制时一致；文件尾附带最后 tick 与校验和用于对拍。
/// </summary>
public sealed class ReplayData
{
    public const string Magic = "AOE2REPLAY";
    public const int FormatVersion = 9;

    public string Name = "对局录像";
    public long CreatedUnix;
    public long Seed;
    public int PlayerCount;
    /// <summary>每个玩家所选文明，按玩家索引排列；空数组表示全部通用文明（旧版录像）。</summary>
    public int[] CivIds = System.Array.Empty<int>();
    /// <summary>玩家到队伍的映射，回放时据此重建同盟关系；旧版录像为空表示各玩家自成队伍。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();
    /// <summary>本局开局资源（木/食/金/石），回放重建对局时据此还原，缺省为空表示标准起始资源。</summary>
    public long[] StartingResources = System.Array.Empty<long>();
    /// <summary>本局起始时代；旧版录像缺省为黑暗时代。</summary>
    public int StartingAge = (int)TechCatalog.AgeDark;
    public int TicksPerTurn = 6;
    /// <summary>本局显示地图档位；旧版录像缺省普通战争迷雾。</summary>
    public VisionMode Visibility = VisionMode.Normal;
    public MatchConfig Config = MatchConfig.Standard;
    public string MapJson = "";
    public Dictionary<long, List<LockstepCommand>> Commands = new();
    public long FinalTick = -1;
    public long FinalChecksum;

    public long TotalCommands()
    {
        long total = 0;
        foreach (List<LockstepCommand> commands in Commands.Values)
        {
            total += commands.Count;
        }
        return total;
    }

    public void Save(string path)
    {
        string? directory = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        using FileStream file = File.Create(path);
        using var writer = new BinaryWriter(file, System.Text.Encoding.UTF8);
        writer.Write(Magic);
        writer.Write(FormatVersion);
        writer.Write(NetProtocol.Version);
        writer.Write(Name);
        writer.Write(CreatedUnix);
        writer.Write(Seed);
        writer.Write(PlayerCount);
        writer.Write(CivIds.Length);
        foreach (int civ in CivIds)
        {
            writer.Write(civ);
        }
        writer.Write(PlayerTeams.Length);
        foreach (long team in PlayerTeams)
        {
            writer.Write(team);
        }
        writer.Write(StartingResources.Length);
        foreach (long resource in StartingResources)
        {
            writer.Write(resource);
        }
        writer.Write(StartingAge);
        writer.Write(TicksPerTurn);
        writer.Write((int)Config.Rules);
        writer.Write(Config.WonderHoldTicks);
        writer.Write(Config.RelicHoldTicks);
        writer.Write(Config.ScoreTickLimit);
        writer.Write((int)Config.Visibility);
        writer.Write(Config.PopulationCapMax);
        writer.Write((int)Config.Mode);
        writer.Write(Config.战役任务编号 ?? "");
        writer.Write(Config.全科技);
        writer.Write(MapJson);
        var turns = new List<long>(Commands.Keys);
        turns.Sort();
        writer.Write(turns.Count);
        foreach (long turn in turns)
        {
            List<LockstepCommand> commands = Commands[turn];
            writer.Write(turn);
            writer.Write(commands.Count);
            foreach (LockstepCommand command in commands)
            {
                foreach (long field in command.ToArray())
                {
                    writer.Write(field);
                }
            }
        }
        writer.Write(FinalTick);
        writer.Write(FinalChecksum);
    }

    public static ReplayData Load(string path)
    {
        using FileStream file = File.OpenRead(path);
        using var reader = new BinaryReader(file, System.Text.Encoding.UTF8);
        ReplayData data = ReadHeader(reader);
        int turnCount = reader.ReadInt32();
        if (turnCount < 0)
        {
            throw new InvalidDataException("录像回合数量非法");
        }
        for (int turn = 0; turn < turnCount; turn++)
        {
            long turnNumber = reader.ReadInt64();
            int commandCount = reader.ReadInt32();
            if (commandCount < 0)
            {
                throw new InvalidDataException("录像指令数量非法");
            }
            var commands = new List<LockstepCommand>(commandCount);
            for (int index = 0; index < commandCount; index++)
            {
                if (!data.Commands.TryGetValue(turnNumber, out List<LockstepCommand>? bucket))
                {
                    bucket = new List<LockstepCommand>();
                    data.Commands[turnNumber] = bucket;
                }
                bucket.Add(LockstepCommand.FromArray(ReadFields(reader)));
            }
        }
        data.FinalTick = reader.ReadInt64();
        data.FinalChecksum = reader.ReadInt64();
        return data;
    }

    /// <summary>只解录像头部（含初始地图与文明），不解指令序列；Load 与 LoadInfo 共用。</summary>
    private static ReplayData ReadHeader(BinaryReader reader)
    {
        string magic = reader.ReadString();
        if (magic != Magic)
        {
            throw new InvalidDataException("不是有效的录像文件");
        }
        int format = reader.ReadInt32();
        // 版本 1 是未携带文明列的旧录像，版本 2 未携带队伍映射；都按默认值补齐后仍可回放。
        if (format < 1 || format > FormatVersion)
        {
            throw new InvalidDataException($"录像格式版本不兼容：文件 {format}，当前 {FormatVersion}");
        }
        int protocol = reader.ReadInt32();
        if (protocol < 1 || protocol > NetProtocol.Version)
        {
            throw new InvalidDataException($"录像协议版本不兼容：文件 {protocol}，当前 {NetProtocol.Version}");
        }
        var data = new ReplayData
        {
            Name = reader.ReadString(),
            CreatedUnix = reader.ReadInt64(),
            Seed = reader.ReadInt64(),
            PlayerCount = reader.ReadInt32(),
        };
        if (format >= 2)
        {
            int civCount = reader.ReadInt32();
            if (civCount < 0 || civCount > data.PlayerCount)
            {
                throw new InvalidDataException("录像文明数量非法");
            }
            var civs = new int[civCount];
            for (int index = 0; index < civCount; index++)
            {
                civs[index] = reader.ReadInt32();
            }
            data.CivIds = civs;
        }
        if (format >= 3)
        {
            int teamCount = reader.ReadInt32();
            if (teamCount < 0 || teamCount > data.PlayerCount)
            {
                throw new InvalidDataException("录像队伍映射数量非法");
            }
            var teams = new long[teamCount];
            for (int index = 0; index < teamCount; index++)
            {
                teams[index] = reader.ReadInt64();
            }
            data.PlayerTeams = teams;
        }
        if (format >= 4)
        {
            int resourceCount = reader.ReadInt32();
            if (resourceCount < 0)
            {
                throw new InvalidDataException("录像起始资源数量非法");
            }
            var resources = new long[resourceCount];
            for (int index = 0; index < resourceCount; index++)
            {
                resources[index] = reader.ReadInt64();
            }
            data.StartingResources = resources;
            data.StartingAge = reader.ReadInt32();
        }
        data.TicksPerTurn = reader.ReadInt32();
        var rules = (VictoryCondition)reader.ReadInt32();
        long wonder = reader.ReadInt64();
        long relic = reader.ReadInt64();
        long score = reader.ReadInt64();
        if (format >= 5)
        {
            var visibility = (VisionMode)reader.ReadInt32();
            data.Visibility = System.Enum.IsDefined(typeof(VisionMode), visibility)
                ? visibility
                : VisionMode.Normal;
        }
        long populationCapMax = format >= 6 ? reader.ReadInt64() : PopulationSystem.DefaultCapMax;
        var mode = format >= 7 ? (GameMode)reader.ReadInt32() : GameMode.Standard;
        string 战役任务编号 = format >= 9 ? reader.ReadString() : "";
        bool 全科技 = format >= 8 && reader.ReadBoolean();
        data.Config = new MatchConfig
        {
            Rules = rules,
            WonderHoldTicks = wonder,
            RelicHoldTicks = relic,
            ScoreTickLimit = score,
            Visibility = data.Visibility,
            PopulationCapMax = PopulationSystem.NormalizeCapMax(populationCapMax),
            Mode = System.Enum.IsDefined(typeof(GameMode), mode) ? mode : GameMode.Standard,
            战役任务编号 = 战役任务编号,
            全科技 = 全科技,
        };
        data.MapJson = reader.ReadString();
        if (string.IsNullOrEmpty(data.MapJson))
        {
            throw new InvalidDataException("录像缺少初始地图数据");
        }
        if (data.PlayerCount <= 0)
        {
            throw new InvalidDataException("录像玩家数量非法");
        }
        return data;
    }

    /// <summary>只解录像列表所需元信息（地图、文明、录制时间、最终 tick），并做损坏降级。</summary>
    public static ReplayInfo LoadInfo(string path)
    {
        var info = new ReplayInfo { Path = path };
        try
        {
            using FileStream file = File.OpenRead(path);
            using var reader = new BinaryReader(file, System.Text.Encoding.UTF8);
            ReplayData data = ReadHeader(reader);
            info.Name = data.Name;
            info.CreatedUnix = data.CreatedUnix;
            info.MapName = MapData.FromJson(data.MapJson).Name;
            info.CivNames = CivNamesOf(data.CivIds);
            if (file.Length < 16)
            {
                throw new InvalidDataException("录像文件缺少结尾信息");
            }
            file.Seek(-16, SeekOrigin.End);
            info.FinalTick = reader.ReadInt64();
        }
        catch (Exception error)
        {
            info.Ok = false;
            info.Error = error.Message;
            info.Name = System.IO.Path.GetFileName(path);
            info.MapName = "";
            info.CivNames = "";
            info.FinalTick = 0;
            info.CreatedUnix = 0;
        }
        return info;
    }

    /// <summary>文明名按「、」拼接；旧版录像没有文明列时统一降级为「通用」。</summary>
    private static string CivNamesOf(int[] civIds)
    {
        if (civIds.Length == 0)
        {
            return "通用";
        }
        var names = new List<string>(civIds.Length);
        foreach (int civId in civIds)
        {
            names.Add(CivilizationCatalog.Name(civId));
        }
        return string.Join("、", names);
    }

    private static long[] ReadFields(BinaryReader reader)
    {
        var fields = new long[LockstepCommand.FieldCount];
        for (int index = 0; index < fields.Length; index++)
        {
            fields[index] = reader.ReadInt64();
        }
        return fields;
    }
}

/// <summary>录像列表项：只解头部元信息与文件尾最终 tick，不解指令序列，供回放列表快速展示与损坏检测。</summary>
public sealed class ReplayInfo
{
    public string Path = "";
    public string Name = "";
    public string MapName = "";
    public string CivNames = "";
    public long FinalTick;
    public long CreatedUnix;
    public bool Ok = true;
    public string Error = "";
}

/// <summary>录制器：挂在服务器上只接收通过校验的指令，并记录每步落定后的 tick。最终校验和在保存时一次计算。</summary>
public sealed class ReplayRecorder : ICommandRecorder
{
    private readonly MapData _map;
    private readonly long _seed;
    private readonly int _playerCount;
    private readonly int _ticksPerTurn;
    private readonly MatchConfig _config;
    private readonly int[] _civIds;
    private readonly long[] _playerTeams;
    private readonly long[] _startingResources;
    private readonly int _startingAge;
    private readonly Dictionary<long, List<LockstepCommand>> _commands = new();

    public long LastTick { get; private set; } = -1;

    public ReplayRecorder(
        MapData map, long seed, int playerCount, int ticksPerTurn, MatchConfig config,
        int[]? civIds = null, long[]? playerTeams = null,
        long[]? startingResources = null, int startingAge = (int)TechCatalog.AgeDark)
    {
        _map = map;
        _seed = seed;
        _playerCount = playerCount;
        _ticksPerTurn = ticksPerTurn;
        _config = config;
        _civIds = civIds == null ? System.Array.Empty<int>() : (int[])civIds.Clone();
        _playerTeams = playerTeams == null ? System.Array.Empty<long>() : (long[])playerTeams.Clone();
        _startingResources = startingResources == null
            ? System.Array.Empty<long>()
            : (long[])startingResources.Clone();
        _startingAge = startingAge;
    }

    public void Record(long turn, LockstepCommand command)
    {
        if (!_commands.TryGetValue(turn, out List<LockstepCommand>? bucket))
        {
            bucket = new List<LockstepCommand>();
            _commands[turn] = bucket;
        }
        bucket.Add(command);
    }

    /// <summary>只记录 tick：录制期间不再每 tick 计算全量世界校验和。</summary>
    public void NoteTick(long tick)
    {
        if (tick >= LastTick)
        {
            LastTick = tick;
        }
    }

    public bool HasData => LastTick >= 0;

    /// <summary>最终世界校验和由持有当前模拟的一侧在保存时计算一次后传入。</summary>
    public ReplayData Build(long finalChecksum) => new()
    {
        Name = _map.Name,
        CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
        Seed = _seed,
        PlayerCount = _playerCount,
        CivIds = _civIds,
        PlayerTeams = _playerTeams,
        StartingResources = _startingResources,
        StartingAge = _startingAge,
        TicksPerTurn = _ticksPerTurn,
        Config = _config,
        MapJson = _map.ToJson(),
        Commands = new Dictionary<long, List<LockstepCommand>>(_commands),
        FinalTick = LastTick,
        FinalChecksum = finalChecksum,
    };
}

/// <summary>
/// 回放会话：用录像里的初始地图与配置重建对局，预先按回合填好已接受指令，
/// 之后每步只推进服务器，与本地局的服务器→快照链路完全一致。
/// </summary>
public sealed class ReplaySession : ILocalSession
{
    public ReplayData Data { get; }
    public SimulationServer Server { get; }
    public SimulationClient Client { get; }

    public long TotalTicks => Data.FinalTick;
    public bool ChecksumMismatch { get; private set; }
    public bool Finished => Data.FinalTick < 0 || Server.Sim.World.Tick >= Data.FinalTick;

    public ReplaySession(ReplayData data, long seekTick = 0)
    {
        Data = data;
        MapData map = MapData.FromJson(data.MapJson);
        long[]? civIds = data.CivIds.Length == 0
            ? null
            : System.Array.ConvertAll(data.CivIds, value => (long)value);
        GameSim sim = MapSetup.BuildGeneratedMatch(
            map, data.Seed, data.PlayerCount, data.TicksPerTurn, data.Config, civIds,
            data.PlayerTeams.Length > 0 ? data.PlayerTeams : null,
            data.StartingResources.Length > 0 ? data.StartingResources : null,
            data.StartingAge);
        Server = new SimulationServer(sim);
        Client = new SimulationClient();
        Client.ApplyStaticMap(StaticMapFrame.FromTerrain(sim.Terrain));
        // 回放是观战视角：不裁剪视野，渲染端在没有迷雾数据时直接隐藏迷雾。
        Server.ViewTeam = -1;
        foreach (KeyValuePair<long, List<LockstepCommand>> pair in data.Commands)
        {
            foreach (LockstepCommand command in pair.Value)
            {
                Server.EnqueueReplay(pair.Key, command);
            }
        }
        Client.ApplySnapshot(Server.Snapshot());
        // 起点至少推进到第 1 tick：第 0 tick 还没有视野，直接展示会是一片黑。
        long target = seekTick <= 0 ? 1 : Math.Min(seekTick, Math.Max(0, data.FinalTick));
        while (!Finished && sim.World.Tick < target)
        {
            Step();
        }
    }

    /// <summary>
    /// 切换回放观察视角：viewerTeam 为 -1 表示观战全图，&gt;=0 表示按该玩家的视野裁剪实体并附带迷雾数据。
    /// 切换后立即按新视角重建一份客户端快照，避免画面停留在旧视角。
    /// </summary>
    public void 设置观察方(long viewerTeam)
    {
        Server.ViewTeam = viewerTeam;
        Client.ApplySnapshot(Server.Snapshot());
    }

    /// <summary>回放是只读的，不接受任何新的玩家输入。</summary>
    public void Submit(CommandFrame frame)
    {
    }

    public void Step()
    {
        if (Finished)
        {
            return;
        }
        Server.Step();
        Client.ApplySnapshot(Server.Snapshot());
        // 只有抵达录像终点时才需要一次校验和，用于对拍录制时的 FinalChecksum。
        if (Data.FinalTick >= 0 && Server.Sim.World.Tick >= Data.FinalTick
            && Server.Checksum() != Data.FinalChecksum)
        {
            ChecksumMismatch = true;
        }
    }

    /// <summary>按需计算当前世界校验和。</summary>
    public long Checksum() => Server.Checksum();
}
