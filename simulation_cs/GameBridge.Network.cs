using Godot;

namespace AOE2Framework;

/// <summary>联机职责：聊天/信号上行与排空、专用服务器启动、接管大厅会话与远端静态地图补齐。</summary>
public partial class GameBridge
{
    /// <summary>上行一条聊天；非联机时为空操作，由表现层本地回显。</summary>
    public void SendChat(long channel, string text) => _multiplayer?.SendChat(channel, text);

    /// <summary>上行一次地图信号；非联机时为空操作，由表现层本地绘制。</summary>
    public void SendMapSignal(long cellX, long cellY) => _multiplayer?.SendMapSignal(cellX, cellY);

    /// <summary>排空已收到的聊天给表现层。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainChat() =>
        _multiplayer?.DrainChat() ?? new Godot.Collections.Array<Godot.Collections.Dictionary>();

    /// <summary>排空已收到的地图信号给表现层。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainMapSignals() =>
        _multiplayer?.DrainMapSignals() ?? new Godot.Collections.Array<Godot.Collections.Dictionary>();

    public void StartDedicatedServer(int port)
    {
        AoeSim.GameSim sim = AoeSim.DemoScenario.Build();
        _dedicated = new AoeSim.DedicatedServer(port, sim);
        _dedicated.Start();
        GD.Print($"dedicated server listening on {port}");
    }

    /// <summary>接管大厅里已经连上的客户端：对局状态只来自服务器快照，本机不再跑模拟。</summary>
    public void AdoptMultiplayer(MultiplayerSession session)
    {
        StopPlayback();
        _map = null;
        _multiplayer = session;
        AddChild(session);
        _session = null;
        _accumulator = 0.0;
        ResetBatchCache();
        PrepareRemoteWorld();
    }

    /// <summary>对局开始后静态地图才下发，地形与空导航网格在此补齐，供渲染与放置预览使用。</summary>
    private void PrepareRemoteWorld()
    {
        AoeSim.StaticMapFrame? map = _multiplayer?.Client?.State.Map;
        if (map == null || _terrain != null)
        {
            return;
        }
        _terrain = AoeSim.TerrainGrid.FromArrays(
            (int)map.Width, (int)map.Height, map.TerrainTypes, map.TerrainVertexHeights);
        _grid = new AoeSim.NavGrid((int)map.Width, (int)map.Height);
    }
}
