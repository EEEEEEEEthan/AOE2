using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 陆地图生成基类：草地打底、四周悬崖封边，双方沿地图中轴镜像，同种子逐格一致。
/// 黑森林与竞技场共用这套骨架，只在特殊地形与资源布局上分化，全部只用整数与 <see cref="SimRng"/>。
/// </summary>
public abstract class 镜像陆地地图生成基类 : IMapGenerator
{
    public const int 默认宽度 = 64;
    public const int 默认高度 = 64;

    protected const int 最小边长 = 24;
    protected const int 城镇中心边长 = 4;
    protected const int 出生点平整半径 = 3;
    private const int 落点尝试次数 = 320;

    protected readonly int 宽;
    protected readonly int 高;

    protected 镜像陆地地图生成基类(int 宽 = 默认宽度, int 高 = 默认高度)
    {
        if (宽 < 最小边长 || 高 < 最小边长)
        {
            throw new ArgumentException($"地图边长至少为 {最小边长}");
        }
        this.宽 = 宽;
        this.高 = 高;
    }

    public abstract MapType Type { get; }

    protected abstract string 地图名 { get; }

    protected abstract (long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径)[] 起始资源簇 { get; }

    protected virtual (long 物种, int 数量, int 最小半径, int 最大半径)[] 起始动物簇 =>
        Array.Empty<(long, int, int, int)>();

    public MapData Generate(long seed, int playerCount)
    {
        if (playerCount < 1 || playerCount > 4)
        {
            throw new ArgumentException("玩家数须在 1 到 4 之间");
        }
        var 随机 = new SimRng(混合种子(seed));
        var 地形 = new TerrainGrid(宽, 高);
        var 通行 = new NavGrid(宽, 高);
        绘制四周封边(地形, 通行);

        List<PlayerStart> 出生点 = 计算出生点(playerCount);
        绘制特殊地形(地形, 通行, 随机, 出生点);

        var 占用 = new HashSet<long>();
        foreach (PlayerStart 起点 in 出生点)
        {
            平整出生点(地形, 通行, 起点);
            标记城镇中心(占用, 起点);
        }

        var 资源 = new List<ResourcePoint>();
        var 动物 = new List<AnimalSpawn>();
        for (int 序号 = 0; 序号 < 出生点.Count; 序号++)
        {
            if (是否为镜像目标(序号))
            {
                continue;
            }
            int 镜像 = 镜像序号(序号);
            PlayerStart? 镜像起点 = 镜像 >= 0 && 镜像 < 出生点.Count ? 出生点[镜像] : null;
            布置起点资源(资源, 动物, 占用, 地形, 通行, 随机, 出生点[序号], 镜像起点);
        }

        布置地图资源(资源, 动物, 占用, 地形, 通行, 随机, 出生点);
        同步通行(地形, 通行);
        return new MapData(地图名, seed, 地形, 通行, resources: 资源, starts: 出生点, animals: 动物);
    }

    protected abstract long 混合种子(long seed);

    protected virtual void 绘制特殊地形(
        TerrainGrid 地形, NavGrid 通行, SimRng 随机, List<PlayerStart> 出生点)
    {
    }

    protected virtual void 布置地图资源(
        List<ResourcePoint> 资源, List<AnimalSpawn> 动物, HashSet<long> 占用,
        TerrainGrid 地形, NavGrid 通行, SimRng 随机, List<PlayerStart> 出生点)
    {
    }

    private List<PlayerStart> 计算出生点(int 玩家数)
    {
        int 半 = 城镇中心边长 / 2;
        int 左X = Math.Max(3, 宽 / 4) - 半;
        int 右X = (宽 - 1 - (宽 / 4)) - 半;
        int 中X = (宽 / 2) - 半;
        int 中Y = (高 / 2) - 半;
        var 出生点 = new List<PlayerStart>(玩家数)
        {
            new(0, 左X, 中Y),
        };
        if (玩家数 >= 2)
        {
            出生点.Add(new PlayerStart(1, 右X, 中Y));
        }
        if (玩家数 >= 3)
        {
            出生点.Add(new PlayerStart(2, 中X, Math.Max(3, 高 / 4) - 半));
        }
        if (玩家数 >= 4)
        {
            出生点.Add(new PlayerStart(3, 中X, (高 - 1 - (高 / 4)) - 半));
        }
        return 出生点;
    }

