using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 指令状态机：攻击移动 / 巡逻 / 守卫 / 跟随 / 原地待命 / 集结点。
/// 在 <see cref="MovementSystem"/> 之前执行，所有结算只用整数与实体 id 升序，纳入校验和。
/// </summary>
public static class OrderSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct OrderLayout
    {
        public readonly 攻地列 攻地;
        public readonly 攻击目标列 攻击目标;
        public readonly 战斗列 战斗;
        public readonly 交战列 交战;
        public readonly 生命列 生命;
        public readonly 移动列 移动;
        public readonly 指令列 指令;
        public readonly 位置列 位置;
        public readonly 集结点列 集结点;
        public readonly 修理列 修理;
        public readonly 施工列 施工;
        public readonly 采集列 采集;
        public readonly 阵营列 阵营;
        public readonly 贸易列 贸易;
        public readonly 速度列 速度;
        public readonly 僧侣列 僧侣;

        public OrderLayout(SimWorld world)
        {
            攻地 = new 攻地列(world);
            攻击目标 = new 攻击目标列(world);
            战斗 = new 战斗列(world);
            交战 = new 交战列(world);
            生命 = new 生命列(world);
            移动 = new 移动列(world);
            指令 = new 指令列(world);
            位置 = new 位置列(world);
            集结点 = new 集结点列(world);
            修理 = new 修理列(world);
            施工 = new 施工列(world);
            采集 = new 采集列(world);
            阵营 = new 阵营列(world);
            贸易 = new 贸易列(world);
            速度 = new 速度列(world);
            僧侣 = new 僧侣列(world);
        }
    }

    public const long TypeNone = 0;
    public const long TypeAttackMove = 1;
    public const long TypePatrol = 2;
    public const long TypeGuard = 3;
    public const long TypeFollow = 4;
    public const long TypeHold = 5;
    /// <summary>普通移动作为可排队指令时的类型；到达目标格后推进队列。</summary>
    public const long TypeMove = 6;
    /// <summary>排队版显式攻击：目标死亡后推进队列。</summary>
    public const long TypeAttack = 7;
    /// <summary>排队版采集：采集任务结束时推进队列。</summary>
    public const long TypeGather = 8;
    /// <summary>排队版施工：施工组件结束（完工或失效）后推进队列。</summary>
    public const long TypeConstruct = 9;
    /// <summary>排队版修理：修理组件结束后推进队列。</summary>
    public const long TypeRepair = 10;
    /// <summary>排队版编队移动：到达阵型槽位后推进队列，队列列里保存槽位与锚点。</summary>
    public const long TypeFormationMove = 11;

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
        ComponentStore orderStore = l.指令.组件.Store;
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
        l.攻击目标.组件.Detach(id);
        l.交战.组件.Detach(id);
        l.攻地.组件.Detach(id);
        if (l.战斗.组件.Has(id))
        {
            l.战斗.组件.Set(id, l.战斗.Stance, CombatStance.StandGround);
        }
    }

    public static void SetRally(SimWorld world, long id, long cellX, long cellY, long target)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.位置.组件.Has(id))
        {
            return;
        }
        l.集结点.组件.Attach(id);
        l.集结点.组件.Set(id, l.集结点.RallyX, cellX);
        l.集结点.组件.Set(id, l.集结点.RallyY, cellY);
        l.集结点.组件.Set(id, l.集结点.RallyTarget, target);
    }

    /// <summary>产出单位时按建筑的集结点下发一次指令；无集结点返回 false。</summary>
    public static bool ApplyRally(SimWorld world, long building, long unit)
    {
        var l = new OrderLayout(world);
        if (!l.集结点.组件.Has(building) || !world.IsAlive(unit))
        {
            return false;
        }
        long target = l.集结点.组件.Get(building, l.集结点.RallyTarget);
        long cellX = l.集结点.组件.Get(building, l.集结点.RallyX);
        long cellY = l.集结点.组件.Get(building, l.集结点.RallyY);
        if (target >= 0 && IsValidEntity(world, l, target))
        {
            // 村民集结点落在资源/猎物上时直接下发采集指令，投放点交给模拟层就近解析。
            if (GatherSystem.IsGatherer(world, unit) && GatherSystem.IsGatherable(world, target))
            {
                GatherSystem.IssueGather(world, unit, target, -1);
                return true;
            }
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
        if (!world.IsAlive(id) || !l.战斗.组件.Has(id))
        {
            return;
        }
        if (!CombatStance.IsValid(stance))
        {
            return;
        }
        l.战斗.组件.Set(id, l.战斗.Stance, stance);
        l.指令.组件.Detach(id);
        l.攻地.组件.Detach(id);
        if (l.交战.组件.Has(id))
        {
            l.交战.组件.Detach(id);
            l.移动.组件.Set(id, l.移动.Active, 0);
            l.速度.组件.Set(id, l.速度.X, 0);
            l.速度.组件.Set(id, l.速度.Y, 0);
        }
    }

    public static void IssueMove(SimWorld world, long id, long cellX, long cellY, bool queue = false)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.移动.组件.Has(id))
        {
            return;
        }
        if (queue)
        {
            // 有未完成指令或正在进行的移动时追加，当前任务结束后再依次执行。
            if (TryQueueAction(world, l, id, TypeMove, -1, cellX, cellY, 0, 0, 0))
            {
                return;
            }
            ClearOrders(id, l);
            ClearFormation(id, l);
            InterruptMonkConversion(id, l);
            Begin(world, l, id, TypeMove, -1, cellX, cellY, 0, 0, 0, false);
            return;
        }
        ClearOrders(id, l);
        ClearFormation(id, l);
        InterruptMonkConversion(id, l);
        l.移动.组件.Set(id, l.移动.TargetX, cellX);
        l.移动.组件.Set(id, l.移动.TargetY, cellY);
        l.移动.组件.Set(id, l.移动.Active, 1);
    }

    /// <summary>
    /// 编队移动：槽位已由模拟层按锚点展开，这里只登记「槽位 = 停靠点、锚点 = 共享流场目标」。
    /// 整队共享锚点流场，MovementSystem 在接近锚点时切换到局部槽位微调。
    /// 带排队标记时复用普通移动的追加语义：固化进行中的任务为队首，再把本段编队移动入队，
    /// 队列列里的 AuxX/AuxY 保存锚点、TargetX/TargetY 保存槽位，推进时按段重新展开。
    /// </summary>
    public static void IssueFormationMove(
        SimWorld world, long id, long slotX, long slotY, long anchorX, long anchorY, bool queue = false)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id) || !l.移动.组件.Has(id))
        {
            return;
        }
        if (queue && TryQueueAction(world, l, id, TypeFormationMove, -1, slotX, slotY, anchorX, anchorY, 0))
        {
            return;
        }
        ClearOrders(id, l);
        InterruptMonkConversion(id, l);
        Begin(world, l, id, TypeFormationMove, -1, slotX, slotY, anchorX, anchorY, 0, false);
        l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
        应用编队移动字段(l, id, slotX, slotY, anchorX, anchorY);
    }

    /// <summary>把当前段编队移动的槽位与锚点写入移动组件，供 MovementSystem 走向锚点流场。</summary>
    private static void 应用编队移动字段(
        in OrderLayout l, long id, long slotX, long slotY, long anchorX, long anchorY)
    {
        l.移动.组件.Set(id, l.移动.TargetX, slotX);
        l.移动.组件.Set(id, l.移动.TargetY, slotY);
        l.移动.组件.Set(id, l.移动.Active, 1);
        l.移动.组件.Set(id, l.移动.FormationActive, 1);
        l.移动.组件.Set(id, l.移动.FormationAnchorX, anchorX);
        l.移动.组件.Set(id, l.移动.FormationAnchorY, anchorY);
        l.移动.组件.Set(id, l.移动.FormationSlotX, slotX);
        l.移动.组件.Set(id, l.移动.FormationSlotY, slotY);
        ClearChase(id, l);
    }

    private static void ClearOrders(long id, OrderLayout l)
    {
        l.攻击目标.组件.Detach(id);
        l.交战.组件.Detach(id);
        l.指令.组件.Detach(id);
        l.修理.组件.Detach(id);
        l.贸易.组件.Detach(id);
        l.攻地.组件.Detach(id);
        ClearChase(id, l);
    }

    /// <summary>
    /// 普通移动/新指令要撤掉追击共享锚点：仅当该列已经存在且为激活态时才写 0，
    /// 避免给从未追击过的单位凭空建出锚点列、改变既有场景校验和。
    /// </summary>
    private static void ClearChase(long id, OrderLayout l)
    {
        if (l.移动.组件.Get(id, l.移动.ChaseActive) != 0)
        {
            l.移动.组件.Set(id, l.移动.ChaseActive, 0);
        }
    }

    /// <summary>
    /// 普通移动要撤掉编队路径：仅当该列已经存在且为激活态时才写 0，
    /// 避免给从未编队过的单位凭空建出阵型列、改变既有场景校验和。
    /// </summary>
    private static void ClearFormation(long id, OrderLayout l)
    {
        if (l.移动.组件.Get(id, l.移动.FormationActive) != 0)
        {
            l.移动.组件.Set(id, l.移动.FormationActive, 0);
        }
    }

    /// <summary>
    /// 移动指令打断招降：原作中僧侣移动会中断正在进行中的招降。仅在招降状态下
    /// 才回写状态列，避免给从未招降过的单位凭空写列、改变既有场景校验和。
    /// </summary>
    private static void InterruptMonkConversion(long id, OrderLayout l)
    {
        if (!l.僧侣.组件.Has(id))
        {
            return;
        }
        if (l.僧侣.组件.Get(id, l.僧侣.State) != MonkSystem.StateConverting)
        {
            return;
        }
        l.僧侣.组件.Set(id, l.僧侣.State, MonkSystem.StateIdle);
        l.僧侣.组件.Set(id, l.僧侣.TargetEntity, -1);
        l.僧侣.组件.Set(id, l.僧侣.ConvertProgress, 0);
    }

    public static void IssueStop(SimWorld world, long id)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id))
        {
            return;
        }
        l.攻击目标.组件.Detach(id);
        l.交战.组件.Detach(id);
        l.指令.组件.Detach(id);
        l.修理.组件.Detach(id);
        l.贸易.组件.Detach(id);
        l.攻地.组件.Detach(id);
        l.移动.组件.Set(id, l.移动.Active, 0);
        l.速度.组件.Set(id, l.速度.X, 0);
        l.速度.组件.Set(id, l.速度.Y, 0);
    }

    public static void IssueAttack(SimWorld world, long attacker, long target, bool queue = false)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(attacker) || !l.战斗.组件.Has(attacker))
        {
            return;
        }
        if (!world.IsAlive(target) || !l.生命.组件.Has(target))
        {
            return;
        }
        if (world.Teams.IsFriendly(
            l.阵营.组件.Get(attacker, l.阵营.TeamId),
            l.阵营.组件.Get(target, l.阵营.TeamId)))
        {
            return;
        }
        if (queue)
        {
            if (TryQueueAction(world, l, attacker, TypeAttack, target, 0, 0, 0, 0, 0))
            {
                return;
            }
            ClearOrders(attacker, l);
            Begin(world, l, attacker, TypeAttack, target, 0, 0, 0, 0, 0, false);
            return;
        }
        if (l.移动.组件.Has(attacker))
        {
            l.移动.组件.Set(attacker, l.移动.Active, 0);
            l.速度.组件.Set(attacker, l.速度.X, 0);
            l.速度.组件.Set(attacker, l.速度.Y, 0);
        }
        l.交战.组件.Detach(attacker);
        l.指令.组件.Detach(attacker);
        l.攻地.组件.Detach(attacker);
        l.攻击目标.组件.Attach(attacker);
        l.攻击目标.组件.Set(attacker, l.攻击目标.TargetEntity, target);
    }

    /// <summary>排队版采集：无未完成指令时直接进入采集，否则追加到当前任务之后。</summary>
    public static void IssueGatherQueued(SimWorld world, long villager, long node, long drop)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(villager) || !l.采集.组件.Has(villager) || !GatherSystem.IsGatherable(world, node))
        {
            return;
        }
        if (TryQueueAction(world, l, villager, TypeGather, node, 0, 0, 0, 0, drop))
        {
            return;
        }
        ClearOrders(villager, l);
        Begin(world, l, villager, TypeGather, node, 0, 0, 0, 0, drop, false);
    }

    /// <summary>排队版施工：无未完成指令时直接开工，否则追加到当前任务之后。</summary>
    public static void IssueConstructQueued(SimWorld world, long villager, long building)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(villager) || !l.移动.组件.Has(villager)
            || !world.IsAlive(building) || !world.HasComponent(building, SimComponents.Building))
        {
            return;
        }
        if (TryQueueAction(world, l, villager, TypeConstruct, building, 0, 0, 0, 0, 0))
        {
            return;
        }
        ClearOrders(villager, l);
        Begin(world, l, villager, TypeConstruct, building, 0, 0, 0, 0, 0, false);
    }

    /// <summary>排队版修理：无未完成指令时直接修理，否则追加到当前任务之后。</summary>
    public static bool IssueRepairQueued(SimWorld world, long villager, long target, long player)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(villager) || !l.采集.组件.Has(villager)
            || l.阵营.组件.Get(villager, l.阵营.TeamId) != player
            || !RepairSystem.CanRepair(world, villager, target))
        {
            return false;
        }
        if (TryQueueAction(world, l, villager, TypeRepair, target, 0, 0, 0, 0, 0))
        {
            return true;
        }
        ClearOrders(villager, l);
        Begin(world, l, villager, TypeRepair, target, 0, 0, 0, 0, 0, false);
        return true;
    }

    /// <summary>
    /// 「攻击地面」：仅具溅射能力的投石车/投石机可下达，落点用格坐标保存。
    /// 与显式攻击目标互斥，清理移动、接战和待执行队列。
    /// </summary>
    public static void IssueAttackGround(SimWorld world, long id, long cellX, long cellY)
    {
        var l = new OrderLayout(world);
        if (!world.IsAlive(id)
            || !l.战斗.组件.Has(id)
            || !l.位置.组件.Has(id))
        {
            return;
        }
        long unitType = l.战斗.组件.Get(id, l.战斗.UnitType);
        if (unitType != UnitDefs.Trebuchet && UnitDefs.基础溅射半径格数(unitType) <= 0)
        {
            return;
        }
        l.攻击目标.组件.Detach(id);
        l.交战.组件.Detach(id);
        l.指令.组件.Detach(id);
        StopMoving(world, l, id);
        l.攻地.组件.Attach(id);
        l.攻地.组件.Set(id, l.攻地.X, cellX);
        l.攻地.组件.Set(id, l.攻地.Y, cellY);
    }

    private static bool CanOrder(SimWorld world, in OrderLayout l, long id) =>
        world.IsAlive(id) && l.位置.组件.Has(id);

    private static bool CanMoveOrder(SimWorld world, in OrderLayout l, long id) =>
        CanOrder(world, l, id) && l.移动.组件.Has(id);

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
        l.指令.组件.Attach(id);
        if (queue && HasPendingOrder(world, l, id))
        {
            Enqueue(world, l, id, type, target, cellX, cellY, auxX, auxY, aux);
            return;
        }
        l.指令.组件.Set(id, l.指令.OrderType, type);
        l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
        l.指令.组件.Set(id, l.指令.TargetEntity, target);
        l.指令.组件.Set(id, l.指令.TargetX, cellX);
        l.指令.组件.Set(id, l.指令.TargetY, cellY);
        l.指令.组件.Set(id, l.指令.AuxX, auxX);
        l.指令.组件.Set(id, l.指令.AuxY, auxY);
        l.指令.组件.Set(id, l.指令.Aux, aux);
        if (!queue)
        {
            l.指令.组件.Set(id, l.指令.QueueCount, 0);
        }
    }

    private static bool HasPendingOrder(SimWorld world, in OrderLayout l, long id) =>
        l.指令.组件.Has(id)
        && l.指令.组件.Get(id, l.指令.OrderType) != TypeNone;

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
        long count = l.指令.组件.Get(id, l.指令.QueueCount);
        if (count < 0 || count >= SimComponents.QueueDepth)
        {
            return;
        }
        int slot = (int)count;
        l.指令.组件.Set(id, l.指令.QueueTypeColumns[slot], type);
        l.指令.组件.Set(id, l.指令.QueueTargetColumns[slot], target);
        l.指令.组件.Set(id, l.指令.QueueXColumns[slot], cellX);
        l.指令.组件.Set(id, l.指令.QueueYColumns[slot], cellY);
        l.指令.组件.Set(id, l.指令.QueueAuxXColumns[slot], auxX);
        l.指令.组件.Set(id, l.指令.QueueAuxYColumns[slot], auxY);
        l.指令.组件.Set(id, l.指令.QueueAuxColumns[slot], aux);
        l.指令.组件.Set(id, l.指令.QueueCount, count + 1);
    }

    /// <summary>
    /// 追加语义入口：已有未完成指令时直接入队；否则把当前进行中的任务（移动/采集/施工/修理/攻击）
    /// 固化成一条指令作为队首，再追加新任务。返回 true 表示已处理（调用方无需另起当前指令）。
    /// 都没有时为 false，由调用方把新任务设为当前指令。
    /// </summary>
    private static bool TryQueueAction(
        SimWorld world, in OrderLayout l, long id,
        long type, long target, long cellX, long cellY, long auxX, long auxY, long aux)
    {
        if (HasPendingOrder(world, l, id))
        {
            Enqueue(world, l, id, type, target, cellX, cellY, auxX, auxY, aux);
            return true;
        }
        if (TryMaterializeCurrent(world, l, id))
        {
            Enqueue(world, l, id, type, target, cellX, cellY, auxX, auxY, aux);
            return true;
        }
        return false;
    }

    /// <summary>
    /// 把单位当前正在做的事固化为一条等价指令（队首），供队列在其完成后继续推进。
    /// 优先级按「更具体的持续任务优先于底层移动」，避免把施工/采集误记成一次移动。
    /// </summary>
    private static bool TryMaterializeCurrent(SimWorld world, in OrderLayout l, long id)
    {
        if (l.施工.组件.Has(id))
        {
            Materialize(world, l, id, TypeConstruct, l.施工.组件.Get(id, l.施工.TargetBase), 0, 0, 0, 0, 0);
            return true;
        }
        if (l.修理.组件.Has(id))
        {
            Materialize(world, l, id, TypeRepair, l.修理.组件.Get(id, l.修理.TargetBase), 0, 0, 0, 0, 0);
            return true;
        }
        if (l.采集.组件.Has(id)
            && l.采集.组件.Get(id, l.采集.GatherState) != GatherSystem.GatherStateIdle)
        {
            Materialize(world, l, id, TypeGather,
                l.采集.组件.Get(id, l.采集.NodeEntity), 0, 0, 0, 0,
                l.采集.组件.Get(id, l.采集.DropEntity));
            return true;
        }
        if (l.攻击目标.组件.Has(id))
        {
            long target = l.攻击目标.组件.Get(id, l.攻击目标.TargetEntity);
            if (target >= 0)
            {
                Materialize(world, l, id, TypeAttack, target, 0, 0, 0, 0, 0);
                return true;
            }
        }
        if (l.移动.组件.Has(id) && l.移动.组件.Get(id, l.移动.Active) != 0)
        {
            if (l.移动.组件.Get(id, l.移动.FormationActive) != 0)
            {
                Materialize(world, l, id, TypeFormationMove, -1,
                    l.移动.组件.Get(id, l.移动.FormationSlotX), l.移动.组件.Get(id, l.移动.FormationSlotY),
                    l.移动.组件.Get(id, l.移动.FormationAnchorX), l.移动.组件.Get(id, l.移动.FormationAnchorY), 0);
                return true;
            }
            Materialize(world, l, id, TypeMove, -1,
                l.移动.组件.Get(id, l.移动.TargetX), l.移动.组件.Get(id, l.移动.TargetY), 0, 0, 0);
            return true;
        }
        return false;
    }

    /// <summary>固化当前任务：按正常入口写入指令字段，并把状态标成「已在进行」以免下一步重复派发。</summary>
    private static void Materialize(
        SimWorld world, in OrderLayout l, long id,
        long type, long target, long cellX, long cellY, long auxX, long auxY, long aux)
    {
        Begin(world, l, id, type, target, cellX, cellY, auxX, auxY, aux, false);
        l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
    }

    private static void Complete(SimWorld world, in OrderLayout l, long id)
    {
        StopMoving(world, l, id);
        long count = l.指令.组件.Get(id, l.指令.QueueCount);
        if (count <= 0)
        {
            l.指令.组件.Set(id, l.指令.OrderType, TypeNone);
            l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
            l.攻击目标.组件.Detach(id);
            return;
        }
        l.指令.组件.Set(id, l.指令.OrderType, l.指令.组件.Get(id, l.指令.QueueTypeColumns[0]));
        l.指令.组件.Set(id, l.指令.TargetEntity, l.指令.组件.Get(id, l.指令.QueueTargetColumns[0]));
        l.指令.组件.Set(id, l.指令.TargetX, l.指令.组件.Get(id, l.指令.QueueXColumns[0]));
        l.指令.组件.Set(id, l.指令.TargetY, l.指令.组件.Get(id, l.指令.QueueYColumns[0]));
        l.指令.组件.Set(id, l.指令.AuxX, l.指令.组件.Get(id, l.指令.QueueAuxXColumns[0]));
        l.指令.组件.Set(id, l.指令.AuxY, l.指令.组件.Get(id, l.指令.QueueAuxYColumns[0]));
        l.指令.组件.Set(id, l.指令.Aux, l.指令.组件.Get(id, l.指令.QueueAuxColumns[0]));
        for (int slot = 0; slot < count - 1; slot++)
        {
            CopySlot(world, l, id, slot + 1, slot);
        }
        int last = (int)(count - 1);
        l.指令.组件.Set(id, l.指令.QueueTypeColumns[last], TypeNone);
        l.指令.组件.Set(id, l.指令.QueueCount, count - 1);
        l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
    }

    private static void CopySlot(SimWorld world, in OrderLayout l, long id, int from, int to)
    {
        l.指令.组件.Set(id, l.指令.QueueTypeColumns[to], l.指令.组件.Get(id, l.指令.QueueTypeColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueTargetColumns[to], l.指令.组件.Get(id, l.指令.QueueTargetColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueXColumns[to], l.指令.组件.Get(id, l.指令.QueueXColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueYColumns[to], l.指令.组件.Get(id, l.指令.QueueYColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueAuxXColumns[to], l.指令.组件.Get(id, l.指令.QueueAuxXColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueAuxYColumns[to], l.指令.组件.Get(id, l.指令.QueueAuxYColumns[from]));
        l.指令.组件.Set(id, l.指令.QueueAuxColumns[to], l.指令.组件.Get(id, l.指令.QueueAuxColumns[from]));
    }

    private static void StepEntity(SimWorld world, in OrderLayout l, SpatialHash spatial, long id)
    {
        long type = l.指令.组件.Get(id, l.指令.OrderType);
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
            case TypeMove:
                StepMove(world, l, id);
                break;
            case TypeAttack:
                StepAttack(world, l, id);
                break;
            case TypeGather:
                StepGather(world, l, id);
                break;
            case TypeConstruct:
                StepConstruct(world, l, id);
                break;
            case TypeRepair:
                StepRepair(world, l, id);
                break;
            case TypeFormationMove:
                StepFormationMove(world, l, id);
                break;
        }
    }

    /// <summary>
    /// 编队移动的一步：新一段开始时把槽位与锚点写回移动组件，到达槽位后推进队列。
    /// 队列中每一段都各自携带锚点与槽位，推进时重新展开，不共享上一段的锚点。
    /// </summary>
    private static void StepFormationMove(SimWorld world, in OrderLayout l, long id)
    {
        long targetX = l.指令.组件.Get(id, l.指令.TargetX);
        long targetY = l.指令.组件.Get(id, l.指令.TargetY);
        long anchorX = l.指令.组件.Get(id, l.指令.AuxX);
        long anchorY = l.指令.组件.Get(id, l.指令.AuxY);
        if (l.指令.组件.Get(id, l.指令.OrderState) == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            应用编队移动字段(l, id, targetX, targetY, anchorX, anchorY);
        }
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            Complete(world, l, id);
        }
    }

    private static void StepMove(SimWorld world, in OrderLayout l, long id)
    {
        long targetX = l.指令.组件.Get(id, l.指令.TargetX);
        long targetY = l.指令.组件.Get(id, l.指令.TargetY);
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            Complete(world, l, id);
            return;
        }
        MoveTowards(world, l, id, targetX, targetY);
    }

    private static void StepAttack(SimWorld world, in OrderLayout l, long id)
    {
        long target = l.指令.组件.Get(id, l.指令.TargetEntity);
        if (l.指令.组件.Get(id, l.指令.OrderState) == StateIdle)
        {
            if (!IsValidEntity(world, l, target))
            {
                Complete(world, l, id);
                return;
            }
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            EnsureAttackTarget(l, id, target);
            return;
        }
        if (!IsValidEntity(world, l, target))
        {
            Complete(world, l, id);
            return;
        }
        EnsureAttackTarget(l, id, target);
    }

    private static void EnsureAttackTarget(in OrderLayout l, long id, long target)
    {
        if (!l.攻击目标.组件.Has(id))
        {
            l.攻击目标.组件.Attach(id);
            l.攻击目标.组件.Set(id, l.攻击目标.TargetEntity, target);
        }
    }

    private static void StepGather(SimWorld world, in OrderLayout l, long id)
    {
        if (l.指令.组件.Get(id, l.指令.OrderState) == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            GatherSystem.IssueGather(
                world, id, l.指令.组件.Get(id, l.指令.TargetEntity), l.指令.组件.Get(id, l.指令.Aux));
            return;
        }
        if (!l.采集.组件.Has(id)
            || l.采集.组件.Get(id, l.采集.GatherState) == GatherSystem.GatherStateIdle)
        {
            Complete(world, l, id);
        }
    }

    private static void StepConstruct(SimWorld world, in OrderLayout l, long id)
    {
        if (l.指令.组件.Get(id, l.指令.OrderState) == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            建筑系统.IssueConstruct(world, id, l.指令.组件.Get(id, l.指令.TargetEntity));
            return;
        }
        if (!l.施工.组件.Has(id))
        {
            Complete(world, l, id);
        }
    }

    private static void StepRepair(SimWorld world, in OrderLayout l, long id)
    {
        if (l.指令.组件.Get(id, l.指令.OrderState) == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            建筑系统.IssueRepair(world, id, l.指令.组件.Get(id, l.指令.TargetEntity), team);
            return;
        }
        if (!l.修理.组件.Has(id))
        {
            Complete(world, l, id);
        }
    }

    private static void StepAttackMove(SimWorld world, in OrderLayout l, SpatialHash spatial, long id)
    {
        long state = l.指令.组件.Get(id, l.指令.OrderState);
        if (state == StateEngaging)
        {
            if (HasExplicitTarget(world, l, id))
            {
                return;
            }
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            state = StateMoving;
        }
        if (state == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
        }
        long targetX = l.指令.组件.Get(id, l.指令.TargetX);
        long targetY = l.指令.组件.Get(id, l.指令.TargetY);
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            Complete(world, l, id);
            return;
        }
        long radius = l.指令.组件.Get(id, l.指令.Aux);
        // 攻击移动的索敌与自动索敌共用同一套按 id 与 tick 的相位节流：
        // 未轮到本 tick 时不查空间哈希，直接继续赶路，把「每 tick 每单位全半径查询」摊薄到 1/AcquireIntervalTicks。
        if (CombatSystem.是否到达索敌时机(world, id))
        {
            long enemy = NearestEnemy(world, l, spatial, id, radius);
            if (enemy >= 0)
            {
                l.指令.组件.Set(id, l.指令.OrderState, StateEngaging);
                StopMoving(world, l, id);
                l.攻击目标.组件.Attach(id);
                l.攻击目标.组件.Set(id, l.攻击目标.TargetEntity, enemy);
                return;
            }
        }
        MoveTowards(world, l, id, targetX, targetY);
    }

    private static void StepPatrol(SimWorld world, in OrderLayout l, long id)
    {
        long state = l.指令.组件.Get(id, l.指令.OrderState);
        if (state == StateIdle)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
        }
        long targetX = l.指令.组件.Get(id, l.指令.TargetX);
        long targetY = l.指令.组件.Get(id, l.指令.TargetY);
        CellOf(world, l, id, out int cellX, out int cellY);
        if (cellX == targetX && cellY == targetY)
        {
            long otherX = l.指令.组件.Get(id, l.指令.AuxX);
            long otherY = l.指令.组件.Get(id, l.指令.AuxY);
            l.指令.组件.Set(id, l.指令.AuxX, targetX);
            l.指令.组件.Set(id, l.指令.AuxY, targetY);
            l.指令.组件.Set(id, l.指令.TargetX, otherX);
            l.指令.组件.Set(id, l.指令.TargetY, otherY);
            targetX = otherX;
            targetY = otherY;
        }
        MoveTowards(world, l, id, targetX, targetY);
    }

    private static void StepGuard(SimWorld world, in OrderLayout l, long id)
    {
        long target = l.指令.组件.Get(id, l.指令.TargetEntity);
        long anchorX;
        long anchorY;
        if (target >= 0 && IsValidEntity(world, l, target) && TryPosition(world, l, target, out anchorX, out anchorY))
        {
            l.指令.组件.Set(id, l.指令.AuxX, anchorX);
            l.指令.组件.Set(id, l.指令.AuxY, anchorY);
        }
        else
        {
            anchorX = l.指令.组件.Get(id, l.指令.AuxX);
            anchorY = l.指令.组件.Get(id, l.指令.AuxY);
        }
        long leash = l.指令.组件.Get(id, l.指令.Aux);
        CellOf(world, l, id, out int cellX, out int cellY);
        long distance = Math.Max(Math.Abs(cellX - anchorX), Math.Abs(cellY - anchorY));
        if (distance > leash)
        {
            l.指令.组件.Set(id, l.指令.OrderState, StateReturning);
            MoveTowards(world, l, id, anchorX, anchorY);
            return;
        }
        long state = l.指令.组件.Get(id, l.指令.OrderState);
        if (state == StateReturning || state == StateMoving)
        {
            StopMoving(world, l, id);
            l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
        }
    }

    private static void StepFollow(SimWorld world, in OrderLayout l, long id)
    {
        long target = l.指令.组件.Get(id, l.指令.TargetEntity);
        if (target < 0 || !IsValidEntity(world, l, target) || !TryPosition(world, l, target, out long anchorX, out long anchorY))
        {
            Complete(world, l, id);
            return;
        }
        long gap = l.指令.组件.Get(id, l.指令.Aux);
        CellOf(world, l, id, out int cellX, out int cellY);
        long distance = Math.Max(Math.Abs(cellX - anchorX), Math.Abs(cellY - anchorY));
        if (distance > gap)
        {
            MoveTowards(world, l, id, anchorX, anchorY);
            l.指令.组件.Set(id, l.指令.OrderState, StateMoving);
            return;
        }
        StopMoving(world, l, id);
        l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
    }

    private static void StepHold(SimWorld world, in OrderLayout l, long id)
    {
        StopMoving(world, l, id);
        l.交战.组件.Detach(id);
        l.指令.组件.Set(id, l.指令.OrderState, StateIdle);
    }

    private static void MoveTowards(SimWorld world, in OrderLayout l, long id, long cellX, long cellY)
    {
        if (!l.移动.组件.Has(id))
        {
            return;
        }
        l.移动.组件.Set(id, l.移动.TargetX, cellX);
        l.移动.组件.Set(id, l.移动.TargetY, cellY);
        l.移动.组件.Set(id, l.移动.Active, 1);
        ClearChase(id, l);
        ClearFormation(id, l);
    }

    private static void StopMoving(SimWorld world, in OrderLayout l, long id)
    {
        if (l.移动.组件.Has(id))
        {
            l.移动.组件.Set(id, l.移动.Active, 0);
            l.速度.组件.Set(id, l.速度.X, 0);
            l.速度.组件.Set(id, l.速度.Y, 0);
        }
    }

    private static bool HasExplicitTarget(SimWorld world, in OrderLayout l, long id)
    {
        if (!l.攻击目标.组件.Has(id))
        {
            return false;
        }
        long target = l.攻击目标.组件.Get(id, l.攻击目标.TargetEntity);
        return target >= 0 && IsValidEntity(world, l, target)
            && !world.Teams.IsFriendly(
                l.阵营.组件.Get(id, l.阵营.TeamId),
                l.阵营.组件.Get(target, l.阵营.TeamId));
    }

    private static bool IsValidEntity(SimWorld world, in OrderLayout l, long id) =>
        id >= 0 && world.IsAlive(id) && l.位置.组件.Has(id);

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
        cellX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        cellY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
    }

    private static long NearestEnemy(SimWorld world, in OrderLayout l, SpatialHash spatial, long attacker, long radiusCells)
    {
        if (radiusCells <= 0)
        {
            return -1;
        }
        long team = l.阵营.组件.Get(attacker, l.阵营.TeamId);
        long x = l.位置.组件.Get(attacker, l.位置.X);
        long y = l.位置.组件.Get(attacker, l.位置.Y);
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
            if (!l.生命.组件.Has(candidate)
                || !l.位置.组件.Has(candidate))
            {
                continue;
            }
            if (!world.Teams.AreHostile(
                team,
                l.阵营.组件.Get(candidate, l.阵营.TeamId)))
            {
                continue;
            }
            long candidateX = l.位置.组件.Get(candidate, l.位置.X);
            long candidateY = l.位置.组件.Get(candidate, l.位置.Y);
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
