using Godot;

namespace AOE2Framework;

/// <summary>指令职责：把表现层操作封装成锁步指令提交，并给出可用性预判与本地权威读值。</summary>
public partial class GameBridge
{
    private void SubmitCommands(AoeSim.LockstepCommand[] commands)
    {
        if (commands.Length == 0)
        {
            return;
        }
        if (_联机会话.已连接)
        {
            if (_联机会话.观战者)
            {
                return;
            }
            _联机会话.客户端?.SubmitCommands(commands);
            return;
        }
        if (_session == null)
        {
            return;
        }
        var frame = new AoeSim.CommandFrame
        {
            Player = MyTeam,
            Turn = _session.Server.Turn,
            Commands = commands,
        };
        _session.Submit(frame);
    }

    public void 移动单位(long[] 编号列表, long 格X, long 格Y, bool 排队 = false) =>
        SubmitCommands(指令工厂.移动(MyTeam, 编号列表, 格X, 格Y, 排队));

    /// <summary>编队移动：只下发一个锚点格与阵型编号，槽位由模拟层展开，整队共享锚点流场。</summary>
    public void FormationMoveUnits(long[] ids, long formation, long cellX, long cellY) =>
        SubmitCommands(指令工厂.FormationMove(MyTeam, ids, cellX, cellY, formation));

    public void 攻击单位(long[] 编号列表, long 目标, bool 排队 = false) =>
        SubmitCommands(指令工厂.攻击(MyTeam, 编号列表, 目标, 排队));

    public void AttackGroundUnits(long[] ids, long cellX, long cellY) =>
        SubmitCommands(指令工厂.AttackGround(MyTeam, ids, cellX, cellY));

    public void 采集单位(long[] 编号列表, long 资源, bool 排队 = false) =>
        SubmitCommands(指令工厂.采集(MyTeam, 编号列表, 资源, 排队));

    /// <summary>村民驱赶动物：羊鹿被赶向目的地并自动采集，野猪被激怒后追击并被引向城镇中心。</summary>
    public void DriveUnits(long[] ids, long animal, long cellX, long cellY) =>
        SubmitCommands(指令工厂.Drive(MyTeam, ids, animal, cellX, cellY));

    /// <summary>僧侣对友军/己方建筑下达治疗；每个僧侣一条指令，非法目标由模拟层丢弃。</summary>
    public void HealUnits(long[] ids, long target) =>
        SubmitCommands(指令工厂.Heal(MyTeam, ids, target));

    /// <summary>僧侣对敌军下达招降；招降进度与打断由模拟层判定。</summary>
    public void ConvertUnits(long[] ids, long target) =>
        SubmitCommands(指令工厂.Convert(MyTeam, ids, target));

    /// <summary>僧侣前往拾取地面圣物；每个僧侣一条指令。</summary>
    public void PickupRelicUnits(long[] ids, long relic) =>
        SubmitCommands(指令工厂.PickupRelic(MyTeam, ids, relic));

    /// <summary>携带圣物的僧侣前往存放点（修道院/圣物槽）；每个僧侣一条指令。</summary>
    public void DepositRelicUnits(long[] ids, long slot) =>
        SubmitCommands(指令工厂.DepositRelic(MyTeam, ids, slot));

    public void StopUnits(long[] ids) => SubmitCommands(指令工厂.Stop(MyTeam, ids));

    /// <summary>切换选中单位战斗姿态：进攻 / 防御 / 坚守 / 不还击，由模拟层校验并随快照回传。</summary>
    public void SetStance(long[] ids, long stance) =>
        SubmitCommands(指令工厂.SetStance(MyTeam, ids, stance));

    public void 攻击移动单位(long[] 编号列表, long 格X, long 格Y, bool 排队 = false) =>
        SubmitCommands(指令工厂.攻击移动(MyTeam, 编号列表, 格X, 格Y, 排队));

    public void 巡逻单位(
        long[] 编号列表, long 首格X, long 首格Y, long 次格X, long 次格Y, bool 排队 = false) =>
        SubmitCommands(指令工厂.巡逻(MyTeam, 编号列表, 首格X, 首格Y, 次格X, 次格Y, 排队));

