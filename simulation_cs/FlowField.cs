namespace AoeSim;

public readonly struct GridDirection
{
    public readonly int X;
    public readonly int Y;

    public GridDirection(int x, int y)
    {
        X = x;
        Y = y;
    }

    public static GridDirection Zero => new(0, 0);

    public bool IsZero => X == 0 && Y == 0;
}

public sealed class FlowField
{
    private static readonly int[,] NeighborsOffsets =
    {
        { 1, 0 },
        { -1, 0 },
        { 0, 1 },
        { 0, -1 },
        { 1, 1 },
        { 1, -1 },
        { -1, 1 },
        { -1, -1 },
    };

    private const int OrthogonalCost = 1000;
    private const int DiagonalCost = 1414;

    /// <summary>
    /// 桶队列的桶数取「最大单步代价 + 1」：边权只有 1000/1414，环形桶保证按距离单调出队，
    /// 出队时父格已定值，方向可在同一次遍历里结算，省掉第二遍全图扫描。
    /// </summary>
    private const int BucketCount = DiagonalCost + 1;

    /// <summary>
    /// 方向每格只需 -1..1 两个分量，9 种取值，压进单个字节即可：编码 = (dy+1)*3 + (dx+1)。
    /// 这样每张流场从「代价 int + 两张方向 int」三张整图降到「代价 int + 方向 byte」约 5/12 的常驻体积，
    /// 最大 256×256 地图单张由约 768KB 降到约 320KB。代价仍需 int（累计路径代价可远超 255）。
    /// </summary>
    private const int 方向值数 = 3;
    private const byte 零方向编码 = 4;
    private readonly byte[] _方向编码;

    /// <summary>每格常驻字节：代价一个 int(4) + 方向一个 byte(1)。</summary>
    public const int 每格常驻字节 = sizeof(int) + sizeof(byte);

    /// <summary>单张流场除数组外的对象与数组头开销估算，用于缓存的内存预算换算。</summary>
    private const int 对象开销字节 = 128;

    /// <summary>按地图尺寸估算单张流场常驻字节（代价数组 + 方向编码数组 + 对象头）。</summary>
    public static long 估算常驻字节(int width, int height) =>
        (long)width * height * 每格常驻字节 + 对象开销字节;

    public int Width { get; }
    public int Height { get; }
    public int GoalX { get; private set; }
    public int GoalY { get; private set; }
    public int[] Cost { get; }

    /// <summary>本张流场的常驻字节估算（代价数组 + 方向编码数组 + 对象头），供内存预算与回归测试使用。</summary>
    public long 常驻字节数 => 估算常驻字节(Width, Height);

    private TerrainGrid? _terrain;
    private long _domain;
    private long _观察者;
    private TeamAlliance? _外交;
    private 通行性缓存? _通行性缓存;

    // 桶队列的暂存区按线程复用（仿真单线程、Compute 不可重入），
    // 避免每张流场再额外分配三张 W×H 数组；线程隔离保证多仿真线程互不干扰。
    // ThreadStatic 的字段初始值只在首个线程生效，其它线程为 null，由 EnsureScratch 兜底分配。
    [System.ThreadStatic] private static int[] _bucketHeads = System.Array.Empty<int>();
    [System.ThreadStatic] private static int[] _bucketPrev = System.Array.Empty<int>();
    [System.ThreadStatic] private static int[] _bucketNext = System.Array.Empty<int>();
    [System.ThreadStatic] private static int[] _bucketOf = System.Array.Empty<int>();

    public FlowField(
        NavGrid grid, TerrainGrid? terrain = null, long domain = MovementDomain.Land,
        通行性缓存? 通行性缓存 = null)
    {
        Width = grid.Width;
        Height = grid.Height;
        _terrain = terrain;
        _domain = domain;
        _通行性缓存 = 通行性缓存;
        Cost = new int[Width * Height];
        _方向编码 = new byte[Width * Height];
        System.Array.Fill(Cost, -1);
        // 未计算格保持零方向，与旧实现两张方向 int 数组默认 0 的读取语义一致。
        System.Array.Fill(_方向编码, 零方向编码);
    }

