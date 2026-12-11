using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    /// <summary>奇观只在帝王时代、且四种资源都留有盈余时动工，避免挤压军队与科技。</summary>
    private bool 可开工奇观()
    {
        if (Sim.PlayerAge(Team) < TechCatalog.AgeImperial)
        {
            return false;
        }
        ResourceCost 造价 = BuildingTypes.Cost(BuildingTypes.Wonder);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            if (Sim.Resource(Team, 资源种类) < 造价.AmountOf(资源种类) + 奇观盈余)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 防御城墙：在城镇中心外一圈找一条可连续落位的短线，用城墙段指令一次性铺好。
    /// 只铺一段而非围死，两端留有空隙，保证村民仍能自由进出。
    /// </summary>
    private void 规划城墙(List<LockstepCommand> 指令, WorldScan 扫描)
    {
        if (扫描.TownCenter < 0 || OccupiesType(扫描, BuildingTypes.Wall) > 0)
        {
            return;
        }
        if (Sim.PlayerAge(Team) < TechCatalog.AgeCastle)
        {
            return;
        }
        var 城墙造价 = BuildingTypes.Cost(BuildingTypes.Wall);
        if (Sim.Resource(Team, GameSim.ResourceStone) < 城墙造价.AmountOf(GameSim.ResourceStone) * 城墙段长度)
        {
            return;
        }
        FlowField? 可达域 = BuildReachabilityField(扫描);
        if (可达域 == null)
        {
            return;
        }
        if (!尝试寻找城墙线(扫描, 可达域, out int 起点X, out int 起点Y, out int 终点X, out int 终点Y))
        {
            return;
        }
        指令.Add(new LockstepCommand(
            Team, LockstepCommand.KindPlaceWallSegment,
            cellX: 起点X, cellY: 起点Y, cell2X: 终点X, cell2Y: 终点Y, aux: BuildingTypes.Wall));
    }

    private bool 尝试寻找城墙线(
        WorldScan 扫描, FlowField 可达域, out int 起点X, out int 起点Y, out int 终点X, out int 终点Y)
    {
        TryFindEnemyAnchor(扫描, out int 敌方X, out int 敌方Y);
        int 走廊X方向 = 敌方X - 扫描.TownCenterX;
        int 走廊Y方向 = 敌方Y - 扫描.TownCenterY;
        for (int 半径 = 8; 半径 <= 12; 半径++)
        {
            for (int 偏移Y = -半径; 偏移Y <= 半径; 偏移Y++)
            {
                for (int 偏移X = -半径; 偏移X <= 半径; 偏移X++)
                {
                    if (Math.Max(Math.Abs(偏移X), Math.Abs(偏移Y)) != 半径)
                    {
                        continue;
                    }
                    int 起点格X = 扫描.TownCenterX + 偏移X;
                    int 起点格Y = 扫描.TownCenterY + 偏移Y;
                    int 线段末X = 起点格X + 城墙段长度 - 1;
                    bool 可用 = true;
                    for (int 格X = 起点格X; 格X <= 线段末X; 格X++)
                    {
                        if (位于出击走廊(扫描, 格X, 起点格Y, 走廊X方向, 走廊Y方向)
                            || !建筑系统.CanPlace(
                                Sim.World, Sim.Grid, Sim.Terrain,
                                BuildingTypes.Wall, 格X, 起点格Y, Team)
                            || !FootprintHasClearance(BuildingTypes.Wall, 格X, 起点格Y)
                            || !城墙临侧可施工(格X, 起点格Y, 可达域))
                        {
                            可用 = false;
                            break;
                        }
                    }
                    if (可用)
                    {
                        起点X = 起点格X;
                        起点Y = 起点格Y;
                        终点X = 线段末X;
                        终点Y = 起点格Y;
                        return true;
                    }
                }
            }
        }
        起点X = 0;
        起点Y = 0;
        终点X = 0;
        终点Y = 0;
        return false;
    }

    /// <summary>
    /// 城墙格必须能从垂直于墙线的两侧之一贴上去施工，避免落位后左右相邻墙格把唯一通道堵死、
    /// 村民永远走不到正上方/正下方而卡在建墙任务里。
    /// </summary>
    private bool 城墙临侧可施工(int 格X, int 格Y, FlowField 可达域)
    {
        for (int 侧 = -1; 侧 <= 1; 侧 += 2)
        {
            int 探测Y = 格Y + 侧;
            if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, 格X, 探测Y, MovementDomain.Land)
                && !InsideAnyBuildingFootprint(格X, 探测Y)
                && 可达域.Reachable(格X, 探测Y))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 城墙不得压在城镇中心通往敌方的直线走廊上，否则会把自己出击与采集的部队堵死。
    /// 只做整型的点到线段距离判定，离线宽超过 4 格即视为不在走廊内。
    /// </summary>
    private bool 位于出击走廊(WorldScan 扫描, int 格X, int 格Y, int 方向X, int 方向Y)
    {
        long 长度平方 = (long)方向X * 方向X + (long)方向Y * 方向Y;
        if (长度平方 == 0)
        {
            return false;
        }
        long 相对X = 格X - 扫描.TownCenterX;
        long 相对Y = 格Y - 扫描.TownCenterY;
        long 叉积 = 相对X * 方向Y - 相对Y * 方向X;
        long 点积 = 相对X * 方向X + 相对Y * 方向Y;
        const long 走廊半宽平方 = 4L * 4L;
        return 点积 > 0 && 点积 < 长度平方
            && 叉积 * 叉积 <= 走廊半宽平方 * 长度平方;
    }
}
