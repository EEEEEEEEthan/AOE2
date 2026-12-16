namespace AOE2Framework;

/// <summary>
/// 把表现层操作翻译成锁步指令的唯一出口。纯函数：只按入参构造 <see cref="AoeSim.LockstepCommand"/>，
/// 不接触任何会话状态，玩家归属与合法性仍由模拟层校验。
/// </summary>
internal static class 指令工厂
{
    private static AoeSim.LockstepCommand[] PerEntity(
        long[] ids, System.Func<long, AoeSim.LockstepCommand> build)
    {
        var commands = new AoeSim.LockstepCommand[ids.Length];
        for (int index = 0; index < ids.Length; index++)
        {
            commands[index] = build(ids[index]);
        }
        return commands;
    }

    private static AoeSim.LockstepCommand[] Single(AoeSim.LockstepCommand command) => new[] { command };

    public static AoeSim.LockstepCommand[] 移动(
        long 队伍, long[] 编号列表, long 格X, long 格Y, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindMove, 编号, 格X, 格Y, queue: 排队 ? 1 : 0));

    /// <summary>
    /// 编队移动：每条指令携带锚点、阵型编号、队伍人数与序号，模拟层据此展开各自槽位，
    /// 但整队共享同一个锚点格，只会建一张流场。序号放在 Stance 字段、排队标记放在 Queue 字段，
    /// 序号即单位在阵型中的位置，固定顺序保证确定性。
    /// </summary>
    public static AoeSim.LockstepCommand[] FormationMove(
        long team, long[] ids, long cellX, long cellY, long formation, bool 排队 = false)
    {
        var commands = new AoeSim.LockstepCommand[ids.Length];
        for (int index = 0; index < ids.Length; index++)
        {
            commands[index] = new AoeSim.LockstepCommand(
                team, AoeSim.LockstepCommand.KindFormationMove, ids[index],
                cellX, cellY, -1, ids.Length, index, 0, 0, formation, 排队 ? 1 : 0);
        }
        return commands;
    }

    public static AoeSim.LockstepCommand[] 攻击(
        long 队伍, long[] 编号列表, long 目标, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindAttack, 编号, 0, 0, 目标, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] AttackGround(long team, long[] ids, long cellX, long cellY) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindAttackGround, id, cellX, cellY));

    public static AoeSim.LockstepCommand[] 采集(
        long 队伍, long[] 编号列表, long 资源, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindGather, 编号, 0, 0, 资源, -1, queue: 排队 ? 1 : 0));

    /// <summary>驱赶/诱捕中立动物：每个村民一条指令，目标动物与目的地一并携带。</summary>
    public static AoeSim.LockstepCommand[] Drive(long team, long[] ids, long animal, long cellX, long cellY) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindDrive, id, cellX, cellY, animal));

    public static AoeSim.LockstepCommand[] Heal(long team, long[] ids, long target) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindHeal, id, 0, 0, target));

    public static AoeSim.LockstepCommand[] Convert(long team, long[] ids, long target) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindConvert, id, 0, 0, target));

    public static AoeSim.LockstepCommand[] PickupRelic(long team, long[] ids, long relic) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindPickupRelic, id, 0, 0, relic));

    public static AoeSim.LockstepCommand[] DepositRelic(long team, long[] ids, long slot) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindDepositRelic, id, 0, 0, slot));

    public static AoeSim.LockstepCommand[] Stop(long team, long[] ids) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindStop, id));

    /// <summary>切换交战姿态：每个单位一条指令，目标姿态放在 Stance 字段，合法性由模拟层校验。</summary>
    public static AoeSim.LockstepCommand[] SetStance(long team, long[] ids, long stance) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindStance, id, 0, 0, -1, -1, stance));

    public static AoeSim.LockstepCommand[] 攻击移动(
        long 队伍, long[] 编号列表, long 格X, long 格Y, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindAttackMove, 编号, 格X, 格Y, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] 巡逻(
        long 队伍, long[] 编号列表,
        long 首格X, long 首格Y, long 次格X, long 次格Y, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindPatrol, 编号,
            首格X, 首格Y, -1, -1, -1, 次格X, 次格Y, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] 守卫(
        long 队伍, long[] 编号列表, long 目标, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindGuard, 编号, 0, 0, 目标, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] 修理(
        long 队伍, long[] 编号列表, long 建筑, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindRepair, 编号, 0, 0, 建筑, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] 建造(
        long 队伍, long[] 编号列表, long 地基, bool 排队 = false) =>
        PerEntity(编号列表, 编号 => new AoeSim.LockstepCommand(
            队伍, AoeSim.LockstepCommand.KindConstruct, 编号, 0, 0, 地基, queue: 排队 ? 1 : 0));

    public static AoeSim.LockstepCommand[] Delete(long team, long[] ids) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindDelete, id));

    public static AoeSim.LockstepCommand[] Garrison(long team, long[] ids, long building) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindGarrison, id, 0, 0, building));

    public static AoeSim.LockstepCommand[] LoadTransport(long team, long[] ids, long ship) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindTransportLoad, id, 0, 0, ship));

    public static AoeSim.LockstepCommand[] UngarrisonBuilding(long team, long building) =>
        Single(new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindUngarrisonBuilding, building));

    public static AoeSim.LockstepCommand[] TownBell(long team, bool dismiss) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindTownBell, -1, 0, 0, -1, -1, -1, 0, 0, dismiss ? 1 : 0));

    public static AoeSim.LockstepCommand[] SetRally(long team, long building, long cellX, long cellY, long target) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindSetRally, building, cellX, cellY, target));

    public static AoeSim.LockstepCommand[] PlaceBuilding(long team, long type, long cellX, long cellY) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindPlaceBuilding, -1, cellX, cellY, -1, -1, -1, 0, 0, type));

    public static AoeSim.LockstepCommand[] ResearchTech(long team, long techId) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindResearch, -1, 0, 0, -1, -1, -1, 0, 0, techId));

    public static AoeSim.LockstepCommand[] AgeUp(long team, long targetAge) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindAgeUp, -1, 0, 0, -1, -1, -1, 0, 0, targetAge));

    public static AoeSim.LockstepCommand[] Train(long team, long building, long unitType) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindTrain, building, 0, 0, -1, -1, -1, 0, 0, unitType));

    public static AoeSim.LockstepCommand[] CancelTraining(long team, long building, long slot) =>
        Single(new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindCancelTrain, building, slot));

    public static AoeSim.LockstepCommand[] TradeRouteToTarget(long team, long unit, long target) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindTradeRoute, unit, 0, 0, target, -1));

    public static AoeSim.LockstepCommand[] UnloadTransport(long team, long ship) =>
        Single(new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindTransportUnload, ship));

    public static AoeSim.LockstepCommand[] MarketBuy(long team, long resource, long amount) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindMarketBuy, -1, amount, 0, -1, -1, -1, 0, 0, resource));

    public static AoeSim.LockstepCommand[] MarketSell(long team, long resource, long amount) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindMarketSell, -1, amount, 0, -1, -1, -1, 0, 0, resource));

    public static AoeSim.LockstepCommand[] Tribute(long team, long target, long resource, long amount) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindTribute, -1, resource, amount, -1, -1, -1, 0, 0, target));

    public static AoeSim.LockstepCommand[] ToggleGate(long team, long[] ids, long state) =>
        PerEntity(ids, id => new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindToggleGate, id, 0, 0, -1, -1, -1, 0, 0, state));

    /// <summary>玩家级自动重播开关：携带明确目标值，0 关闭 / 1 开启。</summary>
    public static AoeSim.LockstepCommand[] SetAutoReseed(long team, bool enabled) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindSetAutoReseed, -1, 0, 0, -1, -1, -1, 0, 0, enabled ? 1 : 0));

    /// <summary>空田手动重播：目标农田放在实体位，归属、完工与耗尽校验与扣费由模拟层裁决。</summary>
    public static AoeSim.LockstepCommand[] ReseedFarm(long team, long building) =>
        Single(new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindReseedFarm, building));

    /// <summary>外交关系指令：目标玩家放在 TargetEntity，关系值放在 Aux。</summary>
    public static AoeSim.LockstepCommand[] SetDiplomacy(long team, long target, long relation) =>
        Single(new AoeSim.LockstepCommand(
            team, AoeSim.LockstepCommand.KindSetDiplomacy, -1, 0, 0, target, -1, -1, 0, 0, relation));

    public static AoeSim.LockstepCommand[] Surrender(long team) =>
        Single(new AoeSim.LockstepCommand(team, AoeSim.LockstepCommand.KindSurrender));
}
