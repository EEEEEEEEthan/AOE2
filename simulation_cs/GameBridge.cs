using Godot;

namespace AOE2Framework;

/// <summary>本地局入口：内嵌本机服务器跑 C# 模拟，客户端只消费快照；表现层经此读状态。</summary>
/// <remarks>
/// 纯门面：本身只保留对局核心状态（会话/地形/导航网格/推进累积器）与开局参数，
/// 存档、录像、联机三块职责分别委托给 <see cref="对局存档服务"/>、<see cref="录像服务"/>、
/// <see cref="联机会话"/>，它们各自持有自己的状态。具体职责仍按 partial 文件分到
/// <c>GameBridge.Match</c>（开局）/ <c>.Save</c>（存读档）/ <c>.Replay</c>（录像）/
/// <c>.Network</c>（联机接入）/ <c>.Commands</c>（指令封装）/ <c>.Queries</c>（查询）/
/// <c>.Snapshot</c>（快照投影）。纯数据变换进一步委托给
/// <see cref="CommandFactory"/>、<see cref="GameQueries"/>、<see cref="SnapshotProjector"/>。
/// </remarks>
[GlobalClass]
public partial class GameBridge : Node, 对局服务上下文
{
    private const double TickSeconds = 1.0 / 30.0;
    private const int MaxStepsPerFrame = 6;
    private const int DefaultTicksPerTurn = 6;

    private readonly 对局存档服务 _存档服务;
    private readonly 录像服务 _录像服务;
    private readonly 联机会话 _联机会话;

    private AoeSim.ILocalSession? _session;
    private AoeSim.NavGrid? _grid;
    private AoeSim.TerrainGrid? _terrain;
    private double _accumulator;
    private AoeSim.MapData? _map;
    private long _seed = 20261127;
    private int _playerCount = 2;
    private int _aiDifficulty = 1;
    private AoeSim.MapType _mapType = AoeSim.MapType.Arabia;
    private string _sourceMapPath = "";
    private long[] _startingResources =
    {
        AoeSim.MapSetup.StartingWood, AoeSim.MapSetup.StartingFood,
        AoeSim.MapSetup.StartingGold, AoeSim.MapSetup.StartingStone,
    };
    private int _startingAge = (int)AoeSim.TechCatalog.AgeDark;
    private string _tutorialId = "";
    private readonly SnapshotProjector _snapshotProjector = new();

    public GameBridge()
    {
        _存档服务 = new 对局存档服务();
        _录像服务 = new 录像服务();
        _联机会话 = new 联机会话();
    }

    public bool HasSession => _session != null || _联机会话.已连接;

    /// <summary>后端「标准」胜利条件位掩码，供表现层显示默认选项，避免两端默认值漂移。</summary>
    public int StandardVictoryRules => (int)AoeSim.MatchConfig.Standard.Rules;

    public bool IsReplay => _录像服务.是否回放;

    public bool IsRemote => _联机会话.已连接;

    /// <summary>是否为联机对局；本地/录像/回放下聊天与信号只在本地回显。</summary>
    public bool IsMultiplayer => _联机会话.已连接;

    public string LastReplayError => _录像服务.最近错误;

    public string LastMapError { get; private set; } = "";

    public string LastMatchError => _存档服务.最近错误;

    public int MyTeam => _联机会话.已连接
        ? (int)_联机会话.座位
        : (int)(_session?.Server.ViewTeam ?? 0);

    private AoeSim.SimulationClient? ClientState => _联机会话.客户端?.State ?? _session?.Client;

    public override void _ExitTree() => _联机会话.停止专用服务器();

