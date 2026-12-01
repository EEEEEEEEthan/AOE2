namespace AoeSim;

/// <summary>
/// 僧侣行为：治疗友军、招降敌军、拾取/携带/存放圣物。
/// 全部按实体 id 升序推进，招降进度为整数累加，确保确定性。
/// </summary>
public static class MonkSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct MonkLayout
    {
        public readonly ComponentAccess Health;
        public readonly ComponentAccess Monk;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Relic;
        public readonly ComponentAccess RelicSlot;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Velocity;
        public readonly ColumnSlot Health_Hp;
        public readonly ColumnSlot Health_MaxHp;
        public readonly ColumnSlot Monk_ConversionResistance;
        public readonly ColumnSlot Monk_ConvertProgress;
        public readonly ColumnSlot Monk_ConvertRate;
        public readonly ColumnSlot Monk_ConvertRequired;
        public readonly ColumnSlot Monk_HealRate;
        public readonly ColumnSlot Monk_LastHp;
        public readonly ColumnSlot Monk_RangeSq;
        public readonly ColumnSlot Monk_State;
        public readonly ColumnSlot Monk_TargetEntity;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Relic_Carrier;
        public readonly ColumnSlot Relic_StoredIn;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;

        public MonkLayout(SimWorld world)
        {
            Health = world.Access(SimComponents.Health);
            Monk = world.Access(SimComponents.Monk);
            Move = world.Access(SimComponents.Move);
            Position = world.Access(SimComponents.Position);
            Relic = world.Access(SimComponents.Relic);
            RelicSlot = world.Access(SimComponents.RelicSlot);
            Team = world.Access(SimComponents.Team);
            Velocity = world.Access(SimComponents.Velocity);
            Health_Hp = Health.Slot(SimComponents.Hp);
            Health_MaxHp = Health.Slot(SimComponents.MaxHp);
            Monk_ConversionResistance = Monk.Slot(SimComponents.ConversionResistance);
            Monk_ConvertProgress = Monk.Slot(SimComponents.ConvertProgress);
            Monk_ConvertRate = Monk.Slot(SimComponents.ConvertRate);
            Monk_ConvertRequired = Monk.Slot(SimComponents.ConvertRequired);
            Monk_HealRate = Monk.Slot(SimComponents.HealRate);
            Monk_LastHp = Monk.Slot(SimComponents.LastHp);
            Monk_RangeSq = Monk.Slot(SimComponents.RangeSq);
            Monk_State = Monk.Slot(SimComponents.State);
            Monk_TargetEntity = Monk.Slot(SimComponents.TargetEntity);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Relic_Carrier = Relic.Slot(SimComponents.Carrier);
            Relic_StoredIn = Relic.Slot(SimComponents.StoredIn);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
        }
    }

    public const long StateIdle = 0;
    public const long StateHealing = 1;
    public const long StateConverting = 2;
    public const long StateCarrying = 3;
    public const long StateSeekRelic = 4;
    public const long StateSeekDeposit = 5;

    public static void Step(SimWorld world)
    {
        var l = new MonkLayout(world);
        ComponentStore monkStore = l.Monk.Store;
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
            StepMonk(world, l, id);
        }
    }

    private static void StepMonk(SimWorld world, in MonkLayout l, long id)
    {
        long hp = l.Health.Get(id, l.Health_Hp);
        long lastHp = l.Monk.Get(id, l.Monk_LastHp);
        long state = l.Monk.Get(id, l.Monk_State);
        if (hp < lastHp && state == StateConverting)
        {
            l.Monk.Set(id, l.Monk_ConvertProgress, 0);
        }
        l.Monk.Set(id, l.Monk_LastHp, hp);

        switch (state)
        {
            case StateHealing:
                StepHealing(world, l, id);
                break;
            case StateConverting:
                StepConverting(world, l, id);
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
        long target = l.Monk.Get(id, l.Monk_TargetEntity);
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
        long healRate = l.Monk.Get(id, l.Monk_HealRate);
        long hp = l.Health.Get(target, l.Health_Hp);
        long maxHp = l.Health.Get(target, l.Health_MaxHp);
        l.Health.Set(target, l.Health_Hp, Fixed.Min(maxHp, hp + healRate));
    }

    private static void StepConverting(SimWorld world, in MonkLayout l, long id)
    {
        long target = l.Monk.Get(id, l.Monk_TargetEntity);
        if (!IsValidEnemy(world, l, id, target))
        {
            BecomeIdle(world, l, id);
            return;
        }
        if (!InRange(world, l, id, target))
        {
            l.Monk.Set(id, l.Monk_ConvertProgress, 0);
            Chase(world, l, id, target);
            return;
        }
        Stop(world, l, id);
        long rate = l.Monk.Get(id, l.Monk_ConvertRate);
        long resistance = l.Monk.Has(target)
            ? l.Monk.Get(target, l.Monk_ConversionResistance)
            : 0;
        long progress = l.Monk.Get(id, l.Monk_ConvertProgress)
            + Fixed.Max(1, rate - resistance);
        long required = l.Monk.Get(id, l.Monk_ConvertRequired);
        if (required <= 0)
        {
            required = 1;
        }
        if (progress < required)
        {
            l.Monk.Set(id, l.Monk_ConvertProgress, progress);
            return;
        }
        l.Team.Set(target, l.Team_TeamId, l.Team.Get(id, l.Team_TeamId));
        if (l.Monk.Has(target))
        {
            BecomeIdle(world, l, target);
        }
        BecomeIdle(world, l, id);
    }

    private static void StepSeekRelic(SimWorld world, in MonkLayout l, long id)
    {
        long relic = l.Monk.Get(id, l.Monk_TargetEntity);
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
        long slot = l.Monk.Get(id, l.Monk_TargetEntity);
        if (!IsSlot(world, l, slot))
        {
            l.Monk.Set(id, l.Monk_State, StateCarrying);
            l.Monk.Set(id, l.Monk_TargetEntity, -1);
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
        if (!world.IsAlive(monk) || !l.Monk.Has(monk))
        {
            return;
        }
        if (monk == target || !world.IsAlive(target) || !l.Health.Has(target))
        {
            return;
        }
        if (!world.Teams.SameTeam(
            l.Team.Get(monk, l.Team_TeamId),
            l.Team.Get(target, l.Team_TeamId)))
        {
            return;
        }
        SetTarget(world, l, monk, StateHealing, target);
    }

    public static void IssueConvert(SimWorld world, long monk, long target)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.Monk.Has(monk))
        {
            return;
        }
        if (monk == target || !world.IsAlive(target) || !l.Health.Has(target))
        {
            return;
        }
        if (world.Teams.SameTeam(
            l.Team.Get(monk, l.Team_TeamId),
            l.Team.Get(target, l.Team_TeamId)))
        {
            return;
        }
        SetTarget(world, l, monk, StateConverting, target);
    }

    public static void IssuePickupRelic(SimWorld world, long monk, long relic)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.Monk.Has(monk))
        {
            return;
        }
        if (!world.IsAlive(relic) || !l.Relic.Has(relic))
        {
            return;
        }
        if (l.Relic.Get(relic, l.Relic_Carrier) >= 0
            || l.Relic.Get(relic, l.Relic_StoredIn) >= 0)
        {
            return;
        }
        SetTarget(world, l, monk, StateSeekRelic, relic);
    }

    public static void IssueDepositRelic(SimWorld world, long monk, long slot)
    {
        var l = new MonkLayout(world);
        if (!world.IsAlive(monk) || !l.Monk.Has(monk))
        {
            return;
        }
        if (!world.IsAlive(slot) || !l.RelicSlot.Has(slot))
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
        if (l.Move.Has(monk))
        {
            l.Move.Set(monk, l.Move_Active, 0);
            l.Velocity.Set(monk, l.Velocity_X, 0);
            l.Velocity.Set(monk, l.Velocity_Y, 0);
        }
        l.Monk.Set(monk, l.Monk_State, state);
        l.Monk.Set(monk, l.Monk_TargetEntity, target);
        l.Monk.Set(monk, l.Monk_ConvertProgress, 0);
    }

    public static long CarriedRelic(SimWorld world, long monk)
    {
        var l = new MonkLayout(world);
        ComponentStore relicStore = l.Relic.Store;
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
            if (l.Relic.Get(id, l.Relic_Carrier) == monk)
            {
                return id;
            }
        }
        return -1;
    }

    private static bool IsGroundRelic(SimWorld world, in MonkLayout l, long relic)
    {
        if (!world.IsAlive(relic) || !l.Relic.Has(relic))
        {
            return false;
        }
        return l.Relic.Get(relic, l.Relic_Carrier) < 0
            && l.Relic.Get(relic, l.Relic_StoredIn) < 0;
    }

    private static bool IsSlot(SimWorld world, in MonkLayout l, long slot) =>
        world.IsAlive(slot) && l.RelicSlot.Has(slot);

    private static bool IsFriendlyPatient(SimWorld world, in MonkLayout l, long monk, long target)
    {
        if (target == monk || !world.IsAlive(target))
        {
            return false;
        }
        if (!l.Health.Has(target)
            || !l.Position.Has(target))
        {
            return false;
        }
        if (!world.Teams.SameTeam(
            l.Team.Get(monk, l.Team_TeamId),
            l.Team.Get(target, l.Team_TeamId)))
        {
            return false;
        }
        long hp = l.Health.Get(target, l.Health_Hp);
        long maxHp = l.Health.Get(target, l.Health_MaxHp);
        return hp < maxHp;
    }

    private static bool IsValidEnemy(SimWorld world, in MonkLayout l, long monk, long target)
    {
        if (target == monk || !world.IsAlive(target))
        {
            return false;
        }
        if (!l.Health.Has(target)
            || !l.Position.Has(target))
        {
            return false;
        }
        return !world.Teams.SameTeam(
            l.Team.Get(monk, l.Team_TeamId),
            l.Team.Get(target, l.Team_TeamId));
    }

    private static bool InRange(SimWorld world, in MonkLayout l, long first, long second)
    {
        long rangeSq = l.Monk.Get(first, l.Monk_RangeSq);
        long deltaX = Fixed.Sub(
            l.Position.Get(second, l.Position_X),
            l.Position.Get(first, l.Position_X));
        long deltaY = Fixed.Sub(
            l.Position.Get(second, l.Position_Y),
            l.Position.Get(first, l.Position_Y));
        return Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY)) <= rangeSq;
    }

    private static void Chase(SimWorld world, in MonkLayout l, long id, long target)
    {
        if (!l.Move.Has(id))
        {
            return;
        }
        l.Move.Set(id, l.Move_TargetX, Fixed.ToInt(l.Position.Get(target, l.Position_X)));
        l.Move.Set(id, l.Move_TargetY, Fixed.ToInt(l.Position.Get(target, l.Position_Y)));
        l.Move.Set(id, l.Move_Active, 1);
    }

    private static void Stop(SimWorld world, in MonkLayout l, long id)
    {
        if (!l.Move.Has(id))
        {
            return;
        }
        l.Move.Set(id, l.Move_Active, 0);
        l.Velocity.Set(id, l.Velocity_X, 0);
        l.Velocity.Set(id, l.Velocity_Y, 0);
    }

    private static void BecomeIdle(SimWorld world, in MonkLayout l, long id)
    {
        l.Monk.Set(id, l.Monk_State, StateIdle);
        l.Monk.Set(id, l.Monk_TargetEntity, -1);
        l.Monk.Set(id, l.Monk_ConvertProgress, 0);
        Stop(world, l, id);
    }
}
