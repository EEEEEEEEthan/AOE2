namespace AoeSim;

/// <summary>
/// 锁步指令路由：public 指令方法保持既有签名，只做转发；真正的校验与状态改写落在对应 System。
/// 放置/城墙/城门 → <see cref="建筑系统"/>，贸易路线 → <see cref="TradeSystem"/>，
/// 僧侣 → <see cref="MonkSystem"/>，采集 → <see cref="GatherSystem"/>，
/// 移动/攻击/姿态/停止 → <see cref="OrderSystem"/>，训练 → <see cref="ProductionSystem"/>。
/// </summary>
public sealed partial class GameSim
{
    public void SetStance(long id, long stance) => OrderSystem.SetStance(World, id, stance);

    /// <summary>修改玩家对玩家的外交关系；合法性由 <see cref="TeamAlliance.SetRelation"/> 判定。</summary>
    public bool SetDiplomacyRelation(long player, long target, long relation) =>
        World.Teams.SetRelation(player, target, relation);

    public void Surrender(long team)
    {
        if (Match == null || Match.Ended || team < 0 || team >= Match.PlayerCount)
        {
            return;
        }
        PlayerState player = Match.Player(team);
        if (player.Defeated)
        {
            return;
        }
        player.Defeated = true;
        player.Surrendered = true;
    }

    public void IssueMove(long id, long cellX, long cellY, bool queue = false) =>
        OrderSystem.IssueMove(World, id, cellX, cellY, queue);

    /// <summary>
    /// 整队编队移动：按固定顺序为每个单位展开槽位，但全部共享同一个锚点格。
    /// 这是表现层多单位编队的唯一入口，避免逐单位不同落点把流场缓存击穿。
    /// </summary>
    public void IssueFormationMove(
        long[] ids, long anchorX, long anchorY, long formation, bool queue = false)
    {
        for (int index = 0; index < ids.Length; index++)
        {
            IssueFormationUnit(ids[index], anchorX, anchorY, formation, ids.Length, index, queue);
        }
    }

    private void IssueFormationUnit(
        long id, long anchorX, long anchorY, long formation, int count, int index, bool queue = false)
    {
        FormationLayout.Offset(formation, count, index, out int offsetX, out int offsetY);
        long slotX = anchorX + offsetX;
        long slotY = anchorY + offsetY;
        if (Grid.Width > 0 && Grid.Height > 0
            && (slotX < 0 || slotY < 0 || slotX >= Grid.Width || slotY >= Grid.Height))
        {
            slotX = anchorX;
            slotY = anchorY;
        }
        OrderSystem.IssueFormationMove(World, id, slotX, slotY, anchorX, anchorY, queue);
    }

    public long IssuePlaceBuilding(long type, int cellX, int cellY, long player) =>
        建筑系统.IssuePlace(this, type, cellX, cellY, player);

    public bool CanTrain(long building, long player, long unitType)
    {
        if (!World.IsAlive(building) || !World.HasComponent(building, SimComponents.Building))
        {
            return false;
        }
        if (World.GetValue(building, SimComponents.Team, SimComponents.TeamId) != player)
        {
            return false;
        }
        if (World.GetValue(building, SimComponents.Building, SimComponents.State) != 建筑系统.StateComplete)
        {
            return false;
        }
        long buildingType = World.GetValue(building, SimComponents.Building, SimComponents.BuildingType);
        return UnitCatalog.是否可训练(this, player, buildingType, unitType);
    }

    /// <summary>训练指令入口：改为入队，由 <see cref="ProductionSystem"/> 计时后出生。</summary>
    public bool TrainUnit(long building, long player, long unitType) =>
        CanTrain(building, player, unitType) && ProductionSystem.Train(this, building, unitType);

    /// <summary>在建筑生产队列里排入一个单位；成功后立即扣费。</summary>
    public bool Train(long building, long unitType) => ProductionSystem.Train(this, building, unitType);

    /// <summary>取消训练：slot 0 为进行中项，1..n 为排队位置（1 最前），按原价退款。</summary>
    public bool CancelTraining(long building, long slot) => ProductionSystem.Cancel(this, building, slot);

    public bool SetRepeatProduction(long building, bool repeat) =>
        ProductionSystem.SetRepeat(World, building, repeat);

