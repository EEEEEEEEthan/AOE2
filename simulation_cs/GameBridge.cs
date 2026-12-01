using Godot;

namespace AOE2Framework;

/// <summary>本地局入口：内嵌本机服务器跑 C# 模拟，客户端只消费快照；表现层经此读状态。</summary>
/// <remarks>
/// 薄门面：本身只保留会话生命周期与每帧推进，具体职责按 partial 文件拆到
/// <c>GameBridge.Match</c>（开局）/ <c>.Save</c>（存读档）/ <c>.Replay</c>（录像）/
/// <c>.Network</c>（联机接入）/ <c>.Commands</c>（指令封装）/ <c>.Queries</c>（查询）/
/// <c>.Snapshot</c>（快照投影）。纯数据变换进一步委托给
/// <see cref="CommandFactory"/>、<see cref="GameQueries"/>、<see cref="SnapshotProjector"/>。
/// </remarks>
[GlobalClass]
public partial class GameBridge : Node
{
    private const double TickSeconds = 1.0 / 30.0;
    private const int MaxStepsPerFrame = 6;
    private const int DefaultTicksPerTurn = 6;

    private AoeSim.ILocalSession? _session;
    private AoeSim.ReplayRecorder? _recorder;
    private AoeSim.ReplaySession? _replay;
    private AoeSim.ReplayData? _replayData;
    private AoeSim.DedicatedServer? _dedicated;
    private MultiplayerSession? _multiplayer;
    private AoeSim.NavGrid? _grid;
    private AoeSim.TerrainGrid? _terrain;
    private double _accumulator;
    private bool _isReplay;
    private bool _replayPaused = true;
    private double _replaySpeed = 1.0;
    private string _savedReplayPath = "";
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
    private string _savedMatchPath = "";
    private double _autoSaveSeconds;
    private const double AutoSaveIntervalSeconds = 300.0;
    private readonly SnapshotProjector _snapshotProjector = new();

    public bool HasSession => _session != null || _multiplayer != null;

    /// <summary>后端「标准」胜利条件位掩码，供表现层显示默认选项，避免两端默认值漂移。</summary>
    public int StandardVictoryRules => (int)AoeSim.MatchConfig.Standard.Rules;

    public bool IsReplay => _isReplay;

    public bool IsRemote => _multiplayer != null;

    /// <summary>是否为联机对局；本地/录像/回放下聊天与信号只在本地回显。</summary>
    public bool IsMultiplayer => _multiplayer != null;

    public string LastReplayError { get; private set; } = "";

    public string LastMapError { get; private set; } = "";

    public string LastMatchError { get; private set; } = "";

    public int MyTeam => _multiplayer != null
        ? (int)_multiplayer.MySeat
        : (int)(_session?.Server.ViewTeam ?? 0);

    private AoeSim.SimulationClient? ClientState => _multiplayer?.Client?.State ?? _session?.Client;

    public override void _ExitTree()
    {
        _dedicated?.Stop();
        _dedicated = null;
    }

    public void Step(double delta)
    {
        if (_multiplayer != null)
        {
            PrepareRemoteWorld();
            return;
        }
        if (_session == null)
        {
            return;
        }
        if (_isReplay)
        {
            if (_replayPaused || _replay == null || _replay.Finished)
            {
                return;
            }
            _accumulator += delta * _replaySpeed;
            int replaySteps = 0;
            while (_accumulator >= TickSeconds && replaySteps < MaxStepsPerFrame && !_replay.Finished)
            {
                _replay.Step();
                _accumulator -= TickSeconds;
                replaySteps += 1;
            }
            return;
        }
        _accumulator += delta;
        int steps = 0;
        while (_accumulator >= TickSeconds && steps < MaxStepsPerFrame)
        {
            long checksum = _session.Step();
            _accumulator -= TickSeconds;
            steps += 1;
            if (_recorder != null)
            {
                NoteRecordedTick(_session.Server.Sim, checksum);
            }
        }
        if (steps > 0 && _map != null && !MatchEnded())
        {
            _autoSaveSeconds += steps * TickSeconds;
            if (_autoSaveSeconds >= AutoSaveIntervalSeconds)
            {
                _autoSaveSeconds = 0.0;
                AutoSaveMatch();
            }
        }
    }

    private void NoteRecordedTick(AoeSim.GameSim sim) => NoteRecordedTick(sim, sim.World.Checksum());

    private void NoteRecordedTick(AoeSim.GameSim sim, long checksum) =>
        _recorder?.NoteTick(sim.World.Tick, checksum);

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

    private static AoeSim.MatchConfig BuildMatchConfig(int victoryRules) => new()
    {
        Rules = victoryRules < 0
            ? AoeSim.MatchConfig.Standard.Rules
            : (AoeSim.VictoryCondition)victoryRules,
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
}
