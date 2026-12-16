using System.Linq;
using System.Threading;
using AoeSim;
using Godot;

namespace AOE2Framework;

/// <summary>
/// 多人大厅与联机对局共用的网络节点：房主进程内跑带大厅的 专用服务器，
/// 自己再以普通客户端连上去，房主与加入者走同一条加入/房间/开始路径。
/// </summary>
[GlobalClass]
public partial class MultiplayerSession : Node
{
    private static readonly Color[] TeamPalette =
    {
        new(0.28f, 0.52f, 0.95f),
        new(0.9f, 0.3f, 0.28f),
        new(0.3f, 0.75f, 0.42f),
        new(0.88f, 0.75f, 0.2f),
        new(0.85f, 0.5f, 0.2f),
        new(0.62f, 0.38f, 0.85f),
        new(0.25f, 0.75f, 0.78f),
        new(0.7f, 0.7f, 0.72f),
    };

    private 远程客户端? _client;
    private 专用服务器? _hostServer;
    private bool _handoff;
    private readonly object _发现锁 = new();
    private 房间发现应答[] _发现房间 = System.Array.Empty<房间发现应答>();
    private long _发现版本;
    private volatile bool _正在发现;

    public string LastError { get; private set; } = "";

    public bool IsHost => _hostServer != null;

    public 远程客户端? Client => _client;

    public bool 已连接 => _client != null && (_client.ViewerTeam >= 0 || _client.观战者);

    public bool MatchStarted => _client != null && _client.MatchStarted;

    public long MySeat => _client?.ViewerTeam ?? -1;

    /// <summary>本机是否以只读观战者身份接入；观战者不占玩家位且不能下发指令。</summary>
    public bool 是否观战者 => _client != null && _client.观战者;

    /// <summary>观战者当前观察方：-1 全图，>=0 指定玩家视角。</summary>
    public long 观战视角 => _client?.观战视角 ?? -1;

    /// <summary>本局参战玩家数（来自服务器握手下发的玩家映射）。</summary>
    public int 玩家数 => _client?.PlayerTeams.Length ?? 0;

    public long LobbyVersion => _client?.LobbyVersion ?? 0;

    /// <summary>本机平滑往返毫秒；尚未采样时为 -1。</summary>
    public long 我的延迟毫秒
    {
        get
        {
            double 平滑往返毫秒 = _client?.SmoothedRttMilliseconds ?? -1;
            return 平滑往返毫秒 < 0 ? -1 : (long)System.Math.Round(平滑往返毫秒);
        }
    }

    /// <summary>
    /// 服务器广播的逐座位延迟快照，供大厅槽位与玩家列表只读展示：
    /// 每项含 seat、rtt_ms（-1 连接中，-2 电脑）与 online（掉线为 false）。
    /// </summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 逐座位延迟()
    {
        var 结果 = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (_client == null)
        {
            return 结果;
        }
        foreach (AoeSim.延迟帧.条目 项 in _client.延迟条目)
        {
            结果.Add(new Godot.Collections.Dictionary
            {
                { "seat", 项.座位 },
                { "rtt_ms", 项.往返毫秒 },
                { "online", 项.在线 },
            });
        }
        return 结果;
    }

    /// <summary>房间发现结果版本号：每次异步刷新完成递增，大厅界面据此决定是否重建列表。</summary>
    public long 发现版本
    {
        get
        {
            lock (_发现锁)
            {
                return _发现版本;
            }
        }
    }

    /// <summary>是否有一次局域网房间查询正在进行。</summary>
    public bool 正在发现 => _正在发现;

    /// <summary>异步刷新局域网房间列表；已有查询进行中时返回 false 并忽略本次请求。</summary>
    public bool 刷新房间列表() => 刷新房间列表(房间发现.默认等待毫秒);

    /// <summary>异步刷新局域网房间列表，并在等待毫秒后结束收集供界面轮询。</summary>
    public bool 刷新房间列表(int 等待毫秒)
    {
        if (_正在发现)
        {
            return false;
        }
        _正在发现 = true;
        var thread = new Thread(() => 执行房间发现(等待毫秒)) { IsBackground = true };
        thread.Start();
        return true;
    }

