using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 圣物落点布置：常规对局每张地图按原作规则生成固定数量（标准 5 个）的圣物。
/// 2 人及以上沿地图中轴成对镜像，奇数数量时中央补一个争夺点；
/// 具体格子是否可用（陆地/水面、占位、连通性）由各生成器传入的判定负责，本类只做选点、镜像与间距控制。
/// 随机数由独立种子流提供，同种子逐格确定，且不扰动各生成器既有的资源/动物随机序列。
/// </summary>
internal static class 圣物落点布置
{
    /// <summary>常规对局每张地图生成的圣物数量，与原作一致。</summary>
    public const int 标准数量 = 5;

    /// <summary>各生成器混合随机种子时追加的圣物专用盐值，避免与资源随机流互相关联。</summary>
    public const long 圣物种子盐 = 0x3C6EF372FE94F82BL;

    private const int 尝试次数 = 600;
    private const int 圣物最小间距 = 3;
    private const int 出生点避让半径 = 7;

    /// <summary>
    /// 选取圣物落点。<paramref name="镜像"/> 为真时按左右中轴 (宽 - 1 - x, y) 成对投放；
    /// <paramref name="可用"/> 必须保证落点合法（地形、占位、玩家可达）且不含已占格。
    /// </summary>
    public static List<RelicSpawn> 生成(
        int 宽,
        int 高,
        SimRng 随机,
        int 数量,
        Func<int, int, bool> 可用,
        IReadOnlyList<PlayerStart> 出生点,
        bool 镜像)
    {
        var 结果 = new List<RelicSpawn>(数量);
        var 已占 = new HashSet<long>();
        int 中心X = 宽 / 2;
        int 中心Y = 高 / 2;

        if (数量 % 2 == 1
            && 尝试中央落点(宽, 高, 中心X, 中心Y, 可用, 出生点, out int 中央X, out int 中央Y))
        {
            结果.Add(new RelicSpawn(中央X, 中央Y));
            已占.Add(单元格键(中央X, 中央Y));
        }

        if (镜像)
        {
            int 对数 = (数量 - 结果.Count) / 2;
            for (int 对 = 0; 对 < 对数; 对++)
            {
                bool 成功 = false;
                for (int 尝试 = 0; 尝试 < 尝试次数 && !成功; 尝试++)
                {
                    int x = (int)随机.NextIntRange(1, 宽 - 2);
                    int y = (int)随机.NextIntRange(1, 高 - 2);
                    int 镜像X = 宽 - 1 - x;
                    if (镜像X == x || Math.Abs(镜像X - x) < 圣物最小间距)
                    {
                        continue;
                    }
                    if (!可接受(可用, 出生点, 已占, 结果, x, y)
                        || !可接受(可用, 出生点, 已占, 结果, 镜像X, y))
                    {
                        continue;
                    }
                    已占.Add(单元格键(x, y));
                    已占.Add(单元格键(镜像X, y));
                    结果.Add(new RelicSpawn(x, y));
                    结果.Add(new RelicSpawn(镜像X, y));
                    成功 = true;
                }
                if (!成功)
                {
                    break;
                }
            }
            return 结果;
        }

        for (int 尝试 = 0; 尝试 < 尝试次数 * 数量 && 结果.Count < 数量; 尝试++)
        {
            int x = (int)随机.NextIntRange(1, 宽 - 2);
            int y = (int)随机.NextIntRange(1, 高 - 2);
            if (!可接受(可用, 出生点, 已占, 结果, x, y))
            {
                continue;
            }
            已占.Add(单元格键(x, y));
            结果.Add(new RelicSpawn(x, y));
        }
        return 结果;
    }

    /// <summary>陆地地图的玩家可达格集合：从各玩家城镇中心所在格出发，沿未被阻断的陆地四邻扩散。</summary>
    public static bool[] 计算陆地可达(
        TerrainGrid 地形, NavGrid 通行, IReadOnlyList<PlayerStart> 出生点)
    {
        var 种子 = new List<(int X, int Y)>(出生点.Count);
        int 偏移 = MapStarts.TownCenterSize / 2;
        foreach (PlayerStart 起点 in 出生点)
        {
            种子.Add((起点.X + 偏移, 起点.Y + 偏移));
        }
        return 计算可达(地形, 通行, 种子, null);
    }