    public long[] IssuePlaceWallSegment(
        long type, int startX, int startY, int endX, int endY, long player) =>
        建筑系统.IssuePlaceWallSegment(this, type, startX, startY, endX, endY, player);

    public bool IssueToggleGate(long gate, long player, long targetState) =>
        建筑系统.IssueToggleGate(this, gate, player, targetState);

    public bool IssueReseedFarm(long building, long player) =>
        建筑系统.IssueReseedFarm(this, building, player);

    public void IssueConstruct(long villager, long building, bool queue = false)
    {
        if (queue)
        {
            OrderSystem.IssueConstructQueued(World, villager, building);
            return;
        }
        建筑系统.IssueConstruct(World, villager, building);
    }

    public bool IssueRepair(long villager, long building, long player, bool queue = false) =>
        queue
            ? OrderSystem.IssueRepairQueued(World, villager, building, player)
            : 建筑系统.IssueRepair(World, villager, building, player);

    public void IssueAttack(long attacker, long target, bool queue = false) =>
        OrderSystem.IssueAttack(World, attacker, target, queue);

    public void IssueAttackGround(long attacker, long cellX, long cellY) =>
        OrderSystem.IssueAttackGround(World, attacker, cellX, cellY);

    public void IssueGather(long villager, long node, long drop, bool queue = false)
    {
        if (queue)
        {
            OrderSystem.IssueGatherQueued(World, villager, node, drop);
            return;
        }
        GatherSystem.IssueGather(World, villager, node, drop);
    }

    /// <summary>驱赶/诱捕中立动物；cellX/cellY 越界时动物或被诱村民自动前往最近己方食物投放点。</summary>
    public void IssueDrive(long villager, long animal, long cellX, long cellY) =>
        BeastSystem.IssueDrive(this, villager, animal, cellX, cellY);

    public void IssueHeal(long monk, long target) =>
        MonkSystem.IssueHeal(World, monk, target);

    public void IssueConvert(long monk, long target) =>
        MonkSystem.IssueConvert(World, monk, target);

    public void IssuePickupRelic(long monk, long relic) =>
        MonkSystem.IssuePickupRelic(World, monk, relic);

    public void IssueDepositRelic(long monk, long slot) =>
        MonkSystem.IssueDepositRelic(World, monk, slot);

    public void Stop(long id) => OrderSystem.IssueStop(World, id);

    /// <summary>
    /// 删除己方实体：建筑交给 <see cref="建筑系统.Delete"/> 释放占地/人口/驻军并结算地基退款，
    /// 其余按单位处理。
    /// </summary>
    public bool DeleteEntity(long id)
    {
        if (!World.IsAlive(id))
        {
            return false;
        }
        if (World.HasComponent(id, SimComponents.Building))
        {
            return 建筑系统.Delete(this, id);
        }
        return DeleteUnit(id);
    }

    /// <summary>删除己方单位：运输船先沉没乘员，再归还人口并销毁实体。</summary>
    public bool DeleteUnit(long id)
    {
        if (!World.IsAlive(id) || World.HasComponent(id, SimComponents.Building))
        {
            return false;
        }
        if (World.HasComponent(id, SimComponents.Transport))
        {
            TransportSystem.SinkPassengers(World, id);
        }
        if (RamGarrisonSystem.IsRamCarrier(World, id))
        {
            RamGarrisonSystem.KillPassengers(World, id);
        }
        PopulationSystem.Release(World, id);
        World.Despawn(id);
        return true;
    }

    public void IssueAttackMove(long id, long cellX, long cellY) =>
        OrderSystem.IssueAttackMove(World, id, cellX, cellY, 0, false);

    public void IssuePatrol(long id, long firstX, long firstY, long secondX, long secondY) =>
        OrderSystem.IssuePatrol(World, id, firstX, firstY, secondX, secondY, false);

    public void IssueGuard(long id, long target) =>
        OrderSystem.IssueGuard(World, id, target, 0, false);

    public void IssueFollow(long id, long target) =>
        OrderSystem.IssueFollow(World, id, target, 0, false);

    public void IssueHold(long id) => OrderSystem.IssueHold(World, id, false);

