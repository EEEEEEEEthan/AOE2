namespace AoeSim;

/// <summary>
/// 商队往返贸易：陆路贸易车在市场之间、海上贸易船在码头之间往返，
/// 抵达下一座停靠建筑时按两端的曼哈顿距离与双方食物价差结算黄金。
/// 行驶复用建筑的邻接接近逻辑，陆地与水面按各自通行域寻路，遍历按实体 id 升序，保证确定性。
/// </summary>
public static class TradeSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct TradeLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Trade;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Trade_TradeHome;
        public readonly ColumnSlot Trade_TradeTarget;

        public TradeLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            Position = world.Access(SimComponents.Position);
            Team = world.Access(SimComponents.Team);
            Trade = world.Access(SimComponents.Trade);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Trade_TradeHome = Trade.Slot(SimComponents.TradeHome);
            Trade_TradeTarget = Trade.Slot(SimComponents.TradeTarget);
        }
    }

    public const long GoldPerDistanceCell = 2;
    public const long PriceDivisor = 10;
    public const double CartSpeedTilesPerTick = 0.2;
    public const double ShipSpeedTilesPerTick = 0.13;

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        var l = new TradeLayout(world);
        ComponentStore tradeStore = l.Trade.Store;
        if (tradeStore.Count == 0)
        {
            return;
        }
        foreach (long id in tradeStore.ActiveIds())
        {
            if (world.IsAlive(id))
            {
                StepTradeUnit(world, l, grid, terrain, sim, id);
            }
        }
    }

    public static bool IsCompletedMarket(SimWorld world, long id)
    {
        var l = new TradeLayout(world);
        return IsCompletedStop(world, l, id, MovementDomain.Land);
    }

    public static bool IsCompletedDock(SimWorld world, long id)
    {
        var l = new TradeLayout(world);
        return IsCompletedStop(world, l, id, MovementDomain.Water);
    }

    /// <summary>按通行域判断停靠建筑：陆路要求完工市场，水面要求完工码头。</summary>
    private static bool IsCompletedStop(SimWorld world, in TradeLayout l, long id, long domain)
    {
        if (!world.IsAlive(id) || !l.Building.Has(id))
        {
            return false;
        }
        long expected = domain == MovementDomain.Water ? BuildingTypes.Dock : BuildingTypes.Market;
        if (l.Building.Get(id, l.Building_BuildingType) != expected)
        {
            return false;
        }
        return l.Building.Get(id, l.Building_State) == BuildingSystem.StateComplete;
    }

    /// <summary>
    /// 设定贸易路线：起点必须是本玩家完工的同域停靠建筑（市场/码头），终点是任意完工同域停靠建筑，
    /// 两端不可相同。贸易单位随后由 <see cref="Step"/> 自动往返，每次抵达按距离与价差产金。
    /// </summary>
    public static bool IssueRoute(SimWorld world, long unit, long home, long target)
    {
        var l = new TradeLayout(world);
        if (!world.IsAlive(unit) || !l.Trade.Has(unit))
        {
            return false;
        }
        long domain = Traversal.DomainOf(world, unit);
        if (!IsCompletedStop(world, l, home, domain) || !IsCompletedStop(world, l, target, domain))
        {
            return false;
        }
        if (home == target)
        {
            return false;
        }
        long team = l.Team.Get(unit, l.Team_TeamId);
        if (l.Team.Get(home, l.Team_TeamId) != team)
        {
            return false;
        }
        l.Trade.Set(unit, l.Trade_TradeHome, home);
        l.Trade.Set(unit, l.Trade_TradeTarget, target);
        return true;
    }

    /// <summary>
    /// 以目标建筑为终点设路线，起点自动取离贸易单位最近的本队完工同域停靠建筑。
    /// 供表现层「选商队后右键目标市场/码头」使用，起点与终点不可相同。
    /// </summary>
    public static bool IssueRouteToTarget(SimWorld world, long unit, long target)
    {
        var l = new TradeLayout(world);
        if (!world.IsAlive(unit) || !l.Trade.Has(unit))
        {
            return false;
        }
        long domain = Traversal.DomainOf(world, unit);
        if (!IsCompletedStop(world, l, target, domain))
        {
            return false;
        }
        long team = l.Team.Get(unit, l.Team_TeamId);
        long unitX = (int)Fixed.ToInt(l.Position.Get(unit, l.Position_X));
        long unitY = (int)Fixed.ToInt(l.Position.Get(unit, l.Position_Y));
        long best = -1;
        long bestDistance = long.MaxValue;
        ComponentStore buildings = l.Building.Store;
        foreach (long id in buildings.ActiveIds())
        {
            if (id == target || !IsCompletedStop(world, l, id, domain))
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) != team)
            {
                continue;
            }
            long x = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
            long y = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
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
        SimWorld world, in TradeLayout l, NavGrid grid, TerrainGrid terrain, GameSim sim, long id)
    {
        long home = l.Trade.Get(id, l.Trade_TradeHome);
        long target = l.Trade.Get(id, l.Trade_TradeTarget);
        if (home < 0 || target < 0)
        {
            return;
        }
        long domain = Traversal.DomainOf(world, id);
        if (!IsCompletedStop(world, l, home, domain)
            || !IsCompletedStop(world, l, target, domain)
            || home == target)
        {
            l.Trade.Detach(id);
            BuildingSystem.StopWorker(world, id);
            return;
        }
        if (!l.Position.Has(id))
        {
            return;
        }
        int targetX = (int)Fixed.ToInt(l.Position.Get(target, l.Position_X));
        int targetY = (int)Fixed.ToInt(l.Position.Get(target, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(target, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(target, l.Building_SizeHeight);
        int unitX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        int unitY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        if (BuildingSystem.IsAdjacent(unitX, unitY, targetX, targetY, sizeWidth, sizeHeight))
        {
            BuildingSystem.StopWorker(world, id);
            long team = l.Team.Get(id, l.Team_TeamId);
            long gold = TripGold(world, l, home, target);
            if (gold > 0)
            {
                sim.AddResource(team, GameSim.ResourceGold, gold);
            }
            l.Trade.Set(id, l.Trade_TradeHome, target);
            l.Trade.Set(id, l.Trade_TradeTarget, home);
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

    private static long TripGold(SimWorld world, in TradeLayout l, long first, long second)
    {
        int firstX = (int)Fixed.ToInt(l.Position.Get(first, l.Position_X));
        int firstY = (int)Fixed.ToInt(l.Position.Get(first, l.Position_Y));
        int secondX = (int)Fixed.ToInt(l.Position.Get(second, l.Position_X));
        int secondY = (int)Fixed.ToInt(l.Position.Get(second, l.Position_Y));
        long distance = System.Math.Abs(firstX - secondX) + System.Math.Abs(firstY - secondY);
        long firstTeam = l.Team.Get(first, l.Team_TeamId);
        long secondTeam = l.Team.Get(second, l.Team_TeamId);
        long priceGap = System.Math.Abs(
            MarketSystem.Rate(world, firstTeam, GameSim.ResourceFood)
            - MarketSystem.Rate(world, secondTeam, GameSim.ResourceFood));
        return distance * GoldPerDistanceCell + priceGap / PriceDivisor;
    }
}
