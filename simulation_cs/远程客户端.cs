using System;
using System.Net.Sockets;

namespace AoeSim;

/// <summary>远程瘦客户端：握手拿自己的观察方 team，之后只向服务器发指令、接收本队视野快照。</summary>
public sealed class 远程客户端
{
    private readonly TcpClient _client = new();
    private readonly System.Func<long> _clock;
    private readonly RttTracker _rttTracker;
    private readonly System.Collections.Generic.Dictionary<long, long> _pendingPings = new();
    private NetworkStream? _stream;
    private long _nextPingSequence;
    private long _lastPingSentAt = long.MinValue;
    private bool _readyForPing;
    private readonly System.Collections.Generic.Queue<聊天帧> _收到聊天 = new();
    private readonly System.Collections.Generic.Queue<地图信号帧> _收到地图信号 = new();
    private 延迟帧.条目[] _延迟条目 = System.Array.Empty<延迟帧.条目>();

    public 远程客户端(System.Func<long>? clock = null)
    {
        _clock = clock ?? (static () => System.Environment.TickCount64);
        _rttTracker = new RttTracker(_clock);
    }

    public SimulationClient State { get; } = new();

    /// <summary>服务器在 Welcome 握手帧里分配的观察方 team；未握手时为 -1。</summary>
    public long ViewerTeam { get; private set; } = -1;

    /// <summary>服务器下发的每回合 tick 数，用于把 RTT 换算成提前回合。</summary>
    public int TicksPerTurn { get; private set; } = 6;

    /// <summary>服务器下发的模拟频率，用于把 RTT 换算成提前回合。</summary>
    public int TicksPerSecond { get; private set; } = 30;

    /// <summary>服务器在握手帧里下发的玩家到队伍映射。</summary>
    public long[] PlayerTeams { get; private set; } = System.Array.Empty<long>();

    /// <summary>该连接是否以只读观战者身份接入；观战者不占玩家位且不能提交指令。</summary>
    public bool 观战者 { get; private set; }

    /// <summary>观战者当前观察方：-1 全图，>=0 按该玩家视角裁剪；非观战者不使用。</summary>
    public long 观战视角 { get; private set; } = -1;

    /// <summary>已应用的下行快照帧数，用于验证快照降频后仍持续推进。</summary>
    public long SnapshotFrames { get; private set; }

    /// <summary>累计收到的 echo 采样数，0 表示尚未测到 RTT。</summary>
    public long RttSampleCount { get; private set; }

    /// <summary>平滑往返毫秒；从未采样时为 -1。</summary>
    public double SmoothedRttMilliseconds => _rttTracker.SmoothedRttMilliseconds;

    /// <summary>服务器最近一次广播的逐座位延迟与在线状态；进入大厅前为空。</summary>
    public 延迟帧.条目[] 延迟条目 => _延迟条目;

    /// <summary>当前应使用的输入提前量：有新鲜 RTT 样本按其换算，否则回退默认值。</summary>
    public int LookaheadTurns => _rttTracker.LookaheadFor(TicksPerTurn, TicksPerSecond);

    /// <summary>最近一次房间快照；未进大厅时为 null。</summary>
    public LobbyMessage? Room { get; private set; }

    /// <summary>房间快照版本号：内容变化时递增，UI 据此决定是否重建列表。</summary>
    public long LobbyVersion { get; private set; }

    public bool MatchStarted => State.Map != null;

    /// <summary>大厅连接：只建立 TCP 与读超时，不阻塞等待静态地图（对局开始后才下发）。</summary>
    public void ConnectLobby(string host, int port)
    {
        _client.Connect(host, port);
        _client.NoDelay = true;
        _client.ReceiveTimeout = 5000;
        _stream = _client.GetStream();
        _client.ReceiveTimeout = 0;
    }

