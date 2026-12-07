using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 按目标格共享的有界 LRU 流场缓存。流场是派生数据、不进校验和，
/// 淘汰后重建结果完全一致；本类只负责缓存与淘汰，不参与模拟编排。
/// </summary>
internal sealed class FlowFieldCache
{
    private readonly NavGrid _grid;
    private readonly TerrainGrid _terrain;
    private readonly Dictionary<long, FlowField> _fields = new();
    private readonly Dictionary<long, LinkedListNode<long>> _fieldNodes = new();
    private readonly LinkedList<long> _fieldRecency = new();
    private readonly Stack<FlowField> _fieldPool = new();

    public FlowFieldCache(NavGrid grid, TerrainGrid terrain, int capacity)
    {
        if (capacity < 1)
        {
            throw new System.ArgumentOutOfRangeException(nameof(capacity));
        }
        _grid = grid;
        _terrain = terrain;
        Capacity = 计算容量(grid.Width, grid.Height, capacity);
    }

    /// <summary>
    /// 容量按地图面积与常驻内存预算动态收敛：请求的 128 只是上限，实际容量取
    /// 「内存预算 / 单张流场常驻字节」。小图单张小、容量仍可达上限；最大地图单张约 320KB，
    /// 容量被压到约 50，使总常驻内存稳定在预算内，而不再随固定 128 膨胀到上百 MB。
    /// 流场是可淘汰可重建的派生数据，缩容只影响重建频率，不影响路径结果。
    /// </summary>
    private static int 计算容量(int width, int height, int 请求容量)
    {
        long 单张字节 = FlowField.估算常驻字节(width, height);
        long 预算可容纳 = GameSim.DefaultFieldCacheMemoryBudget / 单张字节;
        long 容量 = System.Math.Min(请求容量, 预算可容纳);
        return (int)System.Math.Max(1, 容量);
    }

    public int Count => _fields.Count;

    public int Capacity { get; }

    /// <summary>累计按目标格取流场次数，不含淘汰/清空。</summary>
    public long LookupsTotal { get; private set; }

    /// <summary>累计直接命中的取用次数；命中率 = 命中 / 取用。</summary>
    public long HitsTotal { get; private set; }

    public double HitRate => LookupsTotal == 0 ? 0.0 : (double)HitsTotal / LookupsTotal;

    /// <summary>当前缓存条目占用的常驻字节估算，供内存上界回归测试断言。</summary>
    public long 估计常驻字节 => (long)Count * FlowField.估算常驻字节(_grid.Width, _grid.Height);

    /// <summary>本 tick 新建的流场数；每 tick 开始时由 <see cref="ResetTick"/> 清零，不进校验和。</summary>
    public int CreatedThisTick { get; private set; }

    public long CreatedTotal { get; private set; }

    public void ResetTick() => CreatedThisTick = 0;

    /// <summary>全表失效：用于「解除阻挡」等可能在任何位置开新路的变化，以及外部显式调用。</summary>
    public void Invalidate()
    {
        foreach (FlowField field in _fields.Values)
        {
            _fieldPool.Push(field);
        }
        _fields.Clear();
        _fieldNodes.Clear();
        _fieldRecency.Clear();
    }

    /// <summary>
    /// 新增阻挡（建筑落位/完工、城门关闭）时只作废受影响流场：
    /// 仅当矩形内存在对该目标格「可达」（旧代价 ≥ 0）的格子时该流场才可能变化；
    /// 原本不可达的格被封不会改变任何代价，可直接保留，避免建造高峰整表重建。
    /// </summary>
    public void InvalidateForBlockedRect(int originX, int originY, int width, int height)
    {
        if (_fields.Count == 0)
        {
            return;
        }
        List<long>? dirty = null;
        foreach (KeyValuePair<long, FlowField> entry in _fields)
        {
            if (FieldTouchesRect(entry.Value, originX, originY, width, height))
            {
                (dirty ??= new List<long>()).Add(entry.Key);
            }
        }
        if (dirty == null)
        {
            return;
        }
        foreach (long key in dirty)
        {
            RemoveField(key);
        }
    }

