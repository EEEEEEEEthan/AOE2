using System;

namespace AoeSim;

/// <summary>
/// 圣物行为：拾取/携带同步、存放入带 RELIC_SLOT 的实体、存放后按周期产金。
/// 圣物的归属（HolderTeam）用于圣物胜利计数；金矿产量为整数计时，纳入校验和。
/// </summary>
public static class RelicSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct RelicLayout
    {
        public readonly 僧侣列 僧侣;
        public readonly 位置列 位置;
        public readonly 圣物列 圣物;
        public readonly 圣物槽列 圣物槽;
        public readonly 资源列 资源;
        public readonly 阵营列 阵营;

        public RelicLayout(SimWorld world)
        {
            僧侣 = new 僧侣列(world);
            位置 = new 位置列(world);
            圣物 = new 圣物列(world);
            圣物槽 = new 圣物槽列(world);
            资源 = new 资源列(world);
            阵营 = new 阵营列(world);
        }
    }

    internal static long 上次遍历实体数;

    public static void Step(SimWorld world, Func<long, long> inventoryProvider)
    {
        上次遍历实体数 = 0;
        var l = new RelicLayout(world);
        ComponentStore relicStore = l.圣物.组件.Store;
        if (relicStore.Count == 0)
        {
            return;
        }
        System.ReadOnlySpan<long> active = relicStore.ActiveIds();
        上次遍历实体数 += active.Length;
        foreach (long id in active)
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
        long carrier = l.圣物.组件.Get(id, l.圣物.Carrier);
        long stored = l.圣物.组件.Get(id, l.圣物.StoredIn);
        if (stored >= 0)
        {
            if (!IsSlot(world, l, stored))
            {
                l.圣物.组件.Set(id, l.圣物.StoredIn, -1);
                l.圣物.组件.Set(id, l.圣物.Carrier, -1);
                l.圣物.组件.Set(id, l.圣物.HolderTeam, -1);
                return;
            }
            l.圣物.组件.Set(id, l.圣物.HolderTeam, l.圣物槽.组件.Get(stored, l.圣物槽.TeamId));
            return;
        }
        if (carrier >= 0)
        {
            if (!world.IsAlive(carrier) || !l.僧侣.组件.Has(carrier))
            {
                l.圣物.组件.Set(id, l.圣物.Carrier, -1);
                l.圣物.组件.Set(id, l.圣物.HolderTeam, -1);
                return;
            }
            l.位置.组件.Set(id, l.位置.X, l.位置.组件.Get(carrier, l.位置.X));
            l.位置.组件.Set(id, l.位置.Y, l.位置.组件.Get(carrier, l.位置.Y));
            l.圣物.组件.Set(id, l.圣物.HolderTeam, l.阵营.组件.Get(carrier, l.阵营.TeamId));
            return;
        }
        long monk = FindPickupMonk(world, l, id);
        if (monk >= 0)
        {
            l.圣物.组件.Set(id, l.圣物.Carrier, monk);
            l.圣物.组件.Set(id, l.圣物.StoredIn, -1);
            l.圣物.组件.Set(id, l.圣物.HolderTeam, l.阵营.组件.Get(monk, l.阵营.TeamId));
            l.位置.组件.Set(id, l.位置.X, l.位置.组件.Get(monk, l.位置.X));
            l.位置.组件.Set(id, l.位置.Y, l.位置.组件.Get(monk, l.位置.Y));
            l.僧侣.组件.Set(monk, l.僧侣.State, MonkSystem.StateCarrying);
            l.僧侣.组件.Set(monk, l.僧侣.TargetEntity, -1);
        }
    }

    private static long FindPickupMonk(SimWorld world, in RelicLayout l, long relic)
    {
        ComponentStore monkStore = l.僧侣.组件.Store;
        if (monkStore.Count == 0)
        {
            return -1;
        }
        System.ReadOnlySpan<long> active = monkStore.ActiveIds();
        上次遍历实体数 += active.Length;
        foreach (long id in active)
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (l.僧侣.组件.Get(id, l.僧侣.State) != MonkSystem.StateSeekRelic)
            {
                continue;
            }
            if (l.僧侣.组件.Get(id, l.僧侣.TargetEntity) != relic)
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
        ComponentStore monkStore = l.僧侣.组件.Store;
        if (monkStore.Count == 0)
        {
            return;
        }
        System.ReadOnlySpan<long> active = monkStore.ActiveIds();
        上次遍历实体数 += active.Length;
        foreach (long id in active)
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (l.僧侣.组件.Get(id, l.僧侣.State) != MonkSystem.StateSeekDeposit)
            {
                continue;
            }
            long slot = l.僧侣.组件.Get(id, l.僧侣.TargetEntity);
            if (!IsSlot(world, l, slot))
            {
                continue;
            }
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            if (l.圣物槽.组件.Get(slot, l.圣物槽.TeamId) != team)
            {
                l.僧侣.组件.Set(id, l.僧侣.State, MonkSystem.StateCarrying);
                l.僧侣.组件.Set(id, l.僧侣.TargetEntity, -1);
                continue;
            }
            long relic = MonkSystem.CarriedRelic(world, id);
            if (relic < 0 || !InRange(world, l, id, slot))
            {
                continue;
            }
            l.圣物.组件.Set(relic, l.圣物.Carrier, -1);
            l.圣物.组件.Set(relic, l.圣物.StoredIn, slot);
            l.圣物.组件.Set(relic, l.圣物.HolderTeam, team);
            l.僧侣.组件.Set(id, l.僧侣.State, MonkSystem.StateIdle);
            l.僧侣.组件.Set(id, l.僧侣.TargetEntity, -1);
        }
    }

    private static void StepGold(SimWorld world, in RelicLayout l, Func<long, long> inventoryProvider)
    {
        ComponentStore slotStore = l.圣物槽.组件.Store;
        if (slotStore.Count == 0)
        {
            return;
        }
        System.ReadOnlySpan<long> active = slotStore.ActiveIds();
        上次遍历实体数 += active.Length;
        foreach (long id in active)
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long storedCount = StoredCount(world, l, id);
            if (storedCount <= 0)
            {
                l.圣物槽.组件.Set(id, l.圣物槽.GoldProgress, 0);
                continue;
            }
            long period = l.圣物槽.组件.Get(id, l.圣物槽.GoldPeriod);
            if (period <= 0)
            {
                period = 1;
            }
            long rate = l.圣物槽.组件.Get(id, l.圣物槽.GoldRate);
            long progress = l.圣物槽.组件.Get(id, l.圣物槽.GoldProgress) + storedCount;
            long gold = 0;
            while (progress >= period)
            {
                progress -= period;
                gold += rate;
            }
            l.圣物槽.组件.Set(id, l.圣物槽.GoldProgress, progress);
            if (gold <= 0)
            {
                continue;
            }
            long team = l.圣物槽.组件.Get(id, l.圣物槽.TeamId);
            long inventory = inventoryProvider(team);
            if (inventory < 0)
            {
                continue;
            }
            ColumnSlot column = l.资源.ResourceColumns[(int)GameSim.ResourceGold];
            l.资源.组件.Set(inventory, column, l.资源.组件.Get(inventory, column) + gold);
        }
    }

    private static long StoredCount(SimWorld world, in RelicLayout l, long slot)
    {
        ComponentStore relicStore = l.圣物.组件.Store;
        if (relicStore.Count == 0)
        {
            return 0;
        }
        long count = 0;
        System.ReadOnlySpan<long> active = relicStore.ActiveIds();
        上次遍历实体数 += active.Length;
        foreach (long id in active)
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (l.圣物.组件.Get(id, l.圣物.StoredIn) == slot)
            {
                count += 1;
            }
        }
        return count;
    }

    private static bool IsSlot(SimWorld world, in RelicLayout l, long id) =>
        world.IsAlive(id) && l.圣物槽.组件.Has(id);

    private static bool InRange(SimWorld world, in RelicLayout l, long first, long second)
    {
        long rangeSq = l.僧侣.组件.Get(first, l.僧侣.RangeSq);
        long deltaX = Fixed.Sub(
            l.位置.组件.Get(second, l.位置.X),
            l.位置.组件.Get(first, l.位置.X));
        long deltaY = Fixed.Sub(
            l.位置.组件.Get(second, l.位置.Y),
            l.位置.组件.Get(first, l.位置.Y));
        return Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY)) <= rangeSq;
    }
}
