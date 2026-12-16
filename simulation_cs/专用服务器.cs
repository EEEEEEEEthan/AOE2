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
public sealed partial class 专用服务器
{
    /// <summary>单条连接的收发状态：读线程收指令，写线程按有界队列发下行帧，慢客户端只丢旧快照。</summary>
    private sealed class 客户端通道
    {
        private readonly BlockingCollection<出站帧> _outbound =
            new(new ConcurrentQueue<出站帧>(), 8);

        public 客户端通道(TcpClient client, long team)
        {
            Tcp = client;
            Stream = client.GetStream();
            Team = team;
            Name = $"玩家 {team + 1}";
            Color = team;
            AllianceTeam = team;
            Civ = CivilizationCatalog.随机文明;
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

        /// <summary>客户端最近上报的平滑往返毫秒；-1 表示尚未测到。</summary>
        public long 上报往返毫秒 = -1;

        /// <summary>最近一次收到心跳的单调时钟时刻，用于判定是否掉线。</summary>
        public long 最近心跳时刻 = System.Environment.TickCount64;

        public SnapshotDelta Delta { get; } = new();

        /// <summary>写线程与读线程回 echo 共用同一 NetworkStream，靠此锁避免五字节分帧交织。</summary>
        public object WriteGate { get; } = new();
        public volatile bool Alive = true;
        /// <summary>是否已通过房间密码校验；未入场时不计入房间人数、不参与开局。</summary>
        public bool 已入场 = true;
        /// <summary>是否为只读观战者：不占玩家位、不参与准备/开局，指令一律被拒绝。</summary>
        public bool 观战者;
        /// <summary>满员大厅里尚未决定身份的新连接；收到以玩家加入时才报满员，收到观战加入则转为观战者。</summary>
        public bool 待定角色;
        /// <summary>观战者当前观察方：-1 全图，>=0 按指定玩家视角裁剪；非观战者不使用。</summary>
        public volatile int 观战视角 = -1;
        /// <summary>观战视角已变更，模拟线程在下一帧快照前重置增量状态并改发关键帧。</summary>
        public volatile bool 视角已变;

        /// <summary>该连接当前用于快照裁剪的观察方。</summary>
        public long 观察方 => 观战者 ? 观战视角 : Team;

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
            if (_outbound.TryAdd(new 出站帧(网络帧类型.快照, 载荷, 长度, 来自池: true)))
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
                    网络分帧.写入帧(Stream, 网络帧类型.回声, payload);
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
    private readonly int _配置发现端口 = -1;
    private readonly string _发现房间标识 = Guid.NewGuid().ToString("N");
    private 房间发现应答器? _发现应答器;
    private readonly int _baseTicksPerSecond;
    private int _ticksPerSecond;
    private readonly int _snapshotIntervalTicks;
    private readonly object _clientsGate = new();
    private readonly List<客户端通道> _clients = new();
    private readonly HashSet<long> _assignedTeams = new();

    /// <summary>房主为「无真人占用」的座位预设的类型与电脑难度；有真人落座时以真人为准。</summary>
    private readonly Dictionary<long, (long 类型, long 难度)> _座位配置 = new();

    /// <summary>对局中由电脑接管的玩家下标；延迟帧据此给电脑座位打上独立标记。</summary>
    private readonly HashSet<long> _电脑座位 = new();
    private Thread? _acceptThread;
    private Thread? _simThread;
    private Thread? _延迟广播线程;
    private volatile bool _running;
    private volatile bool _matchRunning;
    private 固定节拍调度器? _节拍调度器;

    public 专用服务器(int port, GameSim sim, int ticksPerSecond = 30, int snapshotIntervalTicks = 2)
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
    public 专用服务器(
        int port,
        LobbyRules lobbyRules,
        int ticksPerSecond = 30,
        int snapshotIntervalTicks = 2,
        int 发现端口 = 房间发现.默认发现端口)
    {
        _listener = new TcpListener(IPAddress.Any, port);
        _lobbyRules = lobbyRules;
        _配置发现端口 = 发现端口;
        _baseTicksPerSecond = Math.Max(1, ticksPerSecond);
        _ticksPerSecond = _baseTicksPerSecond;
        _snapshotIntervalTicks = Math.Max(1, snapshotIntervalTicks);
    }

    /// <summary>实际监听端口：构造时传 0 由系统分配，测试据此连接。</summary>
    public int Port { get; private set; }

    /// <summary>实际绑定的 UDP 房间发现端口；未启动或绑定失败时为 -1。</summary>
    public int 发现端口 { get; private set; } = -1;

    /// <summary>每隔多少个模拟 tick 下发一次快照；模拟仍按 <see cref="TicksPerSimulationSecond"/> 推进。</summary>
    public int SnapshotIntervalTicks => _snapshotIntervalTicks;

    /// <summary>模拟频率，与快照下发频率解耦。</summary>
    public int TicksPerSimulationSecond => _ticksPerSecond;

    /// <summary>主循环因追赶超限累计丢弃的欠账毫秒，用于观测节拍漂移。</summary>
    public long 累计丢弃漂移毫秒 => _节拍调度器?.累计丢弃漂移毫秒 ?? 0;

    /// <summary>大厅开局后的权威模拟；尚未开局时为 null，测试可据此校验房主设置已生效。</summary>
    public GameSim? MatchSim => _server?.Sim;

    /// <summary>被服务器拒绝的指令数（含观战者下发的所有指令），供自测验证只读权限。</summary>
    public long 已拒绝指令数 => _server?.RejectedCommands ?? 0;

    /// <summary>已通过归属校验进入回合队列的指令数，供自测验证观战者指令未入队。</summary>
    public long 已接受指令数 => _server?.AcceptedCommands ?? 0;

    public void Start()
    {
        _running = true;
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _acceptThread = new Thread(接受连接循环) { IsBackground = true };
        _acceptThread.Start();
        _延迟广播线程 = new Thread(延迟广播循环) { IsBackground = true };
        _延迟广播线程.Start();
        // 只有大厅模式需要响应局域网房间查询；独立 TCP 模式不广播。
        if (_lobbyRules != null && _配置发现端口 >= 0)
        {
            try
            {
                _发现应答器 = new 房间发现应答器(_配置发现端口, 生成房间发现应答);
                _发现应答器.Start();
                发现端口 = _发现应答器.Port;
            }
            catch (Exception)
            {
                // 发现端口被占用或 UDP 不可用时不阻断建房，只是无法被局域网列表发现。
                _发现应答器 = null;
                发现端口 = -1;
            }
        }
        if (_server != null)
        {
            启动模拟循环();
        }
    }

    private void 启动模拟循环()
    {
        _simThread = new Thread(模拟循环) { IsBackground = true };
        _simThread.Start();
    }

    public void Stop()
    {
        _running = false;
        _发现应答器?.Stop();
        _发现应答器 = null;
        发现端口 = -1;
        try
        {
            _listener.Stop();
        }
        catch (SocketException)
        {
            // 已停止时重复 Stop 视为成功。
        }
        List<客户端通道> channels;
        lock (_clientsGate)
        {
            channels = new List<客户端通道>(_clients);
            _clients.Clear();
            _assignedTeams.Clear();
            _电脑座位.Clear();
        }
        foreach (客户端通道 channel in channels)
        {
            channel.Close();
        }
        _acceptThread?.Join(1000);
        _simThread?.Join(1000);
        _延迟广播线程?.Join(1000);
    }

    private void 接受连接循环()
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
            注册连接(client);
        }
    }