    private static bool FieldTouchesRect(FlowField field, int originX, int originY, int width, int height)
    {
        int minX = System.Math.Max(originX, 0);
        int minY = System.Math.Max(originY, 0);
        int maxX = System.Math.Min(originX + width, field.Width);
        int maxY = System.Math.Min(originY + height, field.Height);
        for (int y = minY; y < maxY; y++)
        {
            for (int x = minX; x < maxX; x++)
            {
                if (field.CostAt(x, y) >= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>
    /// 解除阻挡（建筑倒塌/拆除、开城门）只作废真正受影响的流场：阻挡被移除后格可达性只会变好，
    /// 新路径若要穿过该矩形，必须从矩形外侧某个「旧流场已可达」的邻格进入。因此只要矩形内有格
    /// 的八邻域存在可达格，或目标本身落在矩形内（原先被挡住的落点恢复可站），该流场才可能变化；
    /// 其余流场路径不变，直接保留，避免团战拆建筑时整表 BFS 重算。
    /// </summary>
    public void InvalidateForUnblockedRect(int originX, int originY, int width, int height)
    {
        if (_fields.Count == 0)
        {
            return;
        }
        List<long>? dirty = null;
        foreach (KeyValuePair<long, FlowField> entry in _fields)
        {
            if (FieldTouchesUnblockedRect(entry.Value, originX, originY, width, height))
            {
                (dirty ??= new List<long>()).Add(entry.Key);
            }
        }
        if (dirty == null)
        {
            return;
        }
        foreach (long key in dirty)
        {
            RemoveField(key);
        }
    }

    private static bool FieldTouchesUnblockedRect(FlowField field, int originX, int originY, int width, int height)
    {
        if (field.GoalX >= originX && field.GoalX < originX + width
            && field.GoalY >= originY && field.GoalY < originY + height)
        {
            return true;
        }
        int minX = System.Math.Max(originX, 0);
        int minY = System.Math.Max(originY, 0);
        int maxX = System.Math.Min(originX + width, field.Width);
        int maxY = System.Math.Min(originY + height, field.Height);
        for (int y = minY; y < maxY; y++)
        {
            for (int x = minX; x < maxX; x++)
            {
                if (HasReachableNeighbor(field, x, y))
                {
                    return true;
                }
            }
        }
        return false;
    }

    private static bool HasReachableNeighbor(FlowField field, int x, int y)
    {
        for (int offsetY = -1; offsetY <= 1; offsetY++)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                if (field.CostAt(x + offsetX, y + offsetY) >= 0)
                {
                    return true;
                }
            }
        }
        return false;
    }

    private void RemoveField(long key)
    {
        if (!_fields.Remove(key, out FlowField? field))
        {
            return;
        }
        if (_fieldNodes.Remove(key, out LinkedListNode<long>? node))
        {
            _fieldRecency.Remove(node);
        }
        _fieldPool.Push(field);
    }

    /// <summary>
    /// 按目标格共享有界 LRU 流场：编队或大规模移动必须让单位共享同一目标格的流场，
    /// 单位各自按所在格取方向，不能为分摊落点生成多张流场，否则一次移动会触发多张全图 BFS。
    /// </summary>
    public FlowField Get(int targetX, int targetY, long domain)
    {
        long key = ((long)targetX << 40) ^ ((long)targetY << 16) ^ (domain & 0xFFFFL);
        LookupsTotal += 1;
        if (_fields.TryGetValue(key, out FlowField? field))
        {
            HitsTotal += 1;
            LinkedListNode<long> node = _fieldNodes[key];
            _fieldRecency.Remove(node);
            _fieldRecency.AddLast(node);
            return field;
        }
        if (_fields.Count >= Capacity)
        {
            RemoveField(_fieldRecency.First!.Value);
        }
        field = _fieldPool.Count > 0 ? _fieldPool.Pop() : new FlowField(_grid, _terrain, domain);
        field.Reconfigure(_terrain, domain);
        field.Compute(_grid, targetX, targetY);
        _fields[key] = field;
        _fieldNodes[key] = _fieldRecency.AddLast(key);
        CreatedThisTick += 1;
        CreatedTotal += 1;
        return field;
    }
}
