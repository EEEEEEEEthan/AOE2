using System;

namespace AoeSim;

/// <summary>
/// 八邻域偏移表的唯一来源：寻路（<see cref="FlowField"/>）与移动（<see cref="MovementSystem"/>）共用这一份。
/// 偏移顺序是确定性的来源（BFS 扩展顺序与父格选择的平局裁决都依赖它），
/// 固定为 (1,0)(-1,0)(0,1)(0,-1)(1,1)(1,-1)(-1,1)(-1,-1)，任何调整都会改变流场与移动结果，禁止随意改动。
/// 采用扁平一维数组，热循环里只做单维下标与单次边界检查，省掉旧二维数组的双维下标计算。
/// </summary>
public static class 八邻域
{
    /// <summary>邻居数量（八邻域固定为 8）。</summary>
    public const int 数量 = 8;

    private static readonly GridDirection[] _偏移 =
    {
        new(1, 0),
        new(-1, 0),
        new(0, 1),
        new(0, -1),
        new(1, 1),
        new(1, -1),
        new(-1, 1),
        new(-1, -1),
    };

    /// <summary>按固定顺序排列的八邻域偏移，索引 0..7 与历史实现逐位一致。</summary>
    public static ReadOnlySpan<GridDirection> 偏移 => _偏移;
}
