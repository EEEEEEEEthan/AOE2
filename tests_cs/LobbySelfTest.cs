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
        var server = new DedicatedServer(0, rules, 60);
        var host = new RemoteClient();
        var guest = new RemoteClient();
        RemoteClient[] pair = { host, guest };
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
            });
            Expect(failures, WaitUntil(
                pair,
                () => SlotTeam(host.Room, 1) == 0
                    && SlotCiv(host.Room, 1) == 1
                    && host.Room?.MapType == (long)MapType.Islands
                    && host.Room?.RuleMask == (long)chosenRules
                    && host.Room?.PopulationCapMax == 125,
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

            var third = new RemoteClient();
            third.ConnectLobby("127.0.0.1", server.Port);
            Expect(failures, WaitUntil(
                new[] { third }, () => RoomError(third.Room) == "房间已满", 2000),
                "full room reports an explicit error to the extra client");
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

    private static string RoomError(LobbyMessage? room) =>
        room != null && room.Kind == LobbyMessage.KindError ? room.Error : "";

    private static bool WaitUntil(
        RemoteClient[] clients, System.Func<bool> condition, int timeoutMilliseconds)
    {
        long deadline = System.Environment.TickCount64 + timeoutMilliseconds;
        while (System.Environment.TickCount64 < deadline)
        {
            if (condition())
            {
                return true;
            }
            foreach (RemoteClient client in clients)
            {
                client.Poll();
            }
            Thread.Sleep(5);
        }
        return condition();
    }
}