    private static byte 编码方向(int offsetX, int offsetY) =>
        (byte)(((offsetY + 1) * 方向值数) + (offsetX + 1));

    private static GridDirection 解码方向(byte 编码) =>
        new((编码 % 方向值数) - 1, (编码 / 方向值数) - 1);

    /// <summary>从对象池取出后重设通行域、观察玩家与外交关系表，复用已分配的数组。</summary>
    internal void Reconfigure(
        TerrainGrid? terrain, long domain, long 观察者, TeamAlliance? 外交, 通行性缓存? 通行性缓存)
    {
        _terrain = terrain;
        _domain = domain;
        _观察者 = 观察者;
        _外交 = 外交;
        _通行性缓存 = 通行性缓存;
    }

    private bool Passable(NavGrid grid, int x, int y) =>
        _通行性缓存 != null
            ? _通行性缓存.可通行(grid, _terrain, x, y, _domain, _观察者, _外交)
            : Traversal.CellPassable(grid, _terrain, x, y, _domain, _观察者, _外交);

    public bool Compute(NavGrid grid, int targetX, int targetY)
    {
        GoalX = targetX;
        GoalY = targetY;
        // 只重置代价：未可达格 Cost 恒为 -1，外部（MovementSystem、流场缓存）只在 Cost 可达时读方向，
        // 而每个可达非目标格都会在 ResolveDirection 里重写方向编码，故方向数组无需整图清零。
        System.Array.Fill(Cost, -1);
        if (!Passable(grid, targetX, targetY))
        {
            return false;
        }
        EnsureScratch();
        int cellCount = Width * Height;
        System.Array.Fill(_bucketOf, -1, 0, cellCount);
        System.Array.Fill(_bucketHeads, -1, 0, BucketCount);

        int start = grid.Index(targetX, targetY);
        Cost[start] = 0;
        EnqueueCell(start, 0);
        int queued = 1;
        int currentDist = 0;
        while (queued > 0)
        {
            int cell = _bucketHeads[currentDist % BucketCount];
            if (cell == -1)
            {
                currentDist += 1;
                continue;
            }
            RemoveCell(cell);
            queued -= 1;
            if (currentDist > Cost[cell])
            {
                continue;
            }
            // 当前格代价已定；父格代价严格更小、必然已出队，方向在此一次算完。
            if (currentDist > 0)
            {
                ResolveDirection(grid, cell);
            }
            int currentX = cell % Width;
            int currentY = cell / Width;
            for (int neighborIndex = 0; neighborIndex < NeighborsOffsets.GetLength(0); neighborIndex++)
            {
                int offsetX = NeighborsOffsets[neighborIndex, 0];
                int offsetY = NeighborsOffsets[neighborIndex, 1];
                int neighborX = currentX + offsetX;
                int neighborY = currentY + offsetY;
                if (!Passable(grid, neighborX, neighborY))
                {
                    continue;
                }
                bool diagonal = offsetX != 0 && offsetY != 0;
                if (diagonal)
                {
                    if (!Passable(grid, currentX + offsetX, currentY)
                        || !Passable(grid, currentX, currentY + offsetY))
                    {
                        continue;
                    }
                }
                if (_terrain != null && !_terrain.CanTraverse(currentX, currentY, neighborX, neighborY, _domain))
                {
                    continue;
                }
                int neighbor = grid.Index(neighborX, neighborY);
                int nextCost = currentDist + (diagonal ? DiagonalCost : OrthogonalCost);
                if (Cost[neighbor] != -1 && nextCost >= Cost[neighbor])
                {
                    continue;
                }
                Cost[neighbor] = nextCost;
                if (EnqueueCell(neighbor, nextCost))
                {
                    queued += 1;
                }
            }
        }
        return true;
    }

