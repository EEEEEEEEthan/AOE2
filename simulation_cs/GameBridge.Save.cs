using Godot;

namespace AOE2Framework;

/// <summary>存读档职责：完整存档的写、列、删、读，快速/自动存档固定槽位。</summary>
public partial class GameBridge
{
    private static string MatchSaveDirectory()
    {
        string path = Godot.ProjectSettings.GlobalizePath("user://saves");
        Godot.DirAccess.MakeDirRecursiveAbsolute(path);
        return path;
    }

    /// <summary>存档建议名：地图 + 游戏内时间，供暂停菜单预填。</summary>
    public string SuggestedSaveName()
    {
        string mapName = _map?.Name ?? "对局";
        long seconds = (_session?.Server.Sim.World.Tick ?? 0) / 30;
        return $"{mapName} {seconds / 60:00}:{seconds % 60:00}";
    }

    /// <summary>把当前对局完整保存到磁盘；name 为空时用建议名。返回存档路径，失败返回空并写 LastMatchError。</summary>
    public string SaveMatch(string name)
    {
        LastMatchError = "";
        if (_multiplayer != null)
        {
            LastMatchError = "联机对局不支持本地存档";
            return "";
        }
        if (_isReplay)
        {
            LastMatchError = "录像回放不能存为对局存档";
            return "";
        }
        if (_session == null)
        {
            LastMatchError = "当前没有进行中的对局";
            return "";
        }
        if (HasTutorial)
        {
            LastMatchError = "教程局不支持存档";
            return "";
        }
        AoeSim.MapData? map = _map ?? BuildFallbackMap();
        if (map == null)
        {
            LastMatchError = "当前对局缺少地图信息，无法存档";
            return "";
        }
        string saveName = name.Trim();
        if (saveName.Length == 0)
        {
            saveName = SuggestedSaveName();
        }
        try
        {
            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = MatchSaveDirectory().PathJoin($"{stamp}.aoe2match");
            AoeSim.MatchSaveData.Build(
                _session.Server.Sim, map, saveName, _aiDifficulty,
                _session.Server.CaptureState()).Save(path);
            _savedMatchPath = path;
            return path;
        }
        catch (System.Exception error)
        {
            LastMatchError = error.Message;
            return "";
        }
    }

    /// <summary>固定槽位保存（快速/自动存档会覆盖同名文件）。</summary>
    private string SaveMatchToSlot(string name, string fileName)
    {
        LastMatchError = "";
        if (_multiplayer != null || _isReplay || _session == null)
        {
            LastMatchError = "当前状态不支持存档";
            return "";
        }
        if (HasTutorial)
        {
            LastMatchError = "教程局不支持存档";
            return "";
        }
        AoeSim.MapData? map = _map ?? BuildFallbackMap();
        if (map == null)
        {
            return "";
        }
        try
        {
            string path = MatchSaveDirectory().PathJoin(fileName);
            AoeSim.MatchSaveData.Build(
                _session.Server.Sim, map, name, _aiDifficulty,
                _session.Server.CaptureState()).Save(path);
            return path;
        }
        catch (System.Exception error)
        {
            LastMatchError = error.Message;
            return "";
        }
    }

    public string QuickSaveMatch(string name = "快速存档") =>
        SaveMatchToSlot(name, "quick.aoe2match");

    private void AutoSaveMatch() => SaveMatchToSlot("自动存档", "autosave.aoe2match");

    private AoeSim.MapData? BuildFallbackMap()
    {
        if (_terrain == null || _grid == null)
        {
            return null;
        }
        return new AoeSim.MapData("对局", _seed, _terrain, _grid);
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> ListMatchSaves()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        string directory = MatchSaveDirectory();
        if (!Godot.DirAccess.DirExistsAbsolute(directory))
        {
            return result;
        }
        var entries = new System.Collections.Generic.List<(long created, Godot.Collections.Dictionary item)>();
        foreach (string file in Godot.DirAccess.GetFilesAt(directory))
        {
            if (!file.EndsWith(".aoe2match", System.StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }
            string fullPath = directory.PathJoin(file);
            AoeSim.MatchSaveInfo info = AoeSim.MatchSaveData.LoadInfo(fullPath);
            long seconds = info.Tick / 30;
            entries.Add((info.CreatedUnix, new Godot.Collections.Dictionary
            {
                { "path", fullPath },
                { "name", info.Name },
                { "map", info.MapName },
                { "civs", info.CivNames },
                { "tick", info.Tick },
                { "seconds", seconds },
                { "created", info.CreatedUnix },
                { "ok", info.Ok },
                { "error", info.Error },
            }));
        }
        entries.Sort((left, right) => right.created.CompareTo(left.created));
        foreach (var entry in entries)
        {
            result.Add(entry.item);
        }
        return result;
    }

    public bool DeleteMatchSave(string path)
    {
        try
        {
            string absolute = path.StartsWith("user://", System.StringComparison.Ordinal)
                || path.StartsWith("res://", System.StringComparison.Ordinal)
                ? Godot.ProjectSettings.GlobalizePath(path)
                : path;
            if (System.IO.File.Exists(absolute))
            {
                System.IO.File.Delete(absolute);
            }
            return true;
        }
        catch (System.Exception error)
        {
            LastMatchError = error.Message;
            return false;
        }
    }

    /// <summary>读取存档并直接接管为可继续推进的本地对局；成功返回 true。</summary>
    public bool LoadMatch(string path)
    {
        StopPlayback();
        LastMatchError = "";
        try
        {
            AoeSim.MatchSaveData data = AoeSim.MatchSaveData.Load(path);
            AoeSim.GameSim sim = data.Restore();
            AoeSim.MapData map = data.Map!;
            _map = map;
            _tutorialId = "";
            _seed = data.Seed;
            _playerCount = data.PlayerCount;
            _aiDifficulty = data.AiDifficulty;
            _sourceMapPath = "";
            _grid = sim.Grid;
            _terrain = sim.Terrain;
            var session = new AoeSim.LocalSession(sim);
            _session = session;
            _accumulator = 0.0;
            _autoSaveSeconds = 0.0;
            ResetBatchCache();
            // 读档局不重新录制：录像以 tick 0 的地图初始态为基线，从第 N tick 接续录会与回放校验和不符。
            _recorder = null;
            session.Server.Recorder = null;
            if (data.ServerState != null)
            {
                session.Server.RestoreState(data.ServerState, map.Starts, data.Seed);
            }
            else if (_aiDifficulty >= 0)
            {
                var difficulty = (AoeSim.AiDifficulty)_aiDifficulty;
                for (long team = 1; team < data.PlayerCount; team++)
                {
                    session.Server.AddComputerPlayer(new AoeSim.ComputerPlayer(
                        sim, team, difficulty, map.Starts, data.Seed));
                }
            }
            // 不推进模拟：直接下发当前快照，保证读档后的校验和与存档一致。
            session.Client.ApplySnapshot(session.Server.Snapshot());
            _savedMatchPath = path;
            return true;
        }
        catch (System.Exception error)
        {
            LastMatchError = error.Message;
            return false;
        }
    }
}
