using System;

namespace AoeSim;

/// <summary>
/// 阵型偏移的唯一权威实现：表现层不再逐单位算落点，模拟层按「锚点格 + 阵型编号 + 队伍人数」展开槽位。
/// 全部整数运算、固定顺序，保证锁步回放与跨端一致。
/// </summary>
public static class FormationLayout
{
    public const long Line = 0;
    public const long Wedge = 1;
    public const long Box = 2;
    public const long Staggered = 3;
    public const long Flank = 4;

    /// <summary>返回第 <paramref name="index"/> 个单位相对锚点的整数格偏移，锚点在阵型中心。</summary>
    public static void Offset(long formation, int count, int index, out int offsetX, out int offsetY)
    {
        offsetX = 0;
        offsetY = 0;
        if (count <= 0 || index < 0 || index >= count)
        {
            return;
        }
        if (count == 1)
        {
            return;
        }
        switch (formation)
        {
            case Line:
                offsetX = index - (count - 1) / 2;
                break;
            case Staggered:
                offsetX = (index - (count - 1) / 2) * 2;
                break;
            case Box:
                int columns = (int)Math.Ceiling(Math.Sqrt(count));
                int rows = (int)Math.Ceiling((double)count / columns);
                offsetX = index % columns - (columns - 1) / 2;
                offsetY = index / columns - (rows - 1) / 2;
                break;
            case Wedge:
                if (index != 0)
                {
                    int layer = (index + 1) / 2;
                    int side = index % 2 == 1 ? -1 : 1;
                    offsetX = side * layer;
                    offsetY = layer;
                }
                break;
            case Flank:
                int leftCount = (int)Math.Ceiling(count / 2.0);
                int rightCount = count - leftCount;
                if (index < leftCount)
                {
                    offsetX = -2;
                    offsetY = index - (leftCount - 1) / 2;
                }
                else
                {
                    offsetX = 2;
                    offsetY = index - leftCount - (rightCount - 1) / 2;
                }
                break;
        }
    }
}
