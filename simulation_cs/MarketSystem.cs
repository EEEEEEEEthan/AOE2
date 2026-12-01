namespace AoeSim;

/// <summary>
/// 市场玩法：每玩家维护四类资源的整数基准价，买入价与卖出价按价差展开；
/// 每次成交按数量推动基准价，供需上下限封顶，全部为整数运算并随校验和同步。
/// </summary>
public static class MarketSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct MarketLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess MarketState;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Building_BuildingType;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot[] MarketState_RateColumns;

        public MarketLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            MarketState = world.Access(SimComponents.MarketState);
            Team = world.Access(SimComponents.Team);
            Building_BuildingType = Building.Slot(SimComponents.BuildingType);
            Building_State = Building.Slot(SimComponents.State);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            MarketState_RateColumns = new[] { MarketState.Slot("rate_wood"), MarketState.Slot("rate_food"), MarketState.Slot("rate_gold"), MarketState.Slot("rate_stone") };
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
        ComponentStore store = l.Building.Store;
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
            if (l.Building.Get(id, l.Building_BuildingType) != BuildingTypes.Market)
            {
                continue;
            }
            if (l.Building.Get(id, l.Building_State) != BuildingSystem.StateComplete)
            {
                continue;
            }
            if (l.Team.Get(id, l.Team_TeamId) == team)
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
        return l.MarketState.Get(entity, l.MarketState_RateColumns[(int)resourceKind]);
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
        sim.AddResource(from, resourceKind, -amount);
        sim.AddResource(to, resourceKind, amount);
        return true;
    }

    private static void ShiftRate(SimWorld world, in MarketLayout l, long team, long resourceKind, long signedAmount)
    {
        long delta = ScaledAmount(signedAmount, ImpactPerHundred);
        if (delta == 0)
        {
            return;
        }
        long entity = EnsureState(world, l, team);
        ColumnSlot column = l.MarketState_RateColumns[(int)resourceKind];
        long rate = l.MarketState.Get(entity, column) + delta;
        rate = System.Math.Clamp(rate, MinRate, MaxRate);
        l.MarketState.Set(entity, column, rate);
    }

    private static long EnsureState(SimWorld world, in MarketLayout l, long team)
    {
        if (world.TryGetPlayerEntity(SimComponents.MarketState, team, out long entity))
        {
            return entity;
        }
        entity = world.Spawn();
        l.MarketState.Attach(entity);
        l.Team.Attach(entity);
        l.Team.Set(entity, l.Team_TeamId, team);
        foreach (ColumnSlot column in l.MarketState_RateColumns)
        {
            l.MarketState.Set(entity, column, BaseRate);
        }
        world.RegisterPlayerEntity(SimComponents.MarketState, team, entity);
        return entity;
    }
}
