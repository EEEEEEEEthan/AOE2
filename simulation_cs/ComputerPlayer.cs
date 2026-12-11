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
/// 决策职责按需求分到多个 partial 文件：扫描、经济建造、城墙奇观、放置可达性、
/// 采集渔猎、生产、贸易僧侣圣物、时代研究集结点、渡海登陆、进攻。
/// </summary>
public sealed partial class ComputerPlayer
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
    private const int 停滞地基回收回合数 = 600;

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
    private const long 奇观盈余 = 500;

    /// <summary>防御城墙的单段长度；短线加两端空隙，既形成城墙又不会把村民封在家里。</summary>
    private const int 城墙段长度 = 4;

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
        public readonly List<long> 渔船 = new();
        public readonly List<long> Military = new();
        public readonly List<long> 僧侣 = new();
        public readonly List<long> 运输船 = new();
        public readonly List<long> 贸易单位 = new();
        public readonly Dictionary<long, List<long>> CompleteBuildings = new();
        public readonly Dictionary<long, int> FoundationCounts = new();
        public readonly List<long> Foundations = new();
        public long TownCenter = -1;
        public int TownCenterX;
        public int TownCenterY;
        public int HouseCount;
        public int HouseFoundationCount;
        public int 水域食物节点数;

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
    // 施工长期停在原地基（被后建建筑围死、村民无法到达）时的开始回合，超时后拆除重找位置。
    private readonly Dictionary<long, long> _停滞地基起始回合 = new();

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
        规划城墙(commands, scan);
        PlanGather(commands, scan);
        规划渔业(commands, scan);
        PlanConstruction(commands, scan);
        规划民用生产(commands, scan);
        PlanMilitaryProduction(commands, scan);
        规划贸易路线(commands, scan);
        规划僧侣(commands, scan);
        if (!PlanAge(commands, scan))
        {
            PlanResearch(commands, scan);
        }
        PlanRally(commands, scan);
        if (!规划渡海登陆(commands, scan))
        {
            PlanAttack(commands, scan, turn);
        }
        return commands;
    }

    // —— 共享工具方法（被多个职责文件调用） ——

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