    private static bool 是否为镜像目标(int 序号) => 序号 == 1;

    private static int 镜像序号(int 序号) => 序号 == 0 ? 1 : -1;

    private void 绘制四周封边(TerrainGrid 地形, NavGrid 通行)
    {
        for (int x = 0; x < 宽; x++)
        {
            地形.Set(x, 0, TerrainGrid.TypeCliff, 4);
            地形.Set(x, 高 - 1, TerrainGrid.TypeCliff, 4);
            通行.SetBlocked(x, 0, true);
            通行.SetBlocked(x, 高 - 1, true);
        }
        for (int y = 0; y < 高; y++)
        {
            地形.Set(0, y, TerrainGrid.TypeCliff, 4);
            地形.Set(宽 - 1, y, TerrainGrid.TypeCliff, 4);
            通行.SetBlocked(0, y, true);
            通行.SetBlocked(宽 - 1, y, true);
        }
    }

    private void 平整出生点(TerrainGrid 地形, NavGrid 通行, PlayerStart 起点)
    {
        int 中心X = 起点.X + 城镇中心边长 / 2;
        int 中心Y = 起点.Y + 城镇中心边长 / 2;
        for (int y = 中心Y - 出生点平整半径; y <= 中心Y + 出生点平整半径; y++)
        {
            for (int x = 中心X - 出生点平整半径; x <= 中心X + 出生点平整半径; x++)
            {
                if (!地形.InBounds(x, y))
                {
                    continue;
                }
                地形.Set(x, y, TerrainGrid.TypeGrass, 0);
                通行.SetBlocked(x, y, false);
            }
        }
    }

    private static void 标记城镇中心(HashSet<long> 占用, PlayerStart 起点)
    {
        for (int y = 起点.Y; y < 起点.Y + 城镇中心边长; y++)
        {
            for (int x = 起点.X; x < 起点.X + 城镇中心边长; x++)
            {
                占用.Add(单元格键(x, y));
            }
        }
    }

    private void 布置起点资源(
        List<ResourcePoint> 资源,
        List<AnimalSpawn> 动物,
        HashSet<long> 占用,
        TerrainGrid 地形,
        NavGrid 通行,
        SimRng 随机,
        PlayerStart 起点,
        PlayerStart? 镜像起点)
    {
        int 中心X = 起点.X + 城镇中心边长 / 2;
        int 中心Y = 起点.Y + 城镇中心边长 / 2;
        foreach ((long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径) 簇 in 起始资源簇)
        {
            for (int 索引 = 0; 索引 < 簇.数量; 索引++)
            {
                if (!尝试放置资源点(随机, 占用, 地形, 通行, 中心X, 中心Y, 簇.最小半径, 簇.最大半径,
                    镜像起点 != null, out int x, out int y, out int 镜像X, out int 镜像Y))
                {
                    continue;
                }
                资源.Add(new ResourcePoint(簇.类型, x, y, 簇.储量, 簇.子类));
                if (镜像起点 != null)
                {
                    资源.Add(new ResourcePoint(簇.类型, 镜像X, 镜像Y, 簇.储量, 簇.子类));
                }
            }
        }
        foreach ((long 物种, int 数量, int 最小半径, int 最大半径) 簇 in 起始动物簇)
        {
            for (int 索引 = 0; 索引 < 簇.数量; 索引++)
            {
                if (!尝试放置资源点(随机, 占用, 地形, 通行, 中心X, 中心Y, 簇.最小半径, 簇.最大半径,
                    镜像起点 != null, out int x, out int y, out int 镜像X, out int 镜像Y))
                {
                    continue;
                }
                动物.Add(new AnimalSpawn(簇.物种, x, y));
                if (镜像起点 != null)
                {
                    动物.Add(new AnimalSpawn(簇.物种, 镜像X, 镜像Y));
                }
            }
        }
    }

