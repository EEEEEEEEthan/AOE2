using Godot;

namespace AOE2Framework;

/// <summary>录像职责：录制保存、列表、回放加载/跳转/校验，以及回放状态生命周期。</summary>
public partial class GameBridge
{
    private void StopPlayback()
    {
        _isReplay = false;
        _replay = null;
        _replayData = null;
        _replayPaused = true;
        _replaySpeed = 1.0;
        _recorder = null;
        _savedReplayPath = "";
    }

    private static string ReplayDirectory()
    {
        string path = Godot.ProjectSettings.GlobalizePath("user://replays");
        Godot.DirAccess.MakeDirRecursiveAbsolute(path);
        return path;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> ListReplays()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        string directory = ReplayDirectory();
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

    public bool HasRecording => _recorder != null && _recorder.HasData;

    /// <summary>读档局不带完整录像基线，禁止保存录像；正常开局的本地对局为 true。</summary>
    public bool CanSaveReplay => _recorder != null && _recorder.HasData;

    public bool HasSavedReplay => _savedReplayPath.Length > 0;

    /// <summary>把当前对局（到此为止）保存为录像，返回可读路径；失败时 LastReplayError 给出原因。</summary>
    public string SaveReplay() => SaveReplay("");

    public string SaveReplay(string name)
    {
        if (_recorder == null || !_recorder.HasData)
        {
            LastReplayError = "当前对局没有可保存的录像数据";
            return "";
        }
        if (_savedReplayPath.Length > 0 && name.Length == 0)
        {
            return _savedReplayPath;
        }
        try
        {
            AoeSim.ReplayData data = _recorder.Build();
            if (name.Length > 0)
            {
                data.Name = name;
            }
            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = ReplayDirectory().PathJoin($"{stamp}.aoe2rep");
            data.Save(path);
            _savedReplayPath = path;
            LastReplayError = "";
            return path;
        }
        catch (System.Exception error)
        {
            LastReplayError = error.Message;
            return "";
        }
    }

    /// <summary>结算时自动落盘一次；已保存过则直接复用同一路径。</summary>
    public string SaveReplayIfNeeded()
    {
        if (_savedReplayPath.Length > 0)
        {
            return _savedReplayPath;
        }
        return SaveReplay();
    }

    public bool StartReplay(string path)
    {
        StopPlayback();
        try
        {
            AoeSim.ReplayData data = AoeSim.ReplayData.Load(path);
            var replay = new AoeSim.ReplaySession(data);
            _replayData = data;
            _replay = replay;
            _session = replay;
            _isReplay = true;
            _replayPaused = true;
            _replaySpeed = 1.0;
            _grid = replay.Server.Sim.Grid;
            _terrain = replay.Server.Sim.Terrain;
            replay.Server.ViewTeam = -1;
            _accumulator = 0.0;
            ResetBatchCache();
            LastReplayError = "";
            return true;
        }
        catch (System.Exception error)
        {
            LastReplayError = error.Message;
            return false;
        }
    }

    /// <summary>按目标 tick 重建回放并快进：确定性保证寻址后状态一致。</summary>
    public bool ReplaySeek(long tick)
    {
        if (_replayData == null)
        {
            return false;
        }
        try
        {
            var replay = new AoeSim.ReplaySession(_replayData, tick);
            _replay = replay;
            _session = replay;
            replay.Server.ViewTeam = -1;
            _accumulator = 0.0;
            ResetBatchCache();
            return true;
        }
        catch (System.Exception error)
        {
            LastReplayError = error.Message;
            return false;
        }
    }

    public long ReplayTotalTicks => _replayData?.FinalTick ?? 0;

    public long ReplayTick => _replay?.Server.Sim.World.Tick ?? 0;

    public bool ReplayFinished => _replay == null || _replay.Finished;

    public void SetReplayPaused(bool paused) => _replayPaused = paused;

    public void SetReplaySpeed(double speed) => _replaySpeed = speed <= 0 ? 1.0 : speed;

    public string ReplayChecksumStatus()
    {
        if (_replay == null || _replayData == null)
        {
            return "无回放";
        }
        if (!_replay.Finished)
        {
            return "回放中";
        }
        return _replay.ChecksumMismatch ? "校验和不一致" : "校验和一致";
    }
}
