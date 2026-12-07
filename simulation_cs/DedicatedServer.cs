using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace AoeSim;

/// <summary>TCP 帧类型：客户端上行指令与 ping，服务器下行快照与 echo。</summary>
public static class NetFrameType
{
    public const byte Command = 0;
    public const byte Snapshot = 1;
    public const byte StaticMap = 2;
    public const byte Welcome = 3;
    public const byte Lobby = 4;
    public const byte Ping = 5;
    public const byte Echo = 6;
    public const byte 聊天 = 7;
    public const byte 地图信号 = 8;
}

/// <summary>长度前缀分帧：[type:1][len:4 LE][payload:len]。</summary>
public static class NetFraming
{
    public static void WriteFrame(NetworkStream stream, byte frameType, byte[] payload) =>
        WriteFrame(stream, frameType, payload, payload.Length);

    public static void WriteFrame(NetworkStream stream, byte frameType, byte[] payload, int length)
    {
        byte[] header = new byte[5];
        header[0] = frameType;
        header[1] = (byte)(length & 0xFF);
        header[2] = (byte)((length >> 8) & 0xFF);
        header[3] = (byte)((length >> 16) & 0xFF);
        header[4] = (byte)((length >> 24) & 0xFF);
        stream.Write(header, 0, header.Length);
        stream.Write(payload, 0, length);
        stream.Flush();
    }

    public static bool TryReadFrame(NetworkStream stream, out byte frameType, out byte[] payload)
    {
        frameType = 0;
        payload = System.Array.Empty<byte>();
        byte[]? header = ReadExact(stream, 5);
        if (header == null)
        {
            return false;
        }
        frameType = header[0];
        int length = header[1] | (header[2] << 8) | (header[3] << 16) | (header[4] << 24);
        byte[]? body = ReadExact(stream, length);
        if (body == null)
        {
            return false;
        }
        payload = body;
        return true;
    }

    private static byte[]? ReadExact(NetworkStream stream, int count)
    {
        byte[] buffer = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int read = stream.Read(buffer, offset, count - offset);
            if (read <= 0)
            {
                return null;
            }
            offset += read;
        }
        return buffer;
    }
}

/// <summary>
/// Dedicated server：独立进程跑权威模拟，30Hz 为每个连接按其 team 下发快照、接收客户端指令。
/// 连接层负责把「连接 → 玩家」绑定好，指令入队时以该玩家覆写自报身份；
/// 模拟按锁步回合推进：每 <see cref="Lockstep.TicksPerTurn"/> 个 tick 为一次回合边界，回合开始时
/// 统一应用该回合收到的全部输入，缺输入的玩家按空输入推进（服务器不会因等待输入而停顿）。
/// </summary>
public sealed class DedicatedServer
{
    /// <summary>单条连接的收发状态：读线程收指令，写线程按有界队列发下行帧，慢客户端只丢旧快照。</summary>
    private sealed class ClientChannel
    {
        private readonly BlockingCollection<Outgoing> _outbound =
            new(new ConcurrentQueue<Outgoing>(), 8);

        public ClientChannel(TcpClient client, long team)
        {
            Tcp = client;
            Stream = client.GetStream();
            Team = team;
            Name = $"玩家 {team + 1}";
            Color = team;
            AllianceTeam = team;
            Civ = CivilizationCatalog.Generic;
        }

        public TcpClient Tcp { get; }
        public NetworkStream Stream { get; }
        public long Team { get; set; }
        public string Name { get; set; }
        public long Color { get; set; }
        public bool Ready { get; set; }

        /// <summary>大厅里选定的队伍（同盟分组），与座位号一一对应但可被房主改。</summary>
        public long AllianceTeam { get; set; }

        /// <summary>大厅里选定的文明 id。</summary>
        public long Civ { get; set; }

        public SnapshotDelta Delta { get; } = new();

        /// <summary>写线程与读线程回 echo 共用同一 NetworkStream，靠此锁避免五字节分帧交织。</summary>
        public object WriteGate { get; } = new();
        public volatile bool Alive = true;
        public Thread? Reader { get; set; }
        public Thread? Writer { get; set; }

        public readonly struct Outgoing
        {
            public readonly byte Type;
            public readonly byte[] Payload;
            public readonly int Length;
            public readonly bool Pooled;

            public Outgoing(byte type, byte[] payload, int length = -1, bool pooled = false)
            {
                Type = type;
                Payload = payload;
                Length = length >= 0 ? length : payload.Length;
                Pooled = pooled;
            }
        }

        /// <summary>入队一帧；返回 false 表示客户端跟不上、旧帧已被清空，调用方须重置增量状态改发关键帧。</summary>
        public bool Enqueue(byte frameType, byte[] payload)
        {
            if (!Alive)
            {
                return true;
            }
            if (_outbound.TryAdd(new Outgoing(frameType, payload)))
            {
                return true;
            }
            // 队列满说明客户端跟不上：清空积压，绝不阻塞模拟线程；增量帧有依赖，必须由调用方改发关键帧。
            DrainQueue();
            return false;
        }

        /// <summary>快照入队：从缓冲池取与有效长度等大的载荷，避免每帧新建大数组；写线程用完归还。</summary>
        public bool EnqueueSnapshot(byte[] source, int length)
        {
            if (!Alive)
            {
                return true;
            }
            byte[] payload = ArrayPool<byte>.Shared.Rent(length);
            Buffer.BlockCopy(source, 0, payload, 0, length);
            if (_outbound.TryAdd(new Outgoing(NetFrameType.Snapshot, payload, length, pooled: true)))
            {
                return true;
            }
            DrainQueue();
            ArrayPool<byte>.Shared.Return(payload);
            return false;
        }