    /// <summary>放置一个落点；需要镜像时同时校验并预留中轴对侧的同位格，保证双方成对出现。</summary>
    protected bool 尝试放置资源点(
        SimRng 随机,
        HashSet<long> 占用,
        TerrainGrid 地形,
        NavGrid 通行,
        int 中心X,
        int 中心Y,
        int 最小半径,
        int 最大半径,
        bool 需要镜像,
        out int x,
        out int y,
        out int 镜像X,
        out int 镜像Y)
    {
        for (int 尝试 = 0; 尝试 < 落点尝试次数; 尝试++)
        {
            int 偏移X = (int)随机.NextIntRange(-最大半径, 最大半径);
            int 偏移Y = (int)随机.NextIntRange(-最大半径, 最大半径);
            int 距离 = Math.Max(Math.Abs(偏移X), Math.Abs(偏移Y));
            if (距离 < 最小半径)
            {
                continue;
            }
            int 候选X = 中心X + 偏移X;
            int 候选Y = 中心Y + 偏移Y;
            if (尝试预留(占用, 地形, 通行, 候选X, 候选Y, 需要镜像, out 镜像X, out 镜像Y))
            {
                x = 候选X;
                y = 候选Y;
                return true;
            }
        }
        return 尝试备用资源点(
            随机, 占用, 地形, 通行, 中心X, 中心Y, 最小半径, 最大半径, 需要镜像,
            out x, out y, out 镜像X, out 镜像Y);
    }

    private bool 尝试备用资源点(
        SimRng 随机,
        HashSet<long> 占用,
        TerrainGrid 地形,
        NavGrid 通行,
        int 中心X,
        int 中心Y,
        int 最小半径,
        int 最大半径,
        bool 需要镜像,
        out int x,
        out int y,
        out int 镜像X,
        out int 镜像Y)
    {
        int 偏移 = (int)随机.NextIntRange(0, 宽 * 高 - 1);
        for (int 步 = 0; 步 < 宽 * 高; 步++)
        {
            int 格 = (偏移 + 步) % (宽 * 高);
            int 候选X = 格 % 宽;
            int 候选Y = 格 / 宽;
            int 距离 = Math.Max(Math.Abs(候选X - 中心X), Math.Abs(候选Y - 中心Y));
            if (距离 < 最小半径 || 距离 > 最大半径)
            {
                continue;
            }
            if (尝试预留(占用, 地形, 通行, 候选X, 候选Y, 需要镜像, out 镜像X, out 镜像Y))
            {
                x = 候选X;
                y = 候选Y;
                return true;
            }
        }
        x = 0;
        y = 0;
        镜像X = 0;
        镜像Y = 0;
        return false;
    }

    protected bool 尝试预留(
        HashSet<long> 占用, TerrainGrid 地形, NavGrid 通行, int x, int y, bool 需要镜像,
        out int 镜像X, out int 镜像Y)
    {
        镜像X = 宽 - 1 - x;
        镜像Y = y;
        if (!可放置(占用, 地形, 通行, x, y))
        {
            return false;
        }
        if (需要镜像 && !可放置(占用, 地形, 通行, 镜像X, 镜像Y))
        {
            return false;
        }
        占用.Add(单元格键(x, y));
        占用.Add(单元格键(镜像X, 镜像Y));
        return true;
    }

    protected bool 可放置(HashSet<long> 占用, TerrainGrid 地形, NavGrid 通行, int x, int y)
    {
        if (x < 1 || y < 1 || x >= 宽 - 1 || y >= 高 - 1)
        {
            return false;
        }
        byte 类型 = 地形.TypeAt(x, y);
        if (类型 == TerrainGrid.TypeWater || 类型 == TerrainGrid.TypeCliff)
        {
            return false;
        }
        if (通行.IsTerrainBlocked(x, y) || 通行.IsBuildingBlocked(x, y))
        {
            return false;
        }
        return !占用.Contains(单元格键(x, y));
    }

    protected void 同步通行(TerrainGrid 地形, NavGrid 通行)
    {
        for (int y = 0; y < 高; y++)
        {
            for (int x = 0; x < 宽; x++)
            {
                byte 类型 = 地形.TypeAt(x, y);
                if (类型 == TerrainGrid.TypeWater || 类型 == TerrainGrid.TypeCliff)
                {
                    通行.SetBlocked(x, y, true);
                }
            }
        }
    }

