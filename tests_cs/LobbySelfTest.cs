using System.Collections.Generic;
using System.Threading;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 多人大厅闭环：建房 → 第二客户端加入 → 未准备时拒绝开局 → 准备后房主开始 →
/// 两端拿到各自观察方与持续推进的快照；满员连接收到明确错误。
/// </summary>
public static class LobbySelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        Expect(failures, new LobbyRules().MaxPlayers == MapGenerator.MaxPlayers,
            "lobby defaults to the standard eight seats");
        var rules = new LobbyRules { MaxPlayers = 2, MapName = "阿拉伯" };
        var server = new 专用服务器(0, rules, 60);
        var host = new 远程客户端();
        var guest = new 远程客户端();
        远程客户端[] pair = { host, guest };
        server.Start();
        try
        {
            host.ConnectLobby("127.0.0.1", server.Port);
            host.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "主机" });
            guest.ConnectLobby("127.0.0.1", server.Port);
            guest.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "客人" });

            Expect(failures, WaitUntil(pair, () => SlotCount(host.Room) == 2
                    && SlotName(host.Room, 0) == "主机" && SlotName(host.Room, 1) == "客人", 3000),
                "lobby room lists both players");
            Expect(failures, SlotName(host.Room, 0) == "主机" && SlotName(host.Room, 1) == "客人",
                "lobby keeps each player's name");
            Expect(failures, host.Room?.HostSeat == 0, "first player is the host");
            Expect(failures, host.ViewerTeam == 0 && guest.ViewerTeam == 1,
                "lobby seats map to observer teams");

            // 「随机文明」哨兵必须能穿过大厅校验，作为 -1 原样进房间，开局时再解析成具体文明。
            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeat,
                Seat = 1,
                Team = 1,
                Civ = CivilizationCatalog.随机文明,
            });
            Expect(failures, WaitUntil(pair, () => SlotCiv(host.Room, 1) == CivilizationCatalog.随机文明, 2000),
                "random civ sentinel survives lobby seat validation");

            host.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(failures, WaitUntil(pair, () => RoomError(host.Room).Length > 0, 2000),
                "host cannot start before the guest is ready");
            Expect(failures, !host.MatchStarted, "rejected start keeps the room in the lobby");

            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindProfile,
                Name = "客人",
                Color = 3,
            });
            guest.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindReady, Ready = true });
            Expect(failures, WaitUntil(pair, () => SlotReady(host.Room, 1), 2000),
                "ready flag reaches the host's room state");
            Expect(failures, SlotColor(host.Room, 1) == 3, "slot color is carried in room state");

            // 客人改自己的队伍与文明；房主设置岛屿地图与胜利条件，房间快照应回传这些设置。
            // 两家同队时 Conquest 会在开局即判定「只剩一队」，故这里只开奇迹/分数，
            // 既验证队伍同盟生效，又让对局能持续推进。
            var chosenRules = VictoryCondition.Wonder | VictoryCondition.Score;
            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeat,
                Seat = 1,
                Team = 0,
                Civ = 1,
            });
            host.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindRules,
                MapType = (long)MapType.Islands,
                RuleMask = (long)chosenRules,
                MapWidth = 48,
                MapHeight = 48,
                Seed = 424242,
                StartingWood = 1000,
                StartingFood = 500,
                StartingGold = 300,
                StartingStone = 400,
                StartingAge = TechCatalog.AgeCastle,
                Visibility = (long)VisionMode.Full,
                PopulationCapMax = 125,
                游戏速度档位 = 3,
                全科技 = 1,
            });
            Expect(failures, WaitUntil(
                pair,
                () => SlotTeam(host.Room, 1) == 0
                    && SlotCiv(host.Room, 1) == 1
                    && host.Room?.MapType == (long)MapType.Islands
                    && host.Room?.RuleMask == (long)chosenRules
                    && host.Room?.PopulationCapMax == 125
                    && host.Room?.全科技 == 1,
                3000), "guest seat, host map and victory conditions reach the room state");
            Expect(failures, host.Room?.MapName == "岛屿",
                "host-selected map name is carried in room state");
            Expect(failures,
                host.Room?.MapWidth == 48 && host.Room?.MapHeight == 48
                    && host.Room?.Seed == 424242
                    && host.Room?.StartingWood == 1000 && host.Room?.StartingFood == 500
                    && host.Room?.StartingGold == 300 && host.Room?.StartingStone == 400
                    && host.Room?.StartingAge == TechCatalog.AgeCastle
                    && host.Room?.Visibility == (long)VisionMode.Full
                    && host.Room?.游戏速度档位 == 3,
                "host-selected size, seed, resources, age, visibility and speed reach the room state");

            // 队伍先分配好再锁定，避免与上面的座位变更产生时序竞争。
            host.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindRules,
                MapType = (long)MapType.Islands,
                RuleMask = (long)chosenRules,
                StartingAge = TechCatalog.AgeCastle,
                Visibility = (long)VisionMode.Full,
                游戏速度档位 = 3,
                锁定队伍 = 1,
            });
            Expect(failures, WaitUntil(pair, () => host.Room?.锁定队伍 == 1, 2000),
                "host-selected team lock reaches the room state");

            // 锁定队伍后非房主改队伍被拒，但仍可改自己的文明。
            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeat,
                Seat = 1,
                Team = 1,
                Civ = 1,
            });
            Expect(failures, WaitUntil(pair, () => RoomError(guest.Room).Length > 0, 2000),
                "locked teams reject a non-host team change");
            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeat,
                Seat = 1,
                Team = 0,
                Civ = 2,
            });
            Expect(failures, WaitUntil(pair, () => SlotCiv(host.Room, 1) == 2, 2000),
                "locked teams still allow a non-host to change their own civilization");

            // 非房主改规则应被拒绝。
            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindRules,
                MapType = (long)MapType.Arabia,
                RuleMask = (long)VictoryCondition.Conquest,
            });
            Expect(failures, WaitUntil(pair, () => RoomError(guest.Room).Length > 0, 2000),
                "non-host cannot change map and rules");

            host.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(failures, WaitUntil(
                pair,
                () => host.MatchStarted && guest.MatchStarted
                    && host.State.Latest != null && guest.State.Latest != null,
                5000), "both clients receive the static map and snapshots after start");
            Expect(failures, server.TicksPerSimulationSecond == 120,
                "host-selected game speed scales the authoritative simulation rate");
            Expect(failures, host.TicksPerSecond == 120 && guest.TicksPerSecond == 120,
                "clients receive the host-selected simulation rate");

            long firstTick = host.State.Latest?.Tick ?? -1;
            Expect(failures, WaitUntil(
                pair, () => (host.State.Latest?.Tick ?? -1) > firstTick, 3000),
                "match snapshots keep advancing after the lobby handoff");
            Expect(failures, host.State.Map != null && guest.State.Map != null,
                "clients decode the generated map");
            Expect(failures, server.MatchSim != null, "server builds the match from lobby rules");
            Expect(failures,
                server.MatchSim?.Terrain.Width == 48 && server.MatchSim?.Terrain.Height == 48,
                "host-selected map size takes effect in the match");
            Expect(failures, server.MatchSim?.Progress(0).Age == TechCatalog.AgeCastle,
                "host-selected starting age takes effect in the match");
            Expect(failures, server.MatchSim?.Teams.TeamOf(1) == 0,
                "guest is allied with the host team in the match");
            Expect(failures, server.MatchSim?.Civ(1) == 2,
                "guest civilization takes effect in the match");
            Expect(failures, server.MatchSim?.Match?.Config.Visibility == VisionMode.Full,
                "host-selected visibility takes effect in the match");
            Expect(failures, server.MatchSim?.Match?.Config.PopulationCapMax == 125,
                "host-selected population cap takes effect in the match");
            Expect(failures,
                host.PlayerTeams.Length == 2 && host.PlayerTeams[0] == 0 && host.PlayerTeams[1] == 0,
                "client welcome carries the configured team mapping");

            var third = new 远程客户端();
            third.ConnectLobby("127.0.0.1", server.Port);
            third.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "多余玩家" });
            Expect(failures, WaitUntil(
                new[] { third }, () => RoomError(third.Room) == "房间已满", 2000),
                "full room reports an explicit error to the extra player");
            third.Disconnect();
        }
        catch (System.Exception error)
        {
            failures.Add($"lobby flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            host.Disconnect();
            guest.Disconnect();
            server.Stop();
        }
        failures.AddRange(RunComputerSeatFlows());
        failures.AddRange(运行密码与踢人流程());
        failures.AddRange(运行观战流程());
        failures.AddRange(运行带密码观战流程());
        failures.AddRange(运行房间发现流程());
        return failures;
    }

    /// <summary>
    /// 观战闭环：满员房间仍可以观战者加入、不占玩家位、房主可查看与踢出；
    /// 观战者不能准备/改座位或下发指令；开局后按视角切换收到全图或指定玩家裁剪快照。
    /// </summary>
    private static List<string> 运行观战流程()
    {
        var 失败项 = new List<string>();
        var 房间规则 = new LobbyRules { MaxPlayers = 2, 观战者人数上限 = 2, MapName = "阿拉伯" };
        var 服务器 = new 专用服务器(0, 房间规则, 60);
        var 主机 = new 远程客户端();
        var 客人 = new 远程客户端();
        var 观众甲 = new 远程客户端();
        var 观众乙 = new 远程客户端();
        服务器.Start();
        try
        {
            主机.ConnectLobby("127.0.0.1", 服务器.Port);
            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "主机" });
            客人.ConnectLobby("127.0.0.1", 服务器.Port);
            客人.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "客人" });
            Expect(失败项, WaitUntil(
                new[] { 主机, 客人 }, () => SlotName(主机.Room, 0) == "主机"
                    && SlotName(主机.Room, 1) == "客人" && 主机.Room?.观战者上限 == 2, 3000),
                "lobby exposes the spectator limit");

            观众甲.ConnectLobby("127.0.0.1", 服务器.Port);
            观众甲.SendLobby(new LobbyMessage { Kind = LobbyMessage.以观战者加入, Name = "观众甲" });
            Expect(失败项, WaitUntil(
                new[] { 主机, 观众甲 }, () => 观众甲.观战者 && 观众甲.ViewerTeam == -1
                    && 主机.Room?.观战者人数 == 1 && 主机.Room?.观战者列表.Length == 1
                    && 主机.Room?.观战者列表[0] == "观众甲", 3000),
                "spectator joins a full room without occupying a player seat");
            Expect(失败项, SlotName(主机.Room, 0) == "主机" && SlotName(主机.Room, 1) == "客人"
                    && 主机.Room?.参与玩家数 == 2,
                "spectator join leaves player seats untouched");

            观众乙.ConnectLobby("127.0.0.1", 服务器.Port);
            观众乙.SendLobby(new LobbyMessage { Kind = LobbyMessage.以观战者加入, Name = "观众乙" });
            Expect(失败项, WaitUntil(
                new[] { 主机, 观众乙 }, () => 主机.Room?.观战者人数 == 2
                    && 主机.Room?.观战者列表.Length == 2 && 观众乙.观战者, 3000),
                "second spectator is listed within the limit");

            var 观众丙 = new 远程客户端();
            观众丙.ConnectLobby("127.0.0.1", 服务器.Port);
            观众丙.SendLobby(new LobbyMessage { Kind = LobbyMessage.以观战者加入, Name = "观众丙" });
            Expect(失败项, WaitUntil(
                new[] { 观众丙 }, () => RoomError(观众丙.Room) == "观战人数已满", 2000),
                "spectator capacity is enforced with an explicit error");
            观众丙.Disconnect();

            观众甲.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindReady, Ready = true });
            Expect(失败项, WaitUntil(
                new[] { 观众甲 }, () => RoomError(观众甲.Room) == "观战者不能进行该操作", 2000),
                "spectator lobby actions other than profile are rejected");

            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.踢出观战者, Seat = 0 });
            Expect(失败项, WaitUntil(
                new[] { 观众甲 }, () => RoomError(观众甲.Room) == "你已被房主移出房间", 3000),
                "host can remove a spectator with an explicit notice");
            Expect(失败项, WaitUntil(
                new[] { 主机 }, () => 主机.Room?.观战者人数 == 1
                    && 主机.Room?.观战者列表.Length == 1 && 主机.Room?.观战者列表[0] == "观众乙", 2000),
                "spectator list updates after a kick");

            客人.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindReady, Ready = true });
            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(失败项, WaitUntil(
                new[] { 主机, 客人, 观众乙 },
                () => 主机.MatchStarted && 客人.MatchStarted && 观众乙.MatchStarted
                    && 观众乙.State.Latest != null, 5000),
                "spectator receives the match map and snapshots after start");
            Expect(失败项, 服务器.MatchSim?.Lockstep.PlayerCount == 2,
                "spectator does not become a participating player");

            long 起始刻度 = 观众乙.State.Latest?.Tick ?? -1;
            Expect(失败项, WaitUntil(
                new[] { 主机, 客人, 观众乙 },
                () => (观众乙.State.Latest?.Tick ?? -1) > 起始刻度, 3000),
                "spectator snapshots keep advancing");

            long 全图实体数 = 观众乙.State.Latest?.Entities.Length ?? 0;
            Expect(失败项, 观众乙.State.Latest?.视野状态.Length == 0,
                "spectator defaults to the full-map snapshot without fog vision");

            观众乙.设置观战视角(0);
            Expect(失败项, WaitUntil(
                new[] { 观众乙 },
                () => 观众乙.观战视角 == 0 && 观众乙.State.Latest != null
                    && 观众乙.State.Latest.视野状态.Length > 0, 3000),
                "spectator switches to a player view with trimmed vision data");
            Expect(失败项, (观众乙.State.Latest?.Entities.Length ?? int.MaxValue) <= 全图实体数,
                "player-view snapshot trims entities compared with the full-map view");

            观众乙.设置观战视角(-1);
            Expect(失败项, WaitUntil(
                new[] { 观众乙 },
                () => 观众乙.观战视角 == -1 && 观众乙.State.Latest != null
                    && 观众乙.State.Latest.视野状态.Length == 0, 3000),
                "spectator can switch back to the full-map view");

            long 拒绝前 = 服务器.已拒绝指令数;
            long 接受前 = 服务器.已接受指令数;
            观众乙.SendCommands(new CommandFrame
            {
                Player = 0,
                Turn = 观众乙.State.Latest?.Turn ?? 0,
                Commands = new[]
                {
                    new LockstepCommand(0, LockstepCommand.KindMove, 1, 2, 2),
                },
            });
            Expect(失败项, WaitUntil(
                new[] { 观众乙 }, () => 服务器.已拒绝指令数 > 拒绝前, 2000),
                "spectator commands are rejected by the server");
            Expect(失败项, 服务器.已接受指令数 == 接受前,
                "spectator commands never enter the lockstep turn queue");
        }
        catch (System.Exception error)
        {
            失败项.Add($"spectator flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            主机.Disconnect();
            客人.Disconnect();
            观众甲.Disconnect();
            观众乙.Disconnect();
            服务器.Stop();
        }
        return 失败项;
    }

    /// <summary>
    /// 带密码房间开场后仍校验观战密码：满员新连接以观战者加入时，无密码/错密码被拒，正确密码放行。
    /// </summary>
    private static List<string> 运行带密码观战流程()
    {
        var 失败项 = new List<string>();
        var 房间规则 = new LobbyRules { MaxPlayers = 1, 房间密码 = "secret", MapName = "阿拉伯" };
        var 服务器 = new 专用服务器(0, 房间规则, 60);
        var 主机 = new 远程客户端();
        var 无密码观众 = new 远程客户端();
        var 错密码观众 = new 远程客户端();
        var 正确密码观众 = new 远程客户端();
        服务器.Start();
        try
        {
            主机.ConnectLobby("127.0.0.1", 服务器.Port);
            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "主机", 密码 = "secret" });
            Expect(失败项, WaitUntil(
                new[] { 主机 }, () => 主机.ViewerTeam == 0 && 主机.Room?.有密码 == true, 3000),
                "password-protected lobby admits the host with the correct password");
            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(失败项, WaitUntil(
                new[] { 主机 }, () => 主机.MatchStarted, 5000),
                "password-protected match starts with a full room");

            无密码观众.ConnectLobby("127.0.0.1", 服务器.Port);
            无密码观众.SendLobby(new LobbyMessage { Kind = LobbyMessage.以观战者加入, Name = "无密码观众" });
            Expect(失败项, WaitUntil(
                new[] { 无密码观众 }, () => RoomError(无密码观众.Room) == "需要密码", 3000),
                "spectator joining a running password-protected match must provide the password");
            无密码观众.Disconnect();

            错密码观众.ConnectLobby("127.0.0.1", 服务器.Port);
            错密码观众.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.以观战者加入, Name = "错密码观众", 密码 = "wrong",
            });
            Expect(失败项, WaitUntil(
                new[] { 错密码观众 }, () => RoomError(错密码观众.Room) == "密码错误", 3000),
                "spectator with a wrong password is rejected after the match started");
            错密码观众.Disconnect();

            正确密码观众.ConnectLobby("127.0.0.1", 服务器.Port);
            正确密码观众.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.以观战者加入, Name = "正确密码观众", 密码 = "secret",
            });
            Expect(失败项, WaitUntil(
                new[] { 正确密码观众 }, () => 正确密码观众.观战者 && 正确密码观众.MatchStarted, 5000),
                "spectator with the correct password joins the running match");
        }
        catch (System.Exception error)
        {
            失败项.Add($"password spectator flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            主机.Disconnect();
            无密码观众.Disconnect();
            错密码观众.Disconnect();
            正确密码观众.Disconnect();
            服务器.Stop();
        }
        return 失败项;
    }

    /// <summary>
    /// 大厅房间发现闭环：服务器大厅阶段应答局域网查询，返回房主名、地图、人数、密码标记与 TCP 端口；
    /// 客户端用发现到的地址/端口带密码加入；对局开始后服务器停止应答。
    /// </summary>
    private static List<string> 运行房间发现流程()
    {
        var 失败项 = new List<string>();
        var 房间规则 = new LobbyRules { MaxPlayers = 4, MapName = "阿拉伯", 房间密码 = "secret" };
        var 服务器 = new 专用服务器(0, 房间规则, 60, 2, 0);
        var 主机 = new 远程客户端();
        远程客户端? 客人 = null;
        服务器.Start();
        try
        {
            Expect(失败项, 服务器.发现端口 > 0, "lobby server binds a discovery UDP port");
            主机.ConnectLobby("127.0.0.1", 服务器.Port);
            主机.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindJoin,
                Name = "主机",
                密码 = "secret",
            });
            Expect(失败项, WaitUntil(new[] { 主机 }, () => SlotName(主机.Room, 0) == "主机", 3000),
                "host enters the protected room before discovery");

            var 结果 = 房间发现.查询(new[] { "127.0.0.1" }, 服务器.发现端口, 500);
            Expect(失败项, 结果.Count == 1, "discovery query finds the lobby room");
            if (结果.Count > 0)
            {
                房间发现应答 应答 = 结果[0];
                Expect(失败项, 应答.地址 == "127.0.0.1" && 应答.游戏端口 == 服务器.Port,
                    "discovery answer carries address and TCP game port");
                Expect(失败项, 应答.房主名 == "主机" && 应答.地图名 == "阿拉伯",
                    "discovery answer carries host name and map name");
                Expect(失败项, 应答.当前人数 == 1 && 应答.最大人数 == 4 && 应答.有密码,
                    "discovery answer carries player counts and password flag");
                Expect(失败项, 应答.房间标识.Length > 0, "discovery answer carries a room instance id");

                客人 = new 远程客户端();
                客人.ConnectLobby(应答.地址, 应答.游戏端口);
                客人.SendLobby(new LobbyMessage
                {
                    Kind = LobbyMessage.KindJoin,
                    Name = "客人",
                    密码 = "secret",
                });
                Expect(失败项, WaitUntil(new[] { 主机, 客人 }, () => SlotName(主机.Room, 1) == "客人", 3000),
                    "client joins via the discovered address and port");
                客人.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindReady, Ready = true });
                Expect(失败项, WaitUntil(new[] { 主机, 客人 }, () => SlotReady(主机.Room, 1), 2000),
                    "discovered guest can ready up");
                主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
                Expect(失败项, WaitUntil(
                    new[] { 主机, 客人 },
                    () => 主机.MatchStarted && 客人.MatchStarted,
                    5000), "discovered room starts the match");
                var 开局后 = 房间发现.查询(new[] { "127.0.0.1" }, 服务器.发现端口, 200);
                Expect(失败项, 开局后.Count == 0, "started match stops answering discovery queries");
            }
        }
        catch (System.Exception error)
        {
            失败项.Add($"discovery flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            客人?.Disconnect();
            主机.Disconnect();
            服务器.Stop();
        }
        return 失败项;
    }

    /// <summary>
    /// 密码与踢人闭环：错误密码被拒、缺密码提示、正确密码入场、房主踢出后座位释放。
    /// </summary>
    private static List<string> 运行密码与踢人流程()
    {
        var 失败项 = new List<string>();
        var 房间规则 = new LobbyRules { MaxPlayers = 2, MapName = "阿拉伯", 房间密码 = "open-sesame" };
        var 服务器 = new 专用服务器(0, 房间规则, 60);
        var 主机 = new 远程客户端();
        服务器.Start();
        try
        {
            主机.ConnectLobby("127.0.0.1", 服务器.Port);
            主机.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindJoin,
                Name = "主机",
                密码 = "open-sesame",
            });
            Expect(失败项, WaitUntil(
                new[] { 主机 },
                () => SlotName(主机.Room, 0) == "主机" && 主机.Room?.有密码 == true,
                3000), "host with the right password enters a protected room");
            Expect(失败项, SlotName(主机.Room, 1) == "",
                "pending connections do not occupy a visible room seat");

            var 错误密码端 = new 远程客户端();
            错误密码端.ConnectLobby("127.0.0.1", 服务器.Port);
            错误密码端.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindJoin,
                Name = "错误密码",
                密码 = "wrong",
            });
            Expect(失败项, WaitUntil(new[] { 错误密码端 }, () => RoomError(错误密码端.Room) == "密码错误", 3000),
                "wrong password is rejected with an explicit error");
            Expect(失败项, WaitUntil(new[] { 主机 }, () => SlotName(主机.Room, 1) == "", 2000),
                "rejected password does not leave a stale seat behind");

            var 缺密码端 = new 远程客户端();
            缺密码端.ConnectLobby("127.0.0.1", 服务器.Port);
            缺密码端.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "无密码" });
            Expect(失败项, WaitUntil(new[] { 缺密码端 }, () => RoomError(缺密码端.Room) == "需要密码", 3000),
                "missing password reports that a password is required");

            var 客人 = new 远程客户端();
            客人.ConnectLobby("127.0.0.1", 服务器.Port);
            客人.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindJoin,
                Name = "客人",
                密码 = "open-sesame",
            });
            Expect(失败项, WaitUntil(
                new[] { 客人, 主机 }, () => SlotName(主机.Room, 1) == "客人", 3000),
                "correct password admits the guest into the room");

            主机.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindKick, Seat = 1 });
            Expect(失败项, WaitUntil(new[] { 客人 }, () => RoomError(客人.Room) == "你已被房主移出房间", 3000),
                "kicked guest receives an explicit removal notice");
            Expect(失败项, WaitUntil(new[] { 主机 }, () => SlotName(主机.Room, 1) == "", 2000),
                "host sees the kicked seat freed");

            错误密码端.Disconnect();
            缺密码端.Disconnect();
            客人.Disconnect();
        }
        catch (System.Exception error)
        {
            失败项.Add($"password/kick flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            主机.Disconnect();
            服务器.Stop();
        }
        return 失败项;
    }

    /// <summary>座位类型闭环：房主把空位设为电脑或关闭，电脑按难度参战、关闭位不占人数、非房主只读。</summary>
    private static List<string> RunComputerSeatFlows()
    {
        var failures = new List<string>();

        // 场景一：真人两人 + 电脑补位 + 关闭多余座位。
        var rules = new LobbyRules { MaxPlayers = 4, MapName = "阿拉伯" };
        var server = new 专用服务器(0, rules, 60);
        var host = new 远程客户端();
        var guest = new 远程客户端();
        远程客户端[] pair = { host, guest };
        server.Start();
        try
        {
            host.ConnectLobby("127.0.0.1", server.Port);
            host.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "主机" });
            guest.ConnectLobby("127.0.0.1", server.Port);
            guest.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "客人" });
            Expect(failures, WaitUntil(
                pair, () => SlotCount(host.Room) == 4 && SlotName(host.Room, 1) == "客人", 3000),
                "room exposes all configured seats");

            host.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 2,
                座位类型 = (long)大厅座位类型.电脑,
                电脑难度 = (long)AiDifficulty.困难,
            });
            host.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 3,
                座位类型 = (long)大厅座位类型.关闭,
            });
            Expect(failures, WaitUntil(
                pair,
                () => SlotKind(host.Room, 2) == (long)大厅座位类型.电脑
                    && SlotDifficulty(host.Room, 2) == (long)AiDifficulty.困难
                    && SlotKind(host.Room, 3) == (long)大厅座位类型.关闭
                    && host.Room?.参与玩家数 == 3,
                3000), "host sets an empty seat to computer and closes another; closed seats do not count");

            guest.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 3,
                座位类型 = (long)大厅座位类型.开放,
            });
            Expect(failures, WaitUntil(pair, () => RoomError(guest.Room).Length > 0, 2000),
                "non-host cannot change seat types");

            guest.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindReady, Ready = true });
            Expect(failures, WaitUntil(pair, () => SlotReady(host.Room, 1), 2000),
                "guest readiness reaches the host before start");
            host.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(failures, WaitUntil(
                pair,
                () => host.MatchStarted && guest.MatchStarted && host.State.Latest != null,
                5000), "match starts with a computer seat");
            Expect(failures, server.MatchSim?.Lockstep.PlayerCount == 3,
                "computer seat becomes a participating player without closed seats");
            long firstTick = host.State.Latest?.Tick ?? -1;
            Expect(failures, WaitUntil(
                pair, () => (host.State.Latest?.Tick ?? -1) > firstTick, 3000),
                "snapshots keep advancing with a computer opponent");
        }
        catch (System.Exception error)
        {
            failures.Add($"computer seat flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            host.Disconnect();
            guest.Disconnect();
            server.Stop();
        }

        // 场景二：关闭中间座位制造空洞，电脑座位压缩到连续玩家下标后照常参战。
        var gapRules = new LobbyRules { MaxPlayers = 4, MapName = "阿拉伯" };
        var gapServer = new 专用服务器(0, gapRules, 60);
        var soloHost = new 远程客户端();
        远程客户端[] solo = { soloHost };
        gapServer.Start();
        try
        {
            soloHost.ConnectLobby("127.0.0.1", gapServer.Port);
            soloHost.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindJoin, Name = "主机" });
            Expect(failures, WaitUntil(solo, () => SlotCount(soloHost.Room) == 4, 3000),
                "solo host sees all seats");
            soloHost.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 1,
                座位类型 = (long)大厅座位类型.关闭,
            });
            soloHost.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 2,
                座位类型 = (long)大厅座位类型.电脑,
                电脑难度 = (long)AiDifficulty.简单,
            });
            soloHost.SendLobby(new LobbyMessage
            {
                Kind = LobbyMessage.KindSeatType,
                Seat = 3,
                座位类型 = (long)大厅座位类型.关闭,
            });
            Expect(failures, WaitUntil(
                solo,
                () => SlotKind(soloHost.Room, 1) == (long)大厅座位类型.关闭
                    && SlotKind(soloHost.Room, 2) == (long)大厅座位类型.电脑
                    && soloHost.Room?.参与玩家数 == 2,
                3000), "closed gap seat leaves host plus one computer");
            soloHost.SendLobby(new LobbyMessage { Kind = LobbyMessage.KindStart });
            Expect(failures, WaitUntil(
                solo,
                () => soloHost.MatchStarted && soloHost.State.Latest != null,
                5000), "host can start alone with a computer across a closed gap");
            Expect(failures, gapServer.MatchSim?.Lockstep.PlayerCount == 2,
                "closed gap seat is compacted out of the player indices");
            Expect(failures, soloHost.ViewerTeam == 0,
                "host keeps player index zero after seat compaction");
        }
        catch (System.Exception error)
        {
            failures.Add($"gap seat flow threw: {error.GetType().Name}: {error.Message}");
        }
        finally
        {
            soloHost.Disconnect();
            gapServer.Stop();
        }
        return failures;
    }

    private static int SlotCount(LobbyMessage? room) => room?.Slots.Length ?? 0;

    private static string SlotName(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].Name : "";

    private static bool SlotReady(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length && room.Slots[index].Ready;

    private static long SlotColor(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].Color : -1;

    private static long SlotTeam(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].Team : -1;

    private static long SlotCiv(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].Civ : -1;

    private static long SlotKind(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].类型 : -1;

    private static long SlotDifficulty(LobbyMessage? room, int index) =>
        room != null && index < room.Slots.Length ? room.Slots[index].难度 : -1;

    private static string RoomError(LobbyMessage? room) =>
        room != null && room.Kind == LobbyMessage.KindError ? room.Error : "";

    private static bool WaitUntil(
        远程客户端[] clients, System.Func<bool> condition, int timeoutMilliseconds)
    {
        long deadline = System.Environment.TickCount64 + timeoutMilliseconds;
        while (System.Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }
            foreach (远程客户端 client in clients)
            {
                client.Poll();
            }
            Thread.Sleep(5);
        }
        return condition();
    }
}
