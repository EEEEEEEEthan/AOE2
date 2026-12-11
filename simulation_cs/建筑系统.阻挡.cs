using System.Collections.Generic;

namespace AoeSim;

public static partial class 建筑系统
{
    private static void SetBlock(SimWorld world, in 建筑列组 l, NavGrid grid, long id, bool value)
    {
        int originX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int originY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(id, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(id, l.建筑.SizeHeight);
        grid.SetBuildingBlockedRect(originX, originY, sizeWidth, sizeHeight, value);
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long 城门归属 = value && BuildingTypes.IsGate(type)
            ? l.阵营.组件.Get(id, l.阵营.TeamId)
            : NavGrid.无城门归属;
        grid.设置城门归属矩形(originX, originY, sizeWidth, sizeHeight, 城门归属);
        // 农田在原作中可通行：占地仍写入建筑阻挡层供放置重叠校验与拆除清理，
        // 同时标记为结构可通行，寻路与移动会直接穿过而不再绕行。
        // 城门开启态由 SetGateState/自动开合单独维护，此处只负责农田与拆除清理。
        if (value && type == BuildingTypes.Farm)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, true);
        }
        else if (!value)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, false);
        }
    }
}