    private void 注册连接(TcpClient client)
    {
        client.NoDelay = true;
        bool 已预留座位 = 尝试预留队伍(out long team);
        if (!已预留座位 && _lobbyRules == null)
        {
            // 无大厅协议的专用服务器没有观战加入入口：保留满员即拒绝的旧行为。
            try
            {
                网络分帧.写入帧(
                    client.GetStream(),
                    网络帧类型.大厅,
                    new LobbyMessage { Kind = LobbyMessage.KindError, Error = "房间已满" }.Encode());
            }
            catch (Exception)
            {
                // 对端已经断开时无需再提示。
            }
            client.Close();
            return;
        }
        var channel = new 客户端通道(client, 已预留座位 ? team : -1);
        if (!已预留座位)
        {
            // 大厅满员时仍允许新连接先握手成待定角色：若它以观战者加入则放行，以玩家加入才报满员。
            channel.待定角色 = true;
            channel.已入场 = false;
        }
        else
        {
            // 有密码的房间先挂起：等首条 KindJoin 带对密码再入场，未入场不占房间人数。
            channel.已入场 = _lobbyRules == null || string.IsNullOrEmpty(_lobbyRules.房间密码);
        }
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
            网络分帧.写入帧(channel.Stream, 网络帧类型.欢迎, 生成欢迎帧(channel.Team).Encode());
            if (已预留座位 && !处于大厅)
            {
                网络分帧.写入帧(channel.Stream, 网络帧类型.静态地图, _staticMapPayload!);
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
            if (已预留座位)
            {
                释放队伍(team);
            }
            return;
        }
        channel.Reader = new Thread(() => 读取循环(channel)) { IsBackground = true };
        channel.Writer = new Thread(() => 写入循环(channel)) { IsBackground = true };
        channel.Reader.Start();
        channel.Writer.Start();
        if (已预留座位)
        {
            lock (_clientsGate)
            {
                if (!sentMap && _server != null && _staticMapPayload != null)
                {
                    // 与开局并发接入的客户端：开局循环还没把它算进去，这里补发地图与开始通知。
                    channel.Enqueue(
                        网络帧类型.静态地图,
                        _staticMapPayload);
                    channel.Enqueue(网络帧类型.大厅, 构建开始对局消息().Encode());
                }
            }
            广播房间状态();
        }
    }

