using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 冲车/攻城塔搭载步兵：复用驻军账本（数量/容量）与驻守标记，乘员上车后移出世界占位，
/// 冲车按驻军数量获得比例移速加成；载体被摧毁时乘员随车损失（非放出）。
/// 攻城塔无移速加成，卸载时若紧邻城墙则把乘员放到墙另一侧的合法落点，实现越墙突袭。
/// 只有护甲类为步兵的本队单位可上车；全部结算只用整数与实体 id 升序，随世界校验和同步。
/// </summary>
public static class RamGarrisonSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct RamGarrisonLayout
    {
        public readonly 驻军列 驻军;
        public readonly 驻守列 驻守;
        public readonly 乘载列 乘载;
        public readonly 建筑列 建筑;
        public readonly 攻击目标列 攻击目标;
        public readonly 交战列 交战;
        public readonly 占地列 占地;
        public readonly 采集列 采集;
        public readonly 僧侣列 僧侣;
        public readonly 移动列 移动;
        public readonly 指令列 指令;
        public readonly 位置列 位置;
        public readonly 修理列 修理;
        public readonly 施工列 施工;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 贸易列 贸易;
        public readonly 速度列 速度;
        public readonly 战斗列 战斗;
        public readonly 生命列 生命;

        public RamGarrisonLayout(SimWorld world)
        {
            驻军 = new 驻军列(world);
            驻守 = new 驻守列(world);
            乘载 = new 乘载列(world);
            建筑 = new 建筑列(world);
            攻击目标 = new 攻击目标列(world);
            交战 = new 交战列(world);
            占地 = new 占地列(world);
            采集 = new 采集列(world);
            僧侣 = new 僧侣列(world);
            移动 = new 移动列(world);
            指令 = new 指令列(world);
            位置 = new 位置列(world);
            修理 = new 修理列(world);
            施工 = new 施工列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            贸易 = new 贸易列(world);
            速度 = new 速度列(world);
            战斗 = new 战斗列(world);
            生命 = new 生命列(world);
        }
    }

    /// <summary>冲车基础容量（基础冲车 4，装甲冲车 5，攻城冲车 6）。</summary>
    private const long BaseCapacity = 4;

    /// <summary>每名驻军步兵的移速加成百分比。</summary>
    private const long SpeedBonusPercentPerUnit = 10;

    /// <summary>上车时单位与冲车允许的最大曼哈顿格距。</summary>
    public const long LoadRange = 2;

    /// <summary>卸载时在冲车周围搜寻落点的切比雪夫半径。</summary>
    private const int DropRadius = 2;

    /// <summary>按兵种给出容量：冲车随升级线提升，攻城塔固定 4。</summary>
    public static long CapacityFor(long unitType) =>
        UnitDefs.IsRam(unitType)
            ? BaseCapacity + UnitFamilies.LevelOf(unitType)
            : UnitDefs.IsSiegeTower(unitType)
                ? BaseCapacity
                : 0;

    /// <summary>是否为可搭载步兵的运载单位（冲车线或攻城塔）。</summary>
    public static bool IsCarrier(SimWorld world, long entity)
    {
        var l = new RamGarrisonLayout(world);
        return world.IsAlive(entity)
            && l.驻军.组件.Has(entity)
            && l.战斗.组件.Has(entity)
            && UnitDefs.IsGarrisonCarrier(l.战斗.组件.Get(entity, l.战斗.UnitType));
    }

    private static bool IsSiegeTowerCarrier(SimWorld world, in RamGarrisonLayout l, long carrier) =>
        world.IsAlive(carrier)
            && l.战斗.组件.Has(carrier)
            && UnitDefs.IsSiegeTower(l.战斗.组件.Get(carrier, l.战斗.UnitType));

    public static long Count(SimWorld world, long ram)
    {
        var l = new RamGarrisonLayout(world);
        return l.驻军.组件.Has(ram)
            ? l.驻军.组件.Get(ram, l.驻军.Count)
            : 0;
    }

    /// <summary>新造冲车时挂上驻军账本：清空数量并按车体等级写入容量。</summary>
    public static void EnsureRamGarrison(SimWorld world, long ram, long unitType)
    {
        var l = new RamGarrisonLayout(world);
        if (!l.驻军.组件.Has(ram))
        {
            l.驻军.组件.Attach(ram);
            l.驻军.组件.Set(ram, l.驻军.Count, 0);
            l.驻军.组件.Set(ram, l.驻军.BonusDamage, 0);
            l.驻军.组件.Set(ram, l.驻军.BaseDamage, 0);
            l.驻军.组件.Set(ram, l.驻军.BaseCooldown, 0);
        }
        l.驻军.组件.Set(ram, l.驻军.Capacity, CapacityFor(unitType));
    }

    /// <summary>升级后刷新容量并按新兵种基速重算移速加成。</summary>
    public static void RefreshAfterUpgrade(SimWorld world, long ram, long unitType)
    {
        var l = new RamGarrisonLayout(world);
        if (!l.驻军.组件.Has(ram))
        {
            return;
        }
        l.驻军.组件.Set(ram, l.驻军.Capacity, CapacityFor(unitType));
        ApplySpeedBonus(world, l, ram);
    }

    public static bool CanGarrison(SimWorld world, long unit, long ram)
    {
        var l = new RamGarrisonLayout(world);
        if (!IsCarrier(world, ram))
        {
            return false;
        }
        if (!world.IsAlive(unit)
            || !l.位置.组件.Has(unit)
            || !l.移动.组件.Has(unit)
            || l.驻守.组件.Has(unit)
            || l.乘载.组件.Has(unit))
        {
            return false;
        }
        if (l.建筑.组件.Has(unit)
            || l.资源节点.组件.Has(unit)
            || l.僧侣.组件.Has(unit))
        {
            return false;
        }
        if (!l.战斗.组件.Has(unit))
        {
            return false;
        }
        long unitType = l.战斗.组件.Get(unit, l.战斗.UnitType);
        if (UnitDefs.IsGarrisonCarrier(unitType)
            || l.战斗.组件.Get(unit, l.战斗.ArmorClass) != UnitArmorClass.Infantry)
        {
            return false;
        }
        if (l.阵营.组件.Get(unit, l.阵营.TeamId)
            != l.阵营.组件.Get(ram, l.阵营.TeamId))
        {
            return false;
        }
        if (l.驻军.组件.Get(ram, l.驻军.Count)
            >= l.驻军.组件.Get(ram, l.驻军.Capacity))
        {
            return false;
        }
        int ramX = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.X));
        int ramY = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.Y));
        int unitX = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.X));
        int unitY = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.Y));
        return Math.Abs(unitX - ramX) + Math.Abs(unitY - ramY) <= LoadRange;
    }

    /// <summary>把步兵收入冲车：记录是否在采集，随后摘掉占位/移动/指令/工作组件，并刷新冲车移速。</summary>
    public static bool TryGarrison(SimWorld world, long unit, long ram)
    {
        var l = new RamGarrisonLayout(world);
        if (!CanGarrison(world, unit, ram))
        {
            return false;
        }
        l.驻守.组件.Attach(unit);
        l.驻守.组件.Set(unit, l.驻守.TargetEntity, ram);
        l.驻守.组件.Set(unit, l.驻守.TownBell, GarrisonSystem.TownBellOff);
        l.驻守.组件.Set(unit, l.驻守.Contribution, 0);
        l.驻守.组件.Set(unit, l.驻守.HadGather, l.采集.组件.Has(unit) ? 1 : 0);

        long count = l.驻军.组件.Get(ram, l.驻军.Count) + 1;
        l.驻军.组件.Set(ram, l.驻军.Count, count);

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
        ApplySpeedBonus(world, l, ram);
        return true;
    }

    /// <summary>解除单个乘员：在冲车周边就近落位，并刷新冲车移速。</summary>
    public static bool Release(SimWorld world, NavGrid grid, TerrainGrid terrain, long unit)
    {
        var l = new RamGarrisonLayout(world);
        if (!world.IsAlive(unit) || !l.驻守.组件.Has(unit))
        {
            return false;
        }
        long ram = l.驻守.组件.Get(unit, l.驻守.TargetEntity);
        bool hadGather = l.驻守.组件.Get(unit, l.驻守.HadGather) != 0;
        if (world.IsAlive(ram) && l.驻军.组件.Has(ram))
        {
            long count = l.驻军.组件.Get(ram, l.驻军.Count);
            l.驻军.组件.Set(ram, l.驻军.Count, count > 0 ? count - 1 : 0);
        }

        int cellX = 0;
        int cellY = 0;
        if (world.IsAlive(ram) && l.位置.组件.Has(ram))
        {
            List<(int X, int Y)> cells = IsSiegeTowerCarrier(world, l, ram)
                ? FindAcrossWallCells(world, l, grid, terrain, ram, 1)
                : new List<(int X, int Y)>();
            if (cells.Count == 0)
            {
                cells = FindDropCells(world, l, grid, terrain, ram, 1);
            }
            if (cells.Count > 0)
            {
                (cellX, cellY) = cells[0];
            }
            else
            {
                cellX = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.X));
                cellY = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.Y));
            }
        }
        PlaceUnit(world, l, unit, cellX, cellY, hadGather);
        if (world.IsAlive(ram) && l.驻军.组件.Has(ram))
        {
            ApplySpeedBonus(world, l, ram);
        }
        return true;
    }

    /// <summary>放出冲车内的全部乘员，逐个落位到冲车周边。</summary>
    public static int ReleaseAll(SimWorld world, NavGrid grid, TerrainGrid terrain, long ram)
    {
        var l = new RamGarrisonLayout(world);
        List<long> units = CollectPassengers(world, l, ram);
        int released = 0;
        foreach (long unit in units)
        {
            if (Release(world, grid, terrain, unit))
            {
                released += 1;
            }
        }
        return released;
    }

    /// <summary>冲车被摧毁：车内乘员随车损失，先归还人口再销毁实体。</summary>
    public static int KillPassengers(SimWorld world, long ram)
    {
        var l = new RamGarrisonLayout(world);
        List<long> passengers = CollectPassengers(world, l, ram);
        foreach (long unit in passengers)
        {
            PopulationSystem.Release(world, unit);
            world.Despawn(unit);
        }
        return passengers.Count;
    }

    private static List<long> CollectPassengers(SimWorld world, in RamGarrisonLayout l, long ram)
    {
        var units = new List<long>();
        if (!world.IsAlive(ram))
        {
            return units;
        }
        ComponentStore store = l.驻守.组件.Store;
        foreach (long id in store.ActiveIds())
        {
            if (l.驻守.组件.Get(id, l.驻守.TargetEntity) == ram)
            {
                units.Add(id);
            }
        }
        return units;
    }

    /// <summary>按驻军数量把冲车移速重算为「兵种基速 × (100 + 每人加成 × 人数)」；攻城塔不受驻军影响。</summary>
    private static void ApplySpeedBonus(SimWorld world, in RamGarrisonLayout l, long ram)
    {
        if (!l.移动.组件.Has(ram) || !l.战斗.组件.Has(ram) || !l.阵营.组件.Has(ram))
        {
            return;
        }
        long unitType = l.战斗.组件.Get(ram, l.战斗.UnitType);
        if (!UnitDefs.IsRam(unitType))
        {
            return;
        }
        long count = l.驻军.组件.Has(ram) ? l.驻军.组件.Get(ram, l.驻军.Count) : 0;
        long team = l.阵营.组件.Get(ram, l.阵营.TeamId);
        long baseSpeed = BaseMoveSpeed(world, team, unitType);
        long speed = baseSpeed * (100 + SpeedBonusPercentPerUnit * count) / 100;
        l.移动.组件.Set(ram, l.移动.Speed, speed);
    }

    /// <summary>兵种基础移速：与生成时的科技缩放口径一致。</summary>
    private static long BaseMoveSpeed(SimWorld world, long team, long unitType)
    {
        UnitDef def = UnitDefs.Get(unitType);
        long target = TechCatalog.兵种效果对象(unitType, def.ArmorClass);
        long baseSpeed = Fixed.FromFloat(def.SpeedTilesPerTick);
        long absolute = TechCatalog.TeamEffectiveStat(
            world, team, TechCatalog.StatSpeed, 0, target);
        long percent = TechCatalog.TeamEffectiveStat(
            world, team, TechCatalog.StatSpeedPercent, 0, target);
        return baseSpeed + absolute + Fixed.Mul(baseSpeed, percent);
    }

    private static void PlaceUnit(
        SimWorld world, in RamGarrisonLayout l, long unit, int cellX, int cellY, bool hadGather)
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
        l.驻守.组件.Detach(unit);
    }

    /// <summary>在冲车周围挑合法陆地落点：排除冲车格、建筑占位与已有单位格，按距离、x、y 升序取前若干个。</summary>
    private static List<(int X, int Y)> FindDropCells(
        SimWorld world, in RamGarrisonLayout l, NavGrid grid, TerrainGrid terrain, long ram, int limit)
    {
        int ramX = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.X));
        int ramY = (int)Fixed.ToInt(l.位置.组件.Get(ram, l.位置.Y));
        HashSet<long> occupied = CollectOccupiedCells(world, l, ram);
        var candidates = new List<(int X, int Y, int Distance)>();
        for (int offsetY = -DropRadius; offsetY <= DropRadius; offsetY++)
        {
            for (int offsetX = -DropRadius; offsetX <= DropRadius; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                int cellX = ramX + offsetX;
                int cellY = ramY + offsetY;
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

    /// <summary>收集世界内已有实体占用的格（排除载体自身与隐藏的驻守/乘载单位）。</summary>
    private static HashSet<long> CollectOccupiedCells(
        SimWorld world, in RamGarrisonLayout l, long carrier)
    {
        var occupied = new HashSet<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || id == carrier || !l.位置.组件.Has(id))
            {
                continue;
            }
            if (l.驻守.组件.Has(id) || l.乘载.组件.Has(id))
            {
                continue;
            }
            int x = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            occupied.Add(CellKey(x, y));
        }
        return occupied;
    }

    /// <summary>四方向固定顺序：北、东、南、西，保证越墙落点跨端确定。</summary>
    private static readonly (int Dx, int Dy)[] Directions =
    {
        (0, -1), (1, 0), (0, 1), (-1, 0),
    };

    /// <summary>
    /// 攻城塔紧邻城墙时，沿墙法线在墙另一侧寻找合法陆地落点：
    /// 排除墙格、建筑占位与已有单位格，按离塔距离、x、y 升序取前若干个；
    /// 未紧邻城墙或墙后无合法格时返回空表，由调用方回退到普通卸载。
    /// </summary>
    private static List<(int X, int Y)> FindAcrossWallCells(
        SimWorld world, in RamGarrisonLayout l, NavGrid grid, TerrainGrid terrain, long tower, int limit)
    {
        int towerX = (int)Fixed.ToInt(l.位置.组件.Get(tower, l.位置.X));
        int towerY = (int)Fixed.ToInt(l.位置.组件.Get(tower, l.位置.Y));
        HashSet<long> occupied = CollectOccupiedCells(world, l, tower);
        var wallCells = new HashSet<long>();
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || id == tower || !l.建筑.组件.Has(id)
                || !l.位置.组件.Has(id))
            {
                continue;
            }
            if (!BuildingTypes.IsWallLike(l.建筑.组件.Get(id, l.建筑.BuildingType)))
            {
                continue;
            }
            int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
            int width = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
            int height = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
            for (int offsetY = 0; offsetY < height; offsetY++)
            {
                for (int offsetX = 0; offsetX < width; offsetX++)
                {
                    wallCells.Add(CellKey(originX + offsetX, originY + offsetY));
                }
            }
        }
        if (wallCells.Count == 0)
        {
            return new List<(int X, int Y)>();
        }
        foreach ((int dx, int dy) in Directions)
        {
            if (!wallCells.Contains(CellKey(towerX + dx, towerY + dy)))
            {
                continue;
            }
            var candidates = new List<(int X, int Y, int Distance)>();
            for (int depth = 2; depth <= 3; depth++)
            {
                for (int perp = -1; perp <= 1; perp++)
                {
                    int cellX = towerX + dx * depth + (-dy) * perp;
                    int cellY = towerY + dy * depth + dx * perp;
                    if (!grid.InBounds(cellX, cellY)
                        || wallCells.Contains(CellKey(cellX, cellY))
                        || occupied.Contains(CellKey(cellX, cellY))
                        || !Traversal.CellPassable(grid, terrain, cellX, cellY, MovementDomain.Land))
                    {
                        continue;
                    }
                    candidates.Add((cellX, cellY, Math.Abs(depth) + Math.Abs(perp)));
                }
            }
            if (candidates.Count == 0)
            {
                continue;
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
        return new List<(int X, int Y)>();
    }

    private static long CellKey(int x, int y) => ((long)x << 32) | (uint)y;
}
