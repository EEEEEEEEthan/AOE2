using System;
using System.Collections.Generic;

namespace AoeSim;

/// <summary>电脑难度：五档，与原作一致；只由整数参数区分，不引入浮点，同种子可复现。</summary>
public enum AiDifficulty
{
    最易 = 0,
    简单 = 1,
    普通 = 2,
    困难 = 3,
    最难 = 4,
}

/// <summary>电脑玩家可落盘状态：随机流、决策回合与进攻目标等 ECS 之外的控制器字段。</summary>
public sealed class ComputerPlayerState
{
    public long Team;
    public int Difficulty;
    public long RngState;
    public long LastDecisionTurn;
    public int MilitaryTrained;
    public bool Attacking;
    public int TargetX = -1;
    public int TargetY = -1;
}

/// <summary>
/// 服务器权威的电脑玩家：每个决策回合读取模拟状态（敌方目标须本队视野可见），
/// 产出交给 <see cref="SimulationServer"/> 做归属校验后进入锁步队列的指令。
/// 随机流由种子与队伍派生、决策间隔按整数回合，保证同种子决策确定。
/// </summary>
public sealed class ComputerPlayer
{
    private sealed class Profile
    {
        public int DecisionTurns;
        public int TargetVillagers;
        public int AttackThreshold;
        public int FirstAttackTurn;
        public int MaxMilitary;
        public int HouseGap;
        public int MilitaryQueueRoom;
        public long TargetAge;
    }

    private const int DefenseRadiusCells = 12;
    private const int MaxHouses = 14;

    /// <summary>
    /// 五档强度参数，顺序与 <see cref="AiDifficulty"/> 一一对应：最易 / 简单 / 普通 / 困难 / 最难。
    /// 中间三档即原三档，仅向两端各扩一档；全部整数，保证决策确定性与同种子可复现。
    /// </summary>
    private static readonly Profile[] Profiles =
    {
        new()
        {
            DecisionTurns = 16, TargetVillagers = 5, AttackThreshold = 8,
            FirstAttackTurn = 90, MaxMilitary = 8, HouseGap = 1, MilitaryQueueRoom = 1,
            TargetAge = TechCatalog.AgeFeudal,
        },
        new()
        {
            DecisionTurns = 12, TargetVillagers = 7, AttackThreshold = 6,
            FirstAttackTurn = 60, MaxMilitary = 14, HouseGap = 2, MilitaryQueueRoom = 1,
            TargetAge = TechCatalog.AgeFeudal,
        },
        new()
        {
            DecisionTurns = 8, TargetVillagers = 12, AttackThreshold = 4,
            FirstAttackTurn = 30, MaxMilitary = 30, HouseGap = 2, MilitaryQueueRoom = 2,
            TargetAge = TechCatalog.AgeCastle,
        },
        new()
        {
            DecisionTurns = 5, TargetVillagers = 18, AttackThreshold = 3,
            FirstAttackTurn = 18, MaxMilitary = 50, HouseGap = 3, MilitaryQueueRoom = 2,
            TargetAge = TechCatalog.AgeImperial,
        },
        new()
        {
            DecisionTurns = 3, TargetVillagers = 24, AttackThreshold = 2,
            FirstAttackTurn = 10, MaxMilitary = 80, HouseGap = 4, MilitaryQueueRoom = 3,
            TargetAge = TechCatalog.AgeImperial,
        },
    };

    private static readonly long[] GatherMix =
    {
        GameSim.ResourceWood, GameSim.ResourceWood, GameSim.ResourceFood,
        GameSim.ResourceWood, GameSim.ResourceGold, GameSim.ResourceFood,
        GameSim.ResourceWood, GameSim.ResourceStone,
    };

    /// <summary>生产建筑轮询顺序：先基础兵营再靶场/马厩，最后攻城与城堡、码头。</summary>
    private static readonly long[] ProductionBuildingOrder =
    {
        BuildingTypes.Barracks, BuildingTypes.ArcheryRange, BuildingTypes.Stable,
        BuildingTypes.SiegeWorkshop, BuildingTypes.Castle, BuildingTypes.Dock,
    };

    private readonly struct BuildingStep
    {
        public readonly long Type;
        public readonly int MaxCount;

        public BuildingStep(long type, int maxCount)
        {
            Type = type;
            MaxCount = maxCount;
        }
    }

    /// <summary>
    /// 建造阶梯：兵营在 <see cref="PlanBuildings"/> 里优先单独处理，本表按经济→军事→防御→攻城/城堡排序。
    /// 市场两座供贸易往返、修道院供僧侣、城门补防御，奇观用满科技后的大额盈余施压；码头两座支撑贸易船。
    /// </summary>
    private static readonly BuildingStep[] BuildingLadder =
    {
        new(BuildingTypes.LumberCamp, 1),
        new(BuildingTypes.Mill, 1),
        new(BuildingTypes.MiningCamp, 1),
        new(BuildingTypes.ArcheryRange, 1),
        new(BuildingTypes.Stable, 1),
        new(BuildingTypes.Blacksmith, 1),
        new(BuildingTypes.Market, 2),
        new(BuildingTypes.Tower, 2),
        new(BuildingTypes.Monastery, 1),
        new(BuildingTypes.Gate, 1),
        new(BuildingTypes.SiegeWorkshop, 1),
        new(BuildingTypes.University, 1),
        new(BuildingTypes.Castle, 1),
        new(BuildingTypes.Dock, 2),
        new(BuildingTypes.Wonder, 1),
    };

    /// <summary>奇观预留的盈余阈值：四种资源都超过造价这一额度才动工，避免拖垮经济。</summary>
    private const long WonderSurplus = 500;

    /// <summary>防御城墙的单段长度；短线加两端空隙，既形成城墙又不会把村民封在家里。</summary>
    private const int WallSegmentLength = 4;

    /// <summary>研究优先表：经济科技先行，再铁匠铺攻防、兵种升级、大学与攻城补强；逐项校验时代/承载建筑/前置后取第一项可研究。</summary>
    private static readonly long[] ResearchPlan =
    {
        TechCatalog.TechDoubleBitAxe, TechCatalog.TechWheelbarrow,
        TechCatalog.TechHorseCollar, TechCatalog.TechGoldMining,
        TechCatalog.TechScaleMail, TechCatalog.TechForging,
        TechCatalog.TechFletching, TechCatalog.TechBloodlines,
        TechCatalog.TechSquires, TechCatalog.TechTracking,
        TechCatalog.TechPaddedArcherArmor, TechCatalog.TechScaleBardingArmor,
        TechCatalog.TechBowSaw, TechCatalog.TechHandCart,
        TechCatalog.TechGoldShaftMining, TechCatalog.TechStoneMining,
        TechCatalog.TechStoneShaftMining,
        TechCatalog.TechIronCasting, TechCatalog.TechBodkinArrow,
        TechCatalog.TechMailArmor,
        TechCatalog.TechCrossbowman, TechCatalog.TechPikeman,
        TechCatalog.TechLightCavalry, TechCatalog.TechCavalier,
        TechCatalog.TechBallistics, TechCatalog.TechThumbRing,
        TechCatalog.TechConscription, TechCatalog.TechMasonry,
        TechCatalog.TechTownWatch,
        TechCatalog.TechLeatherArcherArmor, TechCatalog.TechChainBardingArmor,
        TechCatalog.TechBlastFurnace, TechCatalog.TechBracer,
        TechCatalog.TechPlateArmor, TechCatalog.TechRingArcherArmor,
        TechCatalog.TechPlateBardingArmor,
        TechCatalog.TechLongSwordsman, TechCatalog.TechTwoHandedSwordsman,
        TechCatalog.TechChampion, TechCatalog.TechHalberdier,
        TechCatalog.TechArbalest, TechCatalog.TechPaladin,
        TechCatalog.TechHussar,
        TechCatalog.TechCappedRam, TechCatalog.TechOnager,
        TechCatalog.TechHeavyScorpion, TechCatalog.TechSiegeRam,
        TechCatalog.TechSiegeOnager,
        TechCatalog.TechArchitecture, TechCatalog.TechChemistry,
        TechCatalog.TechSiegeEngineers,
        TechCatalog.TechCartography, TechCatalog.TechCoinage,
        TechCatalog.TechCaravan, TechCatalog.TechBanking, TechCatalog.TechGuilds,
        TechCatalog.TechSanctity, TechCatalog.TechFervor, TechCatalog.TechFaith,
        TechCatalog.TechTheocracy, TechCatalog.TechIllumination,
        TechCatalog.TechBlockPrinting, TechCatalog.TechRedemption,
        TechCatalog.TechAtonement, TechCatalog.TechHeresy,
    };

