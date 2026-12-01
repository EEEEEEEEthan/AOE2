using System;

namespace AoeSim;

/// <summary>
/// 圣物行为：拾取/携带同步、存放入带 RELIC_SLOT 的实体、存放后按周期产金。
/// 圣物的归属（HolderTeam）用于圣物胜利计数；金矿产量为整数计时，纳入校验和。
/// </summary>
public static class RelicSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct RelicLayout
    {
        public readonly ComponentAccess Monk;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Relic;
        public readonly ComponentAccess RelicSlot;
        public readonly ComponentAccess Resource;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Monk_RangeSq;
        public readonly ColumnSlot Monk_State;
        public readonly ColumnSlot Monk_TargetEntity;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Relic_Carrier;
        public readonly ColumnSlot Relic_HolderTeam;
        public readonly ColumnSlot Relic_StoredIn;
        public readonly ColumnSlot RelicSlot_GoldPeriod;
        public readonly ColumnSlot RelicSlot_GoldProgress;
        public readonly ColumnSlot RelicSlot_GoldRate;
        public readonly ColumnSlot RelicSlot_TeamId;
        public readonly ColumnSlot Team_TeamId;

        public readonly ColumnSlot[] Resource_ResourceColumns;

        public RelicLayout(SimWorld world)
        {
            Monk = world.Access(SimComponents.Monk);
            Position = world.Access(SimComponents.Position);
            Relic = world.Access(SimComponents.Relic);
            RelicSlot = world.Access(SimComponents.RelicSlot);
            Resource = world.Access(SimComponents.Resource);
            Team = world.Access(SimComponents.Team);
            Monk_RangeSq = Monk.Slot(SimComponents.RangeSq);
            Monk_State = Monk.Slot(SimComponents.State);
            Monk_TargetEntity = Monk.Slot(SimComponents.TargetEntity);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Relic_Carrier = Relic.Slot(SimComponents.Carrier);
            Relic_HolderTeam = Relic.Slot(SimComponents.HolderTeam);
            Relic_StoredIn = Relic.Slot(SimComponents.StoredIn);
            RelicSlot_GoldPeriod = RelicSlot.Slot(SimComponents.GoldPeriod);
            RelicSlot_GoldProgress = RelicSlot.Slot(SimComponents.GoldProgress);
            RelicSlot_GoldRate = RelicSlot.Slot(SimComponents.GoldRate);
            RelicSlot_TeamId = RelicSlot.Slot(SimComponents.TeamId);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
                    Resource_ResourceColumns = new[] { Resource.Slot(SimComponents.Wood), Resource.Slot(SimComponents.Food), Resource.Slot(SimComponents.Gold), Resource.Slot(SimComponents.Stone) };
}
    }

    public static void Step(SimWorld world, Func<long, long> inventoryProvider)
    {
        var l = new RelicLayout(world);
        ComponentStore relicStore = l.Relic.Store;
        if (relicStore.Count == 0)
        {
            return;
        }
        foreach (long id in relicStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepRelic(world, l, id);
        }
        StepDeposits(world, l);
        StepGold(world, l, inventoryProvider);
    }

    private static void StepRelic(SimWorld world, in RelicLayout l, long id)
    {
        long carrier = l.Relic.Get(id, l.Relic_Carrier);
        long stored = l.Relic.Get(id, l.Relic_StoredIn);
        if (stored >= 0)
        {
            if (!IsSlot(world, l, stored))
            {
                l.Relic.Set(id, l.Relic_StoredIn, -1);
                l.Relic.Set(id, l.Relic_Carrier, -1);
                l.Relic.Set(id, l.Relic_HolderTeam, -1);
                return;
            }
            l.Relic.Set(id, l.Relic_HolderTeam, l.RelicSlot.Get(stored, l.RelicSlot_TeamId));
            return;
        }
        if (carrier >= 0)
        {
            if (!world.IsAlive(carrier) || !l.Monk.Has(carrier))
            {
                l.Relic.Set(id, l.Relic_Carrier, -1);
                l.Relic.Set(id, l.Relic_HolderTeam, -1);
                return;
            }
            l.Position.Set(id, l.Position_X, l.Position.Get(carrier, l.Position_X));
            l.Position.Set(id, l.Position_Y, l.Position.Get(carrier, l.Position_Y));
            l.Relic.Set(id, l.Relic_HolderTeam, l.Team.Get(carrier, l.Team_TeamId));
            return;
        }
        long monk = FindPickupMonk(world, l, id);
        if (monk >= 0)
        {
            l.Relic.Set(id, l.Relic_Carrier, monk);
            l.Relic.Set(id, l.Relic_StoredIn, -1);
            l.Relic.Set(id, l.Relic_HolderTeam, l.Team.Get(monk, l.Team_TeamId));
            l.Position.Set(id, l.Position_X, l.Position.Get(monk, l.Position_X));
            l.Position.Set(id, l.Position_Y, l.Position.Get(monk, l.Position_Y));
            l.Monk.Set(monk, l.Monk_State, MonkSystem.StateCarrying);
            l.Monk.Set(monk, l.Monk_TargetEntity, -1);
        }
    }

    private static long FindPickupMonk(SimWorld world, in RelicLayout l, long relic)
    {
        ComponentStore monkStore = l.Monk.Store;
        if (monkStore.Count == 0)
        {
            return -1;
        }
        foreach (long id in world.Entities())
        {
            if (!monkStore.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            if (l.Monk.Get(id, l.Monk_State) != MonkSystem.StateSeekRelic)
            {
                continue;
            }
            if (l.Monk.Get(id, l.Monk_TargetEntity) != relic)
            {
                continue;
            }
            if (InRange(world, l, id, relic))
            {
                return id;
            }
        }
        return -1;
    }

    private static void StepDeposits(SimWorld world, in RelicLayout l)
    {
        ComponentStore monkStore = l.Monk.Store;
        if (monkStore.Count == 0)
        {
            return;
        }
        foreach (long id in world.Entities())
        {
            if (!monkStore.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            if (l.Monk.Get(id, l.Monk_State) != MonkSystem.StateSeekDeposit)
            {
                continue;
            }
            long slot = l.Monk.Get(id, l.Monk_TargetEntity);
            if (!IsSlot(world, l, slot))
            {
                continue;
            }
            long team = l.Team.Get(id, l.Team_TeamId);
            if (l.RelicSlot.Get(slot, l.RelicSlot_TeamId) != team)
            {
                l.Monk.Set(id, l.Monk_State, MonkSystem.StateCarrying);
                l.Monk.Set(id, l.Monk_TargetEntity, -1);
                continue;
            }
            long relic = MonkSystem.CarriedRelic(world, id);
            if (relic < 0 || !InRange(world, l, id, slot))
            {
                continue;
            }
            l.Relic.Set(relic, l.Relic_Carrier, -1);
            l.Relic.Set(relic, l.Relic_StoredIn, slot);
            l.Relic.Set(relic, l.Relic_HolderTeam, team);
            l.Monk.Set(id, l.Monk_State, MonkSystem.StateIdle);
            l.Monk.Set(id, l.Monk_TargetEntity, -1);
        }
    }

    private static void StepGold(SimWorld world, in RelicLayout l, Func<long, long> inventoryProvider)
    {
        ComponentStore slotStore = l.RelicSlot.Store;
        if (slotStore.Count == 0)
        {
            return;
        }
        foreach (long id in world.Entities())
        {
            if (!slotStore.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            long storedCount = StoredCount(world, l, id);
            if (storedCount <= 0)
            {
                l.RelicSlot.Set(id, l.RelicSlot_GoldProgress, 0);
                continue;
            }
            long period = l.RelicSlot.Get(id, l.RelicSlot_GoldPeriod);
            if (period <= 0)
            {
                period = 1;
            }
            long rate = l.RelicSlot.Get(id, l.RelicSlot_GoldRate);
            long progress = l.RelicSlot.Get(id, l.RelicSlot_GoldProgress) + storedCount;
            long gold = 0;
            while (progress >= period)
            {
                progress -= period;
                gold += rate;
            }
            l.RelicSlot.Set(id, l.RelicSlot_GoldProgress, progress);
            if (gold <= 0)
            {
                continue;
            }
            long team = l.RelicSlot.Get(id, l.RelicSlot_TeamId);
            long inventory = inventoryProvider(team);
            if (inventory < 0)
            {
                continue;
            }
            ColumnSlot column = l.Resource_ResourceColumns[(int)GameSim.ResourceGold];
            l.Resource.Set(inventory, column, l.Resource.Get(inventory, column) + gold);
        }
    }

    private static long StoredCount(SimWorld world, in RelicLayout l, long slot)
    {
        ComponentStore relicStore = l.Relic.Store;
        if (relicStore.Count == 0)
        {
            return 0;
        }
        long count = 0;
        foreach (long id in world.Entities())
        {
            if (!relicStore.Has(id) || !world.IsAlive(id))
            {
                continue;
            }
            if (l.Relic.Get(id, l.Relic_StoredIn) == slot)
            {
                count += 1;
            }
        }
        return count;
    }

    private static bool IsSlot(SimWorld world, in RelicLayout l, long id) =>
        world.IsAlive(id) && l.RelicSlot.Has(id);

    private static bool InRange(SimWorld world, in RelicLayout l, long first, long second)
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
}
