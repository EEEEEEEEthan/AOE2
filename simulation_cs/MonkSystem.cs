namespace AoeSim;

/// <summary>
/// 僧侣行为：治疗友军、招降敌军、拾取/携带/存放圣物。
/// 全部按实体 id 升序推进，招降进度为整数累加，确保确定性。
/// </summary>
public static class MonkSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct MonkLayout
    {
        public readonly 生命列 生命;
        public readonly 僧侣列 僧侣;
        public readonly 移动列 移动;
        public readonly 位置列 位置;
        public readonly 圣物列 圣物;
        public readonly 圣物槽列 圣物槽;
        public readonly 阵营列 阵营;
        public readonly 速度列 速度;
        public readonly 建筑列 建筑;

        public MonkLayout(SimWorld world)
        {
            生命 = new 生命列(world);
            僧侣 = new 僧侣列(world);
            移动 = new 移动列(world);
            位置 = new 位置列(world);
            圣物 = new 圣物列(world);
            圣物槽 = new 圣物槽列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
            建筑 = new 建筑列(world);
        }
    }

    public const long StateIdle = 0;
    public const long StateHealing = 1;
    public const long StateConverting = 2;
    public const long StateCarrying = 3;
    public const long StateSeekRelic = 4;
    public const long StateSeekDeposit = 5;

    public static void Step(GameSim sim)
    {
        SimWorld world = sim.World;
        var l = new MonkLayout(world);
        ComponentStore monkStore = l.僧侣.组件.Store;
        if (monkStore.Count == 0)
        {
            return;
        }
        foreach (long id in monkStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepMonk(sim, world, l, id);
        }
    }

    private static void StepMonk(GameSim sim, SimWorld world, in MonkLayout l, long id)
    {
        long hp = l.生命.组件.Get(id, l.生命.Hp);
        long state = l.僧侣.组件.Get(id, l.僧侣.State);
        // 受伤不再中断招降：原作仅移动、目标离开范围/死亡才中断。LastHp 列在此照常
        // 跟随血量写入，保持既有组件布局与快照/校验和口径不变。
        l.僧侣.组件.Set(id, l.僧侣.LastHp, hp);

        switch (state)
        {
            case StateHealing:
                StepHealing(world, l, id);
                break;
            case StateConverting:
                StepConverting(sim, world, l, id);
                break;
            case StateSeekRelic:
                StepSeekRelic(world, l, id);
                break;
            case StateSeekDeposit:
                StepSeekDeposit(world, l, id);
                break;
            case StateCarrying:
                if (CarriedRelic(world, id) < 0)
                {
                    BecomeIdle(world, l, id);
                }
                break;
        }
    }

    private static void StepHealing(SimWorld world, in MonkLayout l, long id)
    {
        long target = l.僧侣.组件.Get(id, l.僧侣.TargetEntity);
        if (!IsFriendlyPatient(world, l, id, target))
        {
            BecomeIdle(world, l, id);
            return;
        }
        if (!InRange(world, l, id, target))
        {
            Chase(world, l, id, target);
            return;
        }
        Stop(world, l, id);
        long healRate = l.僧侣.组件.Get(id, l.僧侣.HealRate);
        long hp = l.生命.组件.Get(target, l.生命.Hp);
        long maxHp = l.生命.组件.Get(target, l.生命.MaxHp);
        l.生命.组件.Set(target, l.生命.Hp, Fixed.Min(maxHp, hp + healRate));
    }

    private static void StepConverting(GameSim sim, SimWorld world, in MonkLayout l, long id)
    {
        long target = l.僧侣.组件.Get(id, l.僧侣.TargetEntity);
        if (!IsValidEnemy(world, l, id, target)
            || !IsConvertibleTarget(world, l, id, target))
        {
            BecomeIdle(world, l, id);
            return;
        }
        if (!InConvertRange(world, l, id, target))
        {
            l.僧侣.组件.Set(id, l.僧侣.ConvertProgress, 0);
            Chase(world, l, id, target);
            return;
        }
        Stop(world, l, id);
        long rate = l.僧侣.组件.Get(id, l.僧侣.ConvertRate);
        long resistance = l.僧侣.组件.Has(target)
            ? l.僧侣.组件.Get(target, l.僧侣.ConversionResistance)
            : 0;
        long progress = l.僧侣.组件.Get(id, l.僧侣.ConvertProgress)
            + Fixed.Max(1, rate - resistance);
        long required = l.僧侣.组件.Get(id, l.僧侣.ConvertRequired);
        if (required <= 0)
        {
            required = 1;
        }
        if (progress < required)
        {
            l.僧侣.组件.Set(id, l.僧侣.ConvertProgress, progress);
            return;
        }
        long converterTeam = l.阵营.组件.Get(id, l.阵营.TeamId);
        if (l.建筑.组件.Has(target))
        {
            建筑易主结算.Transfer(sim, target, converterTeam);
        }
        else
        {
            long defenderTeam = l.阵营.组件.Get(target, l.阵营.TeamId);
            if (TechCatalog.TeamResearched(world, defenderTeam, TechCatalog.TechHeresy))
            {
                sim.DeleteUnit(target);
            }
            else
            {
                l.阵营.组件.Set(target, l.阵营.TeamId, converterTeam);
                if (l.僧侣.组件.Has(target))
                {
                    BecomeIdle(world, l, target);
                }
            }
        }
        BecomeIdle(world, l, id);
    }

    private static void StepSeekRelic(SimWorld world, in MonkLayout l, long id)
    {
        long relic = l.僧侣.组件.Get(id, l.僧侣.TargetEntity);
        if (!IsGroundRelic(world, l, relic))
        {
            BecomeIdle(world, l, id);
            return;
        }
        if (!InRange(world, l, id, relic))
        {
            Chase(world, l, id, relic);
            return;
        }
        Stop(world, l, id);
    }

    private static void StepSeekDeposit(SimWorld world, in MonkLayout l, long id)
    {
        if (CarriedRelic(world, id) < 0)
        {
            BecomeIdle(world, l, id);
            return;
        }
        long slot = l.僧侣.组件.Get(id, l.僧侣.TargetEntity);
        if (!IsSlot(world, l, slot))
        {
            l.僧侣.组件.Set(id, l.僧侣.State, StateCarrying);
            l.僧侣.组件.Set(id, l.僧侣.TargetEntity, -1);
            return;
        }
        if (!InRange(world, l, id, slot))
        {
            Chase(world, l, id, slot);
            return;
        }
        Stop(world, l, id);
    }

    public static void IssueHeal(SimWorld world, long monk, long target)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.僧侣.组件.Has(monk))
        {
            return;
        }
        if (monk == target || !world.IsAlive(target) || !l.生命.组件.Has(target))
        {
            return;
        }
        if (!world.Teams.IsFriendly(
            l.阵营.组件.Get(monk, l.阵营.TeamId),
            l.阵营.组件.Get(target, l.阵营.TeamId)))
        {
            return;
        }
        SetTarget(world, l, monk, StateHealing, target);
    }

    public static void IssueConvert(SimWorld world, long monk, long target)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.僧侣.组件.Has(monk))
        {
            return;
        }
        if (monk == target || !world.IsAlive(target) || !l.生命.组件.Has(target))
        {
            return;
        }
        if (world.Teams.IsFriendly(
            l.阵营.组件.Get(monk, l.阵营.TeamId),
            l.阵营.组件.Get(target, l.阵营.TeamId)))
        {
            return;
        }
        if (!IsConvertibleTarget(world, l, monk, target))
        {
            return;
        }
        SetTarget(world, l, monk, StateConverting, target);
    }

    public static void IssuePickupRelic(SimWorld world, long monk, long relic)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.僧侣.组件.Has(monk))
        {
            return;
        }
        if (!world.IsAlive(relic) || !l.圣物.组件.Has(relic))
        {
            return;
        }
        if (l.圣物.组件.Get(relic, l.圣物.Carrier) >= 0
            || l.圣物.组件.Get(relic, l.圣物.StoredIn) >= 0)
        {
            return;
        }
        SetTarget(world, l, monk, StateSeekRelic, relic);
    }

    public static void IssueDepositRelic(SimWorld world, long monk, long slot)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.僧侣.组件.Has(monk))
        {
            return;
        }
        if (!world.IsAlive(slot) || !l.圣物槽.组件.Has(slot))
        {
            return;
        }
        if (CarriedRelic(world, monk) < 0)
        {
            return;
        }
        SetTarget(world, l, monk, StateSeekDeposit, slot);
    }

    private static void SetTarget(SimWorld world, in MonkLayout l, long monk, long state, long target)
    {
        if (l.移动.组件.Has(monk))
        {
            l.移动.组件.Set(monk, l.移动.Active, 0);
            l.速度.组件.Set(monk, l.速度.X, 0);
            l.速度.组件.Set(monk, l.速度.Y, 0);
        }
        l.僧侣.组件.Set(monk, l.僧侣.State, state);
        l.僧侣.组件.Set(monk, l.僧侣.TargetEntity, target);
        l.僧侣.组件.Set(monk, l.僧侣.ConvertProgress, 0);
    }

    public static long CarriedRelic(SimWorld world, long monk)
    {
        var l = new MonkLayout(world);
        ComponentStore relicStore = l.圣物.组件.Store;
        if (relicStore.Count == 0)
        {
            return -1;
        }
        foreach (long id in world.Entities())
        {
            if (!relicStore.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            if (l.圣物.组件.Get(id, l.圣物.Carrier) == monk)
            {
                return id;
            }
        }
        return -1;
    }

    private static bool IsGroundRelic(SimWorld world, in MonkLayout l, long relic)
    {
        if (!world.IsAlive(relic) || !l.圣物.组件.Has(relic))
        {
            return false;
        }
        return l.圣物.组件.Get(relic, l.圣物.Carrier) < 0
            && l.圣物.组件.Get(relic, l.圣物.StoredIn) < 0;
    }

    private static bool IsSlot(SimWorld world, in MonkLayout l, long slot) =>
        world.IsAlive(slot) && l.圣物槽.组件.Has(slot);

    private static bool IsFriendlyPatient(SimWorld world, in MonkLayout l, long monk, long target)
    {
        if (target == monk || !world.IsAlive(target))
        {
            return false;
        }
        if (!l.生命.组件.Has(target)
            || !l.位置.组件.Has(target))
        {
            return false;
        }
        if (!world.Teams.IsFriendly(
            l.阵营.组件.Get(monk, l.阵营.TeamId),
            l.阵营.组件.Get(target, l.阵营.TeamId)))
        {
            return false;
        }
        long hp = l.生命.组件.Get(target, l.生命.Hp);
        long maxHp = l.生命.组件.Get(target, l.生命.MaxHp);
        return hp < maxHp;
    }

    /// <summary>建筑需完工且已研究救赎才可招降；敌方僧侣需已研究赎罪；其余单位不受限制。</summary>
    private static bool IsConvertibleTarget(SimWorld world, in MonkLayout l, long monk, long target)
    {
        long team = l.阵营.组件.Get(monk, l.阵营.TeamId);
        if (l.建筑.组件.Has(target))
        {
            if (l.建筑.组件.Get(target, l.建筑.State) != 建筑系统.StateComplete)
            {
                return false;
            }
            return TechCatalog.TeamResearched(world, team, TechCatalog.TechRedemption);
        }
        if (l.僧侣.组件.Has(target))
        {
            return TechCatalog.TeamResearched(world, team, TechCatalog.TechAtonement);
        }
        return true;
    }

    private static bool IsValidEnemy(SimWorld world, in MonkLayout l, long monk, long target)
    {
        if (target == monk || !world.IsAlive(target))
        {
            return false;
        }
        if (!l.生命.组件.Has(target)
            || !l.位置.组件.Has(target))
        {
            return false;
        }
        return !world.Teams.IsFriendly(
            l.阵营.组件.Get(monk, l.阵营.TeamId),
            l.阵营.组件.Get(target, l.阵营.TeamId));
    }

    private static bool InRange(SimWorld world, in MonkLayout l, long first, long second) =>
        WithinRange(world, l, first, second, l.僧侣.组件.Get(first, l.僧侣.RangeSq));

    private static bool InConvertRange(SimWorld world, in MonkLayout l, long first, long second)
    {
        long range = l.僧侣.组件.Get(first, l.僧侣.ConvertRange);
        return WithinRange(world, l, first, second, Fixed.Mul(range, range));
    }

    private static bool WithinRange(
        SimWorld world, in MonkLayout l, long first, long second, long rangeSq)
    {
        long deltaX = Fixed.Sub(
            l.位置.组件.Get(second, l.位置.X),
            l.位置.组件.Get(first, l.位置.X));
        long deltaY = Fixed.Sub(
            l.位置.组件.Get(second, l.位置.Y),
            l.位置.组件.Get(first, l.位置.Y));
        return Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY)) <= rangeSq;
    }

    private static void Chase(SimWorld world, in MonkLayout l, long id, long target)
    {
        if (!l.移动.组件.Has(id))
        {
            return;
        }
        l.移动.组件.Set(id, l.移动.TargetX, Fixed.ToInt(l.位置.组件.Get(target, l.位置.X)));
        l.移动.组件.Set(id, l.移动.TargetY, Fixed.ToInt(l.位置.组件.Get(target, l.位置.Y)));
        l.移动.组件.Set(id, l.移动.Active, 1);
    }

    private static void Stop(SimWorld world, in MonkLayout l, long id)
    {
        if (!l.移动.组件.Has(id))
        {
            return;
        }
        l.移动.组件.Set(id, l.移动.Active, 0);
        l.速度.组件.Set(id, l.速度.X, 0);
        l.速度.组件.Set(id, l.速度.Y, 0);
    }

    private static void BecomeIdle(SimWorld world, in MonkLayout l, long id)
    {
        l.僧侣.组件.Set(id, l.僧侣.State, StateIdle);
        l.僧侣.组件.Set(id, l.僧侣.TargetEntity, -1);
        l.僧侣.组件.Set(id, l.僧侣.ConvertProgress, 0);
        Stop(world, l, id);
    }
}
