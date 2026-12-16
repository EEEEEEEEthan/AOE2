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
    private sealed class 难度档案
    {
        public int 决策间隔回合;
        public int 目标村民数;
        public int 进攻兵力阈值;
        public int 首次进攻回合;
        public int 最大军事数;
        public int 房屋余量;
        public int 军事队列空位;
        public long 目标时代;
    }

    private const int 防御半径格数 = 12;
    private const int 最大房屋数 = 14;
    private const int 停滞地基回收回合数 = 600;

    /// <summary>
    /// 五档强度参数，顺序与 <see cref="AiDifficulty"/> 一一对应：最易 / 简单 / 普通 / 困难 / 最难。
    /// 中间三档即原三档，仅向两端各扩一档；全部整数，保证决策确定性与同种子可复现。
    /// </summary>
    private static readonly 难度档案[] 难度档案表 =
    {
        new()
        {
            决策间隔回合 = 16, 目标村民数 = 5, 进攻兵力阈值 = 8,
            首次进攻回合 = 90, 最大军事数 = 8, 房屋余量 = 1, 军事队列空位 = 1,
            目标时代 = TechCatalog.AgeFeudal,
        },
        new()
        {
            决策间隔回合 = 12, 目标村民数 = 7, 进攻兵力阈值 = 6,
            首次进攻回合 = 60, 最大军事数 = 14, 房屋余量 = 2, 军事队列空位 = 1,
            目标时代 = TechCatalog.AgeFeudal,
        },
        new()
        {
            决策间隔回合 = 8, 目标村民数 = 12, 进攻兵力阈值 = 4,
            首次进攻回合 = 30, 最大军事数 = 30, 房屋余量 = 2, 军事队列空位 = 2,
            目标时代 = TechCatalog.AgeCastle,
        },
        new()
        {
            决策间隔回合 = 5, 目标村民数 = 18, 进攻兵力阈值 = 3,
            首次进攻回合 = 18, 最大军事数 = 50, 房屋余量 = 3, 军事队列空位 = 2,
            目标时代 = TechCatalog.AgeImperial,
        },
        new()
        {
            决策间隔回合 = 3, 目标村民数 = 24, 进攻兵力阈值 = 2,
            首次进攻回合 = 10, 最大军事数 = 80, 房屋余量 = 4, 军事队列空位 = 3,
            目标时代 = TechCatalog.AgeImperial,
        },
    };

    private static readonly long[] 采集配比 =
    {
        GameSim.ResourceWood, GameSim.ResourceWood, GameSim.ResourceFood,
        GameSim.ResourceWood, GameSim.ResourceGold, GameSim.ResourceFood,
        GameSim.ResourceWood, GameSim.ResourceStone,
    };

    /// <summary>生产建筑轮询顺序：先基础兵营再靶场/马厩，最后攻城与城堡、码头。</summary>
    private static readonly long[] 生产建筑顺序 =
    {
        BuildingTypes.Barracks, BuildingTypes.ArcheryRange, BuildingTypes.Stable,
        BuildingTypes.SiegeWorkshop, BuildingTypes.Castle, BuildingTypes.Dock,
    };

    private readonly struct 建造阶梯项
    {
        public readonly long Type;
        public readonly int MaxCount;

        public 建造阶梯项(long type, int maxCount)
        {
            Type = type;
            MaxCount = maxCount;
        }
    }

    /// <summary>
    /// 建造阶梯：兵营在 <see cref="规划建造"/> 里优先单独处理，本表按经济→军事→防御→攻城/城堡排序。
    /// 市场两座供贸易往返、修道院供僧侣、城门补防御，奇观用满科技后的大额盈余施压；码头两座支撑贸易船。
    /// </summary>
    private static readonly 建造阶梯项[] 建造阶梯 =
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
    private static readonly long[] 研究计划 =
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

    internal sealed class 世界扫描
    {
        public readonly List<long> 村民 = new();
        public readonly List<long> 渔船 = new();
        public readonly List<long> 军事 = new();
        public readonly List<long> 僧侣 = new();
        public readonly List<long> 运输船 = new();
        public readonly List<long> 贸易单位 = new();
        public readonly Dictionary<long, List<long>> 完工建筑 = new();
        public readonly Dictionary<long, int> 地基计数 = new();
        public readonly List<long> 地基列表 = new();
        public long 城镇中心 = -1;
        public int 城镇中心X;
        public int 城镇中心Y;
        public int 房屋数;
        public int 房屋地基数;
        public int 水域食物节点数;

        public void 重置()
        {
            村民.Clear();
            渔船.Clear();
            军事.Clear();
            僧侣.Clear();
            运输船.Clear();
            贸易单位.Clear();
            foreach (List<long> buildings in 完工建筑.Values)
            {
                buildings.Clear();
            }
            地基计数.Clear();
            地基列表.Clear();
            城镇中心 = -1;
            城镇中心X = 0;
            城镇中心Y = 0;
            房屋数 = 0;
            房屋地基数 = 0;
            水域食物节点数 = 0;
        }

        public List<long> 完工列表(long type)
        {
            if (!完工建筑.TryGetValue(type, out List<long>? buildings))
            {
                buildings = new List<long>();
                完工建筑[type] = buildings;
            }
            return buildings;
        }

        public int 完工数量(long type) =>
            完工建筑.TryGetValue(type, out List<long>? buildings) ? buildings.Count : 0;

        public List<long>? 完工建筑列表(long type) =>
            完工建筑.TryGetValue(type, out List<long>? buildings) ? buildings : null;

        public int 地基数量(long type) =>
            地基计数.TryGetValue(type, out int count) ? count : 0;
    }

    public GameSim Sim { get; }
    public long Team { get; }
    public AiDifficulty Difficulty { get; }

    private readonly 难度档案 _档案;
    private readonly SimRng _随机流;
    private readonly int[] _敌方起点X;
    private readonly int[] _敌方起点Y;
    private long _上次决策回合 = long.MinValue / 2;
    private int _已训练军事数;
    private bool _进攻中;
    private int _目标X = -1;
    private int _目标Y = -1;
    // 施工长期停在原地基（被后建建筑围死、村民无法到达）时的开始回合，超时后拆除重找位置。
    private readonly Dictionary<long, long> _停滞地基起始回合 = new();
    private readonly List<LockstepCommand> _指令缓冲 = new();
    private readonly HashSet<long> _忙碌施工者 = new();
    private readonly HashSet<long> _已分配村民 = new();
    private readonly List<(long Building, long Unit)> _军事生产候选 = new();
    private readonly List<(int X, int Y)> _集结格 = new();
    private readonly List<(int X, int Y)> _探测格 = new();
    private long[]? _城堡单位;
    private 回合世界索引? _当前索引;
    private 回合世界索引? _独立索引;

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
        Difficulty = difficultyIndex >= 0 && difficultyIndex < 难度档案表.Length
            ? difficulty
            : AiDifficulty.普通;
        _档案 = 难度档案表[(int)Difficulty];
        _随机流 = new SimRng(seed ^ ((team + 1) * 0x9E37_79B9L));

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
        _敌方起点X = enemyStartX.ToArray();
        _敌方起点Y = enemyStartY.ToArray();
    }

    /// <summary>导出控制器状态，供对局存档保存随机流与决策进度。</summary>
    public ComputerPlayerState CaptureState() => new()
    {
        Team = Team,
        Difficulty = (int)Difficulty,
        RngState = _随机流.State,
        LastDecisionTurn = _上次决策回合,
        MilitaryTrained = _已训练军事数,
        Attacking = _进攻中,
        TargetX = _目标X,
        TargetY = _目标Y,
    };

    /// <summary>读档时把控制器状态复位到存档时点，避免 AI 重放已做过的决策。</summary>
    public void RestoreState(ComputerPlayerState state)
    {
        if (state.Team != Team || state.Difficulty != (int)Difficulty)
        {
            return;
        }
        _随机流.State = state.RngState;
        _上次决策回合 = state.LastDecisionTurn;
        _已训练军事数 = state.MilitaryTrained;
        _进攻中 = state.Attacking;
        _目标X = state.TargetX;
        _目标Y = state.TargetY;
    }

    /// <summary>独立的单 AI 决策入口，便于不经过服务器时直接调用。</summary>
    public List<LockstepCommand> Think(long turn)
    {
        _独立索引 ??= new 回合世界索引(Sim);
        return Think(turn, _独立索引);
    }

    /// <summary>本决策回合要提交的指令；空列表表示本回合不行动。同一回合的多个 AI 共用回合索引。</summary>
    internal List<LockstepCommand> Think(long turn, 回合世界索引 回合索引)
    {
        List<LockstepCommand> commands = _指令缓冲;
        commands.Clear();
        if (_上次决策回合 + _档案.决策间隔回合 > turn)
        {
            return commands;
        }
        _上次决策回合 = turn;
        _当前索引 = 回合索引;
        世界扫描 scan = 回合索引.获取队伍扫描(Team, turn);
        if (scan.城镇中心 < 0)
        {
            用首个地基作锚点(scan);
        }
        规划经济(commands, scan);
        规划建造(commands, scan);
        规划城墙(commands, scan);
        规划采集(commands, scan);
        规划渔业(commands, scan);
        规划施工(commands, scan);
        规划民用生产(commands, scan);
        规划军事生产(commands, scan);
        规划贸易路线(commands, scan);
        规划僧侣(commands, scan);
        if (!规划时代(commands, scan))
        {
            规划研究(commands, scan);
        }
        规划集结(commands, scan);
        if (!规划渡海登陆(commands, scan))
        {
            规划进攻(commands, scan, turn);
        }
        return commands;
    }

    // —— 共享工具方法（被多个职责文件调用） ——

    private bool 资源足够(long unitType)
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

    private static long 队列总数(SimWorld world, long building)
    {
        if (!world.HasComponent(building, SimComponents.Production))
        {
            return 0;
        }
        long current = world.GetValue(building, SimComponents.Production, SimComponents.ProdCurrent);
        long count = world.GetValue(building, SimComponents.Production, SimComponents.ProdQueueCount);
        return count + (current != ProductionSystem.None ? 1 : 0);
    }

    private LockstepCommand 训练指令(long building, long unitType) =>
        new(Team, LockstepCommand.KindTrain, entity: building, targetEntity: -1, aux: unitType);

    private void 取格坐标(long entity, out int cellX, out int cellY)
    {
        SimWorld world = Sim.World;
        cellX = (int)Fixed.ToInt(world.GetValue(entity, SimComponents.Position, SimComponents.X));
        cellY = (int)Fixed.ToInt(world.GetValue(entity, SimComponents.Position, SimComponents.Y));
    }

    private static long 距离平方(int fromX, int fromY, int toX, int toY)
    {
        long deltaX = toX - fromX;
        long deltaY = toY - fromY;
        return deltaX * deltaX + deltaY * deltaY;
    }
}