    public void 守卫单位(long[] 编号列表, long 目标, bool 排队 = false) =>
        SubmitCommands(指令工厂.守卫(MyTeam, 编号列表, 目标, 排队));

    public void 修理单位(long[] 编号列表, long 建筑, bool 排队 = false) =>
        SubmitCommands(指令工厂.修理(MyTeam, 编号列表, 建筑, 排队));

    public void 建造单位(long[] 编号列表, long 地基, bool 排队 = false) =>
        SubmitCommands(指令工厂.建造(MyTeam, 编号列表, 地基, 排队));

    /// <summary>设置己方城门状态：0 关 / 1 开 / 2 锁；每条城门一条指令，归属与合法性由模拟层校验。</summary>
    public void SetGateState(long[] ids, long state) =>
        SubmitCommands(指令工厂.ToggleGate(MyTeam, ids, state));

    public void DeleteUnits(long[] ids) => DeleteEntities(ids);

    /// <summary>删除本队任意实体（单位或建筑）：每实体一条删除指令，归属与合法性由模拟层校验。</summary>
    public void DeleteEntities(long[] ids) => SubmitCommands(指令工厂.Delete(MyTeam, ids));

    public void DeleteBuildings(long[] ids) => DeleteEntities(ids);

    /// <summary>把选中的单位驻入己方建筑，一单位一条命令；非法或已满的单位由模拟层丢弃。</summary>
    public void GarrisonUnits(long[] unitIds, long building) =>
        SubmitCommands(指令工厂.Garrison(MyTeam, unitIds, building));

    /// <summary>放出某己方建筑内的全部驻军。</summary>
    public void UngarrisonBuilding(long building) =>
        SubmitCommands(指令工厂.UngarrisonBuilding(MyTeam, building));

    public bool CanGarrisonUnit(long unit, long building)
    {
        if (_联机会话.已连接)
        {
            return true;
        }
        if (_session == null)
        {
            return false;
        }
        AoeSim.SimWorld world = _session.Server.Sim.World;
        return AoeSim.RamGarrisonSystem.IsRamCarrier(world, building)
            ? AoeSim.RamGarrisonSystem.CanGarrison(world, unit, building)
            : AoeSim.GarrisonSystem.CanGarrison(world, unit, building);
    }

    /// <summary>城镇警钟：召集本队村民进城镇中心，dismiss 为真时解除并恢复原工作。</summary>
    public void TownBell(bool dismiss) => SubmitCommands(指令工厂.TownBell(MyTeam, dismiss));