    /// <summary>
    /// 读取某格的指向下一格方向。契约：仅在 <see cref="CostAt"/> 可达（&gt;= 0）时其结果有意义；
    /// 方向数组不再整图清零，未可达格保留上一次重算的旧值，不得读取。
    /// </summary>
    public GridDirection DirectionAt(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return GridDirection.Zero;
        }
        int index = y * Width + x;
        return 解码方向(_方向编码[index]);
    }

    public int CostAt(int x, int y)
    {
        if (x < 0 || y < 0 || x >= Width || y >= Height)
        {
            return -1;
        }
        return Cost[y * Width + x];
    }

    public bool Reachable(int x, int y) => CostAt(x, y) >= 0;

    /// <summary>
    /// 与旧 BuildDirections 完全一致的父格选择：按固定邻居顺序取代价严格更小的最小者。
    /// 被选父格代价小于当前格，故调用时其 Cost 已是最终值。
    /// </summary>
    private void ResolveDirection(NavGrid grid, int index)
    {
        int x = index % Width;
        int y = index / Width;
        int bestCost = Cost[index];
        int bestOffsetX = 0;
        int bestOffsetY = 0;
        for (int neighborIndex = 0; neighborIndex < NeighborsOffsets.GetLength(0); neighborIndex++)
        {
            int offsetX = NeighborsOffsets[neighborIndex, 0];
            int offsetY = NeighborsOffsets[neighborIndex, 1];
            int neighborX = x + offsetX;
            int neighborY = y + offsetY;
            if (neighborX < 0 || neighborY < 0 || neighborX >= Width || neighborY >= Height)
            {
                continue;
            }
            if (offsetX != 0 && offsetY != 0)
            {
                if (!Passable(grid, x + offsetX, y) || !Passable(grid, x, y + offsetY))
                {
                    continue;
                }
            }
            if (_terrain != null && !_terrain.CanTraverse(x, y, neighborX, neighborY, _domain))
            {
                continue;
            }
            int neighborCost = Cost[neighborY * Width + neighborX];
            if (neighborCost < 0 || neighborCost >= bestCost)
            {
                continue;
            }
            bestCost = neighborCost;
            bestOffsetX = offsetX;
            bestOffsetY = offsetY;
        }
        _方向编码[index] = 编码方向(bestOffsetX, bestOffsetY);
    }

    private void EnsureScratch()
    {
        int cellCount = Width * Height;
        if (_bucketHeads == null || _bucketHeads.Length < BucketCount)
        {
            _bucketHeads = new int[BucketCount];
        }
        if (_bucketPrev == null || _bucketPrev.Length < cellCount
            || _bucketNext == null || _bucketNext.Length < cellCount
            || _bucketOf == null || _bucketOf.Length < cellCount)
        {
            _bucketPrev = new int[cellCount];
            _bucketNext = new int[cellCount];
            _bucketOf = new int[cellCount];
        }
    }

    /// <summary>入桶；若该格已在桶中（距离被改进）先摘除再按新距离重插。返回是否为新入队。</summary>
    private static bool EnqueueCell(int cell, int distance)
    {
        bool alreadyQueued = _bucketOf[cell] != -1;
        if (alreadyQueued)
        {
            RemoveCell(cell);
        }
        int bucket = distance % BucketCount;
        int head = _bucketHeads[bucket];
        _bucketPrev[cell] = -1;
        _bucketNext[cell] = head;
        if (head != -1)
        {
            _bucketPrev[head] = cell;
        }
        _bucketHeads[bucket] = cell;
        _bucketOf[cell] = bucket;
        return !alreadyQueued;
    }

    private static void RemoveCell(int cell)
    {
        int bucket = _bucketOf[cell];
        int prev = _bucketPrev[cell];
        int next = _bucketNext[cell];
        if (prev != -1)
        {
            _bucketNext[prev] = next;
        }
        else
        {
            _bucketHeads[bucket] = next;
        }
        if (next != -1)
        {
            _bucketPrev[next] = prev;
        }
        _bucketOf[cell] = -1;
    }
}