    private sealed class WorldScan
    {
        public readonly List<long> Villagers = new();
        public readonly List<long> FishingShips = new();
        public readonly List<long> Military = new();
        public readonly List<long> Monks = new();
        public readonly List<long> Transports = new();
        public readonly List<long> TradeUnits = new();
        public readonly Dictionary<long, List<long>> CompleteBuildings = new();
        public readonly Dictionary<long, int> FoundationCounts = new();
        public readonly List<long> Foundations = new();
        public long TownCenter = -1;
        public int TownCenterX;
        public int TownCenterY;
        public int HouseCount;
        public int HouseFoundationCount;
        public int WaterFoodNodes;

        public int CompleteCount(long type) =>
            CompleteBuildings.TryGetValue(type, out List<long>? buildings) ? buildings.Count : 0;

        public List<long>? CompleteBuildingsOfType(long type) =>
            CompleteBuildings.TryGetValue(type, out List<long>? buildings) ? buildings : null;

        public int FoundationCount(long type) =>
            FoundationCounts.TryGetValue(type, out int count) ? count : 0;
    }

    public GameSim Sim { get; }
    public long Team { get; }
    public AiDifficulty Difficulty { get; }

    private readonly Profile _profile;
    private readonly SimRng _rng;
    private readonly int[] _enemyStartX;
    private readonly int[] _enemyStartY;
    private long _lastDecisionTurn = long.MinValue / 2;
    private int _militaryTrained;
    private bool _attacking;
    private int _targetX = -1;
    private int _targetY = -1;

    public ComputerPlayer(
        GameSim sim,
        long team,
        AiDifficulty difficulty = AiDifficulty.普通,
        IReadOnlyList<PlayerStart>? starts = null,
        long seed = 1)
    {
        Sim = sim;
        Team = team;
        int difficultyIndex = (int)difficulty;
        Difficulty = difficultyIndex >= 0 && difficultyIndex < Profiles.Length
            ? difficulty
            : AiDifficulty.普通;
        _profile = Profiles[(int)Difficulty];
        _rng = new SimRng(seed ^ ((team + 1) * 0x9E37_79B9L));

        var enemyStartX = new List<int>();
        var enemyStartY = new List<int>();
        if (starts != null)
        {
            int centerOffsetX = BuildingTypes.SizeWidth(BuildingTypes.TownCenter) / 2;
            int centerOffsetY = BuildingTypes.SizeHeight(BuildingTypes.TownCenter) / 2;
            foreach (PlayerStart start in starts)
            {
                if (start.Team == team)
                {
                    continue;
                }
                enemyStartX.Add(start.X + centerOffsetX);
                enemyStartY.Add(start.Y + centerOffsetY);
            }
        }
        _enemyStartX = enemyStartX.ToArray();
        _enemyStartY = enemyStartY.ToArray();
    }

    /// <summary>导出控制器状态，供对局存档保存随机流与决策进度。</summary>
    public ComputerPlayerState CaptureState() => new()
    {
        Team = Team,
        Difficulty = (int)Difficulty,
        RngState = _rng.State,
        LastDecisionTurn = _lastDecisionTurn,
        MilitaryTrained = _militaryTrained,
        Attacking = _attacking,
        TargetX = _targetX,
        TargetY = _targetY,
    };

    /// <summary>读档时把控制器状态复位到存档时点，避免 AI 重放已做过的决策。</summary>
    public void RestoreState(ComputerPlayerState state)
    {
        if (state.Team != Team || state.Difficulty != (int)Difficulty)
        {
            return;
        }
        _rng.State = state.RngState;
        _lastDecisionTurn = state.LastDecisionTurn;
        _militaryTrained = state.MilitaryTrained;
        _attacking = state.Attacking;
        _targetX = state.TargetX;
        _targetY = state.TargetY;
    }

    /// <summary>本决策回合要提交的指令；空列表表示本回合不行动。</summary>
    public List<LockstepCommand> Think(long turn)
    {
        var commands = new List<LockstepCommand>();
        if (_lastDecisionTurn + _profile.DecisionTurns > turn)
        {
            return commands;
        }
        _lastDecisionTurn = turn;
        WorldScan scan = ScanWorld();
        PlanEconomy(commands, scan);
        PlanBuildings(commands, scan);
        PlanWalls(commands, scan);
        PlanGather(commands, scan);
        PlanFishing(commands, scan);
        PlanConstruction(commands, scan);
        PlanCivilianProduction(commands, scan);
        PlanMilitaryProduction(commands, scan);
        PlanTradeRoutes(commands, scan);
        PlanMonks(commands, scan);
        if (!PlanAge(commands, scan))
        {
            PlanResearch(commands, scan);
        }
        PlanRally(commands, scan);
        if (!PlanIslandWar(commands, scan))
        {
            PlanAttack(commands, scan, turn);
        }
        return commands;
    }

