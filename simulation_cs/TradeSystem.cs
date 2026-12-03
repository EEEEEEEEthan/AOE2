namespace AoeSim;

/// <summary>
/// 商队往返贸易：陆路贸易车在市场之间、海上贸易船在码头之间往返，
/// 抵达下一座停靠建筑时按两端的曼哈顿距离与双方食物价差结算黄金。
/// 行驶复用建筑的邻接接近逻辑，陆地与水面按各自通行域寻路，遍历按实体 id 升序，保证确定性。
/// </summary>
public static class TradeSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct TradeLayout
    {
        public readonly 建筑列 建筑;
        public readonly 位置列 位置;
        public readonly 阵营列 阵营;
        public readonly 贸易列 贸易;

        public TradeLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            位置 = new 位置列(world);
            阵营 = new 阵营列(world);
            贸易 = new 贸易列(world);
        }
    }

    public const long GoldPerDistanceCell = 2;
    public const long PriceDivisor = 10;
    public const double CartSpeedTilesPerTick = 0.2;
    public const double ShipSpeedTilesPerTick = 0.13;

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        var l = new TradeLayout(world);
        ComponentStore tradeStore = l.贸易.组件.Store;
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
        if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
        {
            return false;
        }
        long expected = domain == MovementDomain.Water ? BuildingTypes.Dock : BuildingTypes.Market;
        if (l.建筑.组件.Get(id, l.建筑.BuildingType) != expected)
        {
            return false;
        }
        return l.建筑.组件.Get(id, l.建筑.State) == BuildingSystem.StateComplete;
    }

    /// <summary>
    /// 设定贸易路线：起点必须是本玩家完工的同域停靠建筑（市场/码头），终点是任意完工同域停靠建筑，
    /// 两端不可相同。贸易单位随后由 <see cref="Step"/> 自动往返，每次抵达按距离与价差产金。
    /// </summary>
    public static bool IssueRoute(SimWorld world, long unit, long home, long target)
    {
        var l = new TradeLayout(world);
        if (!world.IsAlive(unit) || !l.贸易.组件.Has(unit))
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
        long team = l.阵营.组件.Get(unit, l.阵营.TeamId);
        if (l.阵营.组件.Get(home, l.阵营.TeamId) != team)
        {
            return false;
        }
        l.贸易.组件.Set(unit, l.贸易.TradeHome, home);
        l.贸易.组件.Set(unit, l.贸易.TradeTarget, target);
        return true;
    }

    /// <summary>
    /// 以目标建筑为终点设路线，起点自动取离贸易单位最近的本队完工同域停靠建筑。
    /// 供表现层「选商队后右键目标市场/码头」使用，起点与终点不可相同。
    /// </summary>
    public static bool IssueRouteToTarget(SimWorld world, long unit, long target)
    {
        var l = new TradeLayout(world);
        if (!world.IsAlive(unit) || !l.贸易.组件.Has(unit))
        {
            return false;
        }
        long domain = Traversal.DomainOf(world, unit);
        if (!IsCompletedStop(world, l, target, domain))
        {
            return false;
        }
        long team = l.阵营.组件.Get(unit, l.阵营.TeamId);
        long unitX = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.X));
        long unitY = (int)Fixed.ToInt(l.位置.组件.Get(unit, l.位置.Y));
        long best = -1;
        long bestDistance = long.MaxValue;
        ComponentStore buildings = l.建筑.组件.Store;
        foreach (long id in buildings.ActiveIds())
        {
            if (id == target || !IsCompletedStop(world, l, id, domain))
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            long x = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
            long y = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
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
        long home = l.贸易.组件.Get(id, l.贸易.TradeHome);
        long target = l.贸易.组件.Get(id, l.贸易.TradeTarget);
        if (home < 0 || target < 0)
        {
            return;
        }
        long domain = Traversal.DomainOf(world, id);
        if (!IsCompletedStop(world, l, home, domain)
            || !IsCompletedStop(world, l, target, domain)
            || home == target)
        {
            l.贸易.组件.Detach(id);
            BuildingSystem.StopWorker(world, id);
            return;
        }
        if (!l.位置.组件.Has(id))
        {
            return;
        }
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        // 商队：按当前研究位图每 tick 重算移速，研究前已存在的贸易单位也立即提速。
        ApplyTradeSpeed(world, id, team, domain);
        int targetX = (int)Fixed.ToInt(l.位置.组件.Get(target, l.位置.X));
        int targetY = (int)Fixed.ToInt(l.位置.组件.Get(target, l.位置.Y));
        int sizeWidth = (int)l.建筑.组件.Get(target, l.建筑.SizeWidth);
        int sizeHeight = (int)l.建筑.组件.Get(target, l.建筑.SizeHeight);
        int unitX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int unitY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        if (BuildingSystem.IsAdjacent(unitX, unitY, targetX, targetY, sizeWidth, sizeHeight))
        {
            BuildingSystem.StopWorker(world, id);
            long gold = ApplyGuilds(world, team, TripGold(world, l, home, target));
            if (gold > 0)
            {
                sim.AddResource(team, GameSim.ResourceGold, gold);
            }
            l.贸易.组件.Set(id, l.贸易.TradeHome, target);
            l.贸易.组件.Set(id, l.贸易.TradeTarget, home);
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

    /// <summary>按通行域取贸易单位基础移速，叠加船只通用移速科技与商队的比例加成。</summary>
    private static void ApplyTradeSpeed(SimWorld world, long id, long team, long domain)
    {
        long baseSpeed = Fixed.FromFloat(
            domain == MovementDomain.Water ? ShipSpeedTilesPerTick : CartSpeedTilesPerTick);
        long speed = domain == MovementDomain.Water
            ? TechCatalog.TeamEffectiveStat(
                world, team, TechCatalog.StatSpeed, baseSpeed, TechCatalog.TargetShip)
            : baseSpeed;
        long caravan = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatTradeSpeed, 0, TechCatalog.TargetAll);
        speed = Fixed.Add(speed, Fixed.Mul(baseSpeed, caravan));
        world.SetValue(id, SimComponents.Move, SimComponents.Speed, speed);
    }

    /// <summary>行会：按研究位图放大到站黄金，未研究时原样返回。</summary>
    private static long ApplyGuilds(SimWorld world, long team, long gold)
    {
        long bonus = TechCatalog.TeamTechStat(
            world, team, TechCatalog.StatTradeGold, 0, TechCatalog.TargetAll);
        if (bonus <= 0)
        {
            return gold;
        }
        return gold + Fixed.ToInt(Fixed.Mul(Fixed.FromInt(gold), bonus));
    }

    private static long TripGold(SimWorld world, in TradeLayout l, long first, long second)
    {
        int firstX = (int)Fixed.ToInt(l.位置.组件.Get(first, l.位置.X));
        int firstY = (int)Fixed.ToInt(l.位置.组件.Get(first, l.位置.Y));
        int secondX = (int)Fixed.ToInt(l.位置.组件.Get(second, l.位置.X));
        int secondY = (int)Fixed.ToInt(l.位置.组件.Get(second, l.位置.Y));
        long distance = System.Math.Abs(firstX - secondX) + System.Math.Abs(firstY - secondY);
        long firstTeam = l.阵营.组件.Get(first, l.阵营.TeamId);
        long secondTeam = l.阵营.组件.Get(second, l.阵营.TeamId);
        long priceGap = System.Math.Abs(
            MarketSystem.Rate(world, firstTeam, GameSim.ResourceFood)
            - MarketSystem.Rate(world, secondTeam, GameSim.ResourceFood));
        return distance * GoldPerDistanceCell + priceGap / PriceDivisor;
    }
}