    protected static long 单元格键(int x, int y) => ((long)x << 32) ^ (y & 0xFFFF_FFFFL);

    protected static bool 紧邻出生点(List<PlayerStart> 出生点, int x, int y, int 半径)
    {
        int 中心偏移 = 城镇中心边长 / 2;
        foreach (PlayerStart 起点 in 出生点)
        {
            int 距离 = Math.Max(
                Math.Abs(x - (起点.X + 中心偏移)), Math.Abs(y - (起点.Y + 中心偏移)));
            if (距离 <= 半径)
            {
                return true;
            }
        }
        return false;
    }
}

/// <summary>
/// 黑森林（Black Forest）：草原上一条贯穿地图的茂密森林带把双方隔开，仅留若干狭窄通道；
/// 起始点周围木材成片，配合森林带形成「木材极富、扩张受限」的战术特征。同种子逐格一致。
/// </summary>
public sealed class 黑森林地图生成器 : 镜像陆地地图生成基类
{
    private static readonly (long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径)[] 资源簇 =
    {
        (ResourceSubtype.Tree, GameSim.ResourceWood, 18, 120, 6, 16),
        (ResourceSubtype.BerryBush, GameSim.ResourceFood, 4, 125, 4, 10),
        (ResourceSubtype.GoldMine, GameSim.ResourceGold, 3, 800, 6, 13),
        (ResourceSubtype.StoneMine, GameSim.ResourceStone, 2, 350, 6, 13),
    };

    private static readonly (long 物种, int 数量, int 最小半径, int 最大半径)[] 动物簇 =
    {
        (AnimalSpecies.Sheep, 4, 4, 7),
        (AnimalSpecies.Deer, 2, 8, 12),
        (AnimalSpecies.Boar, 1, 7, 11),
        (AnimalSpecies.Wolf, 2, 12, 18),
    };

    public 黑森林地图生成器(int 宽 = 默认宽度, int 高 = 默认高度) : base(宽, 高)
    {
    }

    public override MapType Type => MapType.黑森林;

    protected override string 地图名 => "black_forest";

    protected override (long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径)[] 起始资源簇 => 资源簇;

    protected override (long 物种, int 数量, int 最小半径, int 最大半径)[] 起始动物簇 => 动物簇;

    protected override long 混合种子(long seed) => seed ^ 0x1F2E3D4C5B6A7988L;

    protected override void 布置地图资源(
        List<ResourcePoint> 资源, List<AnimalSpawn> 动物, HashSet<long> 占用,
        TerrainGrid 地形, NavGrid 通行, SimRng 随机, List<PlayerStart> 出生点)
    {
        int 森林左界 = 宽 * 2 / 5;
        int 中缝 = 宽 / 2;
        int 走廊间隔 = Math.Max(4, 高 / 8);
        int 走廊宽度 = Math.Max(1, 高 / 24);
        for (int y = 2; y < 高 - 2; y++)
        {
            if (y % 走廊间隔 < 走廊宽度)
            {
                continue;
            }
            for (int x = 森林左界; x < 中缝; x++)
            {
                if (((x + y) & 1) != 0)
                {
                    continue;
                }
                if (紧邻出生点(出生点, x, y, 5))
                {
                    continue;
                }
                if (!尝试预留(占用, 地形, 通行, x, y, true, out int 镜像X, out int 镜像Y))
                {
                    continue;
                }
                资源.Add(new ResourcePoint(GameSim.ResourceWood, x, y, 120, ResourceSubtype.Tree));
                资源.Add(new ResourcePoint(GameSim.ResourceWood, 镜像X, 镜像Y, 120, ResourceSubtype.Tree));
            }
        }
    }
}

/// <summary>
/// 竞技场（Arena）：四面由断崖围墙合拢成一座开阔竞技场，围墙只留四道窄门；
/// 中央金矿与石矿为双方争夺焦点，起始点沿中轴镜像，同种子逐格一致。
/// </summary>
public sealed class 竞技场地图生成器 : 镜像陆地地图生成基类
{
    private static readonly (long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径)[] 资源簇 =
    {
        (ResourceSubtype.Tree, GameSim.ResourceWood, 8, 100, 5, 14),
        (ResourceSubtype.BerryBush, GameSim.ResourceFood, 3, 125, 4, 10),
        (ResourceSubtype.GoldMine, GameSim.ResourceGold, 3, 700, 6, 13),
        (ResourceSubtype.StoneMine, GameSim.ResourceStone, 2, 350, 6, 13),
    };