    /// <summary>把己方单位收入可驻军建筑或己方冲车：建筑每多驻一人就多射一支箭，冲车按人数提速。</summary>
    public bool IssueGarrison(long unit, long carrier) =>
        RamGarrisonSystem.IsRamCarrier(World, carrier)
            ? RamGarrisonSystem.TryGarrison(World, unit, carrier)
            : GarrisonSystem.TryGarrison(World, unit, carrier, false);

    /// <summary>解除单个单位的驻军，在建筑/冲车周边就近落位。</summary>
    public bool IssueUngarrison(long unit)
    {
        if (World.IsAlive(unit)
            && World.HasComponent(unit, SimComponents.Garrisoned)
            && RamGarrisonSystem.IsRamCarrier(
                World, World.GetValue(unit, SimComponents.Garrisoned, SimComponents.TargetEntity)))
        {
            return RamGarrisonSystem.Release(World, Grid, Terrain, unit);
        }
        return GarrisonSystem.Release(World, Grid, Terrain, unit);
    }

    /// <summary>放出某载体内的全部驻军，逐个落位到载体周边。</summary>
    public int IssueUngarrisonBuilding(long carrier) =>
        RamGarrisonSystem.IsRamCarrier(World, carrier)
            ? RamGarrisonSystem.ReleaseAll(World, Grid, Terrain, carrier)
            : GarrisonSystem.放出全部驻军(World, Grid, Terrain, carrier);

    /// <summary>把本队陆地单位装上运输船；要求船靠岸/临码头、单位在船边且船未满载。</summary>
    public bool IssueTransportLoad(long unit, long ship) =>
        TransportSystem.TryLoad(World, Grid, Terrain, unit, ship);

    /// <summary>把船上乘员卸载到船体周边的合法陆地格，装不下的留在船上；船未靠岸时拒绝。</summary>
    public int IssueTransportUnload(long ship) =>
        TransportSystem.TryUnload(World, Grid, Terrain, ship);

    /// <summary>城镇警钟：召集本玩家村民进最近的城镇中心；dismiss 为真时解除并恢复其原工作。</summary>
    public int IssueTownBell(long player, bool dismiss)
    {
        if (player < 0 || player >= Lockstep.PlayerCount)
        {
            return 0;
        }
        return dismiss
            ? GarrisonSystem.DismissTownBell(World, Grid, Terrain, player)
            : GarrisonSystem.SummonTownBell(World, Grid, Terrain, player);
    }

    public void IssueSetRally(long building, long cellX, long cellY, long target) =>
        OrderSystem.SetRally(World, building, cellX, cellY, target);

    public bool ApplyRallyTo(long building, long unit) =>
        OrderSystem.ApplyRally(World, building, unit);

    /// <summary>设定贸易路线，随后由 <see cref="TradeSystem"/> 自动往返产金。</summary>
    public bool IssueTradeRoute(long cart, long homeMarket, long targetMarket) =>
        TradeSystem.IssueRoute(World, cart, homeMarket, targetMarket);

    /// <summary>以目标市场/码头为终点，起点自动取最近本队完工停靠建筑，随后自动往返产金。</summary>
    public bool IssueTradeRouteToTarget(long unit, long target) =>
        TradeSystem.IssueRouteToTarget(World, unit, target);

    /// <summary>
    /// 服务器权威校验：指令玩家必须落在本局玩家范围内；作用于实体的指令还要求该实体属于该玩家。
    /// 作用于玩家的指令（投降/时代/科技/放置建筑）只校验玩家本身。
    /// </summary>
    public bool IsCommandAllowed(LockstepCommand command)
    {
        if (command.Player < 0 || command.Player >= Lockstep.PlayerCount)
        {
            return false;
        }
        if (IsPlayerCommand(command.Kind))
        {
            return true;
        }
        if (!IsEntityCommand(command.Kind) || !World.IsAlive(command.Entity))
        {
            return false;
        }
        return World.HasComponent(command.Entity, SimComponents.Team)
            && World.GetValue(command.Entity, SimComponents.Team, SimComponents.TeamId) == command.Player;
    }

