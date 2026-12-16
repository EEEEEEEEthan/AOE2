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
    private readonly struct 驻军布局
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

        public 驻军布局(SimWorld 世界)
        {
            驻军 = new 驻军列(世界);
            驻守 = new 驻守列(世界);
            乘载 = new 乘载列(世界);
            建筑 = new 建筑列(世界);
            攻击目标 = new 攻击目标列(世界);
            交战 = new 交战列(世界);
            占地 = new 占地列(世界);
            采集 = new 采集列(世界);
            僧侣 = new 僧侣列(世界);
            移动 = new 移动列(世界);
            指令 = new 指令列(世界);
            位置 = new 位置列(世界);
            修理 = new 修理列(世界);
            施工 = new 施工列(世界);
            资源节点 = new 资源节点列(世界);
            阵营 = new 阵营列(世界);
            贸易 = new 贸易列(世界);
            速度 = new 速度列(世界);
            战斗 = new 战斗列(世界);
            生命 = new 生命列(世界);
        }
    }

    /// <summary>冲车基础容量（基础冲车 4，装甲冲车 5，攻城冲车 6）。</summary>
    private const long 基础容量 = 4;

    /// <summary>每名驻军步兵的移速加成百分比。</summary>
    private const long 每名移速加成百分比 = 10;

    /// <summary>上车时单位与冲车允许的最大曼哈顿格距。</summary>
    public const long LoadRange = 2;

    /// <summary>卸载时在冲车周围搜寻落点的切比雪夫半径。</summary>
    private const int 卸载落点半径 = 2;

    /// <summary>四方向固定顺序：北、东、南、西，保证越墙落点跨端确定。</summary>
    private static readonly (int 横向, int 纵向)[] 方向列表 =
    {
        (0, -1), (1, 0), (0, 1), (-1, 0),
    };

    /// <summary>按兵种给出容量：冲车随升级线提升，攻城塔固定 4。</summary>
    public static long CapacityFor(long unitType) =>
        UnitDefs.IsRam(unitType)
            ? 基础容量 + UnitFamilies.LevelOf(unitType)
            : UnitDefs.IsSiegeTower(unitType)
                ? 基础容量
                : 0;

    /// <summary>是否为可搭载步兵的运载单位（冲车线或攻城塔）。</summary>
    public static bool 是否运载载体(SimWorld 世界, long 实体)
    {
        var 布局 = new 驻军布局(世界);
        return 世界.IsAlive(实体)
            && 布局.驻军.组件.Has(实体)
            && 布局.战斗.组件.Has(实体)
            && UnitDefs.IsGarrisonCarrier(布局.战斗.组件.Get(实体, 布局.战斗.UnitType));
    }

    private static bool 是否攻城塔载体(SimWorld 世界, in 驻军布局 布局, long 载体) =>
        世界.IsAlive(载体)
            && 布局.战斗.组件.Has(载体)
            && UnitDefs.IsSiegeTower(布局.战斗.组件.Get(载体, 布局.战斗.UnitType));

    public static long Count(SimWorld 世界, long 冲车)
    {
        var 布局 = new 驻军布局(世界);
        return 布局.驻军.组件.Has(冲车)
            ? 布局.驻军.组件.Get(冲车, 布局.驻军.Count)
            : 0;
    }

    /// <summary>新造冲车时挂上驻军账本：清空数量并按车体等级写入容量。</summary>
    public static void EnsureRamGarrison(SimWorld 世界, long 冲车, long 兵种)
    {
        var 布局 = new 驻军布局(世界);
        if (!布局.驻军.组件.Has(冲车))
        {
            布局.驻军.组件.Attach(冲车);
            布局.驻军.组件.Set(冲车, 布局.驻军.Count, 0);
            布局.驻军.组件.Set(冲车, 布局.驻军.BonusDamage, 0);
            布局.驻军.组件.Set(冲车, 布局.驻军.BaseDamage, 0);
            布局.驻军.组件.Set(冲车, 布局.驻军.BaseCooldown, 0);
        }
        布局.驻军.组件.Set(冲车, 布局.驻军.Capacity, CapacityFor(兵种));
    }

    /// <summary>升级后刷新容量并按新兵种基速重算移速加成。</summary>
    public static void RefreshAfterUpgrade(SimWorld 世界, long 冲车, long 兵种)
    {
        var 布局 = new 驻军布局(世界);
        if (!布局.驻军.组件.Has(冲车))
        {
            return;
        }
        布局.驻军.组件.Set(冲车, 布局.驻军.Capacity, CapacityFor(兵种));
        应用移速加成(世界, 布局, 冲车);
    }

    public static bool CanGarrison(SimWorld 世界, long 单位, long 冲车)
    {
        var 布局 = new 驻军布局(世界);
        if (!是否运载载体(世界, 冲车))
        {
            return false;
        }
        if (!世界.IsAlive(单位)
            || !布局.位置.组件.Has(单位)
            || !布局.移动.组件.Has(单位)
            || 布局.驻守.组件.Has(单位)
            || 布局.乘载.组件.Has(单位))
        {
            return false;
        }
        if (布局.建筑.组件.Has(单位)
            || 布局.资源节点.组件.Has(单位)
            || 布局.僧侣.组件.Has(单位))
        {
            return false;
        }
        if (!布局.战斗.组件.Has(单位))
        {
            return false;
        }
        long 兵种 = 布局.战斗.组件.Get(单位, 布局.战斗.UnitType);
        if (UnitDefs.IsGarrisonCarrier(兵种)
            || 布局.战斗.组件.Get(单位, 布局.战斗.ArmorClass) != UnitArmorClass.Infantry)
        {
            return false;
        }
        if (布局.阵营.组件.Get(单位, 布局.阵营.TeamId)
            != 布局.阵营.组件.Get(冲车, 布局.阵营.TeamId))
        {
            return false;
        }
        if (布局.驻军.组件.Get(冲车, 布局.驻军.Count)
            >= 布局.驻军.组件.Get(冲车, 布局.驻军.Capacity))
        {
            return false;
        }
        int 冲车横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.X));
        int 冲车纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.Y));
        int 单位横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(单位, 布局.位置.X));
        int 单位纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(单位, 布局.位置.Y));
        return Math.Abs(单位横坐标 - 冲车横坐标) + Math.Abs(单位纵坐标 - 冲车纵坐标) <= LoadRange;
    }

    /// <summary>把步兵收入冲车：记录是否在采集，随后摘掉占位/移动/指令/工作组件，并刷新冲车移速。</summary>
    public static bool TryGarrison(SimWorld 世界, long 单位, long 冲车)
    {
        var 布局 = new 驻军布局(世界);
        if (!CanGarrison(世界, 单位, 冲车))
        {
            return false;
        }
        布局.驻守.组件.Attach(单位);
        布局.驻守.组件.Set(单位, 布局.驻守.TargetEntity, 冲车);
        布局.驻守.组件.Set(单位, 布局.驻守.TownBell, GarrisonSystem.TownBellOff);
        布局.驻守.组件.Set(单位, 布局.驻守.Contribution, 0);
        布局.驻守.组件.Set(单位, 布局.驻守.HadGather, 布局.采集.组件.Has(单位) ? 1 : 0);

        long 人数 = 布局.驻军.组件.Get(冲车, 布局.驻军.Count) + 1;
        布局.驻军.组件.Set(冲车, 布局.驻军.Count, 人数);

        布局.位置.组件.Detach(单位);
        布局.移动.组件.Detach(单位);
        布局.速度.组件.Detach(单位);
        布局.占地.组件.Detach(单位);
        布局.指令.组件.Detach(单位);
        布局.采集.组件.Detach(单位);
        布局.攻击目标.组件.Detach(单位);
        布局.交战.组件.Detach(单位);
        布局.施工.组件.Detach(单位);
        布局.修理.组件.Detach(单位);
        布局.贸易.组件.Detach(单位);
        应用移速加成(世界, 布局, 冲车);
        return true;
    }

    /// <summary>解除单个乘员：在冲车周边就近落位，并刷新冲车移速。</summary>
    public static bool Release(SimWorld 世界, NavGrid 网格, TerrainGrid 地形, long 单位)
    {
        var 布局 = new 驻军布局(世界);
        if (!世界.IsAlive(单位) || !布局.驻守.组件.Has(单位))
        {
            return false;
        }
        long 冲车 = 布局.驻守.组件.Get(单位, 布局.驻守.TargetEntity);
        bool 原在采集 = 布局.驻守.组件.Get(单位, 布局.驻守.HadGather) != 0;
        if (世界.IsAlive(冲车) && 布局.驻军.组件.Has(冲车))
        {
            long 人数 = 布局.驻军.组件.Get(冲车, 布局.驻军.Count);
            布局.驻军.组件.Set(冲车, 布局.驻军.Count, 人数 > 0 ? 人数 - 1 : 0);
        }

        int 落点横坐标 = 0;
        int 落点纵坐标 = 0;
        if (世界.IsAlive(冲车) && 布局.位置.组件.Has(冲车))
        {
            List<(int X, int Y)> 落点列表 = 是否攻城塔载体(世界, 布局, 冲车)
                ? 寻找越墙落点(世界, 布局, 网格, 地形, 冲车, 1)
                : new List<(int X, int Y)>();
            if (落点列表.Count == 0)
            {
                落点列表 = 寻找卸载落点(世界, 布局, 网格, 地形, 冲车, 1);
            }
            if (落点列表.Count > 0)
            {
                (落点横坐标, 落点纵坐标) = 落点列表[0];
            }
            else
            {
                落点横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.X));
                落点纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.Y));
            }
        }
        放置单位(世界, 布局, 单位, 落点横坐标, 落点纵坐标, 原在采集);
        if (世界.IsAlive(冲车) && 布局.驻军.组件.Has(冲车))
        {
            应用移速加成(世界, 布局, 冲车);
        }
        return true;
    }

    /// <summary>放出冲车内的全部乘员，逐个落位到冲车周边。</summary>
    public static int ReleaseAll(SimWorld 世界, NavGrid 网格, TerrainGrid 地形, long 冲车)
    {
        var 布局 = new 驻军布局(世界);
        List<long> 乘员列表 = 收集乘员(世界, 布局, 冲车);
        int 放出数量 = 0;
        foreach (long 单位 in 乘员列表)
        {
            if (Release(世界, 网格, 地形, 单位))
            {
                放出数量 += 1;
            }
        }
        return 放出数量;
    }

    /// <summary>冲车被摧毁：车内乘员随车损失，先归还人口再销毁实体。</summary>
    public static int KillPassengers(SimWorld 世界, long 冲车)
    {
        var 布局 = new 驻军布局(世界);
        List<long> 乘员列表 = 收集乘员(世界, 布局, 冲车);
        foreach (long 单位 in 乘员列表)
        {
            PopulationSystem.Release(世界, 单位);
            世界.Despawn(单位);
        }
        return 乘员列表.Count;
    }

    private static List<long> 收集乘员(SimWorld 世界, in 驻军布局 布局, long 冲车)
    {
        var 单位列表 = new List<long>();
        if (!世界.IsAlive(冲车))
        {
            return 单位列表;
        }
        ComponentStore 存储 = 布局.驻守.组件.Store;
        foreach (long 编号 in 存储.ActiveIds())
        {
            if (布局.驻守.组件.Get(编号, 布局.驻守.TargetEntity) == 冲车)
            {
                单位列表.Add(编号);
            }
        }
        return 单位列表;
    }

    /// <summary>按驻军数量把冲车移速重算为「兵种基速 × (100 + 每人加成 × 人数)」；攻城塔不受驻军影响。</summary>
    private static void 应用移速加成(SimWorld 世界, in 驻军布局 布局, long 冲车)
    {
        if (!布局.移动.组件.Has(冲车) || !布局.战斗.组件.Has(冲车) || !布局.阵营.组件.Has(冲车))
        {
            return;
        }
        long 兵种 = 布局.战斗.组件.Get(冲车, 布局.战斗.UnitType);
        if (!UnitDefs.IsRam(兵种))
        {
            return;
        }
        long 人数 = 布局.驻军.组件.Has(冲车) ? 布局.驻军.组件.Get(冲车, 布局.驻军.Count) : 0;
        long 队伍 = 布局.阵营.组件.Get(冲车, 布局.阵营.TeamId);
        long 基础移速值 = 计算基础移速(世界, 队伍, 兵种);
        long 移速 = 基础移速值 * (100 + 每名移速加成百分比 * 人数) / 100;
        布局.移动.组件.Set(冲车, 布局.移动.Speed, 移速);
    }

    /// <summary>兵种基础移速：与生成时的科技缩放口径一致。</summary>
    private static long 计算基础移速(SimWorld 世界, long 队伍, long 兵种)
    {
        UnitDef 定义 = UnitDefs.Get(兵种);
        long 目标 = TechCatalog.兵种效果对象(兵种, 定义.ArmorClass);
        long 基速 = Fixed.FromFloat(定义.SpeedTilesPerTick);
        long 绝对加成 = TechCatalog.TeamEffectiveStat(
            世界, 队伍, TechCatalog.StatSpeed, 0, 目标);
        long 百分比加成 = TechCatalog.TeamEffectiveStat(
            世界, 队伍, TechCatalog.StatSpeedPercent, 0, 目标);
        return 基速 + 绝对加成 + Fixed.Mul(基速, 百分比加成);
    }

    private static void 放置单位(
        SimWorld 世界, in 驻军布局 布局, long 单位, int 格横坐标, int 格纵坐标, bool 原在采集)
    {
        布局.位置.组件.Attach(单位);
        布局.位置.组件.Set(单位, 布局.位置.X, Fixed.Add(Fixed.FromInt(格横坐标), Fixed.Half));
        布局.位置.组件.Set(单位, 布局.位置.Y, Fixed.Add(Fixed.FromInt(格纵坐标), Fixed.Half));
        布局.移动.组件.Attach(单位);
        布局.移动.组件.Set(单位, 布局.移动.TargetX, 格横坐标);
        布局.移动.组件.Set(单位, 布局.移动.TargetY, 格纵坐标);
        布局.移动.组件.Set(单位, 布局.移动.Active, 0);
        布局.速度.组件.Attach(单位);
        布局.速度.组件.Set(单位, 布局.速度.X, 0);
        布局.速度.组件.Set(单位, 布局.速度.Y, 0);
        布局.占地.组件.Attach(单位);
        布局.占地.组件.Set(单位, 布局.占地.FootprintWidth, 1);
        布局.占地.组件.Set(单位, 布局.占地.FootprintHeight, 1);
        if (原在采集)
        {
            布局.采集.组件.Attach(单位);
        }
        布局.驻守.组件.Detach(单位);
    }

    /// <summary>在冲车周围挑合法陆地落点：排除冲车格、建筑占位与已有单位格，按距离、x、y 升序取前若干个。</summary>
    private static List<(int X, int Y)> 寻找卸载落点(
        SimWorld 世界, in 驻军布局 布局, NavGrid 网格, TerrainGrid 地形, long 冲车, int 数量上限)
    {
        int 冲车横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.X));
        int 冲车纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(冲车, 布局.位置.Y));
        HashSet<long> 已占用格 = 收集占用格(世界, 布局, 冲车);
        var 候选列表 = new List<(int X, int Y, int Distance)>();
        for (int 偏移纵 = -卸载落点半径; 偏移纵 <= 卸载落点半径; 偏移纵++)
        {
            for (int 偏移横 = -卸载落点半径; 偏移横 <= 卸载落点半径; 偏移横++)
            {
                if (偏移横 == 0 && 偏移纵 == 0)
                {
                    continue;
                }
                int 格横坐标 = 冲车横坐标 + 偏移横;
                int 格纵坐标 = 冲车纵坐标 + 偏移纵;
                if (!Traversal.CellPassable(网格, 地形, 格横坐标, 格纵坐标, MovementDomain.Land))
                {
                    continue;
                }
                if (已占用格.Contains(格键(格横坐标, 格纵坐标)))
                {
                    continue;
                }
                候选列表.Add((格横坐标, 格纵坐标, Math.Abs(偏移横) + Math.Abs(偏移纵)));
            }
        }
        候选列表.Sort((第一个, 第二个) =>
        {
            int 距离比较 = 第一个.Distance.CompareTo(第二个.Distance);
            if (距离比较 != 0)
            {
                return 距离比较;
            }
            int 横向比较 = 第一个.X.CompareTo(第二个.X);
            return 横向比较 != 0 ? 横向比较 : 第一个.Y.CompareTo(第二个.Y);
        });
        var 落点列表 = new List<(int X, int Y)>(Math.Min(数量上限, 候选列表.Count));
        for (int 序号 = 0; 序号 < 候选列表.Count && 序号 < 数量上限; 序号++)
        {
            落点列表.Add((候选列表[序号].X, 候选列表[序号].Y));
        }
        return 落点列表;
    }

    /// <summary>收集世界内已有实体占用的格（排除载体自身与隐藏的驻守/乘载单位）。</summary>
    private static HashSet<long> 收集占用格(
        SimWorld 世界, in 驻军布局 布局, long 载体)
    {
        var 已占用格 = new HashSet<long>();
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || 编号 == 载体 || !布局.位置.组件.Has(编号))
            {
                continue;
            }
            if (布局.驻守.组件.Has(编号) || 布局.乘载.组件.Has(编号))
            {
                continue;
            }
            int 横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(编号, 布局.位置.X));
            int 纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(编号, 布局.位置.Y));
            已占用格.Add(格键(横坐标, 纵坐标));
        }
        return 已占用格;
    }

    /// <summary>
    /// 攻城塔紧邻城墙时，沿墙法线在墙另一侧寻找合法陆地落点：
    /// 排除墙格、建筑占位与已有单位格，按离塔距离、x、y 升序取前若干个；
    /// 未紧邻城墙或墙后无合法格时返回空表，由调用方回退到普通卸载。
    /// </summary>
    private static List<(int X, int Y)> 寻找越墙落点(
        SimWorld 世界, in 驻军布局 布局, NavGrid 网格, TerrainGrid 地形, long 攻城塔, int 数量上限)
    {
        int 塔横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻城塔, 布局.位置.X));
        int 塔纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(攻城塔, 布局.位置.Y));
        HashSet<long> 已占用格 = 收集占用格(世界, 布局, 攻城塔);
        var 墙格集合 = new HashSet<long>();
        foreach (long 编号 in 世界.Entities())
        {
            if (!世界.IsAlive(编号) || 编号 == 攻城塔 || !布局.建筑.组件.Has(编号)
                || !布局.位置.组件.Has(编号))
            {
                continue;
            }
            if (!BuildingTypes.IsWallLike(布局.建筑.组件.Get(编号, 布局.建筑.BuildingType)))
            {
                continue;
            }
            int 起点横坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(编号, 布局.位置.X));
            int 起点纵坐标 = (int)Fixed.ToInt(布局.位置.组件.Get(编号, 布局.位置.Y));
            int 宽度 = (int)布局.建筑.组件.Get(编号, 布局.建筑.SizeWidth);
            int 高度 = (int)布局.建筑.组件.Get(编号, 布局.建筑.SizeHeight);
            for (int 偏移纵 = 0; 偏移纵 < 高度; 偏移纵++)
            {
                for (int 偏移横 = 0; 偏移横 < 宽度; 偏移横++)
                {
                    墙格集合.Add(格键(起点横坐标 + 偏移横, 起点纵坐标 + 偏移纵));
                }
            }
        }
        if (墙格集合.Count == 0)
        {
            return new List<(int X, int Y)>();
        }
        foreach ((int 横向, int 纵向) in 方向列表)
        {
            if (!墙格集合.Contains(格键(塔横坐标 + 横向, 塔纵坐标 + 纵向)))
            {
                continue;
            }
            var 候选列表 = new List<(int X, int Y, int Distance)>();
            for (int 深度 = 2; 深度 <= 3; 深度++)
            {
                for (int 侧偏 = -1; 侧偏 <= 1; 侧偏++)
                {
                    int 格横坐标 = 塔横坐标 + 横向 * 深度 + (-纵向) * 侧偏;
                    int 格纵坐标 = 塔纵坐标 + 纵向 * 深度 + 横向 * 侧偏;
                    if (!网格.InBounds(格横坐标, 格纵坐标)
                        || 墙格集合.Contains(格键(格横坐标, 格纵坐标))
                        || 已占用格.Contains(格键(格横坐标, 格纵坐标))
                        || !Traversal.CellPassable(网格, 地形, 格横坐标, 格纵坐标, MovementDomain.Land))
                    {
                        continue;
                    }
                    候选列表.Add((格横坐标, 格纵坐标, Math.Abs(深度) + Math.Abs(侧偏)));
                }
            }
            if (候选列表.Count == 0)
            {
                continue;
            }
            候选列表.Sort((第一个, 第二个) =>
            {
                int 距离比较 = 第一个.Distance.CompareTo(第二个.Distance);
                if (距离比较 != 0)
                {
                    return 距离比较;
                }
                int 横向比较 = 第一个.X.CompareTo(第二个.X);
                return 横向比较 != 0 ? 横向比较 : 第一个.Y.CompareTo(第二个.Y);
            });
            var 落点列表 = new List<(int X, int Y)>(Math.Min(数量上限, 候选列表.Count));
            for (int 序号 = 0; 序号 < 候选列表.Count && 序号 < 数量上限; 序号++)
            {
                落点列表.Add((候选列表[序号].X, 候选列表[序号].Y));
            }
            return 落点列表;
        }
        return new List<(int X, int Y)>();
    }

    private static long 格键(int 横坐标, int 纵坐标) => ((long)横坐标 << 32) | (uint)纵坐标;
}