    /// <summary>按当前房主规则构建开始对局通知：开局与对局中接入的观战者都复用它。</summary>
    private LobbyMessage 构建开始对局消息() => new()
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
    };

    private void 读取循环(客户端通道 channel)
    {
        try
        {
            while (_running && channel.Alive)
            {
                if (!网络分帧.尝试读取帧(channel.Stream, out byte frameType, out byte[] payload))
                {
                    break;
                }
                if (frameType == 网络帧类型.指令)
                {
                    // 指令来源以连接分配的 team 为准，客户端自报的 Player 不可信。
                    // 观战者按 -1 来源直接拒绝：计入拒绝统计，绝不进入锁步队列。
                    if (_server != null)
                    {
                        _server.Enqueue(CommandFrame.Decode(payload), channel.观战者 ? -1 : channel.Team);
                    }
                }
                else if (frameType == 网络帧类型.心跳)
                {
                    往返采样帧 心跳 = 往返采样帧.Decode(payload);
                    channel.最近心跳时刻 = System.Environment.TickCount64;
                    if (心跳.往返毫秒 >= 0)
                    {
                        channel.上报往返毫秒 = 心跳.往返毫秒;
                    }
                    channel.Echo(payload);
                }
                else if (frameType == 网络帧类型.聊天)
                {
                    var 聊天 = 聊天帧.Decode(payload);
                    if (!(channel.观战者 && 聊天.频道 == 社交频道.队伍))
                    {
                        转发聊天(channel, 聊天);
                    }
                }
                else if (frameType == 网络帧类型.地图信号)
                {
                    if (!channel.观战者)
                    {
                        转发地图信号(channel, 地图信号帧.Decode(payload));
                    }
                }
                else if (frameType == 网络帧类型.观战视角)
                {
                    处理观战视角(channel, 观战视角帧.Decode(payload));
                }
                else if (frameType == 网络帧类型.大厅)
                {
                    处理大厅消息(channel, LobbyMessage.Decode(payload));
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
            清理断开连接();
        }
    }

    private void 写入循环(客户端通道 channel)
    {
        try
        {
            foreach (客户端通道.出站帧 出站 in channel.TakeAll())
            {
                try
                {
                    lock (channel.WriteGate)
                    {
                        网络分帧.写入帧(channel.Stream, 出站.类型, 出站.载荷, 出站.长度);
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

    private void 模拟循环()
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
            List<客户端通道> channels = 快照连接列表();
            bool removed = false;
            foreach (客户端通道 channel in channels)
            {
                removed |= !channel.Alive;
            }
            bool due = ticksSinceSnapshot >= _snapshotIntervalTicks;
            if (due)
            {
                ticksSinceSnapshot = 0;
                // 同一 tick 的共享基座只构建一次：先投影全量实体/队伍/历史，再按各连接队伍裁剪视野。
                List<客户端通道> alive = new(channels.Count);
                List<long> teams = new(channels.Count);
                foreach (客户端通道 channel in channels)
                {
                    if (!channel.Alive || !channel.已入场 || channel.待定角色)
                    {
                        continue;
                    }
                    alive.Add(channel);
                    teams.Add(channel.观察方);
                }
                if (alive.Count > 0)
                {
                    SnapshotFrame[] frames = server.SnapshotForTeams(teams);
                    for (int index = 0; index < alive.Count; index++)
                    {
                        客户端通道 channel = alive[index];
                        if (channel.视角已变)
                        {
                            // 观战视角切换后实体集合改变：重置增量状态，下一帧必发关键帧。
                            channel.视角已变 = false;
                            channel.Delta.Reset();
                        }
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
                清理断开连接();
            }
        }
    }

    /// <summary>大厅与对局都定期广播延迟快照，让所有客户端看到每位玩家的 ping 与掉线状态。</summary>
    private void 延迟广播循环()
    {
        while (_running)
        {
            广播延迟();
            Thread.Sleep(500);
        }
    }

    /// <summary>
    /// 汇总各连接的平滑 RTT 与在线状态，补上电脑座位后广播；心跳超时的连接标为掉线但仍保留，
    /// 连接被移除后其座位自然从快照消失。
    /// </summary>
    private void 广播延迟()
    {
        List<客户端通道> 连接列表;
        List<long> 电脑座位列表;
        lock (_clientsGate)
        {
            连接列表 = new List<客户端通道>(_clients);
            电脑座位列表 = new List<long>(_电脑座位);
        }
        long 当前时刻 = System.Environment.TickCount64;
        var 延迟条目 = new List<延迟帧.条目>(连接列表.Count + 电脑座位列表.Count);
        foreach (客户端通道 通道 in 连接列表)
        {
            if (通道.观战者 || 通道.待定角色 || 通道.Team < 0)
            {
                continue;
            }
            bool 在线 = 通道.Alive
                && 当前时刻 - 通道.最近心跳时刻 <= RttTracker.SampleTimeoutMilliseconds;
            延迟条目.Add(new 延迟帧.条目(通道.Team, 通道.上报往返毫秒, 在线));
        }
        foreach (long 座位 in 电脑座位列表)
        {
            延迟条目.Add(new 延迟帧.条目(座位, 延迟帧.电脑, true));
        }
        byte[] 载荷 = new 延迟帧 { 条目列表 = 延迟条目.ToArray() }.Encode();
        foreach (客户端通道 通道 in 连接列表)
        {
            if (通道.Alive)
            {
                通道.Enqueue(网络帧类型.延迟, 载荷);
            }
        }
    }

    private List<客户端通道> 快照连接列表()
    {
        lock (_clientsGate)
        {
            return new List<客户端通道>(_clients);
        }
    }

    private void 清理断开连接()
    {
        List<客户端通道> dead = new();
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
                foreach (客户端通道 channel in dead)
                {
                    if (!channel.观战者 && !channel.待定角色 && channel.Team >= 0)
                    {
                        _assignedTeams.Remove(channel.Team);
                    }
                }
            }
            if (removed && 处于大厅)
            {
                压密大厅座位();
            }
        }
        foreach (客户端通道 channel in dead)
        {
            channel.Close();
        }
        if (removed)
        {
            广播房间状态();
        }
    }

}