        private void DrainQueue()
        {
            while (_outbound.TryTake(out Outgoing dropped))
            {
                if (dropped.Pooled)
                {
                    ArrayPool<byte>.Shared.Return(dropped.Payload);
                }
            }
        }

        public void Complete() => _outbound.CompleteAdding();

        /// <summary>
        /// 读线程收到 ping 后立即回 echo：走写锁直写而不进出站队列，
        /// 避免快照有界队列满时被丢弃或被大帧推迟导致 RTT 失真。
        /// </summary>
        public void Echo(byte[] payload)
        {
            if (!Alive)
            {
                return;
            }
            try
            {
                lock (WriteGate)
                {
                    NetFraming.WriteFrame(Stream, NetFrameType.Echo, payload);
                }
            }
            catch (System.Exception)
            {
                Alive = false;
            }
        }

        public IEnumerable<Outgoing> TakeAll() => _outbound.GetConsumingEnumerable();

        public void Close()
        {
            Alive = false;
            Complete();
            try
            {
                Tcp.Close();
            }
            catch (Exception)
            {
                // 关闭时对端已断开属于正常路径。
            }
        }
    }

    private readonly TcpListener _listener;
    private SimulationServer? _server = null;
    private byte[]? _staticMapPayload;
    private readonly LobbyRules? _lobbyRules = null;
    private readonly int _baseTicksPerSecond;
    private int _ticksPerSecond;
    private readonly int _snapshotIntervalTicks;
    private readonly object _clientsGate = new();
    private readonly List<ClientChannel> _clients = new();
    private readonly HashSet<long> _assignedTeams = new();

    /// <summary>房主为「无真人占用」的座位预设的类型与电脑难度；有真人落座时以真人为准。</summary>
    private readonly Dictionary<long, (long 类型, long 难度)> _座位配置 = new();
    private Thread? _acceptThread;
    private Thread? _simThread;
    private volatile bool _running;
    private volatile bool _matchRunning;
    private 固定节拍调度器? _节拍调度器;

