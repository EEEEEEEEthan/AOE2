using Godot;

namespace AOE2Framework;

/// <summary>联机职责：门面转发给 <see cref="联机会话"/>，公开方法签名保持不变。</summary>
public partial class GameBridge
{
    /// <summary>上行一条聊天；非联机时为空操作，由表现层本地回显。</summary>
    public void SendChat(long channel, string text) => _联机会话.发送聊天(channel, text);

    /// <summary>上行一次地图信号；非联机时为空操作，由表现层本地绘制。</summary>
    public void SendMapSignal(long cellX, long cellY) => _联机会话.发送地图信号(cellX, cellY);

    /// <summary>排空已收到的聊天给表现层。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainChat() => _联机会话.排空聊天();

    /// <summary>排空已收到的地图信号给表现层。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainMapSignals() =>
        _联机会话.排空地图信号();

    public void StartDedicatedServer(int port) => _联机会话.启动专用服务器(port);

    /// <summary>本机是否为联机观战者：只读观看，不显示/不接受会影响模拟的操作。</summary>
    public bool IsSpectator => _联机会话.已连接 && _联机会话.观战者;

    /// <summary>观战者当前观察方：-1 全图，>=0 指定玩家视角。</summary>
    public long SpectatorView => _联机会话.观战视角;

    /// <summary>联机对局的参战玩家数，供观战视角下拉列出玩家。</summary>
    public int SpectatorPlayerCount => _联机会话.玩家数;

    /// <summary>观战者切换视角：showFog 且选定具体玩家时按该玩家视野裁剪并带迷雾，否则观战全图。</summary>
    public void SetSpectatorViewer(long player, bool showFog) =>
        _联机会话.设置观战视角(showFog && player >= 0 ? player : -1);

    /// <summary>本机到服务器的平滑往返毫秒；非联机或尚未采样时为 -1。</summary>
    public long 我的延迟毫秒 => _联机会话.我的延迟毫秒;

    /// <summary>服务器广播的逐座位延迟快照（seat / rtt_ms / online），供玩家列表只读展示。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 玩家延迟() => _联机会话.玩家延迟();

    /// <summary>接管大厅里已经连上的客户端：对局状态只来自服务器快照，本机不再跑模拟。</summary>
    public void AdoptMultiplayer(MultiplayerSession session)
    {
        _联机会话.接管联机(this, session);
        设置玩家资料(session.PlayerNamesBySeat(), session.PlayerCivsBySeat());
    }
}
