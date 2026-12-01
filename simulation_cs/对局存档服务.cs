using Godot;

namespace AOE2Framework;

/// <summary>
/// 对局存档服务：持有最近的存档路径与自动存档计时，负责存读档、列表、删除与快速/自动存档。
/// 需要的地图、会话、难度等对局状态按调用从 <see cref="对局服务上下文"/> 读取，不反向持有门面。
/// </summary>
internal sealed class 对局存档服务
{
    private const double 自动存档间隔秒 = 300.0;

    private string _最近存档路径 = "";
    private double _自动存档秒;

    /// <summary>最近一次存档操作的失败原因；成功时清空。</summary>
    public string 最近错误 { get; private set; } = "";

    private static string 存档目录()
    {
        string path = Godot.ProjectSettings.GlobalizePath("user://saves");
        Godot.DirAccess.MakeDirRecursiveAbsolute(path);
        return path;
    }

    public void 重置自动存档() => _自动存档秒 = 0.0;

    /// <summary>存档建议名：地图 + 游戏内时间，供暂停菜单预填。</summary>
    public string 建议存档名(对局服务上下文 上下文)
    {
        string mapName = 上下文.地图?.Name ?? "对局";
        long seconds = (上下文.会话?.Server.Sim.World.Tick ?? 0) / 30;
        return $"{mapName} {seconds / 60:00}:{seconds % 60:00}";
    }

    /// <summary>把当前对局完整保存到磁盘；name 为空时用建议名。返回存档路径，失败返回空并写最近错误。</summary>
    public string 保存对局(对局服务上下文 上下文, string name)
    {
        最近错误 = "";
        if (上下文.处于联机)
        {
            最近错误 = "联机对局不支持本地存档";
            return "";
        }
        if (上下文.处于回放)
        {
            最近错误 = "录像回放不能存为对局存档";
            return "";
        }
        if (上下文.会话 == null)
        {
            最近错误 = "当前没有进行中的对局";
            return "";
        }
        if (上下文.处于教程)
        {
            最近错误 = "教程局不支持存档";
            return "";
        }
        AoeSim.MapData? map = 上下文.地图 ?? 回退地图(上下文);
        if (map == null)
        {
            最近错误 = "当前对局缺少地图信息，无法存档";
            return "";
        }
        string saveName = name.Trim();
        if (saveName.Length == 0)
        {
            saveName = 建议存档名(上下文);
        }
        try
        {
            string stamp = System.DateTime.Now.ToString("yyyyMMdd_HHmmss_fff");
            string path = 存档目录().PathJoin($"{stamp}.aoe2match");
            AoeSim.MatchSaveData.Build(
                上下文.会话.Server.Sim, map, saveName, 上下文.电脑难度,
                上下文.会话.Server.CaptureState()).Save(path);
            _最近存档路径 = path;
            return path;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return "";
        }
    }

    /// <summary>固定槽位保存（快速/自动存档会覆盖同名文件）。</summary>
    private string 保存到槽位(对局服务上下文 上下文, string name, string fileName)
    {
        最近错误 = "";
        if (上下文.处于联机 || 上下文.处于回放 || 上下文.会话 == null)
        {
            最近错误 = "当前状态不支持存档";
            return "";
        }
        if (上下文.处于教程)
        {
            最近错误 = "教程局不支持存档";
            return "";
        }
        AoeSim.MapData? map = 上下文.地图 ?? 回退地图(上下文);
        if (map == null)
        {
            return "";
        }
        try
        {
            string path = 存档目录().PathJoin(fileName);
            AoeSim.MatchSaveData.Build(
                上下文.会话.Server.Sim, map, name, 上下文.电脑难度,
                上下文.会话.Server.CaptureState()).Save(path);
            return path;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return "";
        }
    }

    public string 快速保存(对局服务上下文 上下文, string name) =>
        保存到槽位(上下文, name, "quick.aoe2match");

    /// <summary>按推进秒数累计自动存档计时，满间隔落盘一次。</summary>
    public void 累计自动存档(对局服务上下文 上下文, double 秒)
    {
        _自动存档秒 += 秒;
        if (_自动存档秒 >= 自动存档间隔秒)
        {
            _自动存档秒 = 0.0;
            保存到槽位(上下文, "自动存档", "autosave.aoe2match");
        }
    }

    private static AoeSim.MapData? 回退地图(对局服务上下文 上下文)
    {
        if (上下文.地形 == null || 上下文.导航网格 == null)
        {
            return null;
        }
        return new AoeSim.MapData("对局", 上下文.种子, 上下文.地形, 上下文.导航网格);
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> 列出存档()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        string directory = 存档目录();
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

    public bool 删除存档(string path)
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
            最近错误 = error.Message;
            return false;
        }
    }

    /// <summary>读取存档并直接接管为可继续推进的本地对局；成功返回 true。</summary>
    public bool 读取对局(对局服务上下文 上下文, string path)
    {
        上下文.停止回放();
        最近错误 = "";
        try
        {
            AoeSim.MatchSaveData data = AoeSim.MatchSaveData.Load(path);
            AoeSim.GameSim sim = data.Restore();
            AoeSim.MapData map = data.Map!;
            上下文.地图 = map;
            上下文.教程编号 = "";
            上下文.种子 = data.Seed;
            上下文.玩家数 = data.PlayerCount;
            上下文.电脑难度 = data.AiDifficulty;
            上下文.源地图路径 = "";
            上下文.导航网格 = sim.Grid;
            上下文.地形 = sim.Terrain;
            var session = new AoeSim.LocalSession(sim);
            上下文.会话 = session;
            上下文.推进累积器 = 0.0;
            重置自动存档();
            上下文.重置快照缓存();
            // 读档局不重新录制：录像以 tick 0 的地图初始态为基线，从第 N tick 接续录会与回放校验和不符。
            session.Server.Recorder = null;
            if (data.ServerState != null)
            {
                session.Server.RestoreState(data.ServerState, map.Starts, data.Seed);
            }
            else if (上下文.电脑难度 >= 0)
            {
                var difficulty = (AoeSim.AiDifficulty)上下文.电脑难度;
                for (long team = 1; team < data.PlayerCount; team++)
                {
                    session.Server.AddComputerPlayer(new AoeSim.ComputerPlayer(
                        sim, team, difficulty, map.Starts, data.Seed));
                }
            }
            // 不推进模拟：直接下发当前快照，保证读档后的校验和与存档一致。
            session.Client.ApplySnapshot(session.Server.Snapshot());
            _最近存档路径 = path;
            return true;
        }
        catch (System.Exception error)
        {
            最近错误 = error.Message;
            return false;
        }
    }
}