    public DedicatedServer(int port, GameSim sim, int ticksPerSecond = 30, int snapshotIntervalTicks = 2)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _server = new SimulationServer(sim);
        _staticMapPayload = StaticMapFrame.FromTerrain(sim.Terrain).Encode();
        _baseTicksPerSecond = Math.Max(1, ticksPerSecond);
        _ticksPerSecond = _baseTicksPerSecond;
        _snapshotIntervalTicks = Math.Max(1, snapshotIntervalTicks);
        _matchRunning = true;
    }

    /// <summary>带大厅的模式：先收人、准备、修好房间配置，房主开始后才构建对局。</summary>
    public DedicatedServer(int port, LobbyRules lobbyRules, int ticksPerSecond = 30, int snapshotIntervalTicks = 2)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _lobbyRules = lobbyRules;
        _baseTicksPerSecond = Math.Max(1, ticksPerSecond);
        _ticksPerSecond = _baseTicksPerSecond;
        _snapshotIntervalTicks = Math.Max(1, snapshotIntervalTicks);
    }

    /// <summary>实际监听端口：构造时传 0 由系统分配，测试据此连接。</summary>
    public int Port { get; private set; }

    /// <summary>每隔多少个模拟 tick 下发一次快照；模拟仍按 <see cref="TicksPerSimulationSecond"/> 推进。</summary>
    public int SnapshotIntervalTicks => _snapshotIntervalTicks;

    /// <summary>模拟频率，与快照下发频率解耦。</summary>
    public int TicksPerSimulationSecond => _ticksPerSecond;

    /// <summary>主循环因追赶超限累计丢弃的欠账毫秒，用于观测节拍漂移。</summary>
    public long 累计丢弃漂移毫秒 => _节拍调度器?.累计丢弃漂移毫秒 ?? 0;

    /// <summary>大厅开局后的权威模拟；尚未开局时为 null，测试可据此校验房主设置已生效。</summary>
    public GameSim? MatchSim => _server?.Sim;

    public void Start()
    {
        _running = true;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptThread = new Thread(AcceptLoop) { IsBackground = true };
        _acceptThread.Start();
        if (_server != null)
        {
            StartSimulationLoop();
        }
    }

    private void StartSimulationLoop()
    {
        _simThread = new Thread(SimulateLoop) { IsBackground = true };
        _simThread.Start();
    }

    public void Stop()
    {
        _running = false;
        try
        {
            _listener.Stop();
        }
        catch (SocketException)
        {
            // 已停止时重复 Stop 视为成功。
        }
        List<ClientChannel> channels;
        lock (_clientsGate)
        {
            channels = new List<ClientChannel>(_clients);
            _clients.Clear();
            _assignedTeams.Clear();
        }
        foreach (ClientChannel channel in channels)
        {
            channel.Close();
        }
        _acceptThread?.Join(1000);
        _simThread?.Join(1000);
    }

    private void AcceptLoop()
    {
        while (_running)
        {
            TcpClient client;
            try
            {
                client = _listener.AcceptTcpClient();
            }
            catch (SocketException)
            {
                return;
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            RegisterClient(client);
        }
    }

    private void RegisterClient(TcpClient client)
    {
        client.NoDelay = true;
        if (!TryReserveTeam(out long team))
        {
            // 已满员：先回一条明确错误再断开，避免客户端只看到无声掉线。
            try
            {
                NetFraming.WriteFrame(
                    client.GetStream(),
                    NetFrameType.Lobby,
                    new LobbyMessage { Kind = LobbyMessage.KindError, Error = "房间已满" }.Encode());
            }
            catch (Exception)
            {
                // 对端已经断开时无需再提示。
            }
            client.Close();
            return;
        }
        var channel = new ClientChannel(client, team);
        bool sentMap = false;
        // 先入册再握手：客户端一旦读到 Welcome / StaticMap 就必然已被广播覆盖，
        // 否则并发接入时对方可能先发聊天/快照，连接尚未入册而漏收。
        // 此时读写线程都还没启动，广播只会进有界队列，不会与下面的握手直写交织。
        lock (_clientsGate)
        {
            _clients.Add(channel);
        }
        try
        {
            NetFraming.WriteFrame(channel.Stream, NetFrameType.Welcome, MakeWelcome(team).Encode());
            if (!IsLobby)
            {
                NetFraming.WriteFrame(channel.Stream, NetFrameType.StaticMap, _staticMapPayload!);
                sentMap = true;
            }
        }
        catch (Exception)
        {
            lock (_clientsGate)
            {
                _clients.Remove(channel);
            }
            channel.Close();
            ReleaseTeam(team);
            return;
        }
        channel.Reader = new Thread(() => ReadLoop(channel)) { IsBackground = true };
        channel.Writer = new Thread(() => WriteLoop(channel)) { IsBackground = true };
        channel.Reader.Start();
        channel.Writer.Start();
        lock (_clientsGate)
        {
            if (!sentMap && _server != null && _staticMapPayload != null)
            {
                // 与开局并发接入的客户端：开局循环还没把它算进去，这里补发地图与开始通知。
                channel.Enqueue(
                    NetFrameType.StaticMap,
                    _staticMapPayload);
                channel.Enqueue(NetFrameType.Lobby, new LobbyMessage
                {
                    Kind = LobbyMessage.KindStartMatch,
                    MapName = _lobbyRules?.MapName ?? "",
                    MapType = (long)(_lobbyRules?.Map ?? MapType.Arabia),
                    RuleMask = (long)(_lobbyRules?.Rules ?? MatchConfig.Standard.Rules),
                    MapWidth = _lobbyRules?.MapWidth ?? ArabiaMapGenerator.DefaultWidth,
                    MapHeight = _lobbyRules?.MapHeight ?? ArabiaMapGenerator.DefaultHeight,
                    Seed = _lobbyRules?.Seed ?? 0,
                    StartingWood = _lobbyRules?.StartingWood ?? MapSetup.StartingWood,
                    StartingFood = _lobbyRules?.StartingFood ?? MapSetup.StartingFood,
                    StartingGold = _lobbyRules?.StartingGold ?? MapSetup.StartingGold,
                    StartingStone = _lobbyRules?.StartingStone ?? MapSetup.StartingStone,
                    StartingAge = _lobbyRules?.StartingAge ?? (int)TechCatalog.AgeDark,
                    Visibility = (long)(_lobbyRules?.Visibility ?? VisionMode.Normal),
                    游戏速度档位 = _lobbyRules?.游戏速度档位 ?? LobbyRules.默认游戏速度档位,
                    锁定队伍 = (_lobbyRules?.锁定队伍 ?? false) ? 1 : 0,
                    PopulationCapMax = _lobbyRules?.PopulationCapMax ?? MatchConfig.Standard.PopulationCapMax,
                    GameMode = (long)(_lobbyRules?.Mode ?? GameMode.Standard),
                    Started = true,
                    HostSeat = 0,
                }.Encode());
            }
        }
        BroadcastRoomState();
    }

    private bool IsLobby => _lobbyRules != null && !_matchRunning;

    /// <summary>握手帧带上本局节奏，客户端把 RTT 换算提前量时不再硬编码单一对局配置。</summary>
    private WelcomeFrame MakeWelcome(long team) => new()
    {
        ViewerTeam = team,
        TicksPerTurn = _server?.Sim.Lockstep.TicksPerTurn ?? 6,
        TicksPerSecond = _ticksPerSecond,
        PlayerTeams = _server?.Sim.Teams.Snapshot() ?? System.Array.Empty<long>(),
    };

    /// <summary>为连接分配一个空闲玩家位；满员时返回 false。</summary>
    private bool TryReserveTeam(out long team)
    {
        long capacity = _server?.Sim.Lockstep.PlayerCount ?? _lobbyRules!.MaxPlayers;
        lock (_clientsGate)
        {
            for (long candidate = 0; candidate < capacity; candidate++)
            {
                if (!_assignedTeams.Contains(candidate))
                {
                    _assignedTeams.Add(candidate);
                    // 真人落座优先于房主预留给电脑/关闭的座位。
                    _座位配置.Remove(candidate);
                    team = candidate;
                    return true;
                }
            }
        }
        team = -1;
        return false;
    }

    private void ReleaseTeam(long team)
    {
        lock (_clientsGate)
        {
            _assignedTeams.Remove(team);
        }
    }

    private void ReadLoop(ClientChannel channel)
    {
        try
        {
            while (_running && channel.Alive)
            {
                if (!NetFraming.TryReadFrame(channel.Stream, out byte frameType, out byte[] payload))
                {
                    break;
                }
                if (frameType == NetFrameType.Command)
                {
                    // 指令来源以连接分配的 team 为准，客户端自报的 Player 不可信。
                    if (_server != null)
                    {
                        _server.Enqueue(CommandFrame.Decode(payload), channel.Team);
                    }
                }
                else if (frameType == NetFrameType.Ping)
                {
                    channel.Echo(payload);
                }
                else if (frameType == NetFrameType.聊天)
                {
                    转发聊天(channel, 聊天帧.Decode(payload));
                }
                else if (frameType == NetFrameType.地图信号)
                {
                    转发地图信号(channel, 地图信号帧.Decode(payload));
                }
                else if (frameType == NetFrameType.Lobby)
                {
                    HandleLobbyMessage(channel, LobbyMessage.Decode(payload));
                }
            }
        }
        catch (Exception)
        {
            // 连接中断：清理由写线程与模拟线程统一完成。
        }
        finally
        {
            channel.Alive = false;
            try
            {
                channel.Tcp.Close();
            }
            catch (Exception)
            {
                // 已关闭。
            }
            RemoveDeadClients();
        }
    }

    private void WriteLoop(ClientChannel channel)
    {
        try
        {
            foreach (ClientChannel.Outgoing outgoing in channel.TakeAll())
            {
                try
                {
                    lock (channel.WriteGate)
                    {
                        NetFraming.WriteFrame(channel.Stream, outgoing.Type, outgoing.Payload, outgoing.Length);
                    }
                }
                finally
                {
                    if (outgoing.Pooled)
                    {
                        ArrayPool<byte>.Shared.Return(outgoing.Payload);
                    }
                }
            }
        }
        catch (Exception)
        {
            // 写失败说明客户端已断开：摘除连接，绝不拖慢整体 tick。
        }
        finally
        {
            channel.Alive = false;
            try
            {
                channel.Tcp.Close();
            }
            catch (Exception)
            {
                // 已关闭。
            }
        }
    }

    private void SimulateLoop()
    {
        SimulationServer? server = _server;
        if (server == null)
        {
            return;
        }
        int tickMilliseconds = 1000 / _ticksPerSecond;
        _节拍调度器 = new 固定节拍调度器(static () => Environment.TickCount64, tickMilliseconds);
        int ticksSinceSnapshot = _snapshotIntervalTicks;
        while (_running)
        {
            int 本轮tick数 = _节拍调度器.取本轮应推进tick数();
            if (本轮tick数 == 0)
            {
                long 待睡毫秒 = _节拍调度器.距下次截止毫秒();
                if (待睡毫秒 > 0)
                {
                    Thread.Sleep((int)待睡毫秒);
                }
                continue;
            }
            for (int 已跑tick = 0; 已跑tick < 本轮tick数 && _running; 已跑tick++)
            {
                server.Step();
                ticksSinceSnapshot += 1;
            }
            List<ClientChannel> channels = SnapshotClients();
            bool removed = false;
            foreach (ClientChannel channel in channels)
            {
                removed |= !channel.Alive;
            }
            bool due = ticksSinceSnapshot >= _snapshotIntervalTicks;
            if (due)
            {
                ticksSinceSnapshot = 0;
                // 同一 tick 的共享基座只构建一次：先投影全量实体/队伍/历史，再按各连接队伍裁剪视野。
                List<ClientChannel> alive = new(channels.Count);
                List<long> teams = new(channels.Count);
                foreach (ClientChannel channel in channels)
                {
                    if (!channel.Alive)
                    {
                        continue;
                    }
                    alive.Add(channel);
                    teams.Add(channel.Team);
                }
                if (alive.Count > 0)
                {
                    SnapshotFrame[] frames = server.SnapshotForTeams(teams);
                    for (int index = 0; index < alive.Count; index++)
                    {
                        ClientChannel channel = alive[index];
                        SnapshotFrame outgoing = channel.Delta.Build(frames[index]);
                        byte[] encoded = outgoing.EncodeToBuffer(out int encodedLength);
                        if (!channel.EnqueueSnapshot(encoded, encodedLength))
                        {
                            // 丢帧后客户端状态不再连续：本帧丢弃，下一次重置并重发关键帧。
                            channel.Delta.Reset();
                        }
                    }
                }
            }
            if (removed)
            {
                RemoveDeadClients();
            }
        }
    }

    private List<ClientChannel> SnapshotClients()
    {
        lock (_clientsGate)
        {
            return new List<ClientChannel>(_clients);
        }
    }

    private void RemoveDeadClients()
    {
        List<ClientChannel> dead = new();
        bool removed;
        lock (_clientsGate)
        {
            for (int index = _clients.Count - 1; index >= 0; index--)
            {
                if (!_clients[index].Alive)
                {
                    dead.Add(_clients[index]);
                    _clients.RemoveAt(index);
                }
            }
            removed = dead.Count > 0;
            if (removed)
            {
                foreach (ClientChannel channel in dead)
                {
                    _assignedTeams.Remove(channel.Team);
                }
            }
            if (removed && IsLobby)
            {
                CompactLobbySeats();
            }
        }
        foreach (ClientChannel channel in dead)
        {
            channel.Close();
        }
        if (removed)
        {
            BroadcastRoomState();
        }
    }

    /// <summary>大厅里有人离开后把座位压密：空位不留在中间，剩余玩家依次前移并领到新的观察方编号。</summary>
    private void CompactLobbySeats()
    {
        _clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        _assignedTeams.Clear();
        for (int index = 0; index < _clients.Count; index++)
        {
            ClientChannel channel = _clients[index];
            _assignedTeams.Add(index);
            if (channel.Team == index)
            {
                continue;
            }
            // 未主动改过队伍的玩家默认跟随座位，前移后仍保持「每人一队」的自由混战。
            bool followsSeat = channel.AllianceTeam == channel.Team;
            channel.Team = index;
            if (followsSeat)
            {
                channel.AllianceTeam = index;
            }
            channel.Enqueue(
                NetFrameType.Welcome,
                MakeWelcome(index).Encode());
        }
    }

    /// <summary>聊天中继：全体广播所有人，队伍只发给同队；不把发送方自己算进接收者，本地回显由客户端负责。</summary>
    private void 转发聊天(ClientChannel 发送方, 聊天帧 帧)
    {
        string 正文 = (帧.正文 ?? "").Trim();
        if (正文.Length == 0)
        {
            return;
        }
        if (正文.Length > 聊天帧.正文上限)
        {
            正文 = 正文.Substring(0, 聊天帧.正文上限);
        }
        List<ClientChannel> 接收者;
        lock (_clientsGate)
        {
            接收者 = new List<ClientChannel>(_clients);
        }
        foreach (ClientChannel 目标 in 接收者)
        {
            if (!目标.Alive || 目标 == 发送方)
            {
                continue;
            }
            if (帧.频道 == 社交频道.队伍 && !双方同队(发送方, 目标))
            {
                continue;
            }
            目标.Enqueue(NetFrameType.聊天, new 聊天帧
            {
                频道 = 帧.频道,
                发送者 = 发送方.Team,
                发送者名称 = 发送方.Name,
                正文 = 正文,
            }.Encode());
        }
    }

    /// <summary>地图信号只转发给同队队员，发送方本地即时绘制、无需回传。</summary>
    private void 转发地图信号(ClientChannel 发送方, 地图信号帧 帧)
    {
        List<ClientChannel> 接收者;
        lock (_clientsGate)
        {
            接收者 = new List<ClientChannel>(_clients);
        }
        foreach (ClientChannel 目标 in 接收者)
        {
            if (!目标.Alive || 目标 == 发送方 || !双方同队(发送方, 目标))
            {
                continue;
            }
            目标.Enqueue(NetFrameType.地图信号, new 地图信号帧
            {
                发送者 = 发送方.Team,
                格子X = 帧.格子X,
                格子Y = 帧.格子Y,
            }.Encode());
        }
    }

    /// <summary>两名连接当前是否友好：对局中以玩家外交关系为准，大厅阶段用座位选定的同盟组。</summary>
    private bool 双方同队(ClientChannel 左, ClientChannel 右) =>
        _server != null
            ? _server.Sim.Teams.IsFriendly(左.Team, 右.Team)
            : 左.AllianceTeam == 右.AllianceTeam;

    private void HandleLobbyMessage(ClientChannel channel, LobbyMessage message)
    {
        lock (_clientsGate)
        {
            if (_matchRunning || IsLobby == false)
            {
                SendLobbyError(channel, "对局已经开始");
                return;
            }
            if (message.Kind == LobbyMessage.KindJoin || message.Kind == LobbyMessage.KindProfile)
            {
                string name = message.Name.Trim();
                if (name.Length > 0)
                {
                    channel.Name = name.Length > 20 ? name.Substring(0, 20) : name;
                }
                channel.Color = System.Math.Clamp(message.Color, 0, 7);
            }
            else if (message.Kind == LobbyMessage.KindReady)
            {
                channel.Ready = message.Ready;
            }
            else if (message.Kind == LobbyMessage.KindStart)
            {
                if (channel.Team != 0)
                {
                    SendLobbyError(channel, "只有房主可以开始对局");
                    return;
                }
                if (!TryStartMatch(out string error))
                {
                    SendLobbyError(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindSeat)
            {
                if (!ApplySeatSettings(channel, message, out string error))
                {
                    SendLobbyError(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindSeatType)
            {
                if (channel.Team != 0)
                {
                    SendLobbyError(channel, "只有房主可以设置座位类型");
                    return;
                }
                if (!ApplySeatType(message, out string error))
                {
                    SendLobbyError(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindRules)
            {
                if (channel.Team != 0)
                {
                    SendLobbyError(channel, "只有房主可以设置地图与胜利条件");
                    return;
                }
                if (!ApplyRules(message, out string error))
                {
                    SendLobbyError(channel, error);
                    return;
                }
            }
            else
            {
                SendLobbyError(channel, "未知的大厅请求");
                return;
            }
        }
        BroadcastRoomState();
    }

    /// <summary>改座位队伍/文明：本人只能改自己，房主可改任意座位；数值越界一律夹到合法范围。</summary>
    private bool ApplySeatSettings(ClientChannel sender, LobbyMessage message, out string error)
    {
        long targetSeat = message.Seat;
        if (sender.Team != 0 && targetSeat != sender.Team)
        {
            error = "只能修改自己的队伍与文明";
            return false;
        }
        ClientChannel? target = null;
        foreach (ClientChannel channel in _clients)
        {
            if (channel.Team == targetSeat)
            {
                target = channel;
                break;
            }
        }
        if (target == null)
        {
            error = "目标座位不存在";
            return false;
        }
        if (_lobbyRules!.锁定队伍 && sender.Team != 0 && message.Team != target.AllianceTeam)
        {
            error = "房主已锁定队伍，只能修改自己的文明";
            return false;
        }
        long maxTeam = System.Math.Max(1, _lobbyRules.MaxPlayers) - 1;
        target.AllianceTeam = System.Math.Clamp(message.Team, 0, maxTeam);
        target.Civ = CivilizationCatalog.IsValid(message.Civ)
            ? message.Civ
            : CivilizationCatalog.Generic;
        error = "";
        return true;
    }

    /// <summary>房主设置空座位的类型：开放、电脑或关闭；电脑座位同时记录 AI 难度。真人占用中的座位不可改。</summary>
    private bool ApplySeatType(LobbyMessage message, out string error)
    {
        long capacity = _lobbyRules!.MaxPlayers;
        long seat = message.Seat;
        if (seat < 0 || seat >= capacity)
        {
            error = "目标座位不存在";
            return false;
        }
        foreach (ClientChannel channel in _clients)
        {
            if (channel.Team == seat)
            {
                error = "该座位已有玩家，无法设为电脑或关闭";
                return false;
            }
        }
        var kind = (大厅座位类型)message.座位类型;
        if (kind != 大厅座位类型.开放 && kind != 大厅座位类型.电脑 && kind != 大厅座位类型.关闭)
        {
            error = "未知的座位类型";
            return false;
        }
        if (kind == 大厅座位类型.开放)
        {
            _座位配置.Remove(seat);
        }
        else
        {
            long difficulty = System.Math.Clamp(
                message.电脑难度, (long)AiDifficulty.Easy, (long)AiDifficulty.Hard);
            _座位配置[seat] = ((long)kind, difficulty);
        }
        error = "";
        return true;
    }

    /// <summary>房主设置地图、胜利条件、尺寸、种子、起始资源与起始时代；越界值夹到合法范围。</summary>
    private bool ApplyRules(LobbyMessage message, out string error)
    {
        if (message.MapType < (long)MapType.Arabia || message.MapType > (long)MapType.竞技场)
        {
            error = "不支持的地图类型";
            return false;
        }
        var rules = (VictoryCondition)message.RuleMask & MatchConfig.可达胜利条件;
        if (rules == VictoryCondition.None)
        {
            error = "至少选择一个胜利条件";
            return false;
        }
        _lobbyRules!.SetMap((MapType)message.MapType);
        _lobbyRules.Rules = rules;
        // 非房主改规则时旧客户端可能不带新字段：0 表示沿用当前值，避免把尺寸/种子打回空。
        if (message.MapWidth > 0 && message.MapHeight > 0)
        {
            _lobbyRules.MapWidth = (int)System.Math.Clamp(message.MapWidth, MinLobbyMapSize, MaxLobbyMapSize);
            _lobbyRules.MapHeight = (int)System.Math.Clamp(message.MapHeight, MinLobbyMapSize, MaxLobbyMapSize);
        }
        if (message.Seed > 0)
        {
            _lobbyRules.Seed = message.Seed;
        }
        if (message.StartingWood > 0) _lobbyRules.StartingWood = message.StartingWood;
        if (message.StartingFood > 0) _lobbyRules.StartingFood = message.StartingFood;
        if (message.StartingGold > 0) _lobbyRules.StartingGold = message.StartingGold;
        if (message.StartingStone > 0) _lobbyRules.StartingStone = message.StartingStone;
        if (TechCatalog.IsValidAge(message.StartingAge))
        {
            _lobbyRules.StartingAge = (int)message.StartingAge;
        }
        if (System.Enum.IsDefined(typeof(VisionMode), (int)message.Visibility))
        {
            _lobbyRules.Visibility = (VisionMode)message.Visibility;
        }
        if (message.游戏速度档位 >= 0
            && message.游戏速度档位 < LobbyRules.游戏速度倍率档位.Length)
        {
            _lobbyRules.游戏速度档位 = (int)message.游戏速度档位;
        }
        if (message.锁定队伍 >= 0)
        {
            _lobbyRules.锁定队伍 = message.锁定队伍 != 0;
        }
        if (message.PopulationCapMax > 0)
        {
            _lobbyRules.PopulationCapMax = PopulationSystem.NormalizeCapMax(message.PopulationCapMax);
        }
        if (System.Enum.IsDefined(typeof(GameMode), (int)message.GameMode))
        {
            _lobbyRules.Mode = (GameMode)message.GameMode;
        }
        error = "";
        return true;
    }

    /// <summary>大厅可选地图尺寸的上下限，防止异常值把生成器撑爆或压到不可用。</summary>
    private const int MinLobbyMapSize = 32;
    private const int MaxLobbyMapSize = 256;

    private bool TryStartMatch(out string error)
    {
        if (_clients.Count == 0)
        {
            error = "房间里还没有玩家";
            return false;
        }
        List<ClientChannel> clients = new(_clients);
        clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        foreach (ClientChannel channel in clients)
        {
            if (channel.Team != 0 && !channel.Ready)
            {
                error = $"等待 {channel.Name} 准备";
                return false;
            }
        }
        // 参战座位 = 真人座位 ∪ 电脑座位；关闭与空置的开放座位都不参战。
        var humansBySeat = new SortedDictionary<long, ClientChannel>();
        foreach (ClientChannel channel in clients)
        {
            humansBySeat[channel.Team] = channel;
        }
        var computersBySeat = new SortedDictionary<long, long>();
        foreach (KeyValuePair<long, (long 类型, long 难度)> entry in _座位配置)
        {
            if (entry.Value.类型 == (long)大厅座位类型.电脑 && !humansBySeat.ContainsKey(entry.Key))
            {
                computersBySeat[entry.Key] = entry.Value.难度;
            }
        }
        var activeSeats = new SortedSet<long>(humansBySeat.Keys);
        activeSeats.UnionWith(computersBySeat.Keys);
        int playerCount = activeSeats.Count;
        if (playerCount == 0)
        {
            error = "没有参战玩家，请开放座位或加入电脑";
            return false;
        }
        // 座位号可能因关闭中间座位而出现空洞，这里压缩成 0..playerCount-1 的连续玩家下标。
        var indexBySeat = new Dictionary<long, int>();
        int nextIndex = 0;
        foreach (long seat in activeSeats)
        {
            indexBySeat[seat] = nextIndex++;
        }
        var civs = new long[playerCount];
        var teams = new long[playerCount];
        foreach (KeyValuePair<long, ClientChannel> entry in humansBySeat)
        {
            int index = indexBySeat[entry.Key];
            civs[index] = entry.Value.Civ;
            teams[index] = entry.Value.AllianceTeam;
        }
        long nextComputerTeam = System.Math.Max(1, _lobbyRules!.MaxPlayers);
        foreach (long seat in computersBySeat.Keys)
        {
            int index = indexBySeat[seat];
            civs[index] = CivilizationCatalog.Generic;
            // 电脑各占一支独立队伍；取值刻意避开真人可选队伍范围，保证默认与人类敌对。
            teams[index] = nextComputerTeam++;
        }
        GameSim sim;
        MapData map;
        try
        {
            long[] startingResources =
            {
                _lobbyRules!.StartingWood,
                _lobbyRules.StartingFood,
                _lobbyRules.StartingGold,
                _lobbyRules.StartingStone,
            };
            map = MapGenerator.For(_lobbyRules.Map, _lobbyRules.MapWidth, _lobbyRules.MapHeight)
                .Generate(_lobbyRules.Seed, playerCount);
            sim = MapSetup.BuildGeneratedMatch(
                map, _lobbyRules.Seed, playerCount, 6,
                new MatchConfig
                {
                    Mode = _lobbyRules.Mode,
                    Rules = _lobbyRules.Rules,
                    Visibility = _lobbyRules.Visibility,
                    PopulationCapMax = _lobbyRules.PopulationCapMax,
                },
                civs, teams, startingResources, _lobbyRules.StartingAge);
        }
        catch (System.Exception exception)
        {
            error = $"开局失败：{exception.Message}";
            return false;
        }
        _server = new SimulationServer(sim);
        foreach (KeyValuePair<long, long> entry in computersBySeat)
        {
            int index = indexBySeat[entry.Key];
            _server.AddComputerPlayer(new ComputerPlayer(
                sim, index, (AiDifficulty)entry.Value, map.Starts, _lobbyRules.Seed));
        }
        // 真人按压缩后的玩家下标重排：之后快照按该下标裁剪视野，Welcome 也据此更新。
        var rewritten = new Dictionary<long, long>();
        foreach (KeyValuePair<long, ClientChannel> entry in humansBySeat)
        {
            int index = indexBySeat[entry.Key];
            rewritten[entry.Key] = index;
        }
        lock (_clientsGate)
        {
            _assignedTeams.Clear();
            foreach (KeyValuePair<long, ClientChannel> entry in humansBySeat)
            {
                entry.Value.Team = rewritten[entry.Key];
                _assignedTeams.Add(entry.Value.Team);
            }
        }
        _staticMapPayload = StaticMapFrame.FromTerrain(sim.Terrain).Encode();
        _ticksPerSecond = System.Math.Max(
            1,
            (int)System.Math.Round(
                _baseTicksPerSecond * LobbyRules.游戏速度倍率(_lobbyRules.游戏速度档位)));
        _matchRunning = true;
        var started = new LobbyMessage
        {
            Kind = LobbyMessage.KindStartMatch,
            MapName = _lobbyRules.MapName,
            MapType = (long)_lobbyRules.Map,
            RuleMask = (long)_lobbyRules.Rules,
            MapWidth = _lobbyRules.MapWidth,
            MapHeight = _lobbyRules.MapHeight,
            Seed = _lobbyRules.Seed,
            StartingWood = _lobbyRules.StartingWood,
            StartingFood = _lobbyRules.StartingFood,
            StartingGold = _lobbyRules.StartingGold,
            StartingStone = _lobbyRules.StartingStone,
            StartingAge = _lobbyRules.StartingAge,
            Visibility = (long)_lobbyRules.Visibility,
            游戏速度档位 = _lobbyRules.游戏速度档位,
            锁定队伍 = _lobbyRules.锁定队伍 ? 1 : 0,
            PopulationCapMax = _lobbyRules.PopulationCapMax,
            GameMode = (long)_lobbyRules.Mode,
            参与玩家数 = playerCount,
            Started = true,
            HostSeat = 0,
        };
        clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        foreach (ClientChannel channel in clients)
        {
            channel.Enqueue(
                NetFrameType.Welcome,
                MakeWelcome(channel.Team).Encode());
            channel.Enqueue(NetFrameType.StaticMap, _staticMapPayload!);
            channel.Enqueue(NetFrameType.Lobby, started.Encode());
        }
        StartSimulationLoop();
        error = "";
        return true;
    }

    private void SendLobbyError(ClientChannel channel, string error)
    {
        channel.Enqueue(NetFrameType.Lobby, new LobbyMessage
        {
            Kind = LobbyMessage.KindError,
            Error = error,
        }.Encode());
    }

    private void BroadcastRoomState()
    {
        lock (_clientsGate)
        {
            if (_clients.Count == 0)
            {
                return;
            }
            List<ClientChannel> clients = new(_clients);
            clients.Sort((left, right) => left.Team.CompareTo(right.Team));
            var humansBySeat = new Dictionary<long, ClientChannel>();
            foreach (ClientChannel channel in clients)
            {
                humansBySeat[channel.Team] = channel;
            }
            int capacity = (int)System.Math.Max(1, _lobbyRules?.MaxPlayers ?? MapGenerator.MaxPlayers);
            var slots = new LobbySlot[capacity];
            long playerCount = 0;
            for (int seat = 0; seat < capacity; seat++)
            {
                if (humansBySeat.TryGetValue(seat, out ClientChannel? channel))
                {
                    slots[seat] = new LobbySlot(
                        seat, channel.Name, channel.Color, channel.Ready,
                        channel.AllianceTeam, channel.Civ, (long)大厅座位类型.开放, 0);
                    playerCount += 1;
                    continue;
                }
                long kind = (long)大厅座位类型.开放;
                long difficulty = (long)AiDifficulty.Normal;
                if (_座位配置.TryGetValue(seat, out (long 类型, long 难度) configured))
                {
                    kind = configured.类型;
                    difficulty = configured.难度;
                }
                bool computer = kind == (long)大厅座位类型.电脑;
                if (computer)
                {
                    playerCount += 1;
                }
                slots[seat] = new LobbySlot(
                    seat, computer ? "电脑" : "", seat % 8, false, seat,
                    CivilizationCatalog.Generic, kind, difficulty);
            }
            byte[] payload = new LobbyMessage
            {
                Kind = LobbyMessage.KindRoom,
                MapName = _lobbyRules?.MapName ?? "",
                MapType = (long)(_lobbyRules?.Map ?? MapType.Arabia),
                RuleMask = (long)(_lobbyRules?.Rules ?? MatchConfig.Standard.Rules),
                MapWidth = _lobbyRules?.MapWidth ?? ArabiaMapGenerator.DefaultWidth,
                MapHeight = _lobbyRules?.MapHeight ?? ArabiaMapGenerator.DefaultHeight,
                Seed = _lobbyRules?.Seed ?? 0,
                StartingWood = _lobbyRules?.StartingWood ?? MapSetup.StartingWood,
                StartingFood = _lobbyRules?.StartingFood ?? MapSetup.StartingFood,
                StartingGold = _lobbyRules?.StartingGold ?? MapSetup.StartingGold,
                StartingStone = _lobbyRules?.StartingStone ?? MapSetup.StartingStone,
                StartingAge = _lobbyRules?.StartingAge ?? (int)TechCatalog.AgeDark,
                Visibility = (long)(_lobbyRules?.Visibility ?? VisionMode.Normal),
                游戏速度档位 = _lobbyRules?.游戏速度档位 ?? LobbyRules.默认游戏速度档位,
                锁定队伍 = (_lobbyRules?.锁定队伍 ?? false) ? 1 : 0,
                PopulationCapMax = _lobbyRules?.PopulationCapMax ?? MatchConfig.Standard.PopulationCapMax,
                GameMode = (long)(_lobbyRules?.Mode ?? GameMode.Standard),
                HostSeat = clients.Count > 0 ? clients[0].Team : -1,
                Started = _matchRunning,
                参与玩家数 = playerCount,
                Slots = slots,
            }.Encode();
            foreach (ClientChannel channel in clients)
            {
                channel.Enqueue(NetFrameType.Lobby, payload);
            }
        }
    }
}

/// <summary>远程瘦客户端：握手拿自己的观察方 team，之后只向服务器发指令、接收本队视野快照。</summary>
public sealed class RemoteClient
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

    public RemoteClient(System.Func<long>? clock = null)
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

    /// <summary>已应用的下行快照帧数，用于验证快照降频后仍持续推进。</summary>
    public long SnapshotFrames { get; private set; }

    /// <summary>累计收到的 echo 采样数，0 表示尚未测到 RTT。</summary>
    public long RttSampleCount { get; private set; }

    /// <summary>平滑往返毫秒；从未采样时为 -1。</summary>
    public double SmoothedRttMilliseconds => _rttTracker.SmoothedRttMilliseconds;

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
        NetFraming.WriteFrame(_stream, NetFrameType.Lobby, message.Encode());
    }

    /// <summary>上行一条聊天：正文与频道交给服务器按连接身份补全发送者后广播。</summary>
    public void 发送聊天(聊天帧 帧)
    {
        if (_stream == null)
        {
            return;
        }
        NetFraming.WriteFrame(_stream, NetFrameType.聊天, 帧.Encode());
    }

    /// <summary>上行一次地图信号：服务器只转发给同队队员。</summary>
    public void 发送地图信号(地图信号帧 帧)
    {
        if (_stream == null)
        {
            return;
        }
        NetFraming.WriteFrame(_stream, NetFrameType.地图信号, 帧.Encode());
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
            if (!NetFraming.TryReadFrame(_stream, out byte frameType, out byte[] payload))
            {
                throw new System.IO.IOException("server closed during handshake");
            }
            ApplyFrame(frameType, payload);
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
        NetFraming.WriteFrame(_stream, NetFrameType.Command, frame.Encode());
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
        if (_stream == null || latest == null)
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
            if (!NetFraming.TryReadFrame(_stream, out byte frameType, out byte[] payload))
            {
                return false;
            }
            return ApplyFrame(frameType, payload);
        }
        // 收到过一帧才发 ping：连上即被拒（如房间已满）的客户端还没读到错误帧就写 ping，
        // 会触发对端 RST 把错误帧丢掉。等首帧到达再测 RTT 不影响对局内的采样频率。
        if (_readyForPing)
        {
            SendPingIfDue();
        }
        return false;
    }

    /// <summary>按固定间隔发一条带序号的 ping，并在超时后丢弃未回显的旧序号。</summary>
    private void SendPingIfDue()
    {
        long now = _clock();
        if (_lastPingSentAt != long.MinValue
            && now - _lastPingSentAt < RttTracker.PingIntervalMilliseconds)
        {
            return;
        }
        _lastPingSentAt = now;
        PrunePendingPings(now);
        long sequence = _nextPingSequence++;
        _pendingPings[sequence] = now;
        NetFraming.WriteFrame(_stream!, NetFrameType.Ping, new PingFrame { Sequence = sequence }.Encode());
    }

    private void PrunePendingPings(long now)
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

    private bool ApplyFrame(byte frameType, byte[] payload)
    {
        _readyForPing = true;
        if (frameType == NetFrameType.Welcome)
        {
            WelcomeFrame welcome = WelcomeFrame.Decode(payload);
            ViewerTeam = welcome.ViewerTeam;
            TicksPerTurn = welcome.TicksPerTurn;
            TicksPerSecond = welcome.TicksPerSecond;
            PlayerTeams = welcome.PlayerTeams;
            return true;
        }
        if (frameType == NetFrameType.Echo)
        {
            long sequence = PingFrame.Decode(payload).Sequence;
            if (_pendingPings.Remove(sequence, out long sentAt))
            {
                _rttTracker.Record(_clock() - sentAt);
                RttSampleCount += 1;
            }
            return true;
        }
        if (frameType == NetFrameType.StaticMap)
        {
            State.ApplyStaticMap(payload);
            return true;
        }
        if (frameType == NetFrameType.Snapshot)
        {
            State.ApplySnapshot(payload);
            SnapshotFrames += 1;
            return true;
        }
        if (frameType == NetFrameType.聊天)
        {
            _收到聊天.Enqueue(聊天帧.Decode(payload));
            return true;
        }
        if (frameType == NetFrameType.地图信号)
        {
            _收到地图信号.Enqueue(地图信号帧.Decode(payload));
            return true;
        }
        if (frameType == NetFrameType.Lobby)
        {
            Room = LobbyMessage.Decode(payload);
            LobbyVersion += 1;
            return true;
        }
        return false;
    }
}