    private void 执行房间发现(int 等待毫秒)
    {
        房间发现应答[] 结果;
        try
        {
            var 目标地址 = new[] { "255.255.255.255", "127.0.0.1" };
            结果 = 房间发现.查询(目标地址, 房间发现.默认发现端口, 等待毫秒).ToArray();
        }
        catch (System.Exception)
        {
            结果 = System.Array.Empty<房间发现应答>();
        }
        lock (_发现锁)
        {
            _发现房间 = 结果;
            _发现版本 += 1;
        }
        _正在发现 = false;
    }

    /// <summary>给 GDScript 的已发现房间快照：地址、游戏端口、房主、地图、模式、人数与密码标记。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 房间列表()
    {
        房间发现应答[] 快照;
        lock (_发现锁)
        {
            快照 = _发现房间;
        }
        var 结果 = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (房间发现应答 房间 in 快照)
        {
            结果.Add(new Godot.Collections.Dictionary
            {
                { "address", 房间.地址 },
                { "port", 房间.游戏端口 },
                { "host_name", 房间.房主名 },
                { "map_name", 房间.地图名 },
                { "map_type", 房间.地图类型 },
                { "game_mode", 房间.游戏模式 },
                { "player_count", 房间.当前人数 },
                { "max_players", 房间.最大人数 },
                { "has_password", 房间.有密码 },
            });
        }
        return 结果;
    }

    public Color TeamColor(long team) =>
        TeamPalette[System.Math.Clamp(team, 0, TeamPalette.Length - 1)];

    public override void _Process(double delta) => Poll();

    /// <summary>清空一条连接的待读帧；房间与快照都在这里落地。</summary>
    public void Poll()
    {
        if (_client == null)
        {
            return;
        }
        while (_client.Poll())
        {
        }
    }

    public bool HostRoom(int port, string playerName, string 房间密码 = "")
    {
        Teardown();
        try
        {
            var 房间规则 = new AoeSim.LobbyRules { 房间密码 = 房间密码 ?? "" };
            _hostServer = new 专用服务器(port, 房间规则);
            _hostServer.Start();
            _client = new 远程客户端();
            _client.ConnectLobby("127.0.0.1", _hostServer.Port);
            _client.SendLobby(new AoeSim.LobbyMessage
            {
                Kind = AoeSim.LobbyMessage.KindJoin,
                Name = playerName,
                密码 = 房间密码 ?? "",
            });
            LastError = "";
            return true;
        }
        catch (System.Exception exception)
        {
            LastError = exception.Message;
            Teardown();
            return false;
        }
    }

    public bool 加入房间(string address, int port, string playerName, string 房间密码 = "")
    {
        return 连接并发送加入(address, port, playerName, 房间密码, 观战: false);
    }

    /// <summary>以只读观战者身份加入房间：不占玩家位，满员后仍可加入。</summary>
    public bool 以观战者加入房间(string address, int port, string playerName, string 房间密码 = "")
    {
        return 连接并发送加入(address, port, playerName, 房间密码, 观战: true);
    }

    private bool 连接并发送加入(
        string address, int port, string playerName, string 房间密码, bool 观战)
    {
        Teardown();
        try
        {
            _client = new 远程客户端();
            _client.ConnectLobby(address, port);
            _client.SendLobby(new AoeSim.LobbyMessage
            {
                Kind = 观战 ? AoeSim.LobbyMessage.以观战者加入 : AoeSim.LobbyMessage.KindJoin,
                Name = playerName,
                密码 = 房间密码 ?? "",
            });
            LastError = "";
            return true;
        }
        catch (System.Exception exception)
        {
            LastError = exception.Message;
            Teardown();
            return false;
        }
    }

    /// <summary>观战者切换观察方（-1 全图或玩家下标）；服务器按新视角重发裁剪快照。</summary>
    public void 设置观战视角(long 观察方) => _client?.设置观战视角(观察方);