    private WorldScan ScanWorld()
    {
        var scan = new WorldScan();
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            if (world.HasComponent(id, SimComponents.ResourceNode))
            {
                if (world.GetValue(id, SimComponents.ResourceNode, SimComponents.Remaining) > 0
                    && world.GetValue(id, SimComponents.ResourceNode, SimComponents.NodeType)
                        == GameSim.ResourceFood)
                {
                    CellOf(id, out int nodeX, out int nodeY);
                    if (Sim.Terrain.IsWater(nodeX, nodeY))
                    {
                        scan.WaterFoodNodes += 1;
                    }
                }
                continue;
            }
            if (!world.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != Team)
            {
                continue;
            }
            if (world.HasComponent(id, SimComponents.Building))
            {
                ScanBuilding(scan, id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Transport))
            {
                scan.Transports.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Trade))
            {
                scan.TradeUnits.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Monk))
            {
                scan.Monks.Add(id);
                continue;
            }
            if (world.HasComponent(id, SimComponents.Gather))
            {
                if (Traversal.DomainOf(world, id) == MovementDomain.Water)
                {
                    scan.FishingShips.Add(id);
                }
                else
                {
                    scan.Villagers.Add(id);
                }
                continue;
            }
            if (world.HasComponent(id, SimComponents.Combat))
            {
                scan.Military.Add(id);
            }
        }
        if (scan.TownCenter < 0)
        {
            UseFirstFoundationAsAnchor(scan);
        }
        return scan;
    }

    private void ScanBuilding(WorldScan scan, long id)
    {
        SimWorld world = Sim.World;
        long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
        if (state == 建筑系统.StateRuins)
        {
            return;
        }
        long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
        if (type == BuildingTypes.TownCenter && state == 建筑系统.StateComplete
            && scan.TownCenter < 0)
        {
            scan.TownCenter = id;
            CellOf(id, out scan.TownCenterX, out scan.TownCenterY);
        }
        if (type == BuildingTypes.House)
        {
            scan.HouseCount += 1;
            if (state == 建筑系统.StateFoundation)
            {
                scan.HouseFoundationCount += 1;
            }
        }
        if (state == 建筑系统.StateComplete)
        {
            if (!scan.CompleteBuildings.TryGetValue(type, out List<long>? buildings))
            {
                buildings = new List<long>();
                scan.CompleteBuildings[type] = buildings;
            }
            buildings.Add(id);
        }
        else if (state == 建筑系统.StateFoundation)
        {
            scan.Foundations.Add(id);
            scan.FoundationCounts[type] = scan.FoundationCount(type) + 1;
        }
    }

    private void UseFirstFoundationAsAnchor(WorldScan scan)
    {
        foreach (long foundation in scan.Foundations)
        {
            long type = Sim.World.GetValue(
                foundation, SimComponents.Building, SimComponents.BuildingType);
            if (type != BuildingTypes.TownCenter)
            {
                continue;
            }
            scan.TownCenter = foundation;
            CellOf(foundation, out scan.TownCenterX, out scan.TownCenterY);
            return;
        }
    }

    private void PlanEconomy(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.TownCenter < 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        // 为民用单位预留人口：水图留渔船/运输船，陆图留贸易车与僧侣，避免村民把额度占满。
        int reserve = 0;
        if (Difficulty >= AiDifficulty.普通)
        {
            if (scan.TradeUnits.Count == 0)
            {
                reserve += 1;
            }
            if (scan.Monks.Count == 0)
            {
                reserve += 1;
            }
        }
        if (scan.WaterFoodNodes > 0)
        {
            reserve += 3;
        }
        int villagerTarget = Math.Max(3, _profile.TargetVillagers - reserve);
        bool canTrainVillager = scan.Villagers.Count < villagerTarget
            && Sim.Resource(Team, GameSim.ResourceFood)
                >= UnitDefs.Cost(UnitDefs.Villager).AmountOf(GameSim.ResourceFood)
            && Sim.CanSpawnPopulation(Team, 1)
            && QueuedTotal(world, scan.TownCenter) < 1;
        if (canTrainVillager)
        {
            commands.Add(TrainCommand(scan.TownCenter, UnitDefs.Villager));
        }
    }

    /// <summary>每个决策回合最多落一座地基：兵营最优先，其次补房屋，再按阶梯铺经济/军事/防御/攻城建筑。</summary>
    private void PlanBuildings(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.TownCenter < 0)
        {
            return;
        }
        FlowField? reachField = null;
        FlowField? Reach()
        {
            reachField ??= BuildReachabilityField(scan);
            return reachField;
        }
        if (OccupiesType(scan, BuildingTypes.Barracks) == 0
            && CanAffordBuilding(BuildingTypes.Barracks)
            && TryPlace(commands, BuildingTypes.Barracks, scan, Reach()))
        {
            return;
        }
        bool needsHouse = scan.HouseFoundationCount == 0
            && scan.HouseCount < MaxHouses
            && Sim.PopulationCap(Team) - Sim.PopulationUsed(Team) <= _profile.HouseGap;
        if (needsHouse
            && CanAffordBuilding(BuildingTypes.House)
            && TryPlace(commands, BuildingTypes.House, scan, Reach()))
        {
            return;
        }
        // 水图优先起码头，好尽早开渔业与渡海，避免被陆上产能和人口挤掉。
        if (scan.WaterFoodNodes > 0 && OccupiesType(scan, BuildingTypes.Dock) == 0
            && CanAffordBuilding(BuildingTypes.Dock)
            && TryPlace(commands, BuildingTypes.Dock, scan, Reach()))
        {
            return;
        }
        foreach (BuildingStep step in BuildingLadder)
        {
            if (OccupiesType(scan, step.Type) >= step.MaxCount)
            {
                continue;
            }
            if (BuildingTypes.AgeOf(step.Type) > Sim.PlayerAge(Team))
            {
                continue;
            }
            if (step.Type == BuildingTypes.Wonder && !CanStartWonder())
            {
                continue;
            }
            if (!CanAffordBuilding(step.Type))
            {
                continue;
            }
            if (TryPlace(commands, step.Type, scan, Reach()))
            {
                return;
            }
        }
    }

    /// <summary>奇观只在帝王时代、且四种资源都留有盈余时动工，避免挤压军队与科技。</summary>
    private bool CanStartWonder()
    {
        if (Sim.PlayerAge(Team) < TechCatalog.AgeImperial)
        {
            return false;
        }
        ResourceCost cost = BuildingTypes.Cost(BuildingTypes.Wonder);
        for (long kind = 0; kind < 4; kind++)
        {
            if (Sim.Resource(Team, kind) < cost.AmountOf(kind) + WonderSurplus)
            {
                return false;
            }
        }
        return true;
    }

    /// <summary>
    /// 防御城墙：在城镇中心外一圈找一条可连续落位的短线，用城墙段指令一次性铺好。
    /// 只铺一段而非围死，两端留有空隙，保证村民仍能自由进出。
    /// </summary>
    private void PlanWalls(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.TownCenter < 0 || OccupiesType(scan, BuildingTypes.Wall) > 0)
        {
            return;
        }
        if (Sim.PlayerAge(Team) < TechCatalog.AgeCastle)
        {
            return;
        }
        var cost = BuildingTypes.Cost(BuildingTypes.Wall);
        if (Sim.Resource(Team, GameSim.ResourceStone) < cost.AmountOf(GameSim.ResourceStone) * WallSegmentLength)
        {
            return;
        }
        FlowField? reach = BuildReachabilityField(scan);
        if (reach == null)
        {
            return;
        }
        if (!TryFindWallLine(scan, reach, out int startX, out int startY, out int endX, out int endY))
        {
            return;
        }
        commands.Add(new LockstepCommand(
            Team, LockstepCommand.KindPlaceWallSegment,
            cellX: startX, cellY: startY, cell2X: endX, cell2Y: endY, aux: BuildingTypes.Wall));
    }

    private bool TryFindWallLine(
        WorldScan scan, FlowField reach, out int startX, out int startY, out int endX, out int endY)
    {
        TryFindEnemyAnchor(scan, out int enemyX, out int enemyY);
        int corridorX = enemyX - scan.TownCenterX;
        int corridorY = enemyY - scan.TownCenterY;
        for (int radius = 8; radius <= 12; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int originX = scan.TownCenterX + offsetX;
                    int originY = scan.TownCenterY + offsetY;
                    int lineEndX = originX + WallSegmentLength - 1;
                    bool usable = true;
                    for (int cellX = originX; cellX <= lineEndX; cellX++)
                    {
                        if (InMarchingCorridor(scan, cellX, originY, corridorX, corridorY)
                            || !建筑系统.CanPlace(
                                Sim.World, Sim.Grid, Sim.Terrain,
                                BuildingTypes.Wall, cellX, originY, Team)
                            || !FootprintHasClearance(BuildingTypes.Wall, cellX, originY)
                            || !HasWallSideApproach(cellX, originY, reach))
                        {
                            usable = false;
                            break;
                        }
                    }
                    if (usable)
                    {
                        startX = originX;
                        startY = originY;
                        endX = lineEndX;
                        endY = originY;
                        return true;
                    }
                }
            }
        }
        startX = 0;
        startY = 0;
        endX = 0;
        endY = 0;
        return false;
    }

    /// <summary>
    /// 城墙格必须能从垂直于墙线的两侧之一贴上去施工，避免落位后左右相邻墙格把唯一通道堵死、
    /// 村民永远走不到正上方/正下方而卡在建墙任务里。
    /// </summary>
    private bool HasWallSideApproach(int cellX, int cellY, FlowField reach)
    {
        for (int side = -1; side <= 1; side += 2)
        {
            int probeY = cellY + side;
            if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, cellX, probeY, MovementDomain.Land)
                && !InsideAnyBuildingFootprint(cellX, probeY)
                && reach.Reachable(cellX, probeY))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 城墙不得压在城镇中心通往敌方的直线走廊上，否则会把自己出击与采集的部队堵死。
    /// 只做整型的点到线段距离判定，离线宽超过 4 格即视为不在走廊内。
    /// </summary>
    private bool InMarchingCorridor(WorldScan scan, int cellX, int cellY, int dirX, int dirY)
    {
        long lengthSquared = (long)dirX * dirX + (long)dirY * dirY;
        if (lengthSquared == 0)
        {
            return false;
        }
        long relX = cellX - scan.TownCenterX;
        long relY = cellY - scan.TownCenterY;
        long cross = relX * dirY - relY * dirX;
        long dot = relX * dirX + relY * dirY;
        const long corridorHalfWidthSquared = 4L * 4L;
        return dot > 0 && dot < lengthSquared
            && cross * cross <= corridorHalfWidthSquared * lengthSquared;
    }


    private FlowField? BuildReachabilityField(WorldScan scan)
    {
        if (scan.Villagers.Count == 0)
        {
            return null;
        }
        if (!TryFindTownCenterApproachCell(scan, out int goalX, out int goalY))
        {
            CellOf(scan.Villagers[0], out goalX, out goalY);
        }
        var field = new FlowField(Sim.Grid, Sim.Terrain, MovementDomain.Land);
        return field.Compute(Sim.Grid, goalX, goalY) ? field : null;
    }

    private bool TryFindTownCenterApproachCell(WorldScan scan, out int cellX, out int cellY)
    {
        int originX = scan.TownCenterX;
        int originY = scan.TownCenterY;
        int sizeWidth = BuildingTypes.SizeWidth(BuildingTypes.TownCenter);
        int sizeHeight = BuildingTypes.SizeHeight(BuildingTypes.TownCenter);
        for (int cell = originY - 1; cell <= originY + sizeHeight; cell++)
        {
            for (int column = originX - 1; column <= originX + sizeWidth; column++)
            {
                bool insideFootprint = column >= originX && column < originX + sizeWidth
                    && cell >= originY && cell < originY + sizeHeight;
                if (insideFootprint)
                {
                    continue;
                }
                if (Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, column, cell, MovementDomain.Land))
                {
                    cellX = column;
                    cellY = cell;
                    return true;
                }
            }
        }
        cellX = originX;
        cellY = originY;
        return false;
    }

    private static int OccupiesType(WorldScan scan, long type) =>
        scan.CompleteCount(type) + scan.FoundationCount(type);

    private bool CanAffordBuilding(long buildingType)
    {
        ResourceCost cost = BuildingTypes.Cost(buildingType);
        for (long kind = 0; kind < 4; kind++)
        {
            if (Sim.Resource(Team, kind) < cost.AmountOf(kind))
            {
                return false;
            }
        }
        return true;
    }

    private bool TryPlace(List<LockstepCommand> commands, long type, WorldScan scan, FlowField? reachField)
    {
        if (!TryFindPlacement(type, scan.TownCenterX, scan.TownCenterY, reachField, out int cellX, out int cellY))
        {
            return false;
        }
        commands.Add(new LockstepCommand(
            Team, LockstepCommand.KindPlaceBuilding, cellX: cellX, cellY: cellY, aux: type));
        return true;
    }

    private bool TryFindPlacement(
        long type, int centerX, int centerY, FlowField? reachField, out int cellX, out int cellY)
    {
        for (int radius = 2; radius <= 16; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int candidateX = centerX + offsetX;
                    int candidateY = centerY + offsetY;
                    if (建筑系统.CanPlace(Sim.World, Sim.Grid, Sim.Terrain, type, candidateX, candidateY, Team)
                        && !FootprintHasUnit(type, candidateX, candidateY)
                        && FootprintHasClearance(type, candidateX, candidateY)
                        && HasBuildableAdjacentTile(type, candidateX, candidateY, reachField))
                    {
                        cellX = candidateX;
                        cellY = candidateY;
                        return true;
                    }
                }
            }
        }
        cellX = 0;
        cellY = 0;
        return false;
    }

    /// <summary>地基外圈至少要有 1 格陆地可站立且不被其它建筑占地，否则村民永远贴不到边、无法完工。</summary>
    private bool HasBuildableAdjacentTile(long type, int originX, int originY, FlowField? reachField)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                bool insideFootprint = cellX >= originX && cellX < originX + sizeWidth
                    && cellY >= originY && cellY < originY + sizeHeight;
                if (insideFootprint)
                {
                    continue;
                }
                if (!Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Land))
                {
                    continue;
                }
                if (InsideAnyBuildingFootprint(cellX, cellY))
                {
                    continue;
                }
                if (reachField != null && !reachField.Reachable(cellX, cellY))
                {
                    continue;
                }
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// 新建筑占地（含外扩 1 格）不得与任何现存建筑相邻，强制建筑之间留出一条通道。
    /// 否则一排地基会把资源区与城镇中心之间的走廊封死，村民出不去也回不来。
    /// </summary>
    private bool FootprintHasClearance(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        for (int cellY = originY - 1; cellY <= originY + sizeHeight; cellY++)
        {
            for (int cellX = originX - 1; cellX <= originX + sizeWidth; cellX++)
            {
                if (InsideAnyBuildingFootprint(cellX, cellY))
                {
                    return false;
                }
            }
        }
        return true;
    }

    private bool InsideAnyBuildingFootprint(int cellX, int cellY)
    {
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            long state = world.GetValue(id, SimComponents.Building, SimComponents.State);
            if (state == 建筑系统.StateRuins)
            {
                continue;
            }
            long type = world.GetValue(id, SimComponents.Building, SimComponents.BuildingType);
            CellOf(id, out int originX, out int originY);
            if (cellX >= originX && cellX < originX + BuildingTypes.SizeWidth(type)
                && cellY >= originY && cellY < originY + BuildingTypes.SizeHeight(type))
            {
                return true;
            }
        }
        return false;
    }

    private bool FootprintHasUnit(long type, int originX, int originY)
    {
        int sizeWidth = BuildingTypes.SizeWidth(type);
        int sizeHeight = BuildingTypes.SizeHeight(type);
        SimWorld world = Sim.World;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || world.HasComponent(id, SimComponents.Building)
                || !world.HasComponent(id, SimComponents.Position))
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            if (cellX >= originX && cellX < originX + sizeWidth
                && cellY >= originY && cellY < originY + sizeHeight)
            {
                return true;
            }
        }
        return false;
    }

    private void PlanConstruction(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.Foundations.Count == 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        var busyBuilders = new HashSet<long>();
        foreach (long villager in scan.Villagers)
        {
            if (!world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            busyBuilders.Add(world.GetValue(
                villager, SimComponents.Construct, SimComponents.TargetBase));
        }
        var assignedVillagers = new HashSet<long>();
        foreach (long foundation in scan.Foundations)
        {
            if (busyBuilders.Contains(foundation))
            {
                continue;
            }
            long builder = NearestAvailableVillager(scan.Villagers, assignedVillagers, foundation);
            if (builder < 0)
            {
                continue;
            }
            commands.Add(new LockstepCommand(
                Team, LockstepCommand.KindConstruct, entity: builder, targetEntity: foundation));
            assignedVillagers.Add(builder);
            busyBuilders.Add(foundation);
        }
    }

    private long NearestAvailableVillager(
        List<long> villagers, HashSet<long> assignedVillagers, long foundation)
    {
        SimWorld world = Sim.World;
        CellOf(foundation, out int targetX, out int targetY);
        long bestVillager = -1;
        long bestDistance = long.MaxValue;
        foreach (long villager in villagers)
        {
            if (assignedVillagers.Contains(villager)
                || world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            CellOf(villager, out int villagerX, out int villagerY);
            long distance = DistanceSquared(villagerX, villagerY, targetX, targetY);
            if (distance < bestDistance || (distance == bestDistance
                && (bestVillager < 0 || villager < bestVillager)))
            {
                bestDistance = distance;
                bestVillager = villager;
            }
        }
        return bestVillager;
    }

    private void PlanGather(List<LockstepCommand> commands, WorldScan scan)
    {
        SimWorld world = Sim.World;
        foreach (long villager in scan.Villagers)
        {
            if (world.HasComponent(villager, SimComponents.Construct))
            {
                continue;
            }
            if (world.GetValue(villager, SimComponents.Gather, SimComponents.GatherState)
                != GatherSystem.GatherStateIdle)
            {
                continue;
            }
            long desired = GatherMix[_rng.NextIntRange(0, GatherMix.Length - 1)];
            long node = FindNearestNode(villager, desired, water: false);
            if (node < 0)
            {
                node = FindNearestNode(villager, -1, water: false);
            }
            if (node >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindGather, entity: villager, targetEntity: node,
                    dropEntity: -1));
            }
        }
    }

    /// <summary>渔船采集：空闲渔船就近开往水面鱼群，由码头自动接收食物。</summary>
    private void PlanFishing(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.FishingShips.Count == 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        foreach (long ship in scan.FishingShips)
        {
            if (world.GetValue(ship, SimComponents.Gather, SimComponents.GatherState)
                != GatherSystem.GatherStateIdle)
            {
                continue;
            }
            long node = FindNearestNode(ship, GameSim.ResourceFood, water: true);
            if (node < 0)
            {
                node = FindNearestNode(ship, -1, water: true);
            }
            if (node >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindGather, entity: ship, targetEntity: node,
                    dropEntity: -1));
            }
        }
    }

    private long FindNearestNode(long unit, long resourceType, bool water)
    {
        SimWorld world = Sim.World;
        CellOf(unit, out int fromX, out int fromY);
        long bestNode = -1;
        long bestDistance = long.MaxValue;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.ResourceNode))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.ResourceNode, SimComponents.Remaining) <= 0)
            {
                continue;
            }
            if (resourceType >= 0
                && world.GetValue(id, SimComponents.ResourceNode, SimComponents.NodeType)
                    != resourceType)
            {
                continue;
            }
            CellOf(id, out int nodeX, out int nodeY);
            if (Sim.Terrain.IsWater(nodeX, nodeY) != water)
            {
                continue;
            }
            long distance = DistanceSquared(fromX, fromY, nodeX, nodeY);
            if (distance < bestDistance || (distance == bestDistance
                && (bestNode < 0 || id < bestNode)))
            {
                bestDistance = distance;
                bestNode = id;
            }
        }
        return bestNode;
    }

    /// <summary>
    /// 把各生产建筑的可造兵种汇成候选表，按已训练数轮转取样，保证同资源下各建筑/兵种近乎均摊，
    /// 不再让兵营长期挤占所有产能、马厩/靶场/攻城厂饿死。
    /// </summary>
    private void PlanMilitaryProduction(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.Military.Count >= _profile.MaxMilitary || !Sim.CanSpawnPopulation(Team, 1))
        {
            return;
        }
        long civ = Sim.Civ(Team);
        var candidates = new List<(long Building, long Unit)>();
        foreach (long buildingType in ProductionBuildingOrder)
        {
            List<long>? buildings = scan.CompleteBuildingsOfType(buildingType);
            if (buildings == null)
            {
                continue;
            }
            foreach (long building in buildings)
            {
                if (QueuedTotal(Sim.World, building) >= _profile.MilitaryQueueRoom)
                {
                    continue;
                }
                long[] unitTypes = MilitaryUnitsFor(buildingType, civ);
                foreach (long unitType in unitTypes)
                {
                    if (Sim.CanTrain(building, Team, unitType) && CanAfford(unitType))
                    {
                        candidates.Add((building, unitType));
                    }
                }
            }
        }
        if (candidates.Count == 0)
        {
            return;
        }
        (long chosenBuilding, long chosenUnit) = candidates[_militaryTrained % candidates.Count];
        commands.Add(TrainCommand(chosenBuilding, chosenUnit));
        _militaryTrained += 1;
    }

    private static long[] MilitaryUnitsFor(long buildingType, long civ) => buildingType switch
    {
        BuildingTypes.Barracks => new[] { UnitDefs.Swordsman, UnitDefs.Spearman },
        BuildingTypes.ArcheryRange => new[]
        {
            UnitDefs.Archer, UnitDefs.Skirmisher, UnitDefs.CavalryArcher,
        },
        BuildingTypes.Stable => new[] { UnitDefs.Knight, UnitDefs.Scout, UnitDefs.Camel },
        BuildingTypes.SiegeWorkshop => new[]
        {
            UnitDefs.BatteringRam, UnitDefs.Mangonel, UnitDefs.Scorpion,
        },
        BuildingTypes.Castle => CastleUnitList(civ),
        BuildingTypes.Dock => new[] { UnitDefs.Warship, UnitDefs.FireShip },
        _ => System.Array.Empty<long>(),
    };

    /// <summary>城堡优先独特单位（若本文明有），再补投石机攻城。</summary>
    private static long[] CastleUnitList(long civ)
    {
        long uniqueUnit = CivilizationCatalog.UniqueUnit(civ);
        return uniqueUnit >= 0
            ? new[] { uniqueUnit, UnitDefs.Trebuchet }
            : new[] { UnitDefs.Trebuchet };
    }

    /// <summary>
    /// 民用与水上产能：市场出贸易车、修道院出僧侣、码头出渔船/运输船（够两座码头再补贸易船）。
    /// 与军事轮询分开，避免非战斗单位被军事上限卡死、也不挤占军事产能。
    /// </summary>
    private void PlanCivilianProduction(List<LockstepCommand> commands, WorldScan scan)
    {
        if (!Sim.CanSpawnPopulation(Team, 1))
        {
            return;
        }
        int tradeTarget = Difficulty >= AiDifficulty.普通 ? 1 : 0;
        if (scan.TradeUnits.Count < tradeTarget)
        {
            long market = FirstCompleteWithRoom(scan, BuildingTypes.Market);
            if (market >= 0 && CanAfford(UnitDefs.TradeCart)
                && TryTrain(commands, market, UnitDefs.TradeCart))
            {
                return;
            }
        }
        int monkTarget = Difficulty >= AiDifficulty.普通 ? 1 : 0;
        if (scan.Monks.Count < monkTarget)
        {
            long monastery = FirstCompleteWithRoom(scan, BuildingTypes.Monastery);
            if (monastery >= 0 && CanAfford(UnitDefs.Monk)
                && TryTrain(commands, monastery, UnitDefs.Monk))
            {
                return;
            }
        }
        if (scan.WaterFoodNodes > 0)
        {
            long dock = FirstCompleteWithRoom(scan, BuildingTypes.Dock);
            if (dock >= 0 && scan.FishingShips.Count < 2
                && CanAfford(UnitDefs.FishingShip)
                && TryTrain(commands, dock, UnitDefs.FishingShip))
            {
                return;
            }
        }
        long bestDock = FirstCompleteWithRoom(scan, BuildingTypes.Dock);
        if (bestDock >= 0 && scan.Transports.Count < 1 && CanAfford(UnitDefs.TransportShip)
            && TryTrain(commands, bestDock, UnitDefs.TransportShip))
        {
            return;
        }
        if (scan.CompleteCount(BuildingTypes.Dock) >= 2 && scan.TradeUnits.Count < 1
            && CanAfford(UnitDefs.TradeShip)
            && TryTrain(commands, bestDock, UnitDefs.TradeShip))
        {
            return;
        }
    }

    private long FirstCompleteWithRoom(WorldScan scan, long buildingType)
    {
        List<long>? buildings = scan.CompleteBuildingsOfType(buildingType);
        if (buildings == null)
        {
            return -1;
        }
        foreach (long building in buildings)
        {
            if (QueuedTotal(Sim.World, building) < 1)
            {
                return building;
            }
        }
        return -1;
    }

    private bool TryTrain(List<LockstepCommand> commands, long building, long unitType)
    {
        if (!Sim.CanTrain(building, Team, unitType))
        {
            return false;
        }
        commands.Add(TrainCommand(building, unitType));
        return true;
    }

    /// <summary>贸易路线：空闲贸易车就近对接同队市场、贸易船对接码头，两端不同且同域。</summary>
    private void PlanTradeRoutes(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.TradeUnits.Count == 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        foreach (long unit in scan.TradeUnits)
        {
            if (world.GetValue(unit, SimComponents.Trade, SimComponents.TradeHome) >= 0)
            {
                continue;
            }
            long stopType = Traversal.DomainOf(world, unit) == MovementDomain.Water
                ? BuildingTypes.Dock
                : BuildingTypes.Market;
            List<long>? stops = scan.CompleteBuildingsOfType(stopType);
            if (stops == null || stops.Count < 2)
            {
                continue;
            }
            CellOf(unit, out int unitX, out int unitY);
            long home = -1;
            long homeDistance = long.MaxValue;
            long target = -1;
            foreach (long stop in stops)
            {
                CellOf(stop, out int stopX, out int stopY);
                long distance = DistanceSquared(unitX, unitY, stopX, stopY);
                if (home < 0 || distance < homeDistance)
                {
                    home = stop;
                    homeDistance = distance;
                }
            }
            foreach (long stop in stops)
            {
                if (stop != home)
                {
                    target = stop;
                    break;
                }
            }
            if (home >= 0 && target >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindTradeRoute, entity: unit,
                    targetEntity: target, dropEntity: home));
            }
        }
    }

    /// <summary>僧侣：空闲时优先拾取附近无主圣物，其次治疗附近受伤友军，再次招降视野内敌军。</summary>
    private void PlanMonks(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.Monks.Count == 0)
        {
            return;
        }
        SimWorld world = Sim.World;
        VisionGrid? vision = Sim.VisionFor(Team);
        foreach (long monk in scan.Monks)
        {
            if (world.GetValue(monk, SimComponents.Monk, SimComponents.State) != MonkSystem.StateIdle)
            {
                continue;
            }
            CellOf(monk, out int monkX, out int monkY);
            long relic = FindNearestRelic(monkX, monkY);
            if (relic >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindPickupRelic, entity: monk, targetEntity: relic));
                continue;
            }
            long wounded = FindNearestWoundedAlly(monk, monkX, monkY);
            if (wounded >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindHeal, entity: monk, targetEntity: wounded));
                continue;
            }
            long enemy = FindNearestVisibleEnemy(monkX, monkY, vision);
            if (enemy >= 0)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindConvert, entity: monk, targetEntity: enemy));
            }
        }
    }

    private long FindNearestRelic(int fromX, int fromY)
    {
        SimWorld world = Sim.World;
        long best = -1;
        long bestDistance = long.MaxValue;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Relic))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Relic, SimComponents.Carrier) >= 0
                || world.GetValue(id, SimComponents.Relic, SimComponents.StoredIn) >= 0)
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            long distance = DistanceSquared(fromX, fromY, cellX, cellY);
            if (distance < bestDistance || (distance == bestDistance && (best < 0 || id < best)))
            {
                bestDistance = distance;
                best = id;
            }
        }
        return best;
    }

    private long FindNearestWoundedAlly(long monk, int fromX, int fromY)
    {
        SimWorld world = Sim.World;
        long best = -1;
        long bestDistance = long.MaxValue;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || id == monk || !world.HasComponent(id, SimComponents.Health)
                || world.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (!world.HasComponent(id, SimComponents.Team)
                || world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != Team)
            {
                continue;
            }
            long hp = world.GetValue(id, SimComponents.Health, SimComponents.Hp);
            long maxHp = world.GetValue(id, SimComponents.Health, SimComponents.MaxHp);
            if (hp >= maxHp)
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            long distance = DistanceSquared(fromX, fromY, cellX, cellY);
            if (distance < bestDistance || (distance == bestDistance && (best < 0 || id < best)))
            {
                bestDistance = distance;
                best = id;
            }
        }
        return best;
    }

    private long FindNearestVisibleEnemy(int fromX, int fromY, VisionGrid? vision)
    {
        SimWorld world = Sim.World;
        long best = -1;
        long bestDistance = long.MaxValue;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Health)
                || world.HasComponent(id, SimComponents.Building)
                || !world.HasComponent(id, SimComponents.Team))
            {
                continue;
            }
            long owner = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            if (owner == Team || owner == GameSim.GaiaTeam)
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            if (vision != null && !vision.VisibleAt(cellX, cellY))
            {
                continue;
            }
            long distance = DistanceSquared(fromX, fromY, cellX, cellY);
            if (distance < bestDistance || (distance == bestDistance && (best < 0 || id < best)))
            {
                bestDistance = distance;
                best = id;
            }
        }
        return best;
    }

    private bool PlanAge(List<LockstepCommand> commands, WorldScan scan)
    {
        long currentAge = Sim.PlayerAge(Team);
        if (currentAge >= _profile.TargetAge)
        {
            return false;
        }
        if (ResearchSystem.HasActiveKindFor(Sim.World, Team, ResearchSystem.KindAge))
        {
            return false;
        }
        long nextAge = currentAge + 1;
        if (CompletedBuildingsOfAge(scan, nextAge - 1) < TechCatalog.RequiredBuildings(nextAge))
        {
            return false;
        }
        if (Sim.Resource(Team, GameSim.ResourceFood) < TechCatalog.AgeFoodCostOf(nextAge)
            || Sim.Resource(Team, GameSim.ResourceGold) < TechCatalog.AgeGoldCostOf(nextAge))
        {
            return false;
        }
        commands.Add(new LockstepCommand(Team, LockstepCommand.KindAgeUp, aux: nextAge));
        return true;
    }

    private static long CompletedBuildingsOfAge(WorldScan scan, long age)
    {
        long count = 0;
        for (long type = BuildingTypes.TownCenter; type <= BuildingTypes.MaxKnown; type++)
        {
            if (BuildingTypes.AgeOf(type) == age)
            {
                count += scan.CompleteCount(type);
            }
        }
        return count;
    }

    private bool PlanResearch(List<LockstepCommand> commands, WorldScan scan)
    {
        if (ResearchSystem.HasActiveKindFor(Sim.World, Team, ResearchSystem.KindTech))
        {
            return false;
        }
        long civ = Sim.Civ(Team);
        long age = Sim.PlayerAge(Team);
        long food = Sim.Resource(Team, GameSim.ResourceFood);
        long gold = Sim.Resource(Team, GameSim.ResourceGold);
        foreach (long techId in ResearchPlan)
        {
            if (Sim.IsResearched(Team, techId)
                || !TechCatalog.IsAvailable(civ, techId)
                || age < TechCatalog.RequiredAge(techId))
            {
                continue;
            }
            long prerequisite = TechCatalog.PrerequisiteTech(techId);
            if (prerequisite >= 0 && !Sim.IsResearched(Team, prerequisite))
            {
                continue;
            }
            if (scan.CompleteCount(TechCatalog.RequiredBuilding(techId)) == 0)
            {
                continue;
            }
            if (food < TechCatalog.TechFoodCostOf(techId)
                || gold < TechCatalog.TechGoldCostOf(techId))
            {
                continue;
            }
            commands.Add(new LockstepCommand(Team, LockstepCommand.KindResearch, aux: techId));
            return true;
        }
        return false;
    }

    private void PlanRally(List<LockstepCommand> commands, WorldScan scan)
    {
        if (TryFindEnemyAnchor(scan, out int anchorX, out int anchorY) == false)
        {
            return;
        }
        int rallyX = scan.TownCenterX + (anchorX - scan.TownCenterX) / 4;
        int rallyY = scan.TownCenterY + (anchorY - scan.TownCenterY) / 4;
        foreach (long buildingType in ProductionBuildingOrder)
        {
            List<long>? buildings = scan.CompleteBuildingsOfType(buildingType);
            if (buildings == null)
            {
                continue;
            }
            foreach (long building in buildings)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindSetRally, entity: building,
                    cellX: rallyX, cellY: rallyY, targetEntity: -1));
            }
        }
    }

    /// <summary>
    /// 水图登陆战：当敌方与己方不在同一块陆地时，改用运输船渡海。
    /// 己方岛上的地面部队集结到岸边由空运输船装船，满载后驶向敌岛近岸水域卸载，
    /// 卸载后的部队在敌岛上就地推进。返回 true 表示本回合接管了地面部队，跳过常规陆路进攻。
    /// </summary>
    private bool PlanIslandWar(List<LockstepCommand> commands, WorldScan scan)
    {
        if (scan.TownCenter < 0
            || (scan.CompleteCount(BuildingTypes.Dock) == 0 && scan.Transports.Count == 0))
        {
            return false;
        }
        if (!TryFindEnemyAnchor(scan, out int anchorX, out int anchorY)
            || !TryApproachCell(anchorX, anchorY, out int enemyX, out int enemyY))
        {
            return false;
        }
        var enemyField = new FlowField(Sim.Grid, Sim.Terrain, MovementDomain.Land);
        if (!enemyField.Compute(Sim.Grid, enemyX, enemyY))
        {
            return false;
        }
        TryFindTownCenterApproachCell(scan, out int ownX, out int ownY);
        if (enemyField.Reachable(ownX, ownY))
        {

            return false;
        }

        TryFindShoreWater(anchorX, anchorY, (cx, cy) => enemyField.Reachable(cx, cy),
            out int enemyWaterX, out int enemyWaterY);
        TryFindShoreWater(ownX, ownY, (cx, cy) => !enemyField.Reachable(cx, cy),
            out int homeWaterX, out int homeWaterY);

        foreach (long unit in scan.Military)
        {
            if (Traversal.DomainOf(Sim.World, unit) != MovementDomain.Land)
            {
                continue;
            }
            CellOf(unit, out int unitX, out int unitY);
            if (enemyField.Reachable(unitX, unitY))
            {
                if (!IsMarchingTo(unit, enemyX, enemyY))
                {
                    commands.Add(new LockstepCommand(
                        Team, LockstepCommand.KindAttackMove, entity: unit,
                        cellX: enemyX, cellY: enemyY));
                }
            }
        }

        foreach (long ship in scan.Transports)
        {
            CellOf(ship, out int shipX, out int shipY);
            long aboard = Sim.World.GetValue(ship, SimComponents.Transport, SimComponents.Count);
            if (aboard > 0)
            {
                if (ShoreReaches(shipX, shipY, enemyField.Reachable))
                {
                    commands.Add(new LockstepCommand(
                        Team, LockstepCommand.KindTransportUnload, entity: ship));
                }
                else if (enemyWaterX >= 0)
                {
                    commands.Add(new LockstepCommand(
                        Team, LockstepCommand.KindMove, entity: ship,
                        cellX: enemyWaterX, cellY: enemyWaterY));
                }
                continue;
            }
            LoadOrStageShip(commands, scan, ship, shipX, shipY, enemyField,
                homeWaterX, homeWaterY);
        }
        return true;
    }

    /// <summary>空船：已在岸边就把附近地面部队装船，否则驶回己方岸边并把部队调过来待装。</summary>
    private void LoadOrStageShip(
        List<LockstepCommand> commands, WorldScan scan, long ship,
        int shipX, int shipY, FlowField enemyField, int homeWaterX, int homeWaterY)
    {
        var stagingCells = new List<(int X, int Y)>();
        CollectShoreLandCells(shipX, shipY, enemyField, stagingCells);

        if (stagingCells.Count == 0)
        {
            // 脚下没有可站立的岸边空地（常被码头占地挡住），换一处能上岸的水面停靠。
            if (TryFindStagingWater(shipX, shipY, enemyField, out int stageX, out int stageY)
                && (stageX != shipX || stageY != shipY))
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindMove, entity: ship,
                    cellX: stageX, cellY: stageY));
            }
            else if (homeWaterX >= 0 && (homeWaterX != shipX || homeWaterY != shipY))
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindMove, entity: ship,
                    cellX: homeWaterX, cellY: homeWaterY));
            }
            return;
        }
        long capacity = TransportSystem.Capacity(Sim.World, ship);
        int assigned = 0;
        foreach (long unit in scan.Military)
        {
            if (assigned >= capacity)
            {
                break;
            }
            if (Traversal.DomainOf(Sim.World, unit) != MovementDomain.Land
                || !Sim.World.HasComponent(unit, SimComponents.Position))
            {
                continue;
            }
            CellOf(unit, out int unitX, out int unitY);
            if (enemyField.Reachable(unitX, unitY))
            {
                continue;
            }
            if (TransportSystem.CanLoad(Sim.World, Sim.Grid, Sim.Terrain, unit, ship))
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindTransportLoad, entity: unit, targetEntity: ship));
            }
            else
            {
                (int cellX, int cellY) = stagingCells[assigned % stagingCells.Count];
                if (!IsWalkingTo(unit, cellX, cellY))
                {
                    commands.Add(new LockstepCommand(
                        Team, LockstepCommand.KindMove, entity: unit, cellX: cellX, cellY: cellY));
                }
            }
            assigned += 1;
        }
    }

    private bool IsWalkingTo(long unit, int cellX, int cellY)
    {
        SimWorld world = Sim.World;
        if (!world.HasComponent(unit, SimComponents.Move))
        {
            return false;
        }
        return world.GetValue(unit, SimComponents.Move, SimComponents.TargetX) == cellX
            && world.GetValue(unit, SimComponents.Move, SimComponents.TargetY) == cellY;
    }

    /// <summary>船体附近找一处岸边有可站立空地的水面，供运输船靠岸装人。</summary>
    private bool TryFindStagingWater(
        int shipX, int shipY, FlowField enemyField, out int waterX, out int waterY)
    {
        waterX = -1;
        waterY = -1;
        var probe = new List<(int X, int Y)>();
        for (int radius = 1; radius <= 8; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int cellX = shipX + offsetX;
                    int cellY = shipY + offsetY;
                    if (!Traversal.CellPassable(
                        Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Water))
                    {
                        continue;
                    }
                    probe.Clear();
                    CollectShoreLandCells(cellX, cellY, enemyField, probe);
                    if (probe.Count > 0)
                    {
                        waterX = cellX;
                        waterY = cellY;
                        return true;
                    }
                }
            }
        }
        return false;
    }

    /// <summary>收集船体周边可站立、且不属于敌岛的陆地格，作为待装部队的集结位。</summary>
    private void CollectShoreLandCells(
        int shipX, int shipY, FlowField enemyField, List<(int X, int Y)> cells)
    {
        for (int offsetY = -1; offsetY <= 1; offsetY++)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                int cellX = shipX + offsetX;
                int cellY = shipY + offsetY;
                if (!Traversal.CellPassable(Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Land))
                {
                    continue;
                }
                if (enemyField.Reachable(cellX, cellY))
                {
                    continue;
                }
                cells.Add((cellX, cellY));
            }
        }
    }

    /// <summary>船体周边是否有属于指定陆块的可站立陆地格（用于判断是否已抵达敌岛岸边）。</summary>
    private bool ShoreReaches(int shipX, int shipY, Func<int, int, bool> reachable)
    {
        for (int offsetY = -1; offsetY <= 1; offsetY++)
        {
            for (int offsetX = -1; offsetX <= 1; offsetX++)
            {
                if (offsetX == 0 && offsetY == 0)
                {
                    continue;
                }
                int cellX = shipX + offsetX;
                int cellY = shipY + offsetY;
                if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Land)
                    && reachable(cellX, cellY))
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>在锚点附近找一格可航行水面，且至少有一邻格是满足条件的陆地（己方岸或敌岛岸）。</summary>
    private bool TryFindShoreWater(
        int anchorX, int anchorY, Func<int, int, bool> landMatches, out int waterX, out int waterY)
    {
        waterX = -1;
        waterY = -1;
        long bestDistance = long.MaxValue;
        const int maxRadius = 14;
        for (int offsetY = -maxRadius; offsetY <= maxRadius; offsetY++)
        {
            for (int offsetX = -maxRadius; offsetX <= maxRadius; offsetX++)
            {
                int cellX = anchorX + offsetX;
                int cellY = anchorY + offsetY;
                if (!Traversal.CellPassable(
                    Sim.Grid, Sim.Terrain, cellX, cellY, MovementDomain.Water))
                {
                    continue;
                }
                if (!ShoreReaches(cellX, cellY, landMatches))
                {
                    continue;
                }
                long distance = (long)offsetX * offsetX + (long)offsetY * offsetY;
                if (distance < bestDistance
                    || (distance == bestDistance && (cellX < waterX || (cellX == waterX && cellY < waterY))))
                {
                    bestDistance = distance;
                    waterX = cellX;
                    waterY = cellY;
                }
            }
        }
        return waterX >= 0;
    }

    private void PlanAttack(List<LockstepCommand> commands, WorldScan scan, long turn)
    {
        if (scan.Military.Count == 0)
        {
            return;
        }
        if (!_attacking)
        {
            if (scan.Military.Count < _profile.AttackThreshold
                || turn < _profile.FirstAttackTurn)
            {
                return;
            }
            _attacking = true;
            _targetX = -1;
            _targetY = -1;
        }
        if (!TryFindAttackTarget(scan, out int targetX, out int targetY))
        {
            return;
        }
        bool targetChanged = targetX != _targetX || targetY != _targetY;
        foreach (long unit in scan.Military)
        {
            if (Sim.World.HasComponent(unit, SimComponents.AttackTarget))
            {
                continue;
            }
            if (!targetChanged && IsMarchingTo(unit, targetX, targetY))
            {
                continue;
            }
            commands.Add(new LockstepCommand(
                Team, LockstepCommand.KindAttackMove, entity: unit,
                cellX: targetX, cellY: targetY));
        }
        _targetX = targetX;
        _targetY = targetY;
    }

    private bool TryFindAttackTarget(WorldScan scan, out int targetX, out int targetY)
    {
        SimWorld world = Sim.World;
        VisionGrid? vision = Sim.VisionFor(Team);
        int anchorX = scan.TownCenterX;
        int anchorY = scan.TownCenterY;
        long defendUnit = -1;
        long defendDistance = long.MaxValue;
        int defendX = 0;
        int defendY = 0;
        long enemyDistance = long.MaxValue;
        int enemyX = 0;
        int enemyY = 0;
        long closestEnemy = -1;
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Team)
                || !world.HasComponent(id, SimComponents.Position)
                || !world.HasComponent(id, SimComponents.Health))
            {
                continue;
            }
            long owner = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            if (owner == Team || owner == GameSim.GaiaTeam)
            {
                continue;
            }
            CellOf(id, out int cellX, out int cellY);
            if (vision != null && !vision.VisibleAt(cellX, cellY))
            {
                continue;
            }
            long distance = DistanceSquared(cellX, cellY, anchorX, anchorY);
            bool isBuilding = world.HasComponent(id, SimComponents.Building);
            if (!isBuilding && world.HasComponent(id, SimComponents.Combat)
                && distance <= DefenseRadiusCells * DefenseRadiusCells)
            {
                if (distance < defendDistance || (distance == defendDistance
                    && (defendUnit < 0 || id < defendUnit)))
                {
                    defendDistance = distance;
                    defendUnit = id;
                    defendX = cellX;
                    defendY = cellY;
                }
            }
            if (distance < enemyDistance || (distance == enemyDistance
                && (closestEnemy < 0 || id < closestEnemy)))
            {
                enemyDistance = distance;
                closestEnemy = id;
                enemyX = cellX;
                enemyY = cellY;
            }
        }
        if (defendUnit >= 0)
        {
            return TryApproachCell(defendX, defendY, out targetX, out targetY);
        }
        if (closestEnemy >= 0)
        {
            return TryApproachCell(enemyX, enemyY, out targetX, out targetY);
        }
        if (!TryFindEnemyAnchor(scan, out int fallbackX, out int fallbackY))
        {
            targetX = 0;
            targetY = 0;
            return false;
        }
        return TryApproachCell(fallbackX, fallbackY, out targetX, out targetY);
    }

    /// <summary>目标格可能落在建筑占地内而不可达，改为取最近的可站立邻格。</summary>
    private bool TryApproachCell(int targetX, int targetY, out int cellX, out int cellY)
    {
        if (Traversal.CellPassable(Sim.Grid, Sim.Terrain, targetX, targetY, MovementDomain.Land))
        {
            cellX = targetX;
            cellY = targetY;
            return true;
        }
        for (int radius = 1; radius <= 10; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int candidateX = targetX + offsetX;
                    int candidateY = targetY + offsetY;
                    if (Traversal.CellPassable(
                        Sim.Grid, Sim.Terrain, candidateX, candidateY, MovementDomain.Land))
                    {
                        cellX = candidateX;
                        cellY = candidateY;
                        return true;
                    }
                }
            }
        }
        cellX = targetX;
        cellY = targetY;
        return false;
    }

    private bool TryFindEnemyAnchor(WorldScan scan, out int anchorX, out int anchorY)
    {
        anchorX = 0;
        anchorY = 0;
        if (_enemyStartX.Length == 0)
        {
            anchorX = Sim.Grid.Width / 2;
            anchorY = Sim.Grid.Height / 2;
            return true;
        }
        long bestDistance = long.MaxValue;
        int bestIndex = -1;
        for (int index = 0; index < _enemyStartX.Length; index++)
        {
            long distance = DistanceSquared(
                scan.TownCenterX, scan.TownCenterY, _enemyStartX[index], _enemyStartY[index]);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestIndex = index;
            }
        }
        anchorX = _enemyStartX[bestIndex];
        anchorY = _enemyStartY[bestIndex];
        return true;
    }

    private bool IsMarchingTo(long unit, int cellX, int cellY)
    {
        SimWorld world = Sim.World;
        if (!world.HasComponent(unit, SimComponents.Order))
        {
            return false;
        }
        if (world.GetValue(unit, SimComponents.Order, SimComponents.OrderType)
            != OrderSystem.TypeAttackMove)
        {
            return false;
        }
        return world.GetValue(unit, SimComponents.Order, SimComponents.TargetX) == cellX
            && world.GetValue(unit, SimComponents.Order, SimComponents.TargetY) == cellY;
    }

    private bool CanAfford(long unitType)
    {
        for (long kind = 0; kind < 4; kind++)
        {
            if (Sim.Resource(Team, kind) < UnitDefs.Cost(unitType).AmountOf(kind))
            {
                return false;
            }
        }
        return true;
    }

    private static long QueuedTotal(SimWorld world, long building)
    {
        if (!world.HasComponent(building, SimComponents.Production))
        {
            return 0;
        }
        long current = world.GetValue(building, SimComponents.Production, SimComponents.ProdCurrent);
        long count = world.GetValue(building, SimComponents.Production, SimComponents.ProdQueueCount);
        return count + (current != ProductionSystem.None ? 1 : 0);
    }

    private LockstepCommand TrainCommand(long building, long unitType) =>
        new(Team, LockstepCommand.KindTrain, entity: building, targetEntity: -1, aux: unitType);

    private void CellOf(long entity, out int cellX, out int cellY)
    {
        SimWorld world = Sim.World;
        cellX = (int)Fixed.ToInt(world.GetValue(entity, SimComponents.Position, SimComponents.X));
        cellY = (int)Fixed.ToInt(world.GetValue(entity, SimComponents.Position, SimComponents.Y));
    }

    private static long DistanceSquared(int fromX, int fromY, int toX, int toY)
    {
        long deltaX = toX - fromX;
        long deltaY = toY - fromY;
        return deltaX * deltaX + deltaY * deltaY;
    }
}
