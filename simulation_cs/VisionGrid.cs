using System;

namespace AoeSim;

/// <summary>按玩家的可视性网格：未探索 / 已探索 / 当前可见。全程定点，确定性。</summary>
public sealed class VisionGrid
{
    public const byte StateUnexplored = 0;
    public const byte StateExplored = 1;
    public const byte StateVisible = 2;

    public int Width { get; }
    public int Height { get; }

    /// <summary>
    /// 可视状态每次实际变化时递增。快照据此判断本观察者的视野位图是否需要重新生成与下发，
    /// 未变化时完全跳过逐格拷贝。
    /// </summary>
    public long 版本 { get; private set; }

    private static long _下一个实例编号;

    /// <summary>本视野网格的实例编号：不同观察者各自持有不同网格，版本号需带实例标识才能区分。</summary>
    private long 实例编号 { get; } = System.Threading.Interlocked.Increment(ref _下一个实例编号);

    /// <summary>供快照与表现层判断视野是否变化：同一网格随版本递增，不同网格互不相同。</summary>
    public long 快照版本 => (实例编号 << 32) ^ 版本;

    private byte[]? _缓存状态;
    private long _缓存版本 = -1;

    private readonly byte[] _visible;
    private readonly byte[] _explored;

    /// <summary>
    /// 每格被多少个实体视野覆盖。静止实体只需在移动/死亡时增减计数，避免每 tick 全量重算；
    /// 可见与否由计数是否大于 0 决定，因此多个实体重叠覆盖同一格时互不误删。
    /// </summary>
    private readonly int[] _coverage;

    public VisionGrid(int width, int height)
    {
        Width = width;
        Height = height;
        _visible = new byte[width * height];
        _explored = new byte[width * height];
        _coverage = new int[width * height];
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public int Index(int x, int y) => y * Width + x;

    /// <summary>清空可见层与覆盖计数。只在读档或首帧重建时使用一次，代价与整图成正比。</summary>
    public void ClearVisible()
    {
        Array.Clear(_visible, 0, _visible.Length);
        Array.Clear(_coverage, 0, _coverage.Length);
        版本 += 1;
    }

    public bool IsExplored(int x, int y) => InBounds(x, y) && _explored[Index(x, y)] == 1;

    public bool VisibleAt(int x, int y) => InBounds(x, y) && _visible[Index(x, y)] == 1;

    public byte StateAt(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return StateUnexplored;
        }
        int cell = Index(x, y);
        if (_visible[cell] == 1)
        {
            return StateVisible;
        }
        if (_explored[cell] == 1)
        {
            return StateExplored;
        }
        return StateUnexplored;
    }