    private static readonly (long 物种, int 数量, int 最小半径, int 最大半径)[] 动物簇 =
    {
        (AnimalSpecies.Sheep, 3, 4, 7),
        (AnimalSpecies.Deer, 1, 8, 12),
    };

    public 竞技场地图生成器(int 宽 = 默认宽度, int 高 = 默认高度) : base(宽, 高)
    {
    }

    public override MapType Type => MapType.竞技场;

    protected override string 地图名 => "arena";

    protected override (long 子类, long 类型, int 数量, long 储量, int 最小半径, int 最大半径)[] 起始资源簇 => 资源簇;

    protected override (long 物种, int 数量, int 最小半径, int 最大半径)[] 起始动物簇 => 动物簇;

    protected override long 混合种子(long seed) => seed ^ 0x6A09E667F3BCC909L;

    protected override void 绘制特殊地形(
        TerrainGrid 地形, NavGrid 通行, SimRng 随机, List<PlayerStart> 出生点)
    {
        int 内缩 = Math.Max(5, Math.Min(宽, 高) / 8);
        int 厚度 = 2;
        int 左 = 内缩;
        int 右 = 宽 - 1 - 内缩;
        int 上 = 内缩;
        int 下 = 高 - 1 - 内缩;
        int 门宽 = Math.Max(2, Math.Min(宽, 高) / 16);
        int 中缝X = 宽 / 2;
        int 中缝Y = 高 / 2;
        for (int x = 左; x <= 右; x++)
        {
            if (Math.Abs(x - 中缝X) < 门宽 / 2)
            {
                continue;
            }
            for (int 层 = 0; 层 < 厚度; 层++)
            {
                设墙(地形, 通行, x, 上 + 层);
                设墙(地形, 通行, x, 下 - 层);
            }
        }
        for (int y = 上; y <= 下; y++)
        {
            if (Math.Abs(y - 中缝Y) < 门宽 / 2)
            {
                continue;
            }
            for (int 层 = 0; 层 < 厚度; 层++)
            {
                设墙(地形, 通行, 左 + 层, y);
                设墙(地形, 通行, 右 - 层, y);
            }
        }
    }

    protected override void 布置地图资源(
        List<ResourcePoint> 资源, List<AnimalSpawn> 动物, HashSet<long> 占用,
        TerrainGrid 地形, NavGrid 通行, SimRng 随机, List<PlayerStart> 出生点)
    {
        int 中心X = 宽 / 2;
        int 中心Y = 高 / 2;
        for (int 索引 = 0; 索引 < 3; 索引++)
        {
            if (尝试放置资源点(随机, 占用, 地形, 通行, 中心X, 中心Y, 2, 6, true,
                out int x, out int y, out int 镜像X, out int 镜像Y))
            {
                资源.Add(new ResourcePoint(GameSim.ResourceGold, x, y, 1000, ResourceSubtype.GoldMine));
                资源.Add(new ResourcePoint(GameSim.ResourceGold, 镜像X, 镜像Y, 1000, ResourceSubtype.GoldMine));
            }
        }
        for (int 索引 = 0; 索引 < 2; 索引++)
        {
            if (尝试放置资源点(随机, 占用, 地形, 通行, 中心X, 中心Y, 3, 7, true,
                out int x, out int y, out int 镜像X, out int 镜像Y))
            {
                资源.Add(new ResourcePoint(GameSim.ResourceStone, x, y, 450, ResourceSubtype.StoneMine));
                资源.Add(new ResourcePoint(GameSim.ResourceStone, 镜像X, 镜像Y, 450, ResourceSubtype.StoneMine));
            }
        }
    }

    private static void 设墙(TerrainGrid 地形, NavGrid 通行, int x, int y)
    {
        if (!地形.InBounds(x, y))
        {
            return;
        }
        地形.Set(x, y, TerrainGrid.TypeCliff, 4);
        通行.SetBlocked(x, y, true);
    }
}
