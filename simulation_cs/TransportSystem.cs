using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 运输船装载/卸载：复用驻军的「移出世界占位」思路，乘员上船后摘掉位置/移动/指令等运行时组件，
/// 只在船上保留血量为击沉时一并清除。载入/放出都要求船体靠岸或紧邻本方已完工码头，
/// 卸载在船体周边按距离与坐标确定性选取陆地落点，落满为止、装不下的乘员留在船上。
/// 全部结算只用整数与实体 id 升序，随世界校验和同步。
/// </summary>
public static class TransportSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct TransportLayout
    {
        public readonly 乘载列 乘载;
        public readonly 攻击目标列 攻击目标;
        public readonly 建筑列 建筑;
        public readonly 施工列 施工;
        public readonly 交战列 交战;
        public readonly 占地列 占地;
        public readonly 驻守列 驻守;
        public readonly 采集列 采集;
        public readonly 僧侣列 僧侣;
        public readonly 移动列 移动;
        public readonly 指令列 指令;
        public readonly 位置列 位置;
        public readonly 修理列 修理;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 贸易列 贸易;
        public readonly 运输列 运输;
        public readonly 速度列 速度;

        public TransportLayout(SimWorld world)
        {
            乘载 = new 乘载列(world);
            攻击目标 = new 攻击目标列(world);
            建筑 = new 建筑列(world);
            施工 = new 施工列(world);
            交战 = new 交战列(world);
            占地 = new 占地列(world);
            驻守 = new 驻守列(world);
            采集 = new 采集列(world);
            僧侣 = new 僧侣列(world);
            移动 = new 移动列(world);
            指令 = new 指令列(world);
            位置 = new 位置列(world);
            修理 = new 修理列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            贸易 = new 贸易列(world);
            运输 = new 运输列(world);
            速度 = new 速度列(world);
        }
    }

    /// <summary>原作默认运输船容量 5。</summary>
    public const long DefaultCapacity = 5;

    /// <summary>登船时单位与船体允许的最大曼哈顿格距。</summary>
    public const long LoadRange = 2;

    /// <summary>卸载时在船体周围搜寻落点的切比雪夫半径。</summary>
    private const int UnloadRadius = 2;

    public static long Count(SimWorld world, long ship)
    {
        var l = new TransportLayout(world);
        return l.运输.组件.Has(ship)
            ? l.运输.组件.Get(ship, l.运输.Count)
            : 0;
    }

    public static long Capacity(SimWorld world, long ship)
    {
        var l = new TransportLayout(world);
        return l.运输.组件.Has(ship)
            ? l.运输.组件.Get(ship, l.运输.Capacity)
            : 0;
    }

    public static bool CanLoad(
        SimWorld world, NavGrid grid, TerrainGrid terrain, long unit, long ship)
    {
        var l = new TransportLayout(world);
        if (!world.IsAlive(ship) || !l.运输.组件.Has(ship))
        {
            return false;
        }
        if (!world.IsAlive(unit)
            || !l.位置.组件.Has(unit)
            || !l.移动.组件.Has(unit))
        {
            return false;
        }
        if (l.乘载.组件.Has(unit)
            || l.驻守.组件.Has(unit))
        {
            return false;
        }
        if (l.建筑.组件.Has(unit)
            || l.资源节点.组件.Has(unit)
            || l.僧侣.组件.Has(unit))
        {
            return false;
        }
        if (Traversal.DomainOf(world, unit) != MovementDomain.Land)
        {
            return false;
        }
        if (l.阵营.组件.Get(unit, l.阵营.TeamId)
            != l.阵营.组件.Get(ship, l.阵营.TeamId))
        {
            return false;
        }
        if (Count(world, ship) >= Capacity(world, ship))
        {
            return false;
        }
        if (!IsAtShoreOrDock(world, l, grid, terrain, ship))
        {
            return false;
        }
        int shipX = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.X));
        int shipY = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.Y));
        int unitX = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.X));
        int unitY = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.Y));
        return Math.Abs(unitX - shipX) + Math.Abs(unitY - shipY) <= LoadRange;
    }

    /// <summary>把单位装进运输船：记录是否在采集，随后摘掉占位/移动/指令/工作组件，从世界与选择集中隐藏。</summary>
    public static bool TryLoad(SimWorld world, NavGrid grid, TerrainGrid terrain, long unit, long ship)
    {
        var l = new TransportLayout(world);
        if (!CanLoad(world, grid, terrain, unit, ship))
        {
            return false;
        }
        l.乘载.组件.Attach(unit);
        l.乘载.组件.Set(unit, l.乘载.TargetEntity, ship);
        l.乘载.组件.Set(unit, l.乘载.HadGather, l.采集.组件.Has(unit) ? 1 : 0);

        long count = Count(world, ship) + 1;
        l.运输.组件.Set(ship, l.运输.Count, count);

        l.位置.组件.Detach(unit);
        l.移动.组件.Detach(unit);
        l.速度.组件.Detach(unit);
        l.占地.组件.Detach(unit);
        l.指令.组件.Detach(unit);
        l.采集.组件.Detach(unit);
        l.攻击目标.组件.Detach(unit);
        l.交战.组件.Detach(unit);
        l.施工.组件.Detach(unit);
        l.修理.组件.Detach(unit);
        l.贸易.组件.Detach(unit);
        return true;
    }

    /// <summary>船上有人且已靠岸或临本方码头时才允许卸载，供 UI 判断按钮可用性。</summary>
    public static bool CanUnload(SimWorld world, NavGrid grid, TerrainGrid terrain, long ship)
    {
        var l = new TransportLayout(world);
        return world.IsAlive(ship)
        && l.运输.组件.Has(ship)
        && Count(world, ship) > 0
        && IsAtShoreOrDock(world, l, grid, terrain, ship);
    }

    /// <summary>在船体周边寻找合法陆地落点，按实体 id 升序放出乘员；落点用完或船未靠岸即停止。</summary>
    public static int TryUnload(SimWorld world, NavGrid grid, TerrainGrid terrain, long ship)
    {
        var l = new TransportLayout(world);
        if (!CanUnload(world, grid, terrain, ship))
        {
            return 0;
        }
        var passengers = new List<long>();
        ComponentStore aboardStore = l.乘载.组件.Store;
        foreach (long id in aboardStore.ActiveIds())
        {
            if (l.乘载.组件.Get(id, l.乘载.TargetEntity) == ship)
            {
                passengers.Add(id);
            }
        }
        if (passengers.Count == 0)
        {
            return 0;
        }
        List<(int X, int Y)> cells = FindDropCells(world, l, grid, terrain, ship, passengers.Count);
        long remaining = Count(world, ship);
        int unloaded = 0;
        foreach (long unit in passengers)
        {
            if (unloaded >= cells.Count)
            {
                break;
            }
            (int cellX, int cellY) = cells[unloaded];
            bool hadGather = l.乘载.组件.Get(unit, l.乘载.HadGather) != 0;
            PlaceUnit(world, l, unit, cellX, cellY, hadGather);
            unloaded += 1;
        }
        remaining -= unloaded;
        l.运输.组件.Set(ship, l.运输.Count, remaining > 0 ? remaining : 0);
        return unloaded;
    }

    /// <summary>运输船被击沉：船上乘员一并随船损失，先归还人口再销毁实体。</summary>
    public static int SinkPassengers(SimWorld world, long ship)
    {
        int componentId = world.ComponentId(SimComponents.Aboard);
        if (componentId < 0)
        {
            return 0;
        }
        ComponentStore store = world.Store(componentId);
        int targetColumn = store.ColumnId(SimComponents.TargetEntity);
        var doomed = new List<long>();
        foreach (long id in store.ActiveIds())
        {
            if (store.GetValue(id, targetColumn) == ship)
            {
                doomed.Add(id);
            }
        }
        foreach (long id in doomed)
        {
            PopulationSystem.Release(world, id);
            world.Despawn(id);
        }
        return doomed.Count;
    }

    private static void PlaceUnit(SimWorld world, in TransportLayout l, long unit, int cellX, int cellY, bool hadGather)
    {
        l.位置.组件.Attach(unit);
        l.位置.组件.Set(unit, l.位置.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        l.位置.组件.Set(unit, l.位置.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        l.移动.组件.Attach(unit);
        l.移动.组件.Set(unit, l.移动.TargetX, cellX);
        l.移动.组件.Set(unit, l.移动.TargetY, cellY);
        l.移动.组件.Set(unit, l.移动.Active, 0);
        l.速度.组件.Attach(unit);
        l.速度.组件.Set(unit, l.速度.X, 0);
        l.速度.组件.Set(unit, l.速度.Y, 0);
        l.占地.组件.Attach(unit);
        l.占地.组件.Set(unit, l.占地.FootprintWidth, 1);
        l.占地.组件.Set(unit, l.占地.FootprintHeight, 1);
        if (hadGather)
        {
            l.采集.组件.Attach(unit);
        }
        l.乘载.组件.Detach(unit);
    }

    /// <summary>船临岸（相邻格为合法陆地）或紧邻本方已完工码头的任一占地面积。</summary>
    private static bool IsAtShoreOrDock(
        SimWorld world, in TransportLayout l, NavGrid grid, TerrainGrid terrain, long ship)
    {
        if (!l.位置.组件.Has(ship))
        {
            return false;
        }
        int shipX = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.X));
        int shipY = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.Y));
        for (int offsetY = -1; offsetY <= 1; offsetY++)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                if (Traversal.CellPassable(
                    grid, terrain, shipX + offsetX, shipY + offsetY, MovementDomain.Land))
                {
                    return true;
                }
            }
        }
        long team = l.阵营.组件.Get(ship, l.阵营.TeamId);
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Dock)
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int width = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
            int height = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
            if (shipX >= originX - 1 && shipX <= originX + width
                && shipY >= originY - 1 && shipY <= originY + height)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>在船体半径内挑合法陆地格：排除船格、建筑占位与已有单位格，按距离、x、y 升序取前若干个。</summary>
    private static List<(int X, int Y)> FindDropCells(
        SimWorld world, in TransportLayout l, NavGrid grid, TerrainGrid terrain, long ship, int limit)
    {
        int shipX = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.X));
        int shipY = (int)Fixed.ToInt(l.位置.组件.Get(ship, l.位置.Y));
        var occupied = new HashSet<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !l.位置.组件.Has(id))
            {
                continue;
            }
            if (l.乘载.组件.Has(id)
                || l.驻守.组件.Has(id))
            {
                continue;
            }
            int x = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            occupied.Add(CellKey(x, y));
        }
        var candidates = new List<(int X, int Y, int Distance)>();
        for (int offsetY = -UnloadRadius; offsetY <= UnloadRadius; offsetY++)
        {
            for (int offsetX = -UnloadRadius; offsetX <= UnloadRadius; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                int cellX = shipX + offsetX;
                int cellY = shipY + offsetY;
                if (!Traversal.CellPassable(grid, terrain, cellX, cellY, MovementDomain.Land))
                {
                    continue;
                }
                if (occupied.Contains(CellKey(cellX, cellY)))
                {
                    continue;
                }
                candidates.Add((cellX, cellY, Math.Abs(offsetX) + Math.Abs(offsetY)));
            }
        }
        candidates.Sort((first, second) =>
        {
            int byDistance = first.Distance.CompareTo(second.Distance);
            if (byDistance != 0)
            {
                return byDistance;
            }
            int byX = first.X.CompareTo(second.X);
            return byX != 0 ? byX : first.Y.CompareTo(second.Y);
        });
        var cells = new List<(int X, int Y)>(Math.Min(limit, candidates.Count));
        for (int index = 0; index < candidates.Count && index < limit; index++)
        {
            cells.Add((candidates[index].X, candidates[index].Y));
        }
        return cells;
    }

    private static long CellKey(int x, int y) => ((long)x << 32) | (uint)y;
}