    private static bool IsPlayerCommand(long kind) =>
        kind == LockstepCommand.KindSurrender
        || kind == LockstepCommand.KindAgeUp
        || kind == LockstepCommand.KindResearch
        || kind == LockstepCommand.KindCancelResearch
        || kind == LockstepCommand.KindPlaceBuilding
        || kind == LockstepCommand.KindPlaceWallSegment
        || kind == LockstepCommand.KindTownBell
        || kind == LockstepCommand.KindMarketBuy
        || kind == LockstepCommand.KindMarketSell
        || kind == LockstepCommand.KindTribute
        || kind == LockstepCommand.KindSetAutoReseed
        || kind == LockstepCommand.KindSetDiplomacy;

    private static bool IsEntityCommand(long kind) =>
        kind == LockstepCommand.KindMove
        || kind == LockstepCommand.KindFormationMove
        || kind == LockstepCommand.KindAttack
        || kind == LockstepCommand.KindAttackGround
        || kind == LockstepCommand.KindStop
        || kind == LockstepCommand.KindGather
        || kind == LockstepCommand.KindDrive
        || kind == LockstepCommand.KindHeal
        || kind == LockstepCommand.KindConvert
        || kind == LockstepCommand.KindPickupRelic
        || kind == LockstepCommand.KindDepositRelic
        || kind == LockstepCommand.KindStance
        || kind == LockstepCommand.KindAttackMove
        || kind == LockstepCommand.KindPatrol
        || kind == LockstepCommand.KindGuard
        || kind == LockstepCommand.KindFollow
        || kind == LockstepCommand.KindHold
        || kind == LockstepCommand.KindSetRally
        || kind == LockstepCommand.KindConstruct
        || kind == LockstepCommand.KindReseedFarm
        || kind == LockstepCommand.KindGarrison
        || kind == LockstepCommand.KindUngarrison
        || kind == LockstepCommand.KindUngarrisonBuilding
        || kind == LockstepCommand.KindRepair
        || kind == LockstepCommand.KindTradeRoute
        || kind == LockstepCommand.KindToggleGate
        || kind == LockstepCommand.KindTransportLoad
        || kind == LockstepCommand.KindTransportUnload
        || kind == LockstepCommand.KindTrain
        || kind == LockstepCommand.KindCancelTrain
        || kind == LockstepCommand.KindDelete;