    /// <summary>向服务器发一条大厅请求：加入/资料/开始。</summary>
    public void SendLobby(LobbyMessage message)
    {
        if (_stream == null)
        {
            return;
        }
        网络分帧.写入帧(_stream, 网络帧类型.大厅, message.Encode());
    }

    /// <summary>上行一条聊天：正文与频道交给服务器按连接身份补全发送者后广播。</summary>
    public void 发送聊天(聊天帧 帧)
    {
        if (_stream == null)
        {
            return;
        }
        网络分帧.写入帧(_stream, 网络帧类型.聊天, 帧.Encode());
    }

    /// <summary>观战者请求切换观察方（-1 全图或指定玩家下标）；服务器回执实际生效视角。</summary>
    public void 设置观战视角(long 观察方)
    {
        if (_stream == null || !观战者)
        {
            return;
        }
        网络分帧.写入帧(_stream, 网络帧类型.观战视角, new 观战视角帧 { 观察方 = 观察方 }.Encode());
    }

    /// <summary>上行一次地图信号：服务器只转发给同队队员。</summary>
    public void 发送地图信号(地图信号帧 帧)
    {
        if (_stream == null)
        {
            return;
        }
        网络分帧.写入帧(_stream, 网络帧类型.地图信号, 帧.Encode());
    }

    /// <summary>取出一条已收到的聊天；没有时返回 null，供表现层逐帧排空。</summary>
    public 聊天帧? 取出聊天() => _收到聊天.Count > 0 ? _收到聊天.Dequeue() : null;

    /// <summary>取出一条已收到的地图信号；没有时返回 null。</summary>
    public 地图信号帧? 取出地图信号() => _收到地图信号.Count > 0 ? _收到地图信号.Dequeue() : null;

    public void Connect(string host, int port)
    {
        _client.Connect(host, port);
        _client.NoDelay = true;
        _client.ReceiveTimeout = 5000;
        _stream = _client.GetStream();
        while (ViewerTeam < 0 || State.Map == null)
        {
            if (!网络分帧.尝试读取帧(_stream, out byte frameType, out byte[] payload))
            {
                throw new System.IO.IOException("server closed during handshake");
            }
            处理帧(frameType, payload);
        }
        _client.ReceiveTimeout = 0;
        _lastPingSentAt = long.MinValue;
    }

    public void SendCommands(CommandFrame frame)
    {
        if (_stream == null)
        {
            return;
        }
        网络分帧.写入帧(_stream, 网络帧类型.指令, frame.Encode());
    }

    /// <summary>
    /// 输入转发层：以最近快照的回合为基准加提前量填 <see cref="CommandFrame.Turn"/>，
    /// 再发送指令。提前量默认取实测 RTT 换算值（无新鲜样本时回退
    /// <see cref="InputTiming.DefaultLookaheadTurns"/>），显式传入则覆盖实测。
    /// </summary>
    public void SubmitCommands(
        System.Collections.Generic.IEnumerable<LockstepCommand> commands,
        int? lookaheadTurns = null)
    {
        SnapshotFrame? latest = State.Latest;
        if (_stream == null || latest == null || 观战者)
        {
            return;
        }
        var batch = new System.Collections.Generic.List<LockstepCommand>(commands);
        if (batch.Count == 0)
        {
            return;
        }
        SendCommands(new CommandFrame
        {
            Player = ViewerTeam,
            Turn = InputTiming.PlanTurn(latest.Turn, lookaheadTurns ?? LookaheadTurns),
            Commands = batch.ToArray(),
        });
    }

    public bool Poll()
    {
        if (_stream == null)
        {
            return false;
        }
        // 先读后发 ping：对端回完最后一帧就关闭（如房间已满）时，先读能把错误帧取走，
        // 不会因为先写 ping 触发 RST 而丢掉这条消息。
        if (_stream.DataAvailable)
        {
            if (!网络分帧.尝试读取帧(_stream, out byte frameType, out byte[] payload))
            {
                return false;
            }
            return 处理帧(frameType, payload);
        }
        // 收到过一帧才发 ping：连上即被拒（如房间已满）的客户端还没读到错误帧就写 ping，
        // 会触发对端 RST 把错误帧丢掉。等首帧到达再测 RTT 不影响对局内的采样频率。
        if (_readyForPing)
        {
            到点发送心跳();
        }
        return false;
    }

