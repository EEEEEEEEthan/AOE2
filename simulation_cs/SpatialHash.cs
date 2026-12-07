using System.Collections.Generic;

namespace AoeSim;

public sealed class SpatialHash
{
    public long CellSize { get; }
    private readonly Dictionary<long, List<long>> _buckets = new();
    private readonly Dictionary<long, long> _entityBucket = new();
    private readonly Dictionary<long, int> _entityIndex = new();

    /// <summary>最近一次 <see cref="Sync"/> 实际处理的脏实体数，供增量维护的回归测试断言。</summary>
    public int LastSyncedEntities { get; private set; }

    /// <summary>累计半径查询次数，供索敌节流的回归测试断言。</summary>
    public long RadiusQueryCount { get; private set; }

    public void ResetRadiusQueryCount() => RadiusQueryCount = 0;

    public SpatialHash(int cellTiles = 4)
    {
        CellSize = cellTiles * Fixed.Scale;
    }

    public void Clear()
    {
        _buckets.Clear();
        _entityBucket.Clear();
        _entityIndex.Clear();
    }

    public void Insert(long id, long xFixed, long yFixed)
    {
        long key = Key(Coordinate(xFixed), Coordinate(yFixed));
        if (!_buckets.TryGetValue(key, out List<long>? bucket))
        {
            bucket = new List<long>();
            _buckets[key] = bucket;
        }
        _entityIndex[id] = bucket.Count;
        bucket.Add(id);
        _entityBucket[id] = key;
    }

    /// <summary>增量同步：只对位置变化的实体做删旧桶/插新桶，静止实体不参与。</summary>
    public void Sync(SimWorld world)
    {
        System.ReadOnlySpan<long> dirty = world.SpatialDirtySorted();
        LastSyncedEntities = 0;
        for (int index = 0; index < dirty.Length; index++)
        {
            long id = dirty[index];
            Remove(id);
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Position))
            {
                continue;
            }
            Insert(
                id,
                world.GetValue(id, SimComponents.Position, SimComponents.X),
                world.GetValue(id, SimComponents.Position, SimComponents.Y));
            LastSyncedEntities += 1;
        }
    }

    /// <summary>
    /// 删除走「与桶尾交换再移除」，配合 <see cref="_entityIndex"/> 记录槽位，把单位挤在同一桶时的
    /// <c>List.Remove</c> 线性查找降为 O(1)；空桶随即整体移除，避免残留空列表。
    /// </summary>
    private void Remove(long id)
    {
        if (!_entityBucket.TryGetValue(id, out long key))
        {
            return;
        }
        _entityBucket.Remove(id);
        if (_buckets.TryGetValue(key, out List<long>? bucket)
            && _entityIndex.TryGetValue(id, out int index))
        {
            int lastIndex = bucket.Count - 1;
            if (index != lastIndex)
            {
                long moved = bucket[lastIndex];
                bucket[index] = moved;
                _entityIndex[moved] = index;
            }
            bucket.RemoveAt(lastIndex);
            if (bucket.Count == 0)
            {
                _buckets.Remove(key);
            }
        }
        _entityIndex.Remove(id);
    }

    public List<long> QueryRadius(long xFixed, long yFixed, long radiusFixed)
    {
        var result = new List<long>();
        QueryRadius(xFixed, yFixed, radiusFixed, result);
        return result;
    }

    /// <summary>把半径内候选写入调用方提供的复用缓冲（先清空），热路径用它消除每次分配。</summary>
    public void QueryRadius(long xFixed, long yFixed, long radiusFixed, List<long> result)
    {
        RadiusQueryCount += 1;
        result.Clear();
        if (radiusFixed < 0)
        {
            return;
        }
        long minX = Coordinate(xFixed - radiusFixed);
        long maxX = Coordinate(xFixed + radiusFixed);
        long minY = Coordinate(yFixed - radiusFixed);
        long maxY = Coordinate(yFixed + radiusFixed);
        for (long bucketY = minY; bucketY <= maxY; bucketY++)
        {
            for (long bucketX = minX; bucketX <= maxX; bucketX++)
            {
                if (!_buckets.TryGetValue(Key(bucketX, bucketY), out List<long>? bucket))
                {
                    continue;
                }
                result.AddRange(bucket);
            }
        }
    }

    private long Coordinate(long value)
    {
        long result = value / CellSize;
        if (value < 0 && value % CellSize != 0)
        {
            result -= 1;
        }
        return result;
    }

    private static long Key(long cellX, long cellY) => (cellX << 32) ^ (cellY & 0xFFFF_FFFFL);
}
