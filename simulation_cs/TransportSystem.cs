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
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct TransportLayout
    {
        public readonly ComponentAccess Aboard;
        public readonly ComponentAccess AttackTarget;
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Construct;
        public readonly ComponentAccess Engage;
        public readonly ComponentAccess Footprint;
        public readonly ComponentAccess Garrisoned;
        public readonly ComponentAccess Gather;
        public readonly ComponentAccess Monk;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Order;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Trade;
        public readonly ComponentAccess Transport;
        public readonly ComponentAccess Velocity;
        public readonly ColumnSlot Aboard_HadGather;
        public readonly ColumnSlot Aboard_TargetEntity;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Footprint_FootprintHeight;
        public readonly ColumnSlot Footprint_FootprintWidth;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Transport_Capacity;
        public readonly ColumnSlot Transport_Count;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;

        public TransportLayout(SimWorld world)
        {
            Aboard = world.Access(SimComponents.Aboard);
            AttackTarget = world.Access(SimComponents.AttackTarget);
            Building = world.Access(SimComponents.Building);
            Construct = world.Access(SimComponents.Construct);
            Engage = world.Access(SimComponents.Engage);
            Footprint = world.Access(SimComponents.Footprint);
            Garrisoned = world.Access(SimComponents.Garrisoned);
            Gather = world.Access(SimComponents.Gather);
            Monk = world.Access(SimComponents.Monk);
            Move = world.Access(SimComponents.Move);
            Order = world.Access(SimComponents.Order);
            Position = world.Access(SimComponents.Position);
            Repair = world.Access(SimComponents.Repair);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            Team = world.Access(SimComponents.Team);
            Trade = world.Access(SimComponents.Trade);
            Transport = world.Access(SimComponents.Transport);
            Velocity = world.Access(SimComponents.Velocity);
            Aboard_HadGather = Aboard.Slot(SimComponents.HadGather);
            Aboard_TargetEntity = Aboard.Slot(SimComponents.TargetEntity);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Footprint_FootprintHeight = Footprint.Slot(SimComponents.FootprintHeight);
            Footprint_FootprintWidth = Footprint.Slot(SimComponents.FootprintWidth);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Transport_Capacity = Transport.Slot(SimComponents.Capacity);
            Transport_Count = Transport.Slot(SimComponents.Count);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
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
        return l.Transport.Has(ship)
            ? l.Transport.Get(ship, l.Transport_Count)
            : 0;
    }

    public static long Capacity(SimWorld world, long ship)
    {
        var l = new TransportLayout(world);
        return l.Transport.Has(ship)
            ? l.Transport.Get(ship, l.Transport_Capacity)
            : 0;
    }

    public static bool CanLoad(
        SimWorld world, NavGrid grid, TerrainGrid terrain, long unit, long ship)
    {
        var l = new TransportLayout(world);
        if (!world.IsAlive(ship) || !l.Transport.Has(ship))
        {
            return false;
        }
        if (!world.IsAlive(unit)
            || !l.Position.Has(unit)
            || !l.Move.Has(unit))
        {
            return false;
        }
        if (l.Aboard.Has(unit)
            || l.Garrisoned.Has(unit))
        {
            return false;
        }
        if (l.Building.Has(unit)
            || l.ResourceNode.Has(unit)
            || l.Monk.Has(unit))
        {
            return false;
        }
        if (Traversal.DomainOf(world, unit) != MovementDomain.Land)
        {
            return false;
        }
        if (l.Team.Get(unit, l.Team_TeamId)
            != l.Team.Get(ship, l.Team_TeamId))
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
        int shipX = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_X));
        int shipY = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_Y));
        int unitX = (int)Fixed.ToInt(l.Position.Get(unit, l.Position_X));
        int unitY = (int)Fixed.ToInt(l.Position.Get(unit, l.Position_Y));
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
        l.Aboard.Attach(unit);
        l.Aboard.Set(unit, l.Aboard_TargetEntity, ship);
        l.Aboard.Set(unit, l.Aboard_HadGather, l.Gather.Has(unit) ? 1 : 0);

        long count = Count(world, ship) + 1;
        l.Transport.Set(ship, l.Transport_Count, count);

        l.Position.Detach(unit);
        l.Move.Detach(unit);
        l.Velocity.Detach(unit);
        l.Footprint.Detach(unit);
        l.Order.Detach(unit);
        l.Gather.Detach(unit);
        l.AttackTarget.Detach(unit);
        l.Engage.Detach(unit);
        l.Construct.Detach(unit);
        l.Repair.Detach(unit);
        l.Trade.Detach(unit);
        return true;
    }

    /// <summary>船上有人且已靠岸或临本方码头时才允许卸载，供 UI 判断按钮可用性。</summary>
    public static bool CanUnload(SimWorld world, NavGrid grid, TerrainGrid terrain, long ship)
    {
        var l = new TransportLayout(world);
        return world.IsAlive(ship)
        && l.Transport.Has(ship)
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
        ComponentStore aboardStore = l.Aboard.Store;
        foreach (long id in aboardStore.ActiveIds())
        {
            if (l.Aboard.Get(id, l.Aboard_TargetEntity) == ship)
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
            bool hadGather = l.Aboard.Get(unit, l.Aboard_HadGather) != 0;
            PlaceUnit(world, l, unit, cellX, cellY, hadGather);
            unloaded += 1;
        }
        remaining -= unloaded;
        l.Transport.Set(ship, l.Transport_Count, remaining > 0 ? remaining : 0);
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
        l.Position.Attach(unit);
        l.Position.Set(unit, l.Position_X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        l.Position.Set(unit, l.Position_Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        l.Move.Attach(unit);
        l.Move.Set(unit, l.Move_TargetX, cellX);
        l.Move.Set(unit, l.Move_TargetY, cellY);
        l.Move.Set(unit, l.Move_Active, 0);
        l.Velocity.Attach(unit);
        l.Velocity.Set(unit, l.Velocity_X, 0);
        l.Velocity.Set(unit, l.Velocity_Y, 0);
        l.Footprint.Attach(unit);
        l.Footprint.Set(unit, l.Footprint_FootprintWidth, 1);
        l.Footprint.Set(unit, l.Footprint_FootprintHeight, 1);
        if (hadGather)
        {
            l.Gather.Attach(unit);
        }
        l.Aboard.Detach(unit);
    }

    /// <summary>船临岸（相邻格为合法陆地）或紧邻本方已完工码头的任一占地面积。</summary>
    private static bool IsAtShoreOrDock(
        SimWorld world, in TransportLayout l, NavGrid grid, TerrainGrid terrain, long ship)
    {
        if (!l.Position.Has(ship))
        {
            return false;
        }
        int shipX = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_X));
        int shipY = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_Y));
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
        long team = l.Team.Get(ship, l.Team_TeamId);
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !l.Building.Has(id))
            {
                continue;
            }
            if (l.Building.Get(id, l.Building_BuildingType) != BuildingTypes.Dock)
            {
                continue;
            }
            if (l.Building.Get(id, l.Building_State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) != team)
            {
                continue;
            }
            int originX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
            int originY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
            int width = (int)l.Building.Get(id, l.Building_SizeWidth);
            int height = (int)l.Building.Get(id, l.Building_SizeHeight);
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
        int shipX = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_X));
        int shipY = (int)Fixed.ToInt(l.Position.Get(ship, l.Position_Y));
        var occupied = new HashSet<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !l.Position.Has(id))
            {
                continue;
            }
            if (l.Aboard.Has(id)
                || l.Garrisoned.Has(id))
            {
                continue;
            }
            int x = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
            int y = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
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