    /// <summary>本队闲置村民 id：未采集、未携带、未修理且未移动的村民。按实体 id 升序返回。</summary>
    public Godot.Collections.Array<long> IdleVillagerIds()
    {
        var result = new Godot.Collections.Array<long>();
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return result;
        }
        foreach (AoeSim.EntitySnapshot entity in frame.Entities)
        {
            if (entity.Team != MyTeam || entity.Kind != AoeSim.EntityKind.Villager)
            {
                continue;
            }
            if (entity.GatherState != AoeSim.GatherSystem.GatherStateIdle
                || entity.CarryAmount != 0
                || entity.RepairState != 0
                || entity.Moving != 0
                || entity.Constructing != 0)
            {
                continue;
            }
            result.Add(entity.Id);
        }
        return result;
    }

    /// <summary>本队闲置军事单位 id：含战斗组件且无指令、无攻击/交战目标、未移动、未施工。按实体 id 升序返回。</summary>
    public Godot.Collections.Array<long> IdleMilitaryIds()
    {
        var result = new Godot.Collections.Array<long>();
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return result;
        }
        foreach (AoeSim.EntitySnapshot entity in frame.Entities)
        {
            if (entity.Team != MyTeam || entity.Kind != AoeSim.EntityKind.Unit || entity.Idle == 0)
            {
                continue;
            }
            result.Add(entity.Id);
        }
        return result;
    }

    /// <summary>本队距目标格最近、未移动且未施工的可用村民 id，无则返回 -1；距离相同取 id 较小者。</summary>
    public long NearestAvailableVillager(long cellX, long cellY)
    {
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return -1;
        }
        double targetX = cellX + 0.5;
        double targetY = cellY + 0.5;
        long best = -1;
        double bestDistance = double.MaxValue;
        foreach (AoeSim.EntitySnapshot entity in frame.Entities)
        {
            if (entity.Team != MyTeam || entity.Kind != AoeSim.EntityKind.Villager)
            {
                continue;
            }
            if (entity.Moving != 0 || entity.Constructing != 0)
            {
                continue;
            }
            double offsetX = AoeSim.Fixed.ToFloat(entity.X) - targetX;
            double offsetY = AoeSim.Fixed.ToFloat(entity.Y) - targetY;
            double distance = offsetX * offsetX + offsetY * offsetY;
            if (distance < bestDistance
                || (distance == bestDistance && (best < 0 || entity.Id < best)))
            {
                bestDistance = distance;
                best = entity.Id;
            }
        }
        return best;
    }

    public void SetRally(long building, long cellX, long cellY) =>
        SetRally(building, cellX, cellY, -1);

    public void SetRally(long building, long cellX, long cellY, long target) =>
        SubmitCommands(指令工厂.SetRally(MyTeam, building, cellX, cellY, target));

    public void PlaceBuilding(long type, long cellX, long cellY) =>
        SubmitCommands(指令工厂.PlaceBuilding(MyTeam, type, cellX, cellY));

    public void ResearchTech(long techId) => SubmitCommands(指令工厂.ResearchTech(MyTeam, techId));

    public void AgeUp(long targetAge) => SubmitCommands(指令工厂.AgeUp(MyTeam, targetAge));

    public void Train(long building, long unitType) =>
        SubmitCommands(指令工厂.Train(MyTeam, building, unitType));

    /// <summary>取消训练：slot 0 为进行中的当前项，1..n 为排队位置，退款语义与 ProductionSystem.Cancel 一致。</summary>
    public void CancelTraining(long building, long slot) =>
        SubmitCommands(指令工厂.CancelTraining(MyTeam, building, slot));

    /// <summary>
    /// 给单个商队设贸易路线：右键目标市场/码头时只提交终点，
    /// 起点由模拟层按最近本队完工停靠建筑自动选定，商队随后来回产金。
    /// </summary>
    public void TradeRouteToTarget(long unit, long target) =>
        SubmitCommands(指令工厂.TradeRouteToTarget(MyTeam, unit, target));

    /// <summary>
    /// 建筑生产队列：slot 0 为当前项，1..n 为排队项，附带单位类型、单件剩余/总 tick。
    /// 本地对局直接读权威世界；联机瘦客户端只有快照，返回空，UI 退回快照中的队首信息。
    /// </summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> ProductionQueue(long building)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (_联机会话.已连接 || _session == null)
        {
            return result;
        }
        AoeSim.SimWorld world = _session.Server.Sim.World;
        if (!AoeSim.ProductionSystem.Has(world, building))
        {
            return result;
        }
        long current = world.GetValue(
            building, AoeSim.SimComponents.Production, AoeSim.SimComponents.ProdCurrent);
        if (current != AoeSim.ProductionSystem.None)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "slot", 0L },
                { "unit_type", current },
                { "ticks_left", world.GetValue(
                    building, AoeSim.SimComponents.Production, AoeSim.SimComponents.ProdTicksLeft) },
                { "ticks_total", world.GetValue(
                    building, AoeSim.SimComponents.Production, AoeSim.SimComponents.ProdTicksTotal) },
            });
        }
        long 建筑类型 = world.GetValue(
            building, AoeSim.SimComponents.Building, AoeSim.SimComponents.BuildingType);
        long count = world.GetValue(
            building, AoeSim.SimComponents.Production, AoeSim.SimComponents.ProdQueueCount);
        for (long index = 0; index < count; index++)
        {
            string column = AoeSim.SimComponents.ProdQueueColumns[(int)index];
            long unitType = world.GetValue(building, AoeSim.SimComponents.Production, column);
            long 建筑所属玩家 = world.GetValue(
                building, AoeSim.SimComponents.Team, AoeSim.SimComponents.TeamId);
            long ticks = AoeSim.ProductionSystem.有效训练耗时(
                world,
                建筑所属玩家,
                _session.Server.Sim.PlayerResearch(建筑所属玩家),
                unitType,
                建筑类型);
            result.Add(new Godot.Collections.Dictionary
            {
                { "slot", index + 1 },
                { "unit_type", unitType },
                { "ticks_left", ticks },
                { "ticks_total", ticks },
            });
        }
        return result;
    }

    /// <summary>把选中的陆地单位装上运输船，一单位一条命令。</summary>
    public void LoadTransport(long[] unitIds, long ship) =>
        SubmitCommands(指令工厂.LoadTransport(MyTeam, unitIds, ship));

    public void UnloadTransport(long ship) => SubmitCommands(指令工厂.UnloadTransport(MyTeam, ship));

    public bool CanTransportUnload(long ship)
    {
        if (_联机会话.已连接)
        {
            return true;
        }
        if (_session == null || _grid == null || _terrain == null)
        {
            return false;
        }
        return AoeSim.TransportSystem.CanUnload(
            _session.Server.Sim.World, _grid, _terrain, ship);
    }

    public bool CanTransportLoad(long unit, long ship)
    {
        if (_联机会话.已连接)
        {
            return true;
        }
        if (_session == null || _grid == null || _terrain == null)
        {
            return false;
        }
        return AoeSim.TransportSystem.CanLoad(
            _session.Server.Sim.World, _grid, _terrain, unit, ship);
    }

    public bool HasCompletedMarket
    {
        get
        {
            if (_联机会话.已连接)
            {
                AoeSim.SnapshotFrame? frame = ClientState?.Latest;
                if (frame == null)
                {
                    return false;
                }
                foreach (AoeSim.EntitySnapshot entity in frame.Entities)
                {
                    if (entity.Team == MyTeam
                        && entity.Kind == AoeSim.EntityKind.Building
                        && entity.BuildingType == AoeSim.BuildingTypes.Market
                        && entity.BuildingState == AoeSim.建筑系统.StateComplete)
                    {
                        return true;
                    }
                }
                return false;
            }
            return _session != null
                && AoeSim.MarketSystem.HasCompletedMarket(_session.Server.Sim.World, MyTeam);
        }
    }

    public long MarketBaseRate(long resource)
    {
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            if (player == null)
            {
                return AoeSim.MarketSystem.BaseRate;
            }
            return resource switch
            {
                AoeSim.GameSim.ResourceWood => player.Value.MarketWood,
                AoeSim.GameSim.ResourceFood => player.Value.MarketFood,
                AoeSim.GameSim.ResourceGold => player.Value.MarketGold,
                _ => player.Value.MarketStone,
            };
        }
        return _session == null
            ? AoeSim.MarketSystem.BaseRate
            : AoeSim.MarketSystem.Rate(_session.Server.Sim.World, MyTeam, resource);
    }

    public long MarketBuyRate(long resource) => MarketBaseRate(resource) + AoeSim.MarketSystem.BuySpread;

    public long MarketSellRate(long resource) => MarketBaseRate(resource) - AoeSim.MarketSystem.SellSpread;

    public bool CanMarketBuy(long resource, long amount)
    {
        if (amount <= 0 || amount > AoeSim.MarketSystem.MaxTradeAmount)
        {
            return false;
        }
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            if (player == null || !HasCompletedMarket)
            {
                return false;
            }
            long remoteCost = System.Math.Max(
                1, MarketBuyRate(resource) * amount / 100);
            return player.Value.Gold >= remoteCost;
        }
        if (_session == null)
        {
            return false;
        }
        AoeSim.GameSim sim = _session.Server.Sim;
        if (!AoeSim.MarketSystem.HasCompletedMarket(sim.World, MyTeam))
        {
            return false;
        }
        long cost = System.Math.Max(1, AoeSim.MarketSystem.BuyCost(sim.World, MyTeam, resource, amount));
        return sim.Resource(MyTeam, AoeSim.GameSim.ResourceGold) >= cost;
    }

    public bool CanMarketSell(long resource, long amount)
    {
        if (amount <= 0 || amount > AoeSim.MarketSystem.MaxTradeAmount)
        {
            return false;
        }
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            return player != null && HasCompletedMarket
                && MyResource(player.Value, resource) >= amount;
        }
        if (_session == null)
        {
            return false;
        }
        AoeSim.GameSim sim = _session.Server.Sim;
        if (!AoeSim.MarketSystem.HasCompletedMarket(sim.World, MyTeam))
        {
            return false;
        }
        if (sim.Resource(MyTeam, resource) < amount)
        {
            return false;
        }
        return AoeSim.MarketSystem.SellRevenue(sim.World, MyTeam, resource, amount) > 0;
    }

    public bool CanTribute(long target, long resource, long amount)
    {
        if (amount <= 0 || amount > AoeSim.MarketSystem.MaxTradeAmount)
        {
            return false;
        }
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            return player != null && target != MyTeam
                && MyResource(player.Value, resource) >= amount;
        }
        if (_session == null)
        {
            return false;
        }
        AoeSim.GameSim sim = _session.Server.Sim;
        if (target < 0 || target >= sim.Lockstep.PlayerCount || target == MyTeam)
        {
            return false;
        }
        return sim.Resource(MyTeam, resource) >= amount;
    }

    private static long MyResource(in AoeSim.PlayerSnapshot player, long resource) => resource switch
    {
        AoeSim.GameSim.ResourceWood => player.Wood,
        AoeSim.GameSim.ResourceFood => player.Food,
        AoeSim.GameSim.ResourceGold => player.Gold,
        _ => player.Stone,
    };

    public void MarketBuy(long resource, long amount) =>
        SubmitCommands(指令工厂.MarketBuy(MyTeam, resource, amount));

    public void MarketSell(long resource, long amount) =>
        SubmitCommands(指令工厂.MarketSell(MyTeam, resource, amount));

    public void Tribute(long target, long resource, long amount) =>
        SubmitCommands(指令工厂.Tribute(MyTeam, target, resource, amount));

    /// <summary>当前队伍进贡手续费百分比：联机读取自身快照位图，本地读取模拟进度。</summary>
    public long TributeFeePercent()
    {
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            if (player == null)
            {
                return AoeSim.MarketSystem.TributeFeeDefault;
            }
            return AoeSim.MarketSystem.TributeFeePercent(
                new AoeSim.研究位图(player.Value.Research, player.Value.ResearchHigh));
        }
        if (_session == null)
        {
            return AoeSim.MarketSystem.TributeFeeDefault;
        }
        return AoeSim.MarketSystem.TributeFeePercent(_session.Server.Sim.World, MyTeam);
    }

    public bool CanPlaceBuilding(long type, long cellX, long cellY) =>
        _grid != null
        && _terrain != null
        && (_session != null
            ? AoeSim.建筑系统.CanPlace(
                _session.Server.Sim.World, _grid, _terrain, type, (int)cellX, (int)cellY, MyTeam)
            : AoeSim.建筑系统.CanPlace(_grid, _terrain, type, (int)cellX, (int)cellY));

    public bool CanTrainBuilding(long building, long unitType) =>
        _联机会话.已连接 || (_session != null && _session.Server.Sim.CanTrain(building, MyTeam, unitType));

    /// <summary>玩家级自动重播开关：开启后己方空田在木材足够时自动续种。</summary>
    public void SetAutoReseed(bool enabled) =>
        SubmitCommands(指令工厂.SetAutoReseed(MyTeam, enabled));

    /// <summary>手动重播单个已完工且耗尽的己方农田：扣木材并重置食物节点，由模拟层校验。</summary>
    public void ReseedFarm(long building) =>
        SubmitCommands(指令工厂.ReseedFarm(MyTeam, building));

    /// <summary>修改与某玩家的外交关系：关系值取结盟/中立/敌对，由模拟层校验并生效。</summary>
    public void SetDiplomacyRelation(long target, long relation) =>
        SubmitCommands(指令工厂.SetDiplomacy(MyTeam, target, relation));

    public void Surrender() => SubmitCommands(指令工厂.Surrender(MyTeam));

    public void FastForward(int maxTicks)
    {
        if (_联机会话.已连接 || _session == null)
        {
            return;
        }
        for (int tick = 0; tick < maxTicks && !MatchEnded(); tick++)
        {
            _session.Step();
            if (_录像服务.有录制器)
            {
                _录像服务.记录Tick(_session.Server.Sim);
            }
        }
    }
}
