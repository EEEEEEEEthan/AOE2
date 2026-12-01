using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 指令状态机：攻击移动 / 巡逻 / 守卫 / 跟随 / 原地待命 / 集结点。
/// 在 <see cref="MovementSystem"/> 之前执行，所有结算只用整数与实体 id 升序，纳入校验和。
/// </summary>
public static class OrderSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct OrderLayout
    {
        public readonly ComponentAccess AttackGround;
        public readonly ComponentAccess AttackTarget;
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess Engage;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Order;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Rally;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Trade;
        public readonly ComponentAccess Velocity;
        public readonly ColumnSlot AttackGround_X;
        public readonly ColumnSlot AttackGround_Y;
        public readonly ColumnSlot AttackTarget_TargetEntity;
        public readonly ColumnSlot Combat_Stance;
        public readonly ColumnSlot Combat_UnitType;
        public readonly ColumnSlot Move_Active;
        public readonly ColumnSlot Move_TargetX;
        public readonly ColumnSlot Move_TargetY;
        public readonly ColumnSlot Order_Aux;
        public readonly ColumnSlot Order_AuxX;
        public readonly ColumnSlot Order_AuxY;
        public readonly ColumnSlot Order_OrderState;
        public readonly ColumnSlot Order_OrderType;
        public readonly ColumnSlot Order_QueueCount;
        public readonly ColumnSlot Order_TargetEntity;
        public readonly ColumnSlot Order_TargetX;
        public readonly ColumnSlot Order_TargetY;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Rally_RallyTarget;
        public readonly ColumnSlot Rally_RallyX;
        public readonly ColumnSlot Rally_RallyY;
        public readonly ColumnSlot Team_TeamId;
        public readonly ColumnSlot Velocity_X;
        public readonly ColumnSlot Velocity_Y;
        public readonly ColumnSlot[] Order_QueueAuxColumns;
        public readonly ColumnSlot[] Order_QueueAuxXColumns;
        public readonly ColumnSlot[] Order_QueueAuxYColumns;
        public readonly ColumnSlot[] Order_QueueTargetColumns;
        public readonly ColumnSlot[] Order_QueueTypeColumns;
        public readonly ColumnSlot[] Order_QueueXColumns;
        public readonly ColumnSlot[] Order_QueueYColumns;

        public OrderLayout(SimWorld world)
        {
            AttackGround = world.Access(SimComponents.AttackGround);
            AttackTarget = world.Access(SimComponents.AttackTarget);
            Combat = world.Access(SimComponents.Combat);
            Engage = world.Access(SimComponents.Engage);
            Health = world.Access(SimComponents.Health);
            Move = world.Access(SimComponents.Move);
            Order = world.Access(SimComponents.Order);
            Position = world.Access(SimComponents.Position);
            Rally = world.Access(SimComponents.Rally);
            Repair = world.Access(SimComponents.Repair);
            Team = world.Access(SimComponents.Team);
            Trade = world.Access(SimComponents.Trade);
            Velocity = world.Access(SimComponents.Velocity);
            AttackGround_X = AttackGround.Slot(SimComponents.X);
            AttackGround_Y = AttackGround.Slot(SimComponents.Y);
            AttackTarget_TargetEntity = AttackTarget.Slot(SimComponents.TargetEntity);
            Combat_Stance = Combat.Slot(SimComponents.Stance);
            Combat_UnitType = Combat.Slot(SimComponents.UnitType);
            Move_Active = Move.Slot(SimComponents.Active);
            Move_TargetX = Move.Slot(SimComponents.TargetX);
            Move_TargetY = Move.Slot(SimComponents.TargetY);
            Order_Aux = Order.Slot(SimComponents.Aux);
            Order_AuxX = Order.Slot(SimComponents.AuxX);
            Order_AuxY = Order.Slot(SimComponents.AuxY);
            Order_OrderState = Order.Slot(SimComponents.OrderState);
            Order_OrderType = Order.Slot(SimComponents.OrderType);
            Order_QueueCount = Order.Slot(SimComponents.QueueCount);
            Order_TargetEntity = Order.Slot(SimComponents.TargetEntity);
            Order_TargetX = Order.Slot(SimComponents.TargetX);
            Order_TargetY = Order.Slot(SimComponents.TargetY);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Rally_RallyTarget = Rally.Slot(SimComponents.RallyTarget);
            Rally_RallyX = Rally.Slot(SimComponents.RallyX);
            Rally_RallyY = Rally.Slot(SimComponents.RallyY);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
            Velocity_X = Velocity.Slot(SimComponents.X);
            Velocity_Y = Velocity.Slot(SimComponents.Y);
            Order_QueueAuxColumns = new[] { Order.Slot("q0_aux"), Order.Slot("q1_aux"), Order.Slot("q2_aux") };
            Order_QueueAuxXColumns = new[] { Order.Slot("q0_aux_x"), Order.Slot("q1_aux_x"), Order.Slot("q2_aux_x") };
            Order_QueueAuxYColumns = new[] { Order.Slot("q0_aux_y"), Order.Slot("q1_aux_y"), Order.Slot("q2_aux_y") };
            Order_QueueTargetColumns = new[] { Order.Slot("q0_target"), Order.Slot("q1_target"), Order.Slot("q2_target") };
            Order_QueueTypeColumns = new[] { Order.Slot("q0_type"), Order.Slot("q1_type"), Order.Slot("q2_type") };
            Order_QueueXColumns = new[] { Order.Slot("q0_x"), Order.Slot("q1_x"), Order.Slot("q2_x") };
            Order_QueueYColumns = new[] { Order.Slot("q0_y"), Order.Slot("q1_y"), Order.Slot("q2_y") };
        }
    }

    public const long TypeNone = 0;
    public const long TypeAttackMove = 1;
    public const long TypePatrol = 2;
    public const long TypeGuard = 3;
    public const long TypeFollow = 4;
    public const long TypeHold = 5;

    public const long StateIdle = 0;
    public const long StateMoving = 1;
    public const long StateEngaging = 2;
    public const long StateReturning = 3;

    public const long DefaultAggroCells = 5;
    public const long DefaultLeashCells = 6;
    public const long DefaultFollowCells = 2;

    [ThreadStatic]
    private static List<long>? _candidates;

    public static void Step(SimWorld world, SpatialHash spatial)
    {
        var l = new OrderLayout(world);
        ComponentStore orderStore = l.Order.Store;
        if (orderStore.Count == 0)
        {
            return;
        }
        foreach (long id in orderStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepEntity(world, l, spatial, id);
        }
    }

    public static void IssueAttackMove(SimWorld world, long id, long cellX, long cellY, long aux, bool queue)
    {
        var l = new OrderLayout(world);
        if (!CanMoveOrder(world, l, id))
        {
            return;
        }
        long radius = aux > 0 ? aux : DefaultAggroCells;
        Start(world, l, id, TypeAttackMove, -1, cellX, cellY, 0, 0, radius, queue);
    }

    public static void IssuePatrol(SimWorld world, long id, long firstX, long firstY, long secondX, long secondY, bool queue)
    {
        var l = new OrderLayout(world);
        if (!CanMoveOrder(world, l, id))
        {
            return;
        }
        Start(world, l, id, TypePatrol, -1, secondX, secondY, firstX, firstY, 0, queue);
    }

    public static void IssueGuard(SimWorld world, long id, long target, long leash, bool queue)
    {
        var l = new OrderLayout(world);
        if (!CanOrder(world, l, id))
        {
            return;
        }
        long anchorX = 0;
        long anchorY = 0;
        if (TryPosition(world, l, id, out long selfX, out long selfY))
        {
            anchorX = selfX;
            anchorY = selfY;
        }
        long radius = leash > 0 ? leash : DefaultLeashCells;
        Start(world, l, id, TypeGuard, target, anchorX, anchorY, 0, 0, radius, queue);
    }

    public static void IssueFollow(SimWorld world, long id, long target, long distance, bool queue)
    {
        var l = new OrderLayout(world);
        if (!CanMoveOrder(world, l, id) || !IsValidEntity(world, l, target))
        {
            return;
        }
        long gap = distance > 0 ? distance : DefaultFollowCells;
        Start(world, l, id, TypeFollow, target, 0, 0, 0, 0, gap, queue);
    }

    public static void IssueHold(SimWorld world, long id, bool queue)
    {
        var l = new OrderLayout(world);
        if (!CanOrder(world, l, id))
        {
            return;
        }
        Begin(world, l, id, TypeHold, -1, 0, 0, 0, 0, 0, queue);
        StopMoving(world, l, id);
        l.AttackTarget.Detach(id);
        l.Engage.Detach(id);
        l.AttackGround.Detach(id);
        if (l.Combat.Has(id))
        {
            l.Combat.Set(id, l.Combat_Stance, CombatStance.StandGround);
        }
    }

    public static void SetRally(SimWorld world, long id, long cellX, long cellY, long target)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.Position.Has(id))
        {
            return;
        }
        l.Rally.Attach(id);
        l.Rally.Set(id, l.Rally_RallyX, cellX);
        l.Rally.Set(id, l.Rally_RallyY, cellY);
        l.Rally.Set(id, l.Rally_RallyTarget, target);
    }

    /// <summary>产出单位时按建筑的集结点下发一次指令；无集结点返回 false。</summary>
    public static bool ApplyRally(SimWorld world, long building, long unit)
    {
        var l = new OrderLayout(world);
        if (!l.Rally.Has(building) || !world.IsAlive(unit))
        {
            return false;
        }
        long target = l.Rally.Get(building, l.Rally_RallyTarget);
        long cellX = l.Rally.Get(building, l.Rally_RallyX);
        long cellY = l.Rally.Get(building, l.Rally_RallyY);
        if (target >= 0 && IsValidEntity(world, l, target))
        {
            if (TryPosition(world, l, target, out long targetX, out long targetY))
            {
                cellX = targetX;
                cellY = targetY;
            }
        }
        IssueAttackMove(world, unit, cellX, cellY, 0, false);
        return true;
    }

    public static void SetStance(SimWorld world, long id, long stance)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.Combat.Has(id))
        {
            return;
        }
        if (!CombatStance.IsValid(stance))
        {
            return;
        }
        l.Combat.Set(id, l.Combat_Stance, stance);
        l.Order.Detach(id);
        l.AttackGround.Detach(id);
        if (l.Engage.Has(id))
        {
            l.Engage.Detach(id);
            l.Move.Set(id, l.Move_Active, 0);
            l.Velocity.Set(id, l.Velocity_X, 0);
            l.Velocity.Set(id, l.Velocity_Y, 0);
        }
    }

    public static void IssueMove(SimWorld world, long id, long cellX, long cellY)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.Move.Has(id))
        {
            return;
        }
        l.AttackTarget.Detach(id);
        l.Engage.Detach(id);
        l.Order.Detach(id);
        l.Repair.Detach(id);
        l.Trade.Detach(id);
        l.AttackGround.Detach(id);
        l.Move.Set(id, l.Move_TargetX, cellX);
        l.Move.Set(id, l.Move_TargetY, cellY);
        l.Move.Set(id, l.Move_Active, 1);
    }

    public static void IssueStop(SimWorld world, long id)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id))
        {
            return;
        }
        l.AttackTarget.Detach(id);
        l.Engage.Detach(id);
        l.Order.Detach(id);
        l.Repair.Detach(id);
        l.Trade.Detach(id);
        l.AttackGround.Detach(id);
        l.Move.Set(id, l.Move_Active, 0);
        l.Velocity.Set(id, l.Velocity_X, 0);
        l.Velocity.Set(id, l.Velocity_Y, 0);
    }

    public static void IssueAttack(SimWorld world, long attacker, long target)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(attacker) || !l.Combat.Has(attacker))
        {
            return;
        }
        if (!world.IsAlive(target) || !l.Health.Has(target))
        {
            return;
        }
        if (world.Teams.SameTeam(
            l.Team.Get(attacker, l.Team_TeamId),
            l.Team.Get(target, l.Team_TeamId)))
        {
            return;
        }
        if (l.Move.Has(attacker))
        {
            l.Move.Set(attacker, l.Move_Active, 0);
            l.Velocity.Set(attacker, l.Velocity_X, 0);
            l.Velocity.Set(attacker, l.Velocity_Y, 0);
        }
        l.Engage.Detach(attacker);
        l.Order.Detach(attacker);
        l.AttackGround.Detach(attacker);
        l.AttackTarget.Attach(attacker);
        l.AttackTarget.Set(attacker, l.AttackTarget_TargetEntity, target);
    }

    /// <summary>
    /// 「攻击地面」：仅具溅射能力的投石车/投石机可下达，落点用格坐标保存。
    /// 与显式攻击目标互斥，清理移动、接战和待执行队列。
    /// </summary>
    public static void IssueAttackGround(SimWorld world, long id, long cellX, long cellY)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id)
            || !l.Combat.Has(id)
            || !l.Position.Has(id))
        {
            return;
        }
        long unitType = l.Combat.Get(id, l.Combat_UnitType);
        if (UnitDefs.SplashRadiusCells(unitType) <= 0)
        {
            return;
        }
        l.AttackTarget.Detach(id);
        l.Engage.Detach(id);
        l.Order.Detach(id);
        StopMoving(world, l, id);
        l.AttackGround.Attach(id);
        l.AttackGround.Set(id, l.AttackGround_X, cellX);
        l.AttackGround.Set(id, l.AttackGround_Y, cellY);
    }

    private static bool CanOrder(SimWorld world, in OrderLayout l, long id) =>
        world.IsAlive(id) && l.Position.Has(id);

    private static bool CanMoveOrder(SimWorld world, in OrderLayout l, long id) =>
        CanOrder(world, l, id) && l.Move.Has(id);

    private static void Start(
        SimWorld world, in OrderLayout l,
        long id,
        long type,
        long target,
        long cellX,
        long cellY,
        long auxX,
        long auxY,
        long aux,
        bool queue) =>
        Begin(world, l, id, type, target, cellX, cellY, auxX, auxY, aux, queue);

    private static void Begin(
        SimWorld world, in OrderLayout l,
        long id,
        long type,
        long target,
        long cellX,
        long cellY,
        long auxX,
        long auxY,
        long aux,
        bool queue)
    {
        l.Order.Attach(id);
        if (queue && HasPendingOrder(world, l, id))
        {
            Enqueue(world, l, id, type, target, cellX, cellY, auxX, auxY, aux);
            return;
        }
        l.Order.Set(id, l.Order_OrderType, type);
        l.Order.Set(id, l.Order_OrderState, StateIdle);
        l.Order.Set(id, l.Order_TargetEntity, target);
        l.Order.Set(id, l.Order_TargetX, cellX);
        l.Order.Set(id, l.Order_TargetY, cellY);
        l.Order.Set(id, l.Order_AuxX, auxX);
        l.Order.Set(id, l.Order_AuxY, auxY);
        l.Order.Set(id, l.Order_Aux, aux);
        if (!queue)
        {
            l.Order.Set(id, l.Order_QueueCount, 0);
        }
    }

    private static bool HasPendingOrder(SimWorld world, in OrderLayout l, long id) =>
        l.Order.Has(id)
        && l.Order.Get(id, l.Order_OrderType) != TypeNone;

    private static void Enqueue(
        SimWorld world, in OrderLayout l,
        long id,
        long type,
        long target,
        long cellX,
        long cellY,
        long auxX,
        long auxY,
        long aux)
    {
        long count = l.Order.Get(id, l.Order_QueueCount);
        if (count < 0 || count >= SimComponents.QueueDepth)
        {
            return;
        }
        int slot = (int)count;
        l.Order.Set(id, l.Order_QueueTypeColumns[slot], type);
        l.Order.Set(id, l.Order_QueueTargetColumns[slot], target);
        l.Order.Set(id, l.Order_QueueXColumns[slot], cellX);
        l.Order.Set(id, l.Order_QueueYColumns[slot], cellY);
        l.Order.Set(id, l.Order_QueueAuxXColumns[slot], auxX);
        l.Order.Set(id, l.Order_QueueAuxYColumns[slot], auxY);
        l.Order.Set(id, l.Order_QueueAuxColumns[slot], aux);
        l.Order.Set(id, l.Order_QueueCount, count + 1);
    }

    private static void Complete(SimWorld world, in OrderLayout l, long id)
    {
        StopMoving(world, l, id);
        long count = l.Order.Get(id, l.Order_QueueCount);
        if (count <= 0)
        {
            l.Order.Set(id, l.Order_OrderType, TypeNone);
            l.Order.Set(id, l.Order_OrderState, StateIdle);
            l.AttackTarget.Detach(id);
            return;
        }
        l.Order.Set(id, l.Order_OrderType, l.Order.Get(id, l.Order_QueueTypeColumns[0]));
        l.Order.Set(id, l.Order_TargetEntity, l.Order.Get(id, l.Order_QueueTargetColumns[0]));
        l.Order.Set(id, l.Order_TargetX, l.Order.Get(id, l.Order_QueueXColumns[0]));
        l.Order.Set(id, l.Order_TargetY, l.Order.Get(id, l.Order_QueueYColumns[0]));
        l.Order.Set(id, l.Order_AuxX, l.Order.Get(id, l.Order_QueueAuxXColumns[0]));
        l.Order.Set(id, l.Order_AuxY, l.Order.Get(id, l.Order_QueueAuxYColumns[0]));
        l.Order.Set(id, l.Order_Aux, l.Order.Get(id, l.Order_QueueAuxColumns[0]));
        for (int slot = 0; slot < count - 1; slot++)
        {
            CopySlot(world, l, id, slot + 1, slot);
        }
        int last = (int)(count - 1);
        l.Order.Set(id, l.Order_QueueTypeColumns[last], TypeNone);
        l.Order.Set(id, l.Order_QueueCount, count - 1);
        l.Order.Set(id, l.Order_OrderState, StateIdle);
    }

    private static void CopySlot(SimWorld world, in OrderLayout l, long id, int from, int to)
    {
        l.Order.Set(id, l.Order_QueueTypeColumns[to], l.Order.Get(id, l.Order_QueueTypeColumns[from]));
        l.Order.Set(id, l.Order_QueueTargetColumns[to], l.Order.Get(id, l.Order_QueueTargetColumns[from]));
        l.Order.Set(id, l.Order_QueueXColumns[to], l.Order.Get(id, l.Order_QueueXColumns[from]));
        l.Order.Set(id, l.Order_QueueYColumns[to], l.Order.Get(id, l.Order_QueueYColumns[from]));
        l.Order.Set(id, l.Order_QueueAuxXColumns[to], l.Order.Get(id, l.Order_QueueAuxXColumns[from]));
        l.Order.Set(id, l.Order_QueueAuxYColumns[to], l.Order.Get(id, l.Order_QueueAuxYColumns[from]));
        l.Order.Set(id, l.Order_QueueAuxColumns[to], l.Order.Get(id, l.Order_QueueAuxColumns[from]));
    }

    private static void StepEntity(SimWorld world, in OrderLayout l, SpatialHash spatial, long id)
    {
        long type = l.Order.Get(id, l.Order_OrderType);
        switch (type)
        {
            case TypeAttackMove:
                StepAttackMove(world, l, spatial, id);
                break;
            case TypePatrol:
                StepPatrol(world, l, id);
                break;
            case TypeGuard:
                StepGuard(world, l, id);
                break;
            case TypeFollow:
                StepFollow(world, l, id);
                break;
            case TypeHold:
                StepHold(world, l, id);
                break;
        }
    }

    private static void StepAttackMove(SimWorld world, in OrderLayout l, SpatialHash spatial, long id)
    {
        long state = l.Order.Get(id, l.Order_OrderState);
        if (state == StateEngaging)
        {
            if (HasExplicitTarget(world, l, id))
            {
                return;
            }
            l.Order.Set(id, l.Order_OrderState, StateMoving);
            state = StateMoving;
        }
        if (state == StateIdle)
        {
            l.Order.Set(id, l.Order_OrderState, StateMoving);
        }
        long targetX = l.Order.Get(id, l.Order_TargetX);
        long targetY = l.Order.Get(id, l.Order_TargetY);
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            Complete(world, l, id);
            return;
        }
        long radius = l.Order.Get(id, l.Order_Aux);
        long enemy = NearestEnemy(world, l, spatial, id, radius);
        if (enemy >= 0)
        {
            l.Order.Set(id, l.Order_OrderState, StateEngaging);
            StopMoving(world, l, id);
            l.AttackTarget.Attach(id);
            l.AttackTarget.Set(id, l.AttackTarget_TargetEntity, enemy);
            return;
        }
        MoveTowards(world, l, id, targetX, targetY);
    }

    private static void StepPatrol(SimWorld world, in OrderLayout l, long id)
    {
        long state = l.Order.Get(id, l.Order_OrderState);
        if (state == StateIdle)
        {
            l.Order.Set(id, l.Order_OrderState, StateMoving);
        }
        long targetX = l.Order.Get(id, l.Order_TargetX);
        long targetY = l.Order.Get(id, l.Order_TargetY);
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            long otherX = l.Order.Get(id, l.Order_AuxX);
            long otherY = l.Order.Get(id, l.Order_AuxY);
            l.Order.Set(id, l.Order_AuxX, targetX);
            l.Order.Set(id, l.Order_AuxY, targetY);
            l.Order.Set(id, l.Order_TargetX, otherX);
            l.Order.Set(id, l.Order_TargetY, otherY);
            targetX = otherX;
            targetY = otherY;
        }
        MoveTowards(world, l, id, targetX, targetY);
    }

    private static void StepGuard(SimWorld world, in OrderLayout l, long id)
    {
        long target = l.Order.Get(id, l.Order_TargetEntity);
        long anchorX;
        long anchorY;
        if (target >= 0 && IsValidEntity(world, l, target) && TryPosition(world, l, target, out anchorX, out anchorY))
        {
            l.Order.Set(id, l.Order_AuxX, anchorX);
            l.Order.Set(id, l.Order_AuxY, anchorY);
        }
        else
        {
            anchorX = l.Order.Get(id, l.Order_AuxX);
            anchorY = l.Order.Get(id, l.Order_AuxY);
        }
        long leash = l.Order.Get(id, l.Order_Aux);
        CellOf(world, l, id, out int cellX, out int cellY);
        long distance = Math.Max(Math.Abs(cellX - anchorX), Math.Abs(cellY - anchorY));
        if (distance > leash)
        {
            l.Order.Set(id, l.Order_OrderState, StateReturning);
            MoveTowards(world, l, id, anchorX, anchorY);
            return;
        }
        long state = l.Order.Get(id, l.Order_OrderState);
        if (state == StateReturning || state == StateMoving)
        {
            StopMoving(world, l, id);
            l.Order.Set(id, l.Order_OrderState, StateIdle);
        }
    }

    private static void StepFollow(SimWorld world, in OrderLayout l, long id)
    {
        long target = l.Order.Get(id, l.Order_TargetEntity);
        if (target < 0 || !IsValidEntity(world, l, target) || !TryPosition(world, l, target, out long anchorX, out long anchorY))
        {
            Complete(world, l, id);
            return;
        }
        long gap = l.Order.Get(id, l.Order_Aux);
        CellOf(world, l, id, out int cellX, out int cellY);
        long distance = Math.Max(Math.Abs(cellX - anchorX), Math.Abs(cellY - anchorY));
        if (distance > gap)
        {
            MoveTowards(world, l, id, anchorX, anchorY);
            l.Order.Set(id, l.Order_OrderState, StateMoving);
            return;
        }
        StopMoving(world, l, id);
        l.Order.Set(id, l.Order_OrderState, StateIdle);
    }

    private static void StepHold(SimWorld world, in OrderLayout l, long id)
    {
        StopMoving(world, l, id);
        l.Engage.Detach(id);
        l.Order.Set(id, l.Order_OrderState, StateIdle);
    }

    private static void MoveTowards(SimWorld world, in OrderLayout l, long id, long cellX, long cellY)
    {
        if (!l.Move.Has(id))
        {
            return;
        }
        l.Move.Set(id, l.Move_TargetX, cellX);
        l.Move.Set(id, l.Move_TargetY, cellY);
        l.Move.Set(id, l.Move_Active, 1);
    }

    private static void StopMoving(SimWorld world, in OrderLayout l, long id)
    {
        if (l.Move.Has(id))
        {
            l.Move.Set(id, l.Move_Active, 0);
            l.Velocity.Set(id, l.Velocity_X, 0);
            l.Velocity.Set(id, l.Velocity_Y, 0);
        }
    }

    private static bool HasExplicitTarget(SimWorld world, in OrderLayout l, long id)
    {
        if (!l.AttackTarget.Has(id))
        {
            return false;
        }
        long target = l.AttackTarget.Get(id, l.AttackTarget_TargetEntity);
        return target >= 0 && IsValidEntity(world, l, target)
            && !world.Teams.SameTeam(
                l.Team.Get(id, l.Team_TeamId),
                l.Team.Get(target, l.Team_TeamId));
    }

    private static bool IsValidEntity(SimWorld world, in OrderLayout l, long id) =>
        id >= 0 && world.IsAlive(id) && l.Position.Has(id);

    private static bool TryPosition(SimWorld world, in OrderLayout l, long id, out long cellX, out long cellY)
    {
        if (!IsValidEntity(world, l, id))
        {
            cellX = 0;
            cellY = 0;
            return false;
        }
        CellOf(world, l, id, out int x, out int y);
        cellX = x;
        cellY = y;
        return true;
    }

    private static void CellOf(SimWorld world, in OrderLayout l, long id, out int cellX, out int cellY)
    {
        cellX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        cellY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
    }

    private static long NearestEnemy(SimWorld world, in OrderLayout l, SpatialHash spatial, long attacker, long radiusCells)
    {
        if (radiusCells <= 0)
        {
            return -1;
        }
        long team = l.Team.Get(attacker, l.Team_TeamId);
        long x = l.Position.Get(attacker, l.Position_X);
        long y = l.Position.Get(attacker, l.Position_Y);
        List<long> candidates = _candidates ??= new List<long>();
        spatial.QueryRadius(x, y, Fixed.FromInt(radiusCells + 1), candidates);
        int attackerX = (int)Fixed.ToInt(x);
        int attackerY = (int)Fixed.ToInt(y);
        long best = -1;
        long bestCellDistance = 0;
        long bestDistanceSq = 0;
        foreach (long candidate in candidates)
        {
            if (candidate == attacker || !world.IsAlive(candidate))
            {
                continue;
            }
            if (!l.Health.Has(candidate)
                || !l.Position.Has(candidate))
            {
                continue;
            }
            if (world.Teams.SameTeam(
                team,
                l.Team.Get(candidate, l.Team_TeamId)))
            {
                continue;
            }
            long candidateX = l.Position.Get(candidate, l.Position_X);
            long candidateY = l.Position.Get(candidate, l.Position_Y);
            int cellDistance = Math.Max(
                Math.Abs((int)Fixed.ToInt(candidateX) - attackerX),
                Math.Abs((int)Fixed.ToInt(candidateY) - attackerY));
            if (cellDistance > radiusCells)
            {
                continue;
            }
            long deltaX = Fixed.Sub(candidateX, x);
            long deltaY = Fixed.Sub(candidateY, y);
            long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
            if (best < 0
                || cellDistance < bestCellDistance
                || (cellDistance == bestCellDistance && (distanceSq < bestDistanceSq || (distanceSq == bestDistanceSq && candidate < best))))
            {
                best = candidate;
                bestCellDistance = cellDistance;
                bestDistanceSq = distanceSq;
            }
        }
        return best;
    }
}
