using Godot;

namespace AOE2Framework;

/// <summary>
/// 录像服务：持有录制器、回放会话与暂停/速度状态，负责录像保存、列表、加载、跳转与校验。
/// 对局推进与回放推进由门面调用本服务完成，服务本身不长期持有门面。
/// </summary>
internal sealed class 录像服务
{
    private const double 秒每刻 = 1.0 / 30.0;
    private const int 每帧最大步数 = 6;

    private AoeSim.ReplayRecorder? _录制器;
    private AoeSim.GameSim? _录制模拟;
    private AoeSim.ReplaySession? _回放会话;
    private AoeSim.ReplayData? _回放数据;
    private bool _是否回放;
    private bool _暂停 = true;
    private double _速度 = 1.0;
    private double _回放累积器;
    private string _已保存路径 = "";
    private long _观察玩家 = -1;
    private bool _显示迷雾;

    /// <summary>最近一次录像操作的失败原因；成功时清空。</summary>
    public string 最近错误 { get; private set; } = "";

    public bool 是否回放 => _是否回放;

    public bool 有录制器 => _录制器 != null;

    public bool 有录像 => _录制器 != null && _录制器.HasData;

    public bool 可保存录像 => _录制器 != null && _录制器.HasData;

    public bool 已保存录像 => _已保存路径.Length > 0;

    public long 总刻度 => _回放数据?.FinalTick ?? 0;

    public int 玩家数量 => _回放数据?.PlayerCount ?? 0;

    public long 当前刻度 => _回放会话?.Server.Sim.World.Tick ?? 0;

    public bool 回放结束 => _回放会话 == null || _回放会话.Finished;

    /// <summary>清空回放与录制状态；不触碰当前会话，由调用方接管。</summary>
    public void 停止回放()
    {
        _是否回放 = false;
        _回放会话 = null;
        _回放数据 = null;
        _暂停 = true;
        _速度 = 1.0;
        _录制器 = null;
        _录制模拟 = null;
        _已保存路径 = "";
        _观察玩家 = -1;
        _显示迷雾 = false;
    }

    /// <summary>为新一轮对局建立录制器，并挂到服务器上按已接受指令记录。</summary>
    public void 开始录制(
        对局服务上下文 上下文, AoeSim.MapData map, long seed, int playerCount,
        AoeSim.GameSim sim, int[]? civIds, long[] startingResources, int startingAge)
    {
        _录制器 = new AoeSim.ReplayRecorder(
            map, seed, playerCount, sim.Lockstep.TicksPerTurn, sim.Match!.Config, civIds,
            sim.Teams.Snapshot(), startingResources, startingAge);
        _已保存路径 = "";
        _录制模拟 = sim;
        上下文.会话!.Server.Recorder = _录制器;
    }

    /// <summary>只记录当前 tick；世界校验和推迟到保存时计算一次。</summary>
    public void 记录Tick(AoeSim.GameSim sim) =>
        _录制器?.NoteTick(sim.World.Tick);

    /// <summary>回放推进循环：按速度累加时间、限帧步进，暂停或结束时原地不动。</summary>
    public void 推进回放(double 增量)
    {
        if (_暂停 || _回放会话 == null || _回放会话.Finished)
        {
            return;
        }
        _回放累积器 += 增量 * _速度;
        int 已推进 = 0;
        while (_回放累积器 >= 秒每刻 && 已推进 < 每帧最大步数 && !_回放会话.Finished)
        {
            _回放会话.Step();
            _回放累积器 -= 秒每刻;
            已推进 += 1;
        }
    }

