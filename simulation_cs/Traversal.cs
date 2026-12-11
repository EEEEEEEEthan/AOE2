namespace AoeSim;

/// <summary>
/// 通行域相关的格子判定：把地形类型、坡度、建筑占位与城门阵营归属统一成一个按域区分的可站立判断，
/// 供流场与移动选择下一格时共享，保证陆地/水面两域互不越界。
/// 地图的 NavGrid 仍把水面当作静态阻塞（供陆地单位使用），水面域改为看地形水格。
/// </summary>
public static class Traversal
{
    /// <summary>队伍无关的通行判定：城门开启即对所有人放行，供无外交上下文的调用方沿用旧语义。</summary>
    public static bool CellPassable(NavGrid grid, TerrainGrid? terrain, int x, int y, long domain) =>
        CellPassable(grid, terrain, x, y, domain, -1, null);

    /// <summary>
    /// 按观察玩家（队伍）视角判定通行：城门仅对友军/同盟开启放行，敌方与中立始终不可过。
    /// </summary>
    public static bool CellPassable(
        NavGrid grid, TerrainGrid? terrain, int x, int y, long domain, long 观察者, TeamAlliance? 外交)
    {
        if (!grid.InBounds(x, y)
            || (外交 == null
                ? grid.IsStructureBlocked(x, y)
                : grid.结构是否阻挡队伍(x, y, 观察者, 外交)))
        {
            return false;
        }
        if (terrain == null)
        {
            return !grid.IsBlocked(x, y);
        }
        if (domain == MovementDomain.Water)
        {
            return terrain.IsWaterPassable(x, y);
        }
        return !grid.IsTerrainBlocked(x, y)
            && !grid.IsResourceBlocked(x, y)
            && terrain.IsLandPassable(x, y);
    }

    /// <summary>从某实体读取通行域；未挂域组件的单位一律视为陆地。</summary>
    public static long DomainOf(SimWorld world, long id)
    {
        if (!world.HasComponent(id, SimComponents.Domain))
        {
            return MovementDomain.Land;
        }
        return world.GetValue(id, SimComponents.Domain, SimComponents.DomainId);
    }
}