    /// <summary>
    /// 把圆内格子下标写入调用方缓冲，返回有效个数；缓冲不足时按需扩容后由 ref 参数带回。
    /// 供视野系统为实体缓存覆盖格子列表，移动时再按差集增删，避免每 tick 重复计算整圆。
    /// </summary>
    public int CollectCircleCells(long centerX, long centerY, long radius, ref int[] buffer)
    {
        if (radius <= 0 || Width == 0 || Height == 0)
        {
            return 0;
        }
        long radiusSquared = Fixed.Mul(radius, radius);
        int minX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerX, radius)), 0, Width - 1);
        int maxX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerX, radius)), 0, Width - 1);
        int minY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerY, radius)), 0, Height - 1);
        int maxY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerY, radius)), 0, Height - 1);
        int capacity = (maxX - minX + 1) * (maxY - minY + 1);
        if (buffer.Length < capacity)
        {
            buffer = new int[Math.Max(capacity, buffer.Length == 0 ? 16 : buffer.Length * 2)];
        }
        int count = 0;
        for (int tileY = minY; tileY <= maxY; tileY++)
        {
            for (int tileX = minX; tileX <= maxX; tileX++)
            {
                long deltaX = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileX), Fixed.Half), centerX);
                long deltaY = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileY), Fixed.Half), centerY);
                long distance = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
                if (distance > radiusSquared)
                {
                    continue;
                }
                buffer[count++] = Index(tileX, tileY);
            }
        }
        return count;
    }

    /// <summary>把一组格子的覆盖计数加一，首次覆盖时点亮可见层，并永久记为已探索。</summary>
    public void AddCoverage(int[] cells, int count)
    {
        bool 已变化 = false;
        for (int index = 0; index < count; index++)
        {
            int cell = cells[index];
            if (_explored[cell] == 0)
            {
                _explored[cell] = 1;
                已变化 = true;
            }
            if (_coverage[cell]++ == 0)
            {
                _visible[cell] = 1;
                已变化 = true;
            }
        }
        if (已变化)
        {
            版本 += 1;
        }
    }

    /// <summary>把一组格子的覆盖计数减一，归零时熄灭可见层；已探索记录保留。</summary>
    public void RemoveCoverage(int[] cells, int count)
    {
        bool 已变化 = false;
        for (int index = 0; index < count; index++)
        {
            int cell = cells[index];
            if (_coverage[cell] > 0 && --_coverage[cell] == 0)
            {
                _visible[cell] = 0;
                已变化 = true;
            }
        }
        if (已变化)
        {
            版本 += 1;
        }
    }

    /// <summary>
    /// 手动揭示圆形范围（预览/截图用）：直接点亮可见层与已探索层，不参与实体覆盖计数。
    /// </summary>
    public void RevealCircle(long centerX, long centerY, long radius)
    {
        if (radius <= 0 || Width == 0 || Height == 0)
        {
            return;
        }
        long radiusSquared = Fixed.Mul(radius, radius);
        int minX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerX, radius)), 0, Width - 1);
        int maxX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerX, radius)), 0, Width - 1);
        int minY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerY, radius)), 0, Height - 1);
        int maxY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerY, radius)), 0, Height - 1);
        for (int tileY = minY; tileY <= maxY; tileY++)
        {
            for (int tileX = minX; tileX <= maxX; tileX++)
            {
                long deltaX = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileX), Fixed.Half), centerX);
                long deltaY = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileY), Fixed.Half), centerY);
                long distance = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
                if (distance > radiusSquared)
                {
                    continue;
                }
                int cell = Index(tileX, tileY);
                _explored[cell] = 1;
                _visible[cell] = 1;
            }
        }
        版本 += 1;
    }

    /// <summary>「全部可见」档位：整张地图标记为可见与已探索。</summary>
    public void RevealAll()
    {
        bool 已变化 = false;
        for (int cell = 0; cell < _visible.Length; cell++)
        {
            if (_explored[cell] == 0 || _visible[cell] == 0)
            {
                已变化 = true;
            }
            _explored[cell] = 1;
            _visible[cell] = 1;
        }
        if (已变化)
        {
            版本 += 1;
        }
    }

    /// <summary>「已探索」档位：整张地图标记为已探索，但当前可见仍由实体视野决定。</summary>
    public void ExploreAll()
    {
        bool 已变化 = false;
        for (int cell = 0; cell < _explored.Length; cell++)
        {
            if (_explored[cell] == 0)
            {
                已变化 = true;
            }
            _explored[cell] = 1;
        }
        if (已变化)
        {
            版本 += 1;
        }
    }

    /// <summary>读档专用：按存档里的可视状态位图恢复可见层与已探索层，覆盖计数清零待首帧重建。</summary>
    public void LoadStates(byte[] states)
    {
        Array.Clear(_coverage, 0, _coverage.Length);
        int count = Math.Min(states.Length, _visible.Length);
        for (int cell = 0; cell < count; cell++)
        {
            byte state = states[cell];
            _visible[cell] = state == StateVisible ? (byte)1 : (byte)0;
            _explored[cell] = state != StateUnexplored ? (byte)1 : (byte)0;
        }
        版本 += 1;
    }

    public byte[] States()
    {
        var states = new byte[Width * Height];
        填充状态(states);
        return states;
    }

    /// <summary>
    /// 按当前版本缓存的视野位图：版本未变时直接返回同一缓冲，不再逐格重建；
    /// 版本变化时新建数组，避免覆盖旧快照仍引用着的位图。调用方不得修改返回数组。
    /// </summary>
    public byte[] CachedStates()
    {
        if (_缓存状态 == null || _缓存版本 != 版本)
        {
            var states = new byte[Width * Height];
            填充状态(states);
            _缓存状态 = states;
            _缓存版本 = 版本;
        }
        return _缓存状态;
    }

    private void 填充状态(byte[] states)
    {
        for (int cell = 0; cell < states.Length; cell++)
        {
            if (_visible[cell] == 1)
            {
                states[cell] = StateVisible;
            }
            else if (_explored[cell] == 1)
            {
                states[cell] = StateExplored;
            }
        }
    }

    public long Checksum()
    {
        long hash = SimWorld.FnvOffset;
        foreach (byte value in _visible)
        {
            hash = ((hash ^ value) * SimWorld.FnvPrime) & SimWorld.Mask32;
        }
        foreach (byte value in _explored)
        {
            hash = ((hash ^ value) * SimWorld.FnvPrime) & SimWorld.Mask32;
        }
        return hash;
    }
}
