using System.Collections.Generic;
using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    public long Tick;
    public long Turn;
    public long Phase = -1;
    public long WinnerTeam = -1;
    public long Reason = AoeSim.VictoryReason.None;
    public long EndTick = -1;

    /// <summary>本局启用的胜利规则位掩码，供目标面板展示胜利条件。</summary>
    public long RuleMask;
    public long WonderHoldTicks;
    public long RelicHoldTicks;
    public long ScoreTickLimit;
    public long VisionWidth;
    public long VisionHeight;
    public bool HasVision;
    public byte[] VisionStates = System.Array.Empty<byte>();
    public PlayerSnapshot[] Players = System.Array.Empty<PlayerSnapshot>();

    /// <summary>玩家到队伍的映射（下标=玩家 id，值=队伍 id），供表现层显示同盟与队伍配色。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();

    /// <summary>玩家对玩家的外交关系矩阵（行优先），供外交面板与关系判定读取。</summary>
    public long[] PlayerRelations = System.Array.Empty<long>();

    public EntitySnapshot[] Entities = System.Array.Empty<EntitySnapshot>();

    /// <summary>为 true 时 Entities 只含新增/变化实体，RemovedEntities 含本帧消失的实体 id。</summary>
    public bool Delta;
    /// <summary>与 <see cref="Entities"/> 一一对应的字段掩码：仅这些字段被编码，其余沿用客户端上一帧的值。</summary>
    public ulong[] EntityMasks = System.Array.Empty<ulong>();
    public long[] RemovedEntities = System.Array.Empty<long>();

    /// <summary>分数曲线样本（与 Players 同队伍顺序），仅在变化或关键帧下发。</summary>
    public bool HasHistory;
    public long[] HistoryTicks = System.Array.Empty<long>();
    public long[][] HistoryScores = System.Array.Empty<long[]>();

    [System.ThreadStatic] private static List<EntitySnapshot>? _entityBuffer;
    [System.ThreadStatic] private static Dictionary<long, long>? _inventoryBuffer;
    [System.ThreadStatic] private static MemoryStream? _encodeStream;

    /// <summary>组合共享组件列组，只声明快照投影用到的子集。</summary>
    internal readonly struct SnapshotLayout
    {
        public readonly 资源列 资源;
        public readonly 阵营列 阵营;
        public readonly 位置列 位置;
        public readonly 移动列 移动;
        public readonly 生命列 生命;
        public readonly 战斗列 战斗;
        public readonly 资源节点列 资源节点;
        public readonly 猎物列 猎物;
        public readonly 采集列 采集;
        public readonly 修理列 修理;
        public readonly 施工列 施工;
        public readonly 建筑列 建筑;
        public readonly 驻军列 驻军;
        public readonly 玩家进度列 玩家进度;
        public readonly 奇观列 奇观;
        public readonly 国王列 国王;
        public readonly 圣物槽列 圣物槽;
        public readonly 投放点列 投放点;
        public readonly 僧侣列 僧侣;
        public readonly 圣物列 圣物;
        public readonly 贸易列 贸易;
        public readonly 运输列 运输;
        public readonly 生产列 生产;
        public readonly 投石机列 投石机;
        public readonly 研究槽列 研究槽;
        public readonly 领域列 领域;
        public readonly 集结点列 集结点;
        public readonly 指令列 指令;
        public readonly 攻击目标列 攻击目标;
        public readonly 交战列 交战;

        public SnapshotLayout(SimWorld world)
        {
            资源 = new 资源列(world);
            阵营 = new 阵营列(world);
            位置 = new 位置列(world);
            移动 = new 移动列(world);
            生命 = new 生命列(world);
            战斗 = new 战斗列(world);
            资源节点 = new 资源节点列(world);
            猎物 = new 猎物列(world);
            采集 = new 采集列(world);
            修理 = new 修理列(world);
            施工 = new 施工列(world);
            建筑 = new 建筑列(world);
            驻军 = new 驻军列(world);
            玩家进度 = new 玩家进度列(world);
            奇观 = new 奇观列(world);
            国王 = new 国王列(world);
            圣物槽 = new 圣物槽列(world);
            投放点 = new 投放点列(world);
            僧侣 = new 僧侣列(world);
            圣物 = new 圣物列(world);
            贸易 = new 贸易列(world);
            运输 = new 运输列(world);
            生产 = new 生产列(world);
            投石机 = new 投石机列(world);
            研究槽 = new 研究槽列(world);
            领域 = new 领域列(world);
            集结点 = new 集结点列(world);
            指令 = new 指令列(world);
            攻击目标 = new 攻击目标列(world);
            交战 = new 交战列(world);
        }
    }

    public static SnapshotFrame Build(
        SimWorld world,
        long turn,
        MatchState? match = null,
        VisionGrid? vision = null,
        long viewerTeam = -1)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> entities = _entityBuffer ??= new List<EntitySnapshot>();
        entities.Clear();
        Dictionary<long, long> inventories = _inventoryBuffer ??= new Dictionary<long, long>();
        inventories.Clear();
        bool[] kingsAlive = match != null ? new bool[match.PlayerCount] : System.Array.Empty<bool>();
        foreach (long id in world.Entities())
        {
            if (layout.资源.组件.Has(id) && layout.阵营.组件.Has(id))
            {
                inventories[layout.阵营.组件.Get(id, layout.阵营.TeamId)] = id;
            }
            if (!layout.位置.组件.Has(id))
            {
                continue;
            }
            if (kingsAlive.Length > 0 && layout.国王.组件.Has(id) && layout.阵营.组件.Has(id))
            {
                long kingOwner = layout.阵营.组件.Get(id, layout.阵营.TeamId);
                if (kingOwner >= 0 && kingOwner < kingsAlive.Length)
                {
                    kingsAlive[kingOwner] = true;
                }
            }
            if (vision != null && viewerTeam >= 0 && !ShouldInclude(id, vision, viewerTeam, layout))
            {
                continue;
            }
            long kind = ClassifyEntity(id, layout);
            long team = layout.阵营.组件.Get(id, layout.阵营.TeamId);
            long hp = layout.生命.组件.Get(id, layout.生命.Hp);
            long maxHp = layout.生命.组件.Has(id)
                ? layout.生命.组件.Get(id, layout.生命.MaxHp)
                : hp;
            long unitType = ResolveUnitType(id, layout);
            // 战斗与移动属性取实体上的生效值（已叠加文明/时代/科技加成），与模拟层结算一致。
            long damage = 0;
            long armorMelee = 0;
            long armorPierce = 0;
            long armorSiege = 0;
            long rangeMin = 0;
            long rangeMax = 0;
            long cooldown = 0;
            if (layout.战斗.组件.Has(id))
            {
                damage = layout.战斗.组件.Get(id, layout.战斗.Damage);
                armorMelee = layout.战斗.组件.Get(id, layout.战斗.ArmorMelee);
                armorPierce = layout.战斗.组件.Get(id, layout.战斗.ArmorPierce);
                armorSiege = layout.战斗.组件.Get(id, layout.战斗.ArmorSiege);
                rangeMin = layout.战斗.组件.Get(id, layout.战斗.RangeMin);
                rangeMax = layout.战斗.组件.Get(id, layout.战斗.RangeMax);
                cooldown = layout.战斗.组件.Get(id, layout.战斗.Cooldown);
            }
            long speed = layout.移动.组件.Has(id)
                ? layout.移动.组件.Get(id, layout.移动.Speed)
                : 0;
            long nodeType = 0;
            long nodeSubtype = 0;
            long nodeRemaining = 0;
            if (layout.资源节点.组件.Has(id))
            {
                nodeType = layout.资源节点.组件.Get(id, layout.资源节点.NodeType);
                nodeSubtype = layout.资源节点.组件.Get(id, layout.资源节点.Subtype);
                nodeRemaining = layout.资源节点.组件.Get(id, layout.资源节点.Remaining);
            }
            else if (layout.猎物.组件.Has(id))
            {
                nodeSubtype = layout.猎物.组件.Get(id, layout.猎物.Species);
            }
            long gatherState = 0;
            long carryType = 0;
            long carryAmount = 0;
            if (kind == EntityKind.Villager)
            {
                gatherState = layout.采集.组件.Get(id, layout.采集.GatherState);
                carryType = layout.采集.组件.Get(id, layout.采集.CarryType);
                carryAmount = layout.采集.组件.Get(id, layout.采集.CarryAmount);
            }
            long buildingType = 0;
            long width = 0;
            long height = 0;
            long buildingState = 0;
            long buildingProgress = 0;
            long buildingMaxProgress = 0;
            long garrisonCount = 0;
            long garrisonCapacity = 0;
            long repairState = 0;
            long repairTarget = -1;
            long gateState = BuildingSystem.GateClosed;
            long prodUnitType = ProductionSystem.None;
            long prodTicksLeft = 0;
            long prodTicksTotal = 0;
            long prodQueueCount = 0;
            long prodRepeat = 0;
            long transportCount = 0;
            long transportCapacity = 0;
            long trebuchetState = 0;
            long researchKind = ResearchSystem.KindNone;
            long researchTarget = 0;
            long researchProgress = 0;
            long researchMaxProgress = 0;
            long towerLevel = 0;
            long rallyX = -1;
            long rallyY = -1;
            long rallyTarget = -1;
            long moving = layout.移动.组件.Has(id)
                ? layout.移动.组件.Get(id, layout.移动.Active)
                : 0;
            long constructing = layout.施工.组件.Has(id) ? 1 : 0;
            long idle = 0;
            if (kind == EntityKind.Unit
                && moving == 0
                && constructing == 0
                && !layout.攻击目标.组件.Has(id)
                && !layout.交战.组件.Has(id)
                && (!layout.指令.组件.Has(id)
                    || layout.指令.组件.Get(id, layout.指令.OrderType) == OrderSystem.TypeNone))
            {
                idle = 1;
            }
            if (layout.投石机.组件.Has(id))
            {
                trebuchetState = layout.投石机.组件.Get(id, layout.投石机.State);
            }
            if (kind == EntityKind.Villager && layout.修理.组件.Has(id))
            {
                repairState = layout.修理.组件.Get(id, layout.修理.State);
                repairTarget = layout.修理.组件.Get(id, layout.修理.TargetBase);
            }
            if (kind == EntityKind.Building)
            {
                buildingType = layout.建筑.组件.Get(id, layout.建筑.BuildingType);
                width = layout.建筑.组件.Get(id, layout.建筑.SizeWidth);
                height = layout.建筑.组件.Get(id, layout.建筑.SizeHeight);
                buildingState = layout.建筑.组件.Get(id, layout.建筑.State);
                buildingProgress = layout.建筑.组件.Get(id, layout.建筑.Progress);
                buildingMaxProgress = layout.建筑.组件.Get(id, layout.建筑.MaxProgress);
                if (BuildingTypes.IsGate(buildingType))
                {
                    gateState = layout.建筑.组件.Get(id, layout.建筑.GateState);
                }
                if (buildingType == BuildingTypes.Tower)
                {
                    towerLevel = layout.建筑.组件.Get(id, layout.建筑.TowerLevel);
                }
                if (layout.驻军.组件.Has(id))
                {
                    garrisonCount = layout.驻军.组件.Get(id, layout.驻军.Count);
                    garrisonCapacity = layout.驻军.组件.Get(id, layout.驻军.Capacity);
                }
                if (layout.生产.组件.Has(id))
                {
                    prodUnitType = layout.生产.组件.Get(id, layout.生产.ProdCurrent);
                    prodTicksLeft = layout.生产.组件.Get(id, layout.生产.ProdTicksLeft);
                    prodTicksTotal = layout.生产.组件.Get(id, layout.生产.ProdTicksTotal);
                    prodQueueCount = layout.生产.组件.Get(id, layout.生产.ProdQueueCount);
                    prodRepeat = layout.生产.组件.Get(id, layout.生产.ProdRepeat);
                }
                // 每建筑研究进度随实体快照下发，客户端可据此并行展示各建筑研究。
                if (layout.研究槽.组件.Has(id))
                {
                    researchKind = layout.研究槽.组件.Get(id, layout.研究槽.ResearchKind);
                    researchTarget = layout.研究槽.组件.Get(id, layout.研究槽.ResearchTarget);
                    researchProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchProgress);
                    researchMaxProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchMaxProgress);
                }
            }
            if (layout.集结点.组件.Has(id))
            {
                long storedTarget = layout.集结点.组件.Get(id, layout.集结点.RallyTarget);
                // 目标实体已消失时不再下发集结点：表现层据此清除失效旗帜。
                if (storedTarget < 0 || world.IsAlive(storedTarget))
                {
                    rallyX = layout.集结点.组件.Get(id, layout.集结点.RallyX);
                    rallyY = layout.集结点.组件.Get(id, layout.集结点.RallyY);
                    rallyTarget = storedTarget;
                }
            }
            if (layout.运输.组件.Has(id))
            {
                transportCount = layout.运输.组件.Get(id, layout.运输.Count);
                transportCapacity = layout.运输.组件.Get(id, layout.运输.Capacity);
            }
            entities.Add(new EntitySnapshot(
                id,
                layout.位置.组件.Get(id, layout.位置.X),
                layout.位置.组件.Get(id, layout.位置.Y),
                team,
                kind,
                hp,
                nodeType,
                nodeSubtype,
                nodeRemaining,
                gatherState,
                carryType,
                carryAmount,
                buildingType,
                width,
                height,
                buildingState,
                buildingProgress,
                buildingMaxProgress,
                garrisonCount,
                garrisonCapacity,
                repairState,
                repairTarget,
                gateState,
                unitType,
                maxHp,
                prodUnitType,
                prodTicksLeft,
                prodTicksTotal,
                prodQueueCount,
                prodRepeat,
                transportCount,
                transportCapacity,
                trebuchetState,
                damage,
                armorMelee,
                armorPierce,
                armorSiege,
                rangeMin,
                rangeMax,
                cooldown,
                speed,
                researchKind,
                researchTarget,
                researchProgress,
                researchMaxProgress,
                towerLevel,
                moving,
                constructing,
                rallyX,
                rallyY,
                rallyTarget,
                idle));
        }
        var frame = new SnapshotFrame { Tick = world.Tick, Turn = turn, Entities = entities.ToArray() };
        frame.PlayerTeams = world.Teams.Snapshot();
        frame.PlayerRelations = world.Teams.SnapshotRelations();
        if (vision != null)
        {
            frame.VisionWidth = vision.Width;
            frame.VisionHeight = vision.Height;
            frame.VisionStates = vision.States();
            frame.HasVision = true;
        }
        if (match != null)
        {
            frame.Phase = match.Phase;
            frame.WinnerTeam = match.WinnerTeam;
            frame.Reason = match.Reason;
            frame.EndTick = match.EndTick;
            frame.RuleMask = (long)match.Config.Rules;
            frame.WonderHoldTicks = match.Config.WonderHoldTicks;
            frame.RelicHoldTicks = match.Config.RelicHoldTicks;
            frame.ScoreTickLimit = match.Config.ScoreTickLimit;
            var players = new PlayerSnapshot[match.PlayerCount];
            for (long team = 0; team < match.PlayerCount; team++)
            {
                PlayerState player = match.Player(team);
                long progressEntity = PlayerProgress.FindEntity(world, team);
                long age = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Age)
                    : TechCatalog.AgeDark;
                long research = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Research)
                    : 0;
                long researchHigh = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.ResearchHigh)
                    : 0;
                long autoReseed = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.AutoReseed)
                    : 0;
                // 玩家级研究态取该玩家第一项进行中的研究，供旧 HUD 单槽展示；每建筑细节见实体快照。
                ResearchSystem.TryGetActive(
                    world,
                    team,
                    out long researchKind,
                    out long researchTarget,
                    out long researchProgress,
                    out long researchMaxProgress);
                long wood = 0;
                long food = 0;
                long gold = 0;
                long stone = 0;
                if (inventories.TryGetValue(team, out long inventory))
                {
                    wood = layout.资源.组件.Get(inventory, layout.资源.Wood);
                    food = layout.资源.组件.Get(inventory, layout.资源.Food);
                    gold = layout.资源.组件.Get(inventory, layout.资源.Gold);
                    stone = layout.资源.组件.Get(inventory, layout.资源.Stone);
                }
                players[team] = new PlayerSnapshot
                {
                    Team = team,
                    Defeated = player.Defeated ? 1 : 0,
                    Winner = player.Winner ? 1 : 0,
                    Score = player.Score,
                    Participants = player.Participants,
                    Age = age,
                    Research = research,
                    ResearchHigh = researchHigh,
                    ResearchKind = researchKind,
                    ResearchTarget = researchTarget,
                    ResearchProgress = researchProgress,
                    ResearchMaxProgress = researchMaxProgress,
                    Wood = wood,
                    Food = food,
                    Gold = gold,
                    Stone = stone,
                    MarketWood = MarketSystem.Rate(world, team, GameSim.ResourceWood),
                    MarketFood = MarketSystem.Rate(world, team, GameSim.ResourceFood),
                    MarketGold = MarketSystem.Rate(world, team, GameSim.ResourceGold),
                    MarketStone = MarketSystem.Rate(world, team, GameSim.ResourceStone),
                    PopulationUsed = PopulationSystem.Used(world, team),
                    PopulationCap = PopulationSystem.Cap(world, team),
                    Kills = match.Kills[team],
                    Losses = match.Losses[team],
                    Gathered = match.Gathered[team],
                    ScoreMilitary = match.MilitaryScore[team],
                    ScoreEconomy = match.EconomyScore[team],
                    ScoreTech = match.TechScore[team],
                    WonderHold = player.WonderHold,
                    RelicHold = player.RelicHold,
                    KingAlive = kingsAlive.Length > 0 && kingsAlive[team] ? 1 : 0,
                    HadKing = player.HadKing ? 1 : 0,
                    AutoReseed = autoReseed != 0 ? 1 : 0,
                };
            }
            frame.Players = players;
            frame.HasHistory = match.HistoryTicks.Count > 0;
            frame.HistoryTicks = match.HistoryTicks.ToArray();
            frame.HistoryScores = match.HistoryScores.ToArray();
        }
        return frame;
    }

    /// <summary>
    /// 从同 tick 的全量快照按观察方视野裁剪。全量快照的实体、玩家与市场价格只构建一次，
    /// 各连接只复用它并按队伍裁剪实体，避免每个观察者都重新遍历世界、重算玩家派生数据。
    /// </summary>
    public static SnapshotFrame Filter(SimWorld world, SnapshotFrame full, VisionGrid vision, long viewerTeam)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> kept = _entityBuffer ??= new List<EntitySnapshot>();
        kept.Clear();
        foreach (EntitySnapshot entity in full.Entities)
        {
            if (ShouldInclude(entity.Id, vision, viewerTeam, layout))
            {
                kept.Add(entity);
            }
        }
        return new SnapshotFrame
        {
            Tick = full.Tick,
            Turn = full.Turn,
            Phase = full.Phase,
            WinnerTeam = full.WinnerTeam,
            Reason = full.Reason,
            EndTick = full.EndTick,
            RuleMask = full.RuleMask,
            WonderHoldTicks = full.WonderHoldTicks,
            RelicHoldTicks = full.RelicHoldTicks,
            ScoreTickLimit = full.ScoreTickLimit,
            Players = full.Players,
            PlayerTeams = full.PlayerTeams,
            PlayerRelations = full.PlayerRelations,
            HasHistory = full.HasHistory,
            HistoryTicks = full.HistoryTicks,
            HistoryScores = full.HistoryScores,
            Entities = kept.ToArray(),
            VisionWidth = vision.Width,
            VisionHeight = vision.Height,
            HasVision = true,
            VisionStates = vision.States(),
        };
    }

    /// <summary>
    /// 快照里的兵种编号：战斗单位取战斗列；不带战斗的采集单位按通行域区分，
    /// 水面采集者标记为渔船，其余（村民）沿用村民编号。
    /// </summary>
    private static long ResolveUnitType(long id, in SnapshotLayout layout)
    {
        if (layout.战斗.组件.Has(id))
        {
            return layout.战斗.组件.Get(id, layout.战斗.UnitType);
        }
        if (!layout.采集.组件.Has(id))
        {
            return -1;
        }
        bool isWaterGatherer = layout.领域.组件.Has(id)
            && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water;
        return isWaterGatherer ? UnitDefs.FishingShip : UnitDefs.Villager;
    }

    private static long ClassifyEntity(long id, in SnapshotLayout layout)
    {
        // 农田同时持有 Building 与 ResourceNode：先判建筑，否则会被当成普通资源点丢掉建筑字段。
        if (layout.建筑.组件.Has(id))
        {
            return EntityKind.Building;
        }
        if (layout.资源节点.组件.Has(id))
        {
            return EntityKind.ResourceNode;
        }
        if (layout.猎物.组件.Has(id))
        {
            return EntityKind.HuntingAnimal;
        }
        if (layout.投放点.组件.Has(id))
        {
            return EntityKind.DropSite;
        }
        if (layout.采集.组件.Has(id))
        {
            return EntityKind.Villager;
        }
        if (layout.僧侣.组件.Has(id))
        {
            return EntityKind.Monk;
        }
        if (layout.圣物.组件.Has(id))
        {
            return EntityKind.Relic;
        }
        if (layout.圣物槽.组件.Has(id))
        {
            return EntityKind.RelicSlot;
        }
        if (layout.贸易.组件.Has(id))
        {
            return layout.领域.组件.Has(id)
                && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water
                ? EntityKind.TradeShip
                : EntityKind.TradeCart;
        }
        if (layout.运输.组件.Has(id))
        {
            return EntityKind.TransportShip;
        }
        if (layout.战斗.组件.Has(id))
        {
            return EntityKind.Unit;
        }
        return EntityKind.Inventory;
    }

    /// <summary>按观察者玩家裁剪快照：己方恒可见，中立与静态建筑按已探索，敌方单位仅当前可见。</summary>
    public static bool ShouldInclude(SimWorld world, long id, VisionGrid vision, long viewerTeam) =>
        ShouldInclude(id, vision, viewerTeam, new SnapshotLayout(world));

    /// <summary>单次调用场景建一套 layout；批量循环请先 <see cref="CreateLayout"/> 再复用重载。</summary>
    internal static SnapshotLayout CreateLayout(SimWorld world) => new(world);

    internal static bool ShouldInclude(long id, VisionGrid vision, long viewerTeam, in SnapshotLayout layout)
    {
        int tileX = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.X));
        int tileY = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.Y));
        bool hasTeam = layout.阵营.组件.Has(id);
        if (hasTeam && layout.阵营.组件.Get(id, layout.阵营.TeamId) == viewerTeam)
        {
            return true;
        }
        if (!hasTeam)
        {
            return vision.IsExplored(tileX, tileY);
        }
        bool structure = layout.建筑.组件.Has(id)
            || layout.奇观.组件.Has(id)
            || layout.圣物槽.组件.Has(id);
        if (structure)
        {
            return vision.IsExplored(tileX, tileY);
        }
        return vision.VisibleAt(tileX, tileY);
    }
}
