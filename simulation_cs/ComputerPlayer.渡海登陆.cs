using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    /// <summary>
    /// 水图登陆战：当敌方与己方不在同一块陆地时，改用运输船渡海。
    /// 己方岛上的地面部队集结到岸边由空运输船装船，满载后驶向敌岛近岸水域卸载，
    /// 卸载后的部队在敌岛上就地推进。返回 true 表示本回合接管了地面部队，跳过常规陆路进攻。
    /// </summary>
    private bool 规划渡海登陆(List<LockstepCommand> 指令, WorldScan 扫描)
    {
        if (扫描.TownCenter < 0
            || (扫描.CompleteCount(BuildingTypes.Dock) == 0 && 扫描.运输船.Count == 0))
        {
            return false;
        }
        if (!TryFindEnemyAnchor(扫描, out int 锚点X, out int 锚点Y)
            || !TryApproachCell(锚点X, 锚点Y, out int 敌方X, out int 敌方Y))
        {
            return false;
        }
        var 敌方场 = new FlowField(Sim.Grid, Sim.Terrain, MovementDomain.Land);
        if (!敌方场.Compute(Sim.Grid, 敌方X, 敌方Y))
        {
            return false;
        }
        TryFindTownCenterApproachCell(扫描, out int 己方X, out int 己方Y);
        if (敌方场.Reachable(己方X, 己方Y))
        {
            return false;
        }

        尝试寻找靠岸水域(锚点X, 锚点Y, (格X, 格Y) => 敌方场.Reachable(格X, 格Y),
            out int 敌方水域X, out int 敌方水域Y);
        尝试寻找靠岸水域(己方X, 己方Y, (格X, 格Y) => !敌方场.Reachable(格X, 格Y),
            out int 己方水域X, out int 己方水域Y);

        foreach (long 单位 in 扫描.Military)
        {
            if (Traversal.DomainOf(Sim.World, 单位) != MovementDomain.Land)
            {
                continue;
            }
            CellOf(单位, out int 单位X, out int 单位Y);
            if (敌方场.Reachable(单位X, 单位Y))
            {
                if (!IsMarchingTo(单位, 敌方X, 敌方Y))
                {
                    指令.Add(new LockstepCommand(
                        Team, LockstepCommand.KindAttackMove, entity: 单位,
                        cellX: 敌方X, cellY: 敌方Y));
                }
            }
        }

        foreach (long 船只 in 扫描.运输船)
        {
            CellOf(船只, out int 船只X, out int 船只Y);
            long 载员 = Sim.World.GetValue(船只, SimComponents.Transport, SimComponents.Count);
            if (载员 > 0)
            {
                if (岸边可达陆块(船只X, 船只Y, 敌方场.Reachable))
                {
                    指令.Add(new LockstepCommand(
                        Team, LockstepCommand.KindTransportUnload, entity: 船只));
                }
                else if (敌方水域X >= 0)
                {
                    指令.Add(new LockstepCommand(
                        Team, LockstepCommand.KindMove, entity: 船只,
                        cellX: 敌方水域X, cellY: 敌方水域Y));
                }
                continue;
            }
            装船或集结(指令, 扫描, 船只, 船只X, 船只Y, 敌方场,
                己方水域X, 己方水域Y);
        }
        return true;
    }

    /// <summary>空船：已在岸边就把附近地面部队装船，否则驶回己方岸边并把部队调过来待装。</summary>
    private void 装船或集结(
        List<LockstepCommand> 指令, WorldScan 扫描, long 船只,
        int 船只X, int 船只Y, FlowField 敌方场, int 己方水域X, int 己方水域Y)
    {
        var 集结格 = new List<(int X, int Y)>();
        收集岸边陆地格(船只X, 船只Y, 敌方场, 集结格);

        if (集结格.Count == 0)
        {
            // 脚下没有可站立的岸边空地（常被码头占地挡住），换一处能上岸的水面停靠。
            if (尝试寻找集结水域(船只X, 船只Y, 敌方场, out int 集结X, out int 集结Y)
                && (集结X != 船只X || 集结Y != 船只Y))
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindMove, entity: 船只,
                    cellX: 集结X, cellY: 集结Y));
            }
            else if (己方水域X >= 0 && (己方水域X != 船只X || 己方水域Y != 船只Y))
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindMove, entity: 船只,
                    cellX: 己方水域X, cellY: 己方水域Y));
            }
            return;
        }
        long 载量 = TransportSystem.Capacity(Sim.World, 船只);
        int 已分配 = 0;
        foreach (long 单位 in 扫描.Military)
        {
            if (已分配 >= 载量)
            {
                break;
            }
            if (Traversal.DomainOf(Sim.World, 单位) != MovementDomain.Land
                || !Sim.World.HasComponent(单位, SimComponents.Position))
            {
                continue;
            }
            CellOf(单位, out int 单位X, out int 单位Y);
            if (敌方场.Reachable(单位X, 单位Y))
            {
                continue;
            }
            if (TransportSystem.CanLoad(Sim.World, Sim.Grid, Sim.Terrain, 单位, 船只))
            {
                指令.Add(new LockstepCommand(
                    Team, LockstepCommand.KindTransportLoad, entity: 单位, targetEntity: 船只));
            }
            else
            {
                (int 格X, int 格Y) = 集结格[已分配 % 集结格.Count];
                if (!正走向(单位, 格X, 格Y))
                {
                    指令.Add(new LockstepCommand(
                        Team, LockstepCommand.KindMove, entity: 单位, cellX: 格X, cellY: 格Y));
                }
            }
            已分配 += 1;
        }
    }

    private bool 正走向(long 单位, int 格X, int 格Y)
    {
        SimWorld 世界 = Sim.World;
        if (!世界.HasComponent(单位, SimComponents.Move))
        {
            return false;
        }
        return 世界.GetValue(单位, SimComponents.Move, SimComponents.TargetX) == 格X
            && 世界.GetValue(单位, SimComponents.Move, SimComponents.TargetY) == 格Y;
    }

    /// <summary>船体附近找一处岸边有可站立空地的水面，供运输船靠岸装人。</summary>
    private bool 尝试寻找集结水域(
        int 船只X, int 船只Y, FlowField 敌方场, out int 水域X, out int 水域Y)
    {
        水域X = -1;
        水域Y = -1;
        var 探测格 = new List<(int X, int Y)>();
        for (int 半径 = 1; 半径 <= 8; 半径++)
        {
            for (int 偏移Y = -半径; 偏移Y <= 半径; 偏移Y++)
            {
                for (int 偏移X = -半径; 偏移X <= 半径; 偏移X++)
                {
                    if (Math.Max(Math.Abs(偏移X), Math.Abs(偏移Y)) != 半径)
                    {
                        continue;
                    }
                    int 格X = 船只X + 偏移X;
                    int 格Y = 船只Y + 偏移Y;
                    if (!Traversal.CellPassable(
                        Sim.Grid, Sim.Terrain, 格X, 格Y, MovementDomain.Water))
                    {
                        continue;
                    }
                    探测格.Clear();
                    收集岸边陆地格(格X, 格Y, 敌方场, 探测格);
                    if (探测格.Count > 0)
                    {
                        水域X = 格X;
                        水域Y = 格Y;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    /// <summary>收集船体周边可站立、且不属于敌岛的陆地格，作为待装部队的集结位。</summary>
    private void 收集岸边陆地格(
        int 船只X, int 船只Y, FlowField 敌方场, List<(int X, int Y)> 陆地格)
    {
        for (int 偏移Y = -1; 偏移Y <= 1; 偏移Y++)
        {
            for (int 偏移X = -1; 偏移X <= 1; 偏移X++)
            {
                if (偏移X == 0 && 偏移Y == 0)
                {
                    continue;
                }
                int 格X = 船只X + 偏移X;
                int 格Y = 船只Y + 偏移Y;
                if (!Traversal.CellPassable(Sim.Grid, Sim.Terrain, 格X, 格Y, MovementDomain.Land))
                {
                    continue;
                }
                if (敌方场.Reachable(格X, 格Y))
                {
                    continue;
                }
                陆地格.Add((格X, 格Y));
            }
        }
    }

    /// <summary>船体周边是否有属于指定陆块的可站立陆地格（用于判断是否已抵达敌岛岸边）。</summary>
    private bool 岸边可达陆块(int 船只X, int 船只Y, Func<int, int, bool> 可达判定)
    {
        for (int 偏移Y = -1; 偏移Y <= 1; 偏移Y++)
        {
            for (int 偏移X = -1; 偏移X <= 1; 偏移X++)
            {
                if (偏移X == 0 && 偏移Y == 0)
                {
                    continue;
                }
                int 格X = 船只X + 偏移X;
                int 格Y = 船只Y + 偏移Y;
                if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, 格X, 格Y, MovementDomain.Land)
                    && 可达判定(格X, 格Y))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>在锚点附近找一格可航行水面，且至少有一邻格是满足条件的陆地（己方岸或敌岛岸）。</summary>
    private bool 尝试寻找靠岸水域(
        int 锚点X, int 锚点Y, Func<int, int, bool> 陆地匹配, out int 水域X, out int 水域Y)
    {
        水域X = -1;
        水域Y = -1;
        long 最近距离 = long.MaxValue;
        const int 最大半径 = 14;
        for (int 偏移Y = -最大半径; 偏移Y <= 最大半径; 偏移Y++)
        {
            for (int 偏移X = -最大半径; 偏移X <= 最大半径; 偏移X++)
            {
                int 格X = 锚点X + 偏移X;
                int 格Y = 锚点Y + 偏移Y;
                if (!Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, 格X, 格Y, MovementDomain.Water))
                {
                    continue;
                }
                if (!岸边可达陆块(格X, 格Y, 陆地匹配))
                {
                    continue;
                }
                long 距离 = (long)偏移X * 偏移X + (long)偏移Y * 偏移Y;
                if (距离 < 最近距离
                    || (距离 == 最近距离 && (格X < 水域X || (格X == 水域X && 格Y < 水域Y))))
                {
                    最近距离 = 距离;
                    水域X = 格X;
                    水域Y = 格Y;
                }
            }
        }
        return 水域X >= 0;
    }
}
