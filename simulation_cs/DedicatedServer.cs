using System;
using System.Buffers;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace AoeSim;


/// <summary>
/// Dedicated server：独立进程跑权威模拟，30Hz 为每个连接按其 team 下发快照、接收客户端指令。
/// 连接层负责把「连接 → 玩家」绑定好，指令入队时以该玩家覆写自报身份；
/// 模拟按锁步回合推进：每 <see cref="Lockstep.TicksPerTurn"/> 个 tick 为一次回合边界，回合开始时
/// 统一应用该回合收到的全部输入，缺输入的玩家按空输入推进（服务器不会因等待输入而停顿）。
/// </summary>
public sealed partial class DedicatedServer
{
    /// <summary>单条连接的收发状态：读线程收指令，写线程按有界队列发下行帧，慢客户端只丢旧快照。</summary>
    private sealed class ClientChannel
    {
        private readonly BlockingCollection<出站帧> _outbound =
            new(new ConcurrentQueue<出站帧>(), 8);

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

        public readonly struct 出站帧
        {
            public readonly byte 类型;
            public readonly byte[] 载荷;
            public readonly int 长度;
            public readonly bool 来自缓冲池;

            public 出站帧(byte 帧类型, byte[] 帧载荷, int 帧长度 = -1, bool 来自池 = false)
            {
                this.类型 = 帧类型;
                this.载荷 = 帧载荷;
                this.长度 = 帧长度 >= 0 ? 帧长度 : 帧载荷.Length;
                this.来自缓冲池 = 来自池;
            }
        }

        /// <summary>入队一帧；返回 false 表示客户端跟不上、旧帧已被清空，调用方须重置增量状态改发关键帧。</summary>
        public bool Enqueue(byte frameType, byte[] payload)
        {
            if (!Alive)
            {
                return true;
            }
            if (_outbound.TryAdd(new 出站帧(frameType, payload)))
            {
                return true;
            }
            // 队列满说明客户端跟不上：清空积压，绝不阻塞模拟线程；增量帧有依赖，必须由调用方改发关键帧。
            清空队列();
            return false;
        }

        /// <summary>快照入队：从缓冲池取与有效长度等大的载荷，避免每帧新建大数组；写线程用完归还。</summary>
        public bool 入队快照(byte[] 来源, int 长度)
        {
            if (!Alive)
            {
                return true;
            }
            byte[] 载荷 = ArrayPool<byte>.Shared.Rent(长度);
            Buffer.BlockCopy(来源, 0, 载荷, 0, 长度);
            if (_outbound.TryAdd(new 出站帧(NetFrameType.Snapshot, 载荷, 长度, 来自池: true)))
            {
                return true;
            }
            清空队列();
            ArrayPool<byte>.Shared.Return(载荷);
            return false;
        }

        private void 清空队列()
        {
            while (_outbound.TryTake(out 出站帧 丢弃帧))
            {
                if (丢弃帧.来自缓冲池)
                {
                    ArrayPool<byte>.Shared.Return(丢弃帧.载荷);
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

        public IEnumerable<出站帧> TakeAll() => _outbound.GetConsumingEnumerable();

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
            foreach (ClientChannel.出站帧 出站 in channel.TakeAll())
            {
                try
                {
                    lock (channel.WriteGate)
                    {
                        NetFraming.WriteFrame(channel.Stream, 出站.类型, 出站.载荷, 出站.长度);
                    }
                }
                finally
                {
                    if (出站.来自缓冲池)
                    {
                        ArrayPool<byte>.Shared.Return(出站.载荷);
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
                        if (!channel.入队快照(encoded, encodedLength))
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

}
