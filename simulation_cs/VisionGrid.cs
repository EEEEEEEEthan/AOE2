using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>按玩家的可视性网格：未探索 / 已探索 / 当前可见。全程定点，确定性。</summary>
public sealed class VisionGrid
{
    public const byte StateUnexplored = 0;
    public const byte StateExplored = 1;
    public const byte StateVisible = 2;

    public int Width { get; }
    public int Height { get; }

    private readonly byte[] _visible;
    private readonly byte[] _explored;

    /// <summary>本 tick 处于可见状态的格子下标，供下一页差分清除，免去整图清零。</summary>
    private readonly List<int> _revealedCells = new();

    public VisionGrid(int width, int height)
    {
        Width = width;
        Height = height;
        _visible = new byte[width * height];
        _explored = new byte[width * height];
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public int Index(int x, int y) => y * Width + x;

    /// <summary>只清上一 tick 揭示过的格子，代价与视野覆盖面积成正比而非整图。</summary>
    public void ClearVisible()
    {
        foreach (int cell in _revealedCells)
        {
            _visible[cell] = 0;
        }
        _revealedCells.Clear();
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

    /// <summary>以定点坐标为中心揭示圆；欧氏距离用 Q16.16 计算，保证跨端一致。</summary>
    public void RevealCircle(long centerX, long centerY, long radius)
    {
        if (radius <= 0 || Width == 0 || Height == 0)
        {
            return;
        }
        long radiusSq = Fixed.Mul(radius, radius);
        int minX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerX, radius)), 0, Width - 1);
        int maxX = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerX, radius)), 0, Width - 1);
        int minY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Sub(centerY, radius)), 0, Height - 1);
        int maxY = (int)Fixed.Clamp(Fixed.ToInt(Fixed.Add(centerY, radius)), 0, Height - 1);
        for (int tileY = minY; tileY <= maxY; tileY++)
        {
            for (int tileX = minX; tileX <= maxX; tileX++)
            {
                long dx = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileX), Fixed.Half), centerX);
                long dy = Fixed.Sub(Fixed.Add(Fixed.FromInt(tileY), Fixed.Half), centerY);
                long distance = Fixed.Add(Fixed.Mul(dx, dx), Fixed.Mul(dy, dy));
                if (distance > radiusSq)
                {
                    continue;
                }
                int cell = Index(tileX, tileY);
                _explored[cell] = 1;
                if (_visible[cell] == 0)
                {
                    _visible[cell] = 1;
                    _revealedCells.Add(cell);
                }
            }
        }
    }

    /// <summary>「全部可见」档位：整张地图标记为可见与已探索，并纳入本 tick 的差分清除列表。</summary>
    public void RevealAll()
    {
        for (int cell = 0; cell < _visible.Length; cell++)
        {
            _explored[cell] = 1;
            if (_visible[cell] == 0)
            {
                _visible[cell] = 1;
                _revealedCells.Add(cell);
            }
        }
    }

    /// <summary>「已探索」档位：整张地图标记为已探索，但当前可见仍由实体视野决定。</summary>
    public void ExploreAll()
    {
        for (int cell = 0; cell < _explored.Length; cell++)
        {
            _explored[cell] = 1;
        }
    }

    /// <summary>读档专用：按存档里的可视状态位图恢复可见层与已探索层。</summary>
    public void LoadStates(byte[] states)
    {
        int count = System.Math.Min(states.Length, _visible.Length);
        for (int cell = 0; cell < count; cell++)
        {
            byte state = states[cell];
            _visible[cell] = state == StateVisible ? (byte)1 : (byte)0;
            _explored[cell] = state != StateUnexplored ? (byte)1 : (byte)0;
        }
        _revealedCells.Clear();
        for (int cell = 0; cell < _visible.Length; cell++)
        {
            if (_visible[cell] == 1)
            {
                _revealedCells.Add(cell);
            }
        }
    }

    public byte[] States()
    {
        var states = new byte[Width * Height];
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
        return states;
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
