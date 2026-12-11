namespace AoeSim;

/// <summary>
/// 单 tick 内的通行性记忆：按「格索引 + 通行域 + 观察者」做一次 <see cref="Traversal.CellPassable"/> 判定后复用，
/// 免去同 tick 内多张流场、多个移动单位对同一批格子重复走 NavGrid/地形/资源层。
/// 标记随 tick 递增失效；建筑落位、城门开合、资源耗尽等 mutation 点显式 <see cref="失效"/> 后立刻生效。
/// 由 <see cref="GameSim"/> 持有一份，供 <see cref="MovementSystem"/> 与 <see cref="FlowField"/> 共用。
/// </summary>
public sealed class 通行性缓存
{
    private bool[] _陆地可通行 = System.Array.Empty<bool>();
    private bool[] _水面可通行 = System.Array.Empty<bool>();
    private int[] _陆地标记 = System.Array.Empty<int>();
    private int[] _水面标记 = System.Array.Empty<int>();
    private long[] _陆地视图 = System.Array.Empty<long>();
    private long[] _水面视图 = System.Array.Empty<long>();
    private int _当前标记;

    /// <summary>累计实际走 <see cref="Traversal.CellPassable"/> 的判定次数，供性能回归断言缓存命中效果。</summary>
    public long 判定次数 { get; private set; }

    /// <summary>推进到新一 tick：旧标记全部作废，跨 tick 不复用。</summary>
    public void 开始Tick()
    {
        _当前标记 += 1;
        if (_当前标记 != int.MaxValue)
        {
            return;
        }
        System.Array.Clear(_陆地标记);
        System.Array.Clear(_水面标记);
        _当前标记 = 1;
    }

    /// <summary>通行性发生 mutation 时立刻失效，保证建筑落位/城门开合后本 tick 剩余计算按新状态。</summary>
    public void 失效() => 开始Tick();

    public bool 可通行(
        NavGrid grid, TerrainGrid? terrain, int x, int y, long domain, long 观察者, TeamAlliance? 外交)
    {
        if (!grid.InBounds(x, y))
        {
            return false;
        }
        int 格数 = grid.Width * grid.Height;
        int 索引 = (y * grid.Width) + x;
        if (domain == MovementDomain.Water)
        {
            确保容量(格数);
            if (_水面标记[索引] == _当前标记 && _水面视图[索引] == 观察者)
            {
                return _水面可通行[索引];
            }
            bool 值 = Traversal.CellPassable(grid, terrain, x, y, domain, 观察者, 外交);
            判定次数 += 1;
            _水面标记[索引] = _当前标记;
            _水面视图[索引] = 观察者;
            _水面可通行[索引] = 值;
            return 值;
        }
        确保容量(格数);
        if (_陆地标记[索引] == _当前标记 && _陆地视图[索引] == 观察者)
        {
            return _陆地可通行[索引];
        }
        bool 陆地值 = Traversal.CellPassable(grid, terrain, x, y, domain, 观察者, 外交);
        判定次数 += 1;
        _陆地标记[索引] = _当前标记;
        _陆地视图[索引] = 观察者;
        _陆地可通行[索引] = 陆地值;
        return 陆地值;
    }

    private void 确保容量(int 格数)
    {
        if (_陆地标记.Length >= 格数)
        {
            return;
        }
        _陆地可通行 = new bool[格数];
        _水面可通行 = new bool[格数];
        _陆地标记 = new int[格数];
        _水面标记 = new int[格数];
        _陆地视图 = new long[格数];
        _水面视图 = new long[格数];
        // 新数组标记为 0，token 必须避开 0，否则首查会误命中「未计算」的默认假值。
        _当前标记 = 1;
    }
}
