namespace AoeSim;

/// <summary>
/// 市场玩法：每玩家维护四类资源的整数基准价，买入价与卖出价按价差展开；
/// 每次成交按数量推动基准价，供需上下限封顶，全部为整数运算并随校验和同步。
/// </summary>
public static class MarketSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct MarketLayout
    {
        public readonly 建筑列 建筑;
        public readonly 市场状态列 市场状态;
        public readonly 阵营列 阵营;

        public MarketLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            市场状态 = new 市场状态列(world);
            阵营 = new 阵营列(world);
        }
    }

    public const long BaseRate = 100;
    public const long BuySpread = 25;
    public const long SellSpread = 25;
    public const long MinRate = 40;
    public const long MaxRate = 200;
    public const long ImpactPerHundred = 10;
    public const long RateScale = 100;
    public const long MaxTradeAmount = 10000;

    /// <summary>进贡手续费百分比：无科技 30%，铸币 20%，银行 0%。</summary>
    public const long TributeFeeDefault = 30;
    public const long TributeFeeCoinage = 20;
    public const long TributeFeeBanking = 0;

    private static bool IsValidResource(long resourceKind) =>
        resourceKind >= 0 && resourceKind < SimComponents.ResourceColumns.Length;

    /// <summary>单次买卖/进贡的数量上限，挡住来自 LockstepCommand 的超大数量与溢出玩法。</summary>
    private static bool IsValidAmount(long amount) =>
        amount > 0 && amount <= MaxTradeAmount;

    /// <summary>先除后乘，避免 amount × rate 在边界改动后溢出；结果与原式整数截断一致。</summary>
    private static long ScaledAmount(long amount, long rate)
    {
        long quotient = amount / RateScale;
        long remainder = amount % RateScale;
        return quotient * rate + remainder * rate / RateScale;
    }

    public static bool HasCompletedMarket(SimWorld world, long team)
    {
        var l = new MarketLayout(world);
        ComponentStore store = l.建筑.组件.Store;
        if (store.Count == 0)
        {
            return false;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Market)
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.阵营.组件.Get(id, l.阵营.TeamId) == team)
            {
                return true;
            }
        }
        return false;
    }

    public static long Rate(SimWorld world, long team, long resourceKind)
    {
        var l = new MarketLayout(world);
        if (!IsValidResource(resourceKind)
            || !world.TryGetPlayerEntity(SimComponents.MarketState, team, out long entity))
        {
            return BaseRate;
        }
        return l.市场状态.组件.Get(entity, l.市场状态.RateColumns[(int)resourceKind]);
    }

    public static long BuyRate(SimWorld world, long team, long resourceKind)
    {
        var l = new MarketLayout(world);
        return Rate(world, team, resourceKind) + BuySpread;
    }

    public static long SellRate(SimWorld world, long team, long resourceKind)
    {
        var l = new MarketLayout(world);
        return Rate(world, team, resourceKind) - SellSpread;
    }

    public static long BuyCost(SimWorld world, long team, long resourceKind, long amount)
    {
        var l = new MarketLayout(world);
        return ScaledAmount(amount, BuyRate(world, team, resourceKind));
    }

    public static long SellRevenue(SimWorld world, long team, long resourceKind, long amount)
    {
        var l = new MarketLayout(world);
        return ScaledAmount(amount, SellRate(world, team, resourceKind));
    }

    /// <summary>买入：仅拥有完工市场的玩家可买，先扣金再入资源，成交后抬升基准价。</summary>
    public static bool Buy(GameSim sim, long team, long resourceKind, long amount)
    {
        var l = new MarketLayout(sim.World);
        if (!IsValidResource(resourceKind) || !IsValidAmount(amount))
        {
            return false;
        }
        if (team < 0 || team >= sim.Lockstep.PlayerCount)
        {
            return false;
        }
        if (!HasCompletedMarket(sim.World, team))
        {
            return false;
        }
        long cost = System.Math.Max(1, BuyCost(sim.World, team, resourceKind, amount));
        if (sim.Resource(team, GameSim.ResourceGold) < cost)
        {
            return false;
        }
        sim.AddResource(team, GameSim.ResourceGold, -cost);
        sim.AddResource(team, resourceKind, amount);
        ShiftRate(sim.World, l, team, resourceKind, amount);
        return true;
    }

    /// <summary>卖出：资源不足或数量折算不出金币时拒绝，避免白扣资源；成交后压低基准价。</summary>
    public static bool Sell(GameSim sim, long team, long resourceKind, long amount)
    {
        var l = new MarketLayout(sim.World);
        if (!IsValidResource(resourceKind) || !IsValidAmount(amount))
        {
            return false;
        }
        if (team < 0 || team >= sim.Lockstep.PlayerCount)
        {
            return false;
        }
        if (!HasCompletedMarket(sim.World, team))
        {
            return false;
        }
        if (sim.Resource(team, resourceKind) < amount)
        {
            return false;
        }
        long revenue = SellRevenue(sim.World, team, resourceKind, amount);
        if (revenue <= 0)
        {
            return false;
        }
        sim.AddResource(team, resourceKind, -amount);
        sim.AddResource(team, GameSim.ResourceGold, revenue);
        ShiftRate(sim.World, l, team, resourceKind, -amount);
        return true;
    }

    /// <summary>进贡：从发起方库存原子转入目标玩家，可向队友或对手输送四类资源。</summary>
    public static bool Tribute(GameSim sim, long from, long to, long resourceKind, long amount)
    {
        if (!IsValidResource(resourceKind) || !IsValidAmount(amount) || from == to)
        {
            return false;
        }
        if (from < 0 || from >= sim.Lockstep.PlayerCount || to < 0 || to >= sim.Lockstep.PlayerCount)
        {
            return false;
        }
        if (sim.Resource(from, resourceKind) < amount)
        {
            return false;
        }
        long received = TributeReceived(sim.World, from, amount);
        sim.AddResource(from, resourceKind, -amount);
        sim.AddResource(to, resourceKind, received);
        return true;
    }

    /// <summary>按已研究科技位图推导进贡手续费百分比：银行优先，其次铸币，否则默认。</summary>
    public static long TributeFeePercent(研究位图 researchMask)
    {
        if (TechCatalog.IsResearched(researchMask, TechCatalog.TechBanking))
        {
            return TributeFeeBanking;
        }
        if (TechCatalog.IsResearched(researchMask, TechCatalog.TechCoinage))
        {
            return TributeFeeCoinage;
        }
        return TributeFeeDefault;
    }

    /// <summary>读取发起方进度实体的研究位图推导手续费；无进度实体时回落到默认 30%。</summary>
    public static long TributeFeePercent(SimWorld world, long team)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long entity))
        {
            return TributeFeeDefault;
        }
        return TributeFeePercent(TechCatalog.ReadResearch(world, entity));
    }

    /// <summary>按已研究科技位图计算受贡方实收：名义额减去手续费后整数截断。</summary>
    public static long TributeReceived(研究位图 researchMask, long amount) =>
        ScaledAmount(amount, RateScale - TributeFeePercent(researchMask));

    /// <summary>读取发起方进度实体计算受贡方实收。</summary>
    public static long TributeReceived(SimWorld world, long from, long amount) =>
        ScaledAmount(amount, RateScale - TributeFeePercent(world, from));

    private static void ShiftRate(SimWorld world, in MarketLayout l, long team, long resourceKind, long signedAmount)
    {
        long delta = ScaledAmount(signedAmount, ImpactPerHundred);
        if (delta == 0)
        {
            return;
        }
        long entity = EnsureState(world, l, team);
        ColumnSlot column = l.市场状态.RateColumns[(int)resourceKind];
        long rate = l.市场状态.组件.Get(entity, column) + delta;
        rate = System.Math.Clamp(rate, MinRate, MaxRate);
        l.市场状态.组件.Set(entity, column, rate);
    }

    private static long EnsureState(SimWorld world, in MarketLayout l, long team)
    {
        if (world.TryGetPlayerEntity(SimComponents.MarketState, team, out long entity))
        {
            return entity;
        }
        entity = world.Spawn();
        l.市场状态.组件.Attach(entity);
        l.阵营.组件.Attach(entity);
        l.阵营.组件.Set(entity, l.阵营.TeamId, team);
        foreach (ColumnSlot column in l.市场状态.RateColumns)
        {
            l.市场状态.组件.Set(entity, column, BaseRate);
        }
        world.RegisterPlayerEntity(SimComponents.MarketState, team, entity);
        return entity;
    }
}
