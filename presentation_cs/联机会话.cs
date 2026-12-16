using Godot;

namespace AOE2Framework;

/// <summary>
/// 联机会话：持有联机对局节点与专用服务器，封装聊天/信号上行与排空、远端静态地图补齐。
/// 对局核心状态按调用从 <see cref="对局服务上下文"/> 读写，不反向持有门面。
/// </summary>
internal sealed class 联机会话
{
    private MultiplayerSession? _联机对局;
    private AoeSim.专用服务器? _专用服务器;

    public bool 已连接 => _联机对局 != null;

    public long 座位 => _联机对局?.MySeat ?? -1;

    public bool 观战者 => _联机对局?.是否观战者 ?? false;

    public long 观战视角 => _联机对局?.观战视角 ?? -1;

    public int 玩家数 => _联机对局?.玩家数 ?? 0;

    public void 设置观战视角(long 观察方) => _联机对局?.设置观战视角(观察方);

    public AoeSim.远程客户端? 客户端 => _联机对局?.Client;

    public void 发送聊天(long channel, string text) => _联机对局?.SendChat(channel, text);

    public void 发送地图信号(long cellX, long cellY) => _联机对局?.SendMapSignal(cellX, cellY);

    public Godot.Collections.Array<Godot.Collections.Dictionary> 排空聊天() =>
        _联机对局?.DrainChat() ?? new Godot.Collections.Array<Godot.Collections.Dictionary>();

    public Godot.Collections.Array<Godot.Collections.Dictionary> 排空地图信号() =>
        _联机对局?.DrainMapSignals() ?? new Godot.Collections.Array<Godot.Collections.Dictionary>();

    public Godot.Collections.Array<Godot.Collections.Dictionary> 玩家延迟() =>
        _联机对局?.逐座位延迟() ?? new Godot.Collections.Array<Godot.Collections.Dictionary>();

    public long 我的延迟毫秒 => _联机对局?.我的延迟毫秒 ?? -1;

    public void 启动专用服务器(int port)
    {
        AoeSim.GameSim sim = AoeSim.DemoScenario.Build();
        _专用服务器 = new AoeSim.专用服务器(port, sim);
        _专用服务器.Start();
        GD.Print($"dedicated server listening on {port}");
    }

    /// <summary>接管大厅里已经连上的客户端：对局状态只来自服务器快照，本机不再跑模拟。</summary>
    public void 接管联机(对局服务上下文 上下文, MultiplayerSession session)
    {
        上下文.停止回放();
        上下文.地图 = null;
        _联机对局 = session;
        上下文.挂载节点(session);
        上下文.会话 = null;
        上下文.推进累积器 = 0.0;
        上下文.重置快照缓存();
        补齐远端世界(上下文);
    }

    /// <summary>对局开始后静态地图才下发，地形与空导航网格在此补齐，供渲染与放置预览使用。</summary>
    public void 补齐远端世界(对局服务上下文 上下文)
    {
        AoeSim.StaticMapFrame? map = _联机对局?.Client?.State.Map;
        if (map == null || 上下文.地形 != null)
        {
            return;
        }
        上下文.地形 = AoeSim.TerrainGrid.FromArrays(
            (int)map.Width, (int)map.Height, map.TerrainTypes, map.TerrainVertexHeights);
        上下文.导航网格 = new AoeSim.NavGrid((int)map.Width, (int)map.Height);
    }

    public void 停止专用服务器()
    {
        _专用服务器?.Stop();
        _专用服务器 = null;
    }
}