    public bool ApplyCommand(LockstepCommand command)
    {
        if (!IsCommandAllowed(command))
        {
            return false;
        }
        switch (command.Kind)
        {
            case LockstepCommand.KindMove:
                IssueMove(command.Entity, command.CellX, command.CellY, command.Queue != 0);
                break;
            case LockstepCommand.KindFormationMove:
            {
                // 新版编队指令把阵型序号放在 Stance、排队标记放在 Queue；
                // 旧录像/存档中 Stance 为 -1，序号仍留在 Queue 且不支持排队，按旧语义归一化。
                bool 新版 = command.Stance >= 0;
                long 序号 = 新版 ? command.Stance : command.Queue;
                IssueFormationUnit(
                    command.Entity, command.CellX, command.CellY,
                    command.Aux, (int)command.DropEntity, (int)序号, 新版 && command.Queue != 0);
                break;
            }
            case LockstepCommand.KindAttack:
                IssueAttack(command.Entity, command.TargetEntity, command.Queue != 0);
                break;
            case LockstepCommand.KindAttackGround:
                IssueAttackGround(command.Entity, command.CellX, command.CellY);
                break;
            case LockstepCommand.KindStop:
                Stop(command.Entity);
                break;
            case LockstepCommand.KindGather:
                IssueGather(command.Entity, command.TargetEntity, command.DropEntity, command.Queue != 0);
                break;
            case LockstepCommand.KindDrive:
                IssueDrive(command.Entity, command.TargetEntity, command.CellX, command.CellY);
                break;
            case LockstepCommand.KindSurrender:
                Surrender(command.Player);
                break;
            case LockstepCommand.KindHeal:
                IssueHeal(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindConvert:
                IssueConvert(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindPickupRelic:
                IssuePickupRelic(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindDepositRelic:
                IssueDepositRelic(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindStance:
                SetStance(command.Entity, command.Stance);
                break;
            case LockstepCommand.KindAttackMove:
                OrderSystem.IssueAttackMove(
                    World, command.Entity, command.CellX, command.CellY, command.Aux, command.Queue != 0);
                break;
            case LockstepCommand.KindPatrol:
                OrderSystem.IssuePatrol(
                    World, command.Entity, command.CellX, command.CellY,
                    command.Cell2X, command.Cell2Y, command.Queue != 0);
                break;
            case LockstepCommand.KindGuard:
                OrderSystem.IssueGuard(
                    World, command.Entity, command.TargetEntity, command.Aux, command.Queue != 0);
                break;
            case LockstepCommand.KindFollow:
                OrderSystem.IssueFollow(
                    World, command.Entity, command.TargetEntity, command.Aux, command.Queue != 0);
                break;
            case LockstepCommand.KindHold:
                OrderSystem.IssueHold(World, command.Entity, command.Queue != 0);
                break;
            case LockstepCommand.KindSetRally:
                OrderSystem.SetRally(World, command.Entity, command.CellX, command.CellY, command.TargetEntity);
                break;
            case LockstepCommand.KindAgeUp:
                AgeUp(command.Player, command.Aux);
                break;
            case LockstepCommand.KindResearch:
                Research(command.Player, command.Aux);
                break;
            case LockstepCommand.KindCancelResearch:
                CancelResearch(command.Player, command.Entity);
                break;
            case LockstepCommand.KindPlaceBuilding:
                IssuePlaceBuilding(command.Aux, (int)command.CellX, (int)command.CellY, command.Player);
                break;
            case LockstepCommand.KindPlaceWallSegment:
                IssuePlaceWallSegment(
                    command.Aux,
                    (int)command.CellX,
                    (int)command.CellY,
                    (int)command.Cell2X,
                    (int)command.Cell2Y,
                    command.Player);
                break;
            case LockstepCommand.KindConstruct:
                IssueConstruct(command.Entity, command.TargetEntity, command.Queue != 0);
                break;
            case LockstepCommand.KindReseedFarm:
                IssueReseedFarm(command.Entity, command.Player);
                break;
            case LockstepCommand.KindGarrison:
                IssueGarrison(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindUngarrison:
                IssueUngarrison(command.Entity);
                break;
            case LockstepCommand.KindUngarrisonBuilding:
                IssueUngarrisonBuilding(command.Entity);
                break;
            case LockstepCommand.KindTownBell:
                IssueTownBell(command.Player, command.Aux != 0);
                break;
            case LockstepCommand.KindRepair:
                IssueRepair(command.Entity, command.TargetEntity, command.Player, command.Queue != 0);
                break;
            case LockstepCommand.KindMarketBuy:
                return MarketSystem.Buy(this, command.Player, command.Aux, command.CellX);
            case LockstepCommand.KindMarketSell:
                return MarketSystem.Sell(this, command.Player, command.Aux, command.CellX);
            case LockstepCommand.KindTribute:
                return MarketSystem.Tribute(
                    this, command.Player, command.Aux, command.CellX, command.CellY);
            case LockstepCommand.KindTradeRoute:
                // DropEntity < 0 表示只给终点，起点由服务器按最近本队完工停靠建筑自动选定。
                if (command.DropEntity < 0)
                {
                    IssueTradeRouteToTarget(command.Entity, command.TargetEntity);
                }
                else
                {
                    IssueTradeRoute(command.Entity, command.TargetEntity, command.DropEntity);
                }
                break;
            case LockstepCommand.KindToggleGate:
                IssueToggleGate(command.Entity, command.Player, command.Aux);
                break;
            case LockstepCommand.KindSetAutoReseed:
                IssueSetAutoReseed(command.Player, command.Aux != 0);
                break;
            case LockstepCommand.KindSetDiplomacy:
                SetDiplomacyRelation(command.Player, command.TargetEntity, command.Aux);
                break;
            case LockstepCommand.KindTransportLoad:
                IssueTransportLoad(command.Entity, command.TargetEntity);
                break;
            case LockstepCommand.KindTransportUnload:
                IssueTransportUnload(command.Entity);
                break;
            case LockstepCommand.KindTrain:
                TrainUnit(command.Entity, command.Player, command.Aux);
                break;
            case LockstepCommand.KindCancelTrain:
                CancelTraining(command.Entity, command.CellX);
                break;
            case LockstepCommand.KindDelete:
                DeleteEntity(command.Entity);
                break;
        }
        return true;
    }
}
