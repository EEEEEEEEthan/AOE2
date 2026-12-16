using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class 专用服务器
{
    private bool 处于大厅 => _lobbyRules != null && !_matchRunning;

    /// <summary>
    /// 房间发现应答器查询的实时快照：只在大厅阶段应答，取最新房主名、规则、人数与端口；
    /// 对局开始后返回 null，让发现线程保持沉默，避免已开局的房间还出现在列表里。
    /// </summary>
    private 房间发现应答? 生成房间发现应答()
    {
        if (_lobbyRules == null || _matchRunning)
        {
            return null;
        }
        lock (_clientsGate)
        {
            string 房主名 = "";
            int 当前人数 = 0;
            foreach (客户端通道 通道 in _clients)
            {
                if (!通道.Alive || !通道.已入场)
                {
                    continue;
                }
                当前人数 += 1;
                if (通道.Team == 0)
                {
                    房主名 = 通道.Name;
                }
            }
            foreach (KeyValuePair<long, (long 类型, long 难度)> entry in _座位配置)
            {
                if (entry.Value.类型 != (long)大厅座位类型.电脑)
                {
                    continue;
                }
                bool 已有真人 = false;
                foreach (客户端通道 通道 in _clients)
                {
                    if (通道.Alive && 通道.已入场 && 通道.Team == entry.Key)
                    {
                        已有真人 = true;
                        break;
                    }
                }
                if (!已有真人)
                {
                    当前人数 += 1;
                }
            }
            return new 房间发现应答
            {
                房间标识 = _发现房间标识,
                房主名 = 房主名.Length > 0 ? 房主名 : "房主",
                地图名 = _lobbyRules.MapName,
                地图类型 = (long)_lobbyRules.Map,
                游戏模式 = (long)_lobbyRules.Mode,
                当前人数 = 当前人数,
                最大人数 = Math.Max(1, _lobbyRules.MaxPlayers),
                有密码 = !string.IsNullOrEmpty(_lobbyRules.房间密码),
                游戏端口 = Port,
            };
        }
    }

    /// <summary>握手帧带上本局节奏，客户端把 RTT 换算提前量时不再硬编码单一对局配置。</summary>
    private WelcomeFrame 生成欢迎帧(long team) => new()
    {
        ViewerTeam = team,
        TicksPerTurn = _server?.Sim.Lockstep.TicksPerTurn ?? 6,
        TicksPerSecond = _ticksPerSecond,
        PlayerTeams = _server?.Sim.Teams.Snapshot() ?? System.Array.Empty<long>(),
    };

    /// <summary>为连接分配一个空闲玩家位；满员时返回 false。</summary>
    private bool 尝试预留队伍(out long team)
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

    private void 释放队伍(long team)
    {
        lock (_clientsGate)
        {
            _assignedTeams.Remove(team);
        }
    }

    /// <summary>大厅里有人离开后把座位压密：空位不留在中间，剩余玩家依次前移并领到新的观察方编号。</summary>
    private void 压密大厅座位()
    {
        _clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        _assignedTeams.Clear();
        for (int index = 0; index < _clients.Count; index++)
        {
            客户端通道 channel = _clients[index];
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
                网络帧类型.欢迎,
                生成欢迎帧(index).Encode());
        }
    }

    /// <summary>聊天中继：全体广播所有人，队伍只发给同队；不把发送方自己算进接收者，本地回显由客户端负责。</summary>
    private void 转发聊天(客户端通道 发送方, 聊天帧 帧)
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
        List<客户端通道> 接收者;
        lock (_clientsGate)
        {
            接收者 = new List<客户端通道>(_clients);
        }
        foreach (客户端通道 目标 in 接收者)
        {
            if (!目标.Alive || 目标 == 发送方)
            {
                continue;
            }
            if (帧.频道 == 社交频道.队伍 && !双方同队(发送方, 目标))
            {
                continue;
            }
            目标.Enqueue(网络帧类型.聊天, new 聊天帧
            {
                频道 = 帧.频道,
                发送者 = 发送方.Team,
                发送者名称 = 发送方.Name,
                正文 = 正文,
            }.Encode());
        }
    }

    /// <summary>地图信号只转发给同队队员，发送方本地即时绘制、无需回传。</summary>
    private void 转发地图信号(客户端通道 发送方, 地图信号帧 帧)
    {
        List<客户端通道> 接收者;
        lock (_clientsGate)
        {
            接收者 = new List<客户端通道>(_clients);
        }
        foreach (客户端通道 目标 in 接收者)
        {
            if (!目标.Alive || 目标 == 发送方 || !双方同队(发送方, 目标))
            {
                continue;
            }
            目标.Enqueue(网络帧类型.地图信号, new 地图信号帧
            {
                发送者 = 发送方.Team,
                格子X = 帧.格子X,
                格子Y = 帧.格子Y,
            }.Encode());
        }
    }

    /// <summary>两名连接当前是否友好：对局中以玩家外交关系为准，大厅阶段用座位选定的同盟组。</summary>
    private bool 双方同队(客户端通道 左, 客户端通道 右) =>
        _server != null
            ? _server.Sim.Teams.IsFriendly(左.Team, 右.Team)
            : 左.AllianceTeam == 右.AllianceTeam;

    private void 处理大厅消息(客户端通道 channel, LobbyMessage message)
    {
        bool 座位需要压实 = false;
        lock (_clientsGate)
        {
            if (_matchRunning || 处于大厅 == false)
            {
                发送大厅错误(channel, "对局已经开始");
                return;
            }
            if (message.Kind == LobbyMessage.KindJoin && !channel.已入场)
            {
                string 房间密码要求 = _lobbyRules?.房间密码 ?? "";
                if (!string.Equals(message.密码 ?? "", 房间密码要求, System.StringComparison.Ordinal))
                {
                    // 密码不符：直接写一帧错误再断开，客户端能读到明确提示而不是无声掉线。
                    直接发送大厅错误并断开(
                        channel,
                        string.IsNullOrEmpty(message.密码) ? "需要密码" : "密码错误");
                    _clients.Remove(channel);
                    _assignedTeams.Remove(channel.Team);
                    座位需要压实 = true;
                    return;
                }
                channel.已入场 = true;
            }
            if (!channel.已入场 && message.Kind != LobbyMessage.KindJoin)
            {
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
                    发送大厅错误(channel, "只有房主可以开始对局");
                    return;
                }
                if (!尝试开始对局(out string error))
                {
                    发送大厅错误(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindKick)
            {
                if (channel.Team != 0)
                {
                    发送大厅错误(channel, "只有房主可以踢出玩家");
                    return;
                }
                客户端通道? 目标连接 = null;
                foreach (客户端通道 其他连接 in _clients)
                {
                    if (其他连接 != channel && 其他连接.已入场 && 其他连接.Team == message.Seat)
                    {
                        目标连接 = 其他连接;
                        break;
                    }
                }
                if (目标连接 == null)
                {
                    发送大厅错误(channel, "目标座位没有玩家");
                    return;
                }
                直接发送大厅错误并断开(目标连接, "你已被房主移出房间");
                _clients.Remove(目标连接);
                _assignedTeams.Remove(目标连接.Team);
                座位需要压实 = true;
            }
            else if (message.Kind == LobbyMessage.KindSeat)
            {
                if (!应用座位设置(channel, message, out string error))
                {
                    发送大厅错误(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindSeatType)
            {
                if (channel.Team != 0)
                {
                    发送大厅错误(channel, "只有房主可以设置座位类型");
                    return;
                }
                if (!应用座位类型(message, out string error))
                {
                    发送大厅错误(channel, error);
                    return;
                }
            }
            else if (message.Kind == LobbyMessage.KindRules)
            {
                if (channel.Team != 0)
                {
                    发送大厅错误(channel, "只有房主可以设置地图与胜利条件");
                    return;
                }
                if (!应用规则(message, out string error))
                {
                    发送大厅错误(channel, error);
                    return;
                }
            }
            else
            {
                发送大厅错误(channel, "未知的大厅请求");
                return;
            }
        }
        if (座位需要压实)
        {
            压密大厅座位();
        }
        广播房间状态();
    }

    /// <summary>直接写一帧大厅错误（绕过出站队列），随后由调用方断开连接，保证对端一定读到原因。</summary>
    private static void 直接发送大厅错误并断开(客户端通道 channel, string error)
    {
        try
        {
            lock (channel.WriteGate)
            {
                网络分帧.写入帧(
                    channel.Stream,
                    网络帧类型.大厅,
                    new LobbyMessage { Kind = LobbyMessage.KindError, Error = error }.Encode());
            }
        }
        catch (System.Exception)
        {
            // 对端已经断开时无需再提示。
        }
        channel.Close();
    }

    /// <summary>改座位队伍/文明：本人只能改自己，房主可改任意座位；数值越界一律夹到合法范围。</summary>
    private bool 应用座位设置(客户端通道 sender, LobbyMessage message, out string error)
    {
        long targetSeat = message.Seat;
        if (sender.Team != 0 && targetSeat != sender.Team)
        {
            error = "只能修改自己的队伍与文明";
            return false;
        }
        客户端通道? target = null;
        foreach (客户端通道 channel in _clients)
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
        // 「随机文明」哨兵要原样保留到开局再解析，其余非法编号仍回落通用文明。
        target.Civ = CivilizationCatalog.是否随机文明(message.Civ) || CivilizationCatalog.IsValid(message.Civ)
            ? message.Civ
            : CivilizationCatalog.Generic;
        error = "";
        return true;
    }

    /// <summary>房主设置空座位的类型：开放、电脑或关闭；电脑座位同时记录 AI 难度。真人占用中的座位不可改。</summary>
    private bool 应用座位类型(LobbyMessage message, out string error)
    {
        long capacity = _lobbyRules!.MaxPlayers;
        long seat = message.Seat;
        if (seat < 0 || seat >= capacity)
        {
            error = "目标座位不存在";
            return false;
        }
        foreach (客户端通道 channel in _clients)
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
                message.电脑难度, (long)AiDifficulty.最易, (long)AiDifficulty.最难);
            _座位配置[seat] = ((long)kind, difficulty);
        }
        error = "";
        return true;
    }

    /// <summary>房主设置地图、胜利条件、尺寸、种子、起始资源与起始时代；越界值夹到合法范围。</summary>
    private bool 应用规则(LobbyMessage message, out string error)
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
        if (message.全科技 >= 0)
        {
            _lobbyRules.全科技 = message.全科技 != 0;
        }
        error = "";
        return true;
    }

    /// <summary>大厅可选地图尺寸的上下限，防止异常值把生成器撑爆或压到不可用。</summary>
    private const int MinLobbyMapSize = 32;
    private const int MaxLobbyMapSize = 256;

    private bool 尝试开始对局(out string error)
    {
        List<客户端通道> clients = new(_clients);
        clients.RemoveAll(连接 => !连接.已入场 || !连接.Alive);
        if (clients.Count == 0)
        {
            error = "房间里还没有玩家";
            return false;
        }
        clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        foreach (客户端通道 channel in clients)
        {
            if (channel.Team != 0 && !channel.Ready)
            {
                error = $"等待 {channel.Name} 准备";
                return false;
            }
        }
        // 参战座位 = 真人座位 ∪ 电脑座位；关闭与空置的开放座位都不参战。
        var humansBySeat = new SortedDictionary<long, 客户端通道>();
        foreach (客户端通道 channel in clients)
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
        foreach (KeyValuePair<long, 客户端通道> entry in humansBySeat)
        {
            int index = indexBySeat[entry.Key];
            civs[index] = entry.Value.Civ;
            teams[index] = entry.Value.AllianceTeam;
        }
        long nextComputerTeam = System.Math.Max(1, _lobbyRules!.MaxPlayers);
        foreach (long seat in computersBySeat.Keys)
        {
            int index = indexBySeat[seat];
            civs[index] = CivilizationCatalog.随机文明;
            // 电脑各占一支独立队伍；取值刻意避开真人可选队伍范围，保证默认与人类敌对。
            teams[index] = nextComputerTeam++;
        }
        // 开局前把「随机文明」按房主种子解析成具体可选文明（不含通用）；写回座位后广播，两端 HUD 都显示实际文明。
        civs = CivilizationCatalog.解析随机文明(civs, playerCount, _lobbyRules!.Seed);
        foreach (KeyValuePair<long, 客户端通道> entry in humansBySeat)
        {
            entry.Value.Civ = civs[indexBySeat[entry.Key]];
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
                    全科技 = _lobbyRules.全科技,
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
        foreach (KeyValuePair<long, 客户端通道> entry in humansBySeat)
        {
            int index = indexBySeat[entry.Key];
            rewritten[entry.Key] = index;
        }
        lock (_clientsGate)
        {
            _assignedTeams.Clear();
            foreach (KeyValuePair<long, 客户端通道> entry in humansBySeat)
            {
                entry.Value.Team = rewritten[entry.Key];
                _assignedTeams.Add(entry.Value.Team);
            }
            _电脑座位.Clear();
            foreach (long seat in computersBySeat.Keys)
            {
                _电脑座位.Add(indexBySeat[seat]);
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
            全科技 = _lobbyRules.全科技 ? 1 : 0,
            参与玩家数 = playerCount,
            Started = true,
            HostSeat = 0,
        };
        clients.Sort((left, right) => left.Team.CompareTo(right.Team));
        foreach (客户端通道 channel in clients)
        {
            channel.Enqueue(
                网络帧类型.欢迎,
                生成欢迎帧(channel.Team).Encode());
            channel.Enqueue(网络帧类型.静态地图, _staticMapPayload!);
            channel.Enqueue(网络帧类型.大厅, started.Encode());
        }
        启动模拟循环();
        error = "";
        return true;
    }

    private void 发送大厅错误(客户端通道 channel, string error)
    {
        channel.Enqueue(网络帧类型.大厅, new LobbyMessage
        {
            Kind = LobbyMessage.KindError,
            Error = error,
        }.Encode());
    }

    private void 广播房间状态()
    {
        lock (_clientsGate)
        {
            if (_clients.Count == 0)
            {
                return;
            }
            List<客户端通道> clients = new(_clients);
            clients.Sort((left, right) => left.Team.CompareTo(right.Team));
            var humansBySeat = new Dictionary<long, 客户端通道>();
            foreach (客户端通道 channel in clients)
            {
                if (!channel.Alive || !channel.已入场)
                {
                    continue;
                }
                humansBySeat[channel.Team] = channel;
            }
            int capacity = (int)System.Math.Max(1, _lobbyRules?.MaxPlayers ?? MapGenerator.MaxPlayers);
            var slots = new LobbySlot[capacity];
            long playerCount = 0;
            for (int seat = 0; seat < capacity; seat++)
            {
                if (humansBySeat.TryGetValue(seat, out 客户端通道? channel))
                {
                    slots[seat] = new LobbySlot(
                        seat, channel.Name, channel.Color, channel.Ready,
                        channel.AllianceTeam, channel.Civ, (long)大厅座位类型.开放, 0);
                    playerCount += 1;
                    continue;
                }
                long kind = (long)大厅座位类型.开放;
                long difficulty = (long)AiDifficulty.普通;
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
                    CivilizationCatalog.随机文明, kind, difficulty);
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
                全科技 = (_lobbyRules?.全科技 ?? false) ? 1 : 0,
                HostSeat = clients.Count > 0 ? clients[0].Team : -1,
                Started = _matchRunning,
                参与玩家数 = playerCount,
                Slots = slots,
                有密码 = !string.IsNullOrEmpty(_lobbyRules?.房间密码),
            }.Encode();
            foreach (客户端通道 channel in clients)
            {
                channel.Enqueue(网络帧类型.大厅, payload);
            }
        }
    }
}