    /// <summary>按固定间隔发一条带序号的 ping，并在超时后丢弃未回显的旧序号。</summary>
    private void 到点发送心跳()
    {
        long now = _clock();
        if (_lastPingSentAt != long.MinValue
            && now - _lastPingSentAt < RttTracker.PingIntervalMilliseconds)
        {
            return;
        }
        _lastPingSentAt = now;
        清理过期心跳(now);
        long sequence = _nextPingSequence++;
        _pendingPings[sequence] = now;
        long 上报往返毫秒 = _rttTracker.SmoothedRttMilliseconds < 0
            ? -1
            : (long)System.Math.Round(_rttTracker.SmoothedRttMilliseconds);
        网络分帧.写入帧(_stream!, 网络帧类型.心跳, new 往返采样帧
        {
            序号 = sequence,
            往返毫秒 = 上报往返毫秒,
        }.Encode());
    }

    private void 清理过期心跳(long now)
    {
        if (_pendingPings.Count == 0)
        {
            return;
        }
        var expired = new System.Collections.Generic.List<long>();
        foreach (System.Collections.Generic.KeyValuePair<long, long> pending in _pendingPings)
        {
            if (now - pending.Value > RttTracker.SampleTimeoutMilliseconds)
            {
                expired.Add(pending.Key);
            }
        }
        foreach (long sequence in expired)
        {
            _pendingPings.Remove(sequence);
        }
    }

    public void Disconnect()
    {
        _stream = null;
        _pendingPings.Clear();
        _client.Close();
    }

    private bool 处理帧(byte frameType, byte[] payload)
    {
        _readyForPing = true;
        if (frameType == 网络帧类型.欢迎)
        {
            WelcomeFrame welcome = WelcomeFrame.Decode(payload);
            ViewerTeam = welcome.ViewerTeam;
            TicksPerTurn = welcome.TicksPerTurn;
            TicksPerSecond = welcome.TicksPerSecond;
            PlayerTeams = welcome.PlayerTeams;
            观战者 = welcome.观战者;
            观战视角 = welcome.观战者 ? welcome.观战视角 : -1;
            return true;
        }
        if (frameType == 网络帧类型.观战视角)
        {
            观战视角帧 frame = 观战视角帧.Decode(payload);
            观战视角 = frame.观察方;
            return true;
        }
        if (frameType == 网络帧类型.回声)
        {
            long sequence = 往返采样帧.Decode(payload).序号;
            if (_pendingPings.Remove(sequence, out long sentAt))
            {
                _rttTracker.Record(_clock() - sentAt);
                RttSampleCount += 1;
            }
            return true;
        }
        if (frameType == 网络帧类型.静态地图)
        {
            State.ApplyStaticMap(payload);
            return true;
        }
        if (frameType == 网络帧类型.快照)
        {
            State.ApplySnapshot(payload);
            SnapshotFrames += 1;
            return true;
        }
        if (frameType == 网络帧类型.聊天)
        {
            _收到聊天.Enqueue(聊天帧.Decode(payload));
            return true;
        }
        if (frameType == 网络帧类型.地图信号)
        {
            _收到地图信号.Enqueue(地图信号帧.Decode(payload));
            return true;
        }
        if (frameType == 网络帧类型.大厅)
        {
            Room = LobbyMessage.Decode(payload);
            LobbyVersion += 1;
            return true;
        }
        if (frameType == 网络帧类型.延迟)
        {
            _延迟条目 = 延迟帧.Decode(payload).条目列表;
            return true;
        }
        return false;
    }
}