    public void Step(double delta)
    {
        if (_联机会话.已连接)
        {
            _联机会话.补齐远端世界(this);
            return;
        }
        if (_session == null)
        {
            return;
        }
        if (_录像服务.是否回放)
        {
            _录像服务.推进回放(delta);
            return;
        }
        _accumulator += delta;
        int steps = 0;
        while (_accumulator >= TickSeconds && steps < MaxStepsPerFrame)
        {
            long checksum = _session.Step();
            _accumulator -= TickSeconds;
            steps += 1;
            if (_录像服务.有录制器)
            {
                _录像服务.记录Tick(_session.Server.Sim, checksum);
            }
        }
        if (steps > 0 && _map != null && !MatchEnded())
        {
            _存档服务.累计自动存档(this, steps * TickSeconds);
        }
    }

    private AoeSim.PlayerSnapshot? MyPlayerSnapshot()
    {
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null || MyTeam < 0 || MyTeam >= frame.Players.Length)
        {
            return null;
        }
        return frame.Players[MyTeam];
    }

    private static long[]? ToLongs(int[]? values)
    {
        if (values == null)
        {
            return null;
        }
        var result = new long[values.Length];
        for (int index = 0; index < values.Length; index++)
        {
            result[index] = values[index];
        }
        return result;
    }

    private static AoeSim.MatchConfig BuildMatchConfig(int victoryRules, int visibilityMode = 0) => new()
    {
        Rules = victoryRules < 0
            ? AoeSim.MatchConfig.Standard.Rules
            : (AoeSim.VictoryCondition)victoryRules,
        Visibility = System.Enum.IsDefined(typeof(AoeSim.VisionMode), visibilityMode)
            ? (AoeSim.VisionMode)visibilityMode
            : AoeSim.VisionMode.Normal,
    };

    private static string ResolveMapPath(string path)
    {
        if (path.StartsWith("res://", System.StringComparison.Ordinal)
            || path.StartsWith("user://", System.StringComparison.Ordinal))
        {
            return Godot.ProjectSettings.GlobalizePath(path);
        }
        return path;
    }

    private static void CompleteBuilding(AoeSim.GameSim sim, long id)
    {
        long type = sim.World.GetValue(
            id, AoeSim.SimComponents.Building, AoeSim.SimComponents.BuildingType);
        sim.World.SetValue(
            id, AoeSim.SimComponents.Building, AoeSim.SimComponents.Progress,
            AoeSim.BuildingTypes.BuildTicks(type));
        sim.World.SetValue(
            id, AoeSim.SimComponents.Building, AoeSim.SimComponents.State,
            AoeSim.BuildingSystem.StateComplete);
    }

    // ── 对局服务上下文 ─────────────────────────────────────────────

    AoeSim.ILocalSession? 对局服务上下文.会话 { get => _session; set => _session = value; }

    AoeSim.MapData? 对局服务上下文.地图 { get => _map; set => _map = value; }

    AoeSim.TerrainGrid? 对局服务上下文.地形 { get => _terrain; set => _terrain = value; }

    AoeSim.NavGrid? 对局服务上下文.导航网格 { get => _grid; set => _grid = value; }

    double 对局服务上下文.推进累积器 { get => _accumulator; set => _accumulator = value; }

    long 对局服务上下文.种子 { get => _seed; set => _seed = value; }

    int 对局服务上下文.玩家数 { get => _playerCount; set => _playerCount = value; }

    int 对局服务上下文.电脑难度 { get => _aiDifficulty; set => _aiDifficulty = value; }

    string 对局服务上下文.源地图路径 { get => _sourceMapPath; set => _sourceMapPath = value; }

    string 对局服务上下文.教程编号 { get => _tutorialId; set => _tutorialId = value; }

    bool 对局服务上下文.处于联机 => _联机会话.已连接;

    bool 对局服务上下文.处于回放 => _录像服务.是否回放;

    bool 对局服务上下文.处于教程 => HasTutorial;

    void 对局服务上下文.重置快照缓存() => ResetBatchCache();

    void 对局服务上下文.挂载节点(Godot.Node 节点) => AddChild(节点);

    void 对局服务上下文.停止回放() => _录像服务.停止回放();
}