    private static string 录像目录()
    {
        string path = Godot.ProjectSettings.GlobalizePath("user://replays");
        Godot.DirAccess.MakeDirRecursiveAbsolute(path);
        return path;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> 列出录像()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        string directory = 录像目录();
        if (!Godot.DirAccess.DirExistsAbsolute(directory))
        {
            return result;
        }
        var entries = new System.Collections.Generic.List<(long created, Godot.Collections.Dictionary item)>();
        foreach (string file in Godot.DirAccess.GetFilesAt(directory))
        {
            if (!file.EndsWith(".aoe2rep", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            string fullPath = directory.PathJoin(file);
            try
            {
                AoeSim.ReplayData data = AoeSim.ReplayData.Load(fullPath);
                entries.Add((data.CreatedUnix, new Godot.Collections.Dictionary
                {
                    { "path", fullPath },
                    { "name", data.Name },
                    { "ticks", data.FinalTick },
                    { "commands", data.TotalCommands() },
                    { "created", data.CreatedUnix },
                    { "ok", true },
                }));
            }
            catch (System.Exception error)
            {
                entries.Add((0, new Godot.Collections.Dictionary
                {
                    { "path", fullPath },
                    { "name", file },
                    { "ticks", 0L },
                    { "commands", 0L },
                    { "created", 0L },
                    { "ok", false },
                    { "error", error.Message },
                }));
            }
        }
        entries.Sort((left, right) => right.created.CompareTo(left.created));
        foreach (var entry in entries)
        {
            result.Add(entry.item);
        }
        return result;
    }

    public string 保存录像() => 保存录像("");

    /// <summary>把当前对局（到此为止）保存为录像，返回可读路径；失败时最近错误给出原因。</summary>
    public string 保存录像(string name)
    {
        if (_录制器 == null || !_录制器.HasData)
        {
            最近错误 = "当前对局没有可保存的录像数据";
            return "";
        }
        if (_已保存路径.Length > 0 && name.Length == 0)
        {
            return _已保存路径;
        }
        try
        {
            AoeSim.ReplayData data = _录制器.Build(_录制模拟?.World.Checksum() ?? 0);
            if (name.Length > 0)
            {
                data.Name = name;
            }
            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = 录像目录().PathJoin($"{stamp}.aoe2rep");
            data.Save(path);
            _已保存路径 = path;
            最近错误 = "";
            return path;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return "";
        }
    }

    /// <summary>结算时自动落盘一次；已保存过则直接复用同一路径。</summary>
    public string 按需保存录像()
    {
        if (_已保存路径.Length > 0)
        {
            return _已保存路径;
        }
        return 保存录像();
    }

    public bool 开始回放(对局服务上下文 上下文, string path)
    {
        停止回放();
        try
        {
            AoeSim.ReplayData data = AoeSim.ReplayData.Load(path);
            var replay = new AoeSim.ReplaySession(data);
            _回放数据 = data;
            _回放会话 = replay;
            上下文.会话 = replay;
            _是否回放 = true;
            _暂停 = true;
            _速度 = 1.0;
            _回放累积器 = 0.0;
            上下文.导航网格 = replay.Server.Sim.Grid;
            上下文.地形 = replay.Server.Sim.Terrain;
            replay.Server.ViewTeam = -1;
            上下文.推进累积器 = 0.0;
            上下文.重置快照缓存();
            最近错误 = "";
            return true;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return false;
        }
    }

    /// <summary>按目标 tick 重建回放并快进：确定性保证寻址后状态一致。</summary>
    public bool 回放跳转(对局服务上下文 上下文, long tick)
    {
        if (_回放数据 == null)
        {
            return false;
        }
        try
        {
            var replay = new AoeSim.ReplaySession(_回放数据, tick);
            _回放会话 = replay;
            上下文.会话 = replay;
            应用观察视角();
            _回放累积器 = 0.0;
            上下文.推进累积器 = 0.0;
            上下文.重置快照缓存();
            return true;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return false;
        }
    }

    /// <summary>按当前「观察玩家 + 显示迷雾」选择把观察方应用到回放会话；-1 为观战全图。</summary>
    private void 应用观察视角()
    {
        if (_回放会话 == null)
        {
            return;
        }
        long viewerTeam = _显示迷雾 && _观察玩家 >= 0 ? _观察玩家 : -1;
        _回放会话.设置观察方(viewerTeam);
    }

    /// <summary>设置回放观察玩家（-1 观战全图）与战争迷雾开关，切换后重建当前视角快照。</summary>
    public void 设置观察视角(对局服务上下文 上下文, long player, bool showFog)
    {
        _观察玩家 = player;
        _显示迷雾 = showFog;
        应用观察视角();
        上下文.重置快照缓存();
    }

    public void 设置暂停(bool paused) => _暂停 = paused;

    public void 设置速度(double speed) => _速度 = speed <= 0 ? 1.0 : speed;

    public string 校验状态()
    {
        if (_回放会话 == null || _回放数据 == null)
        {
            return "无回放";
        }
        if (!_回放会话.Finished)
        {
            return "回放中";
        }
        return _回放会话.ChecksumMismatch ? "校验和不一致" : "校验和一致";
    }
}
