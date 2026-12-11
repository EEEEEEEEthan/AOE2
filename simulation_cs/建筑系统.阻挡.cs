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
        long gateOwner = value && BuildingTypes.IsGate(type)
            ? l.阵营.组件.Get(id, l.阵营.TeamId)
            : NavGrid.NoGateOwner;
        grid.SetGateOwnerRect(originX, originY, sizeWidth, sizeHeight, gateOwner);
        if (!value)
        {
            grid.SetStructurePassableRect(originX, originY, sizeWidth, sizeHeight, false);
        }
    }
}