    /// <summary>房主踢出观战者名单中指定序号的观战者。</summary>
    public void 踢出观战者(long index) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.踢出观战者,
            Seat = index,
        });

    public void SetProfile(string name, long color) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindProfile,
            Name = name,
            Color = color,
        });

    public void SetReady(bool ready) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindReady,
            Ready = ready,
        });

    public void RequestStart() =>
        _client?.SendLobby(new AoeSim.LobbyMessage { Kind = AoeSim.LobbyMessage.KindStart });

    /// <summary>改某座位的队伍与文明；非房主只能改自己，越权由服务器拒绝。</summary>
    public void SetSeat(long seat, long team, long civ) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindSeat,
            Seat = seat,
            Team = team,
            Civ = civ,
        });

    /// <summary>房主改空座位的类型（开放 / 电脑 / 关闭）与电脑 AI 难度。</summary>
    public void SetSeatType(long seat, long kind, long difficulty) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindSeatType,
            Seat = seat,
            座位类型 = kind,
            电脑难度 = difficulty,
        });

    /// <summary>房主踢出目标座位上的玩家；非房主由服务器拒绝。</summary>
    public void 踢出座位(long seat) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindKick,
            Seat = seat,
        });

    /// <summary>房主改地图、胜利条件、尺寸、种子、起始资源、起始时代、显示地图、人口上限、游戏速度、队伍锁定与全科技。</summary>
    public void SetRules(
        long mapType, long ruleMask, long mapWidth, long mapHeight, long seed,
        long startingWood, long startingFood, long startingGold, long startingStone,
        long startingAge, long visibility, long populationCapMax, long 游戏速度档位, long 锁定队伍,
        long 游戏模式, long 全科技) =>
        _client?.SendLobby(new AoeSim.LobbyMessage
        {
            Kind = AoeSim.LobbyMessage.KindRules,
            MapType = mapType,
            RuleMask = ruleMask,
            MapWidth = mapWidth,
            MapHeight = mapHeight,
            Seed = seed,
            StartingWood = startingWood,
            StartingFood = startingFood,
            StartingGold = startingGold,
            StartingStone = startingStone,
            StartingAge = startingAge,
            Visibility = visibility,
            PopulationCapMax = populationCapMax,
            游戏速度档位 = 游戏速度档位,
            锁定队伍 = 锁定队伍,
            GameMode = 游戏模式,
            全科技 = 全科技,
        });

    /// <summary>上行一条聊天：全体或队伍，发送者由服务器按连接身份补全。</summary>
    public void SendChat(long channel, string text) =>
        _client?.发送聊天(new AoeSim.聊天帧 { 频道 = channel, 正文 = text });

    /// <summary>上行一次地图信号，只发给同队队员。</summary>
    public void SendMapSignal(long cellX, long cellY) =>
        _client?.发送地图信号(new AoeSim.地图信号帧 { 格子X = cellX, 格子Y = cellY });

    /// <summary>排空已收到的聊天，逐条交给 GDScript。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainChat()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (_client == null)
        {
            return result;
        }
        AoeSim.聊天帧? frame = _client.取出聊天();
        while (frame != null)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "channel", frame.频道 },
                { "sender", frame.发送者 },
                { "sender_name", frame.发送者名称 },
                { "text", frame.正文 },
            });
            frame = _client.取出聊天();
        }
        return result;
    }

    /// <summary>排空已收到的地图信号，逐条交给 GDScript。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> DrainMapSignals()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (_client == null)
        {
            return result;
        }
        AoeSim.地图信号帧? frame = _client.取出地图信号();
        while (frame != null)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "sender", frame.发送者 },
                { "x", frame.格子X },
                { "y", frame.格子Y },
            });
            frame = _client.取出地图信号();
        }
        return result;
    }

    /// <summary>从节点上摘下来、交给对局场景持有；期间离开场景树不触发断线清理。</summary>
    public void PrepareHandoff() => _handoff = true;

    public override void _ExitTree()
    {
        if (_handoff)
        {
            _handoff = false;
            return;
        }
        Teardown();
    }

    public void Leave()
    {
        Teardown();
    }

    private void Teardown()
    {
        if (_client != null)
        {
            _client.Disconnect();
            _client = null;
        }
        if (_hostServer != null)
        {
            _hostServer.Stop();
            _hostServer = null;
        }
    }

    /// <summary>按席位索引的玩家名，供对局内 HUD 展示；房间缺失时返回空数组。</summary>
    public string[] PlayerNamesBySeat()
    {
        AoeSim.LobbyMessage? room = _client?.Room;
        if (room == null)
        {
            return System.Array.Empty<string>();
        }
        var names = new string[SeatCount(room)];
        foreach (AoeSim.LobbySlot slot in room.Slots)
        {
            names[slot.Seat] = slot.Name ?? "";
        }
        return names;
    }

    /// <summary>按席位索引的玩家文明 id，供对局内 HUD 展示；房间缺失时返回空数组。</summary>
    public long[] PlayerCivsBySeat()
    {
        AoeSim.LobbyMessage? room = _client?.Room;
        if (room == null)
        {
            return System.Array.Empty<long>();
        }
        var civs = new long[SeatCount(room)];
        foreach (AoeSim.LobbySlot slot in room.Slots)
        {
            civs[slot.Seat] = slot.Civ;
        }
        return civs;
    }

    private static int SeatCount(AoeSim.LobbyMessage room)
    {
        int count = 0;
        foreach (AoeSim.LobbySlot slot in room.Slots)
        {
            count = System.Math.Max(count, (int)slot.Seat + 1);
        }
        return count;
    }

    /// <summary>给 GDScript 的房间快照：连接状态、错误、槽位与房主/自己座位。</summary>
    public Godot.Collections.Dictionary Snapshot()
    {
        AoeSim.LobbyMessage? room = _client?.Room;
        var slots = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (room != null)
        {
            foreach (AoeSim.LobbySlot slot in room.Slots)
            {
                slots.Add(new Godot.Collections.Dictionary
                {
                    { "seat", slot.Seat },
                    { "name", slot.Name },
                    { "color", slot.Color },
                    { "ready", slot.Ready },
                    { "team", slot.Team },
                    { "civ", slot.Civ },
                    { "kind", slot.类型 },
                    { "difficulty", slot.难度 },
                    { "occupied", slot.类型 == (long)AoeSim.大厅座位类型.开放
                        && !string.IsNullOrEmpty(slot.Name) },
                    { "host", slot.Seat == room.HostSeat },
                    { "mine", slot.Seat == MySeat },
                });
            }
        }
        var spectators = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (room != null)
        {
            for (int index = 0; index < room.观战者列表.Length; index++)
            {
                spectators.Add(new Godot.Collections.Dictionary
                {
                    { "index", index },
                    { "name", room.观战者列表[index] },
                });
            }
        }
        string error = room != null && room.Kind == AoeSim.LobbyMessage.KindError
            ? room.Error
            : "";
        return new Godot.Collections.Dictionary
        {
            { "connected", 已连接 },
            { "started", MatchStarted },
            { "error", error },
            { "map_name", room?.MapName ?? "" },
            { "map_type", room?.MapType ?? 0 },
            { "map_width", room?.MapWidth ?? 0 },
            { "map_height", room?.MapHeight ?? 0 },
            { "seed", room?.Seed ?? 0 },
            { "starting_wood", room?.StartingWood ?? 0 },
            { "starting_food", room?.StartingFood ?? 0 },
            { "starting_gold", room?.StartingGold ?? 0 },
            { "starting_stone", room?.StartingStone ?? 0 },
            { "starting_age", room?.StartingAge ?? 0 },
            { "visibility", room?.Visibility ?? 0 },
            { "population_cap_max", room?.PopulationCapMax ?? AoeSim.MatchConfig.Standard.PopulationCapMax },
            { "game_speed", room?.游戏速度档位 ?? AoeSim.LobbyRules.默认游戏速度档位 },
            { "lock_teams", room?.锁定队伍 ?? 0 },
            { "game_mode", room?.GameMode ?? (long)AoeSim.GameMode.Standard },
            { "all_techs", room != null && room.全科技 >= 0 ? room.全科技 : 0 },
            { "rule_mask", room?.RuleMask ?? 0 },
            { "player_count", room?.参与玩家数 ?? 0 },
            { "has_password", room?.有密码 ?? false },
            { "host_seat", room?.HostSeat ?? -1 },
            { "my_seat", MySeat },
            { "version", LobbyVersion },
            { "slots", slots },
            { "is_spectator", 是否观战者 },
            { "spectators", spectators },
            { "spectator_count", room?.观战者人数 ?? 0 },
            { "spectator_max", room?.观战者上限 ?? 0 },
        };
    }
}
