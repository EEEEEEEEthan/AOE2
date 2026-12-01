namespace AoeSim;

/// <summary>
/// 商队往返贸易：陆路贸易车在市场之间、海上贸易船在码头之间往返，
/// 抵达下一座停靠建筑时按两端的曼哈顿距离与双方食物价差结算黄金。
/// 行驶复用建筑的邻接接近逻辑，陆地与水面按各自通行域寻路，遍历按实体 id 升序，保证确定性。
/// </summary>
public static class TradeSystem
{
    public const long GoldPerDistanceCell = 2;
    public const long PriceDivisor = 10;
    public const double CartSpeedTilesPerTick = 0.2;
    public const double ShipSpeedTilesPerTick = 0.13;

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        ComponentStore tradeStore = world.Store(SimComponents.Trade);
        if (tradeStore.Count == 0)
        {
            return;
        }
        foreach (long id in tradeStore.ActiveIds())
        {
            if (world.IsAlive(id))
            {
                StepTradeUnit(world, grid, terrain, sim, id);
            }
        }
    }

    public static bool IsCompletedMarket(SimWorld world, long id) =>
        IsCompletedStop(world, id, MovementDomain.Land);

    public static bool IsCompletedDock(SimWorld world, long id) =>
        IsCompletedStop(world, id, MovementDomain.Water);

    /// <summary>按通行域判断停靠建筑：陆路要求完工市场，水面要求完工码头。</summary>
    private static bool IsCompletedStop(SimWorld world, long id, long domain)
    {
        if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        long expected = domain == MovementDomain.Water ? BuildingTypes.Dock : BuildingTypes.Market;
        if (world.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != expected)
        {
            return false;
        }
        return world.GetValue(id, SimComponents.Building, SimComponents.State) == BuildingSystem.StateComplete;
    }

    /// <summary>
    /// 设定贸易路线：起点必须是本玩家完工的同域停靠建筑（市场/码头），终点是任意完工同域停靠建筑，
    /// 两端不可相同。贸易单位随后由 <see cref="Step"/> 自动往返，每次抵达按距离与价差产金。
    /// </summary>
    public static bool IssueRoute(SimWorld world, long unit, long home, long target)
    {
        if (!world.IsAlive(unit) || !world.HasComponent(unit, SimComponents.Trade))
        {
            return false;
        }
        long domain = Traversal.DomainOf(world, unit);
        if (!IsCompletedStop(world, home, domain) || !IsCompletedStop(world, target, domain))
        {
            return false;
        }
        if (home == target)
        {
            return false;
        }
        long team = world.GetValue(unit, SimComponents.Team, SimComponents.TeamId);
        if (world.GetValue(home, SimComponents.Team, SimComponents.TeamId) != team)
        {
            return false;
        }
        world.SetValue(unit, SimComponents.Trade, SimComponents.TradeHome, home);
        world.SetValue(unit, SimComponents.Trade, SimComponents.TradeTarget, target);
        return true;
    }

    /// <summary>
    /// 以目标建筑为终点设路线，起点自动取离贸易单位最近的本队完工同域停靠建筑。
    /// 供表现层「选商队后右键目标市场/码头」使用，起点与终点不可相同。
    /// </summary>
    public static bool IssueRouteToTarget(SimWorld world, long unit, long target)
    {
        if (!world.IsAlive(unit) || !world.HasComponent(unit, SimComponents.Trade))
        {
            return false;
        }
        long domain = Traversal.DomainOf(world, unit);
        if (!IsCompletedStop(world, target, domain))
        {
            return false;
        }
        long team = world.GetValue(unit, SimComponents.Team, SimComponents.TeamId);
        long unitX = (int)Fixed.ToInt(world.GetValue(unit, SimComponents.Position, SimComponents.X));
        long unitY = (int)Fixed.ToInt(world.GetValue(unit, SimComponents.Position, SimComponents.Y));
        long best = -1;
        long bestDistance = long.MaxValue;
        ComponentStore buildings = world.Store(SimComponents.Building);
        foreach (long id in buildings.ActiveIds())
        {
            if (id == target || !IsCompletedStop(world, id, domain))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            long x = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));
            long y = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.Y));
            long distance = System.Math.Abs(x - unitX) + System.Math.Abs(y - unitY);
            if (distance < bestDistance || (distance == bestDistance && id < best))
            {
                best = id;
                bestDistance = distance;
            }
        }
        if (best < 0)
        {
            return false;
        }
        return IssueRoute(world, unit, best, target);
    }

    private static void StepTradeUnit(
        SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim, long id)
    {
        long home = world.GetValue(id, SimComponents.Trade, SimComponents.TradeHome);
        long target = world.GetValue(id, SimComponents.Trade, SimComponents.TradeTarget);
        if (home < 0 || target < 0)
        {
            return;
        }
        long domain = Traversal.DomainOf(world, id);
        if (!IsCompletedStop(world, home, domain)
            || !IsCompletedStop(world, target, domain)
            || home == target)
        {
            world.Detach(id, SimComponents.Trade);
            BuildingSystem.StopWorker(world, id);
            return;
        }
        if (!world.HasComponent(id, SimComponents.Position))
        {
            return;
        }
        int targetX = (int)Fixed.ToInt(world.GetValue(target, SimComponents.Position, SimComponents.X));
        int targetY = (int)Fixed.ToInt(world.GetValue(target, SimComponents.Position, SimComponents.Y));
        int sizeWidth = (int)world.GetValue(target, SimComponents.Building, SimComponents.SizeWidth);
        int sizeHeight = (int)world.GetValue(target, SimComponents.Building, SimComponents.SizeHeight);
        int unitX = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.X));
        int unitY = (int)Fixed.ToInt(world.GetValue(id, SimComponents.Position, SimComponents.Y));
        if (BuildingSystem.IsAdjacent(unitX, unitY, targetX, targetY, sizeWidth, sizeHeight))
        {
            BuildingSystem.StopWorker(world, id);
            long team = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            long gold = TripGold(world, home, target);
            if (gold > 0)
            {
                sim.AddResource(team, GameSim.ResourceGold, gold);
            }
            world.SetValue(id, SimComponents.Trade, SimComponents.TradeHome, target);
            world.SetValue(id, SimComponents.Trade, SimComponents.TradeTarget, home);
            return;
        }
        if (domain == MovementDomain.Water)
        {
            BuildingSystem.ApproachWater(
                world, grid, terrain, id, unitX, unitY, targetX, targetY, sizeWidth, sizeHeight);
        }
        else
        {
            BuildingSystem.Approach(
                world, grid, terrain, id, unitX, unitY, targetX, targetY, sizeWidth, sizeHeight);
        }
    }

    private static long TripGold(SimWorld world, long first, long second)
    {
        int firstX = (int)Fixed.ToInt(world.GetValue(first, SimComponents.Position, SimComponents.X));
        int firstY = (int)Fixed.ToInt(world.GetValue(first, SimComponents.Position, SimComponents.Y));
        int secondX = (int)Fixed.ToInt(world.GetValue(second, SimComponents.Position, SimComponents.X));
        int secondY = (int)Fixed.ToInt(world.GetValue(second, SimComponents.Position, SimComponents.Y));
        long distance = System.Math.Abs(firstX - secondX) + System.Math.Abs(firstY - secondY);
        long firstTeam = world.GetValue(first, SimComponents.Team, SimComponents.TeamId);
        long secondTeam = world.GetValue(second, SimComponents.Team, SimComponents.TeamId);
        long priceGap = System.Math.Abs(
            MarketSystem.Rate(world, firstTeam, GameSim.ResourceFood)
            - MarketSystem.Rate(world, secondTeam, GameSim.ResourceFood));
        return distance * GoldPerDistanceCell + priceGap / PriceDivisor;
    }
}