    /// <summary>指定区域内的连通块：从区域内第一处可通行格出发四邻扩散，用于群岛中性岛。</summary>
    public static bool[] 计算区域可达(
        TerrainGrid 地形, NavGrid 通行, Func<int, int, bool> 区域)
    {
        var 种子 = new List<(int X, int Y)>();
        for (int y = 0; y < 地形.Height && 种子.Count == 0; y++)
        {
            for (int x = 0; x < 地形.Width; x++)
            {
                if (区域(x, y) && !通行.IsBlocked(x, y))
                {
                    种子.Add((x, y));
                    break;
                }
            }
        }
        return 计算可达(地形, 通行, 种子, 区域);
    }

    private static bool[] 计算可达(
        TerrainGrid 地形,
        NavGrid 通行,
        List<(int X, int Y)> 种子,
        Func<int, int, bool>? 区域)
    {
        int 宽 = 地形.Width;
        int 高 = 地形.Height;
        var 可达 = new bool[宽 * 高];
        var 队列 = new Queue<int>();
        foreach ((int x, int y) in 种子)
        {
            if (x < 0 || y < 0 || x >= 宽 || y >= 高)
            {
                continue;
            }
            if (通行.IsBlocked(x, y))
            {
                continue;
            }
            int 索引 = y * 宽 + x;
            if (可达[索引])
            {
                continue;
            }
            可达[索引] = true;
            队列.Enqueue(索引);
        }
        int[] 横向 = { 1, -1, 0, 0 };
        int[] 纵向 = { 0, 0, 1, -1 };
        while (队列.Count > 0)
        {
            int 当前 = 队列.Dequeue();
            int 当前X = 当前 % 宽;
            int 当前Y = 当前 / 宽;
            for (int 方向 = 0; 方向 < 4; 方向++)
            {
                int 邻X = 当前X + 横向[方向];
                int 邻Y = 当前Y + 纵向[方向];
                if (邻X < 0 || 邻Y < 0 || 邻X >= 宽 || 邻Y >= 高)
                {
                    continue;
                }
                if (区域 != null && !区域(邻X, 邻Y))
                {
                    continue;
                }
                if (通行.IsBlocked(邻X, 邻Y))
                {
                    continue;
                }
                int 邻索引 = 邻Y * 宽 + 邻X;
                if (可达[邻索引])
                {
                    continue;
                }
                可达[邻索引] = true;
                队列.Enqueue(邻索引);
            }
        }
        return 可达;
    }

    private static bool 尝试中央落点(
        int 宽,
        int 高,
        int 中心X,
        int 中心Y,
        Func<int, int, bool> 可用,
        IReadOnlyList<PlayerStart> 出生点,
        out int x,
        out int y)
    {
        int 最大半径 = Math.Max(宽, 高);
        for (int 半径 = 0; 半径 <= 最大半径; 半径++)
        {
            for (int 偏移Y = -半径; 偏移Y <= 半径; 偏移Y++)
            {
                for (int 偏移X = -半径; 偏移X <= 半径; 偏移X++)
                {
                    if (Math.Max(Math.Abs(偏移X), Math.Abs(偏移Y)) != 半径)
                    {
                        continue;
                    }
                    int 候选X = 中心X + 偏移X;
                    int 候选Y = 中心Y + 偏移Y;
                    if (候选X < 1 || 候选Y < 1 || 候选X >= 宽 - 1 || 候选Y >= 高 - 1)
                    {
                        continue;
                    }
                    if (距出生点过近(出生点, 候选X, 候选Y) || !可用(候选X, 候选Y))
                    {
                        continue;
                    }
                    x = 候选X;
                    y = 候选Y;
                    return true;
                }
            }
        }
        x = 0;
        y = 0;
        return false;
    }

    private static bool 可接受(
        Func<int, int, bool> 可用,
        IReadOnlyList<PlayerStart> 出生点,
        HashSet<long> 已占,
        List<RelicSpawn> 已放,
        int x,
        int y)
    {
        if (已占.Contains(单元格键(x, y)) || !可用(x, y) || 距出生点过近(出生点, x, y))
        {
            return false;
        }
        foreach (RelicSpawn 圣物 in 已放)
        {
            if (Math.Max(Math.Abs(圣物.X - x), Math.Abs(圣物.Y - y)) < 圣物最小间距)
            {
                return false;
            }
        }
        return true;
    }

    private static bool 距出生点过近(IReadOnlyList<PlayerStart> 出生点, int x, int y)
    {
        int 偏移 = MapStarts.TownCenterSize / 2;
        foreach (PlayerStart 起点 in 出生点)
        {
            int 距离 = Math.Max(
                Math.Abs(x - (起点.X + 偏移)), Math.Abs(y - (起点.Y + 偏移)));
            if (距离 < 出生点避让半径)
            {
                return true;
            }
        }
        return false;
    }

    private static long 单元格键(int x, int y) => ((long)x << 32) ^ (y & 0xFFFF_FFFFL);
}
