using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 电脑玩家自测：经济采集、房屋/兵营建造、出兵、进攻、两档难度可区分，
/// 以及同种子同指令下校验和一致。
/// </summary>
public static class ComputerPlayerSelfTest
{
    private const int MapWidth = 40;
    private const int MapHeight = 40;

    public static List<string> Run()
    {
        // 各组用例各建各的 SimulationServer、各用各的种子，内核热路径缓冲均为 [ThreadStatic]，
        // 不共享可变状态，因此可并行跑，压掉整档最重的这一段墙钟；失败信息用并发集合收，
        // 顺序不再固定，但条目与逐条断言完全一致。
        var 各组 = new (string 名称, System.Action<List<string>> 运行)[]
        {
            ("经济", CheckEconomyAndProduction),
            ("进攻", CheckAttack),
            ("确定性", CheckDeterminism),
            ("难度", CheckDifficultyDiffers),
            ("升时代", CheckAgeUpAndResearch),
            ("多建筑", CheckMultiBuildingProduction),
        ("市场修院城墙", 检查市场修院城墙),
        ("市场贸易", 检查市场贸易),
        ("水图渔业登陆", 检查水图渔业登陆),
        ("共享索引", 检查共享索引),
        ("地基锚点", 检查城镇中心地基锚点),
        };
        var 全部失败 = new System.Collections.Concurrent.ConcurrentBag<string>();
        System.Threading.Tasks.Parallel.ForEach(各组, 组 =>
        {
            var 本组失败 = new List<string>();
            组.运行(本组失败);
            foreach (string 失败 in 本组失败)
            {
                全部失败.Add(失败);
            }
        });
        return new List<string>(全部失败);
    }

    private static SimulationServer Build(long seed, AiDifficulty difficulty, bool rich, out GameSim sim)
    {
        MapData map = MapGenerator.For(MapType.Arabia, MapWidth, MapHeight).Generate(seed, 2);
        sim = MapSetup.BuildGeneratedMatch(map, seed, 2);
        if (rich)
        {
            for (long kind = 0; kind < 4; kind++)
            {
                sim.AddResource(1, kind, 5000);
            }
        }
        var server = new SimulationServer(sim);
        server.AddComputerPlayer(new ComputerPlayer(sim, 1, difficulty, map.Starts, seed));
        return server;
    }

    private static long Advance(SimulationServer server, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            server.Step();
        }
        return server.Checksum();
    }

    private static int CountVillagers(GameSim sim, long team) =>
        CountTeamEntities(sim, team, SimComponents.Gather, excludeBuildings: true);

    private static int 统计军事单位数(GameSim sim, long team)
    {
        int count = 0;
        foreach (long id in sim.World.Entities())
        {
            // 村民可被攻击后也带战斗组件，但属于采集单位，不计入军队。
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat)
                || sim.World.HasComponent(id, SimComponents.Gather)
                || sim.World.HasComponent(id, SimComponents.Building)
                || !sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            count += 1;
        }
        return count;
    }

    private static int CountTeamEntities(GameSim sim, long team, string component, bool excludeBuildings)
    {
        int count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, component))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (excludeBuildings && sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            count += 1;
        }
        return count;
    }

    private static long FindBuilding(GameSim sim, long team, long type)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) == type)
            {
                return id;
            }
        }
        return -1;
    }

    private static bool HasGatheringVillager(GameSim sim, long team)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Gather))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Gather, SimComponents.NodeEntity) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckEconomyAndProduction(List<string> failures)
    {
        SimulationServer server = Build(701, AiDifficulty.普通, rich: false, out GameSim sim);
        Advance(server, 900);

        int villagers = CountVillagers(sim, 1);
        int military = 统计军事单位数(sim, 1);
        long barracks = FindBuilding(sim, 1, BuildingTypes.Barracks);
        long barracksState = barracks >= 0
            ? sim.World.GetValue(barracks, SimComponents.Building, SimComponents.State)
            : -1;
        Expect(failures,
            villagers > MapSetup.StartingVillagers,
            $"ai trains additional villagers (villagers={villagers}, food={sim.Resource(1, GameSim.ResourceFood)}, wood={sim.Resource(1, GameSim.ResourceWood)}, pop={sim.PopulationUsed(1)}/{sim.PopulationCap(1)})");
        Expect(failures,
            barracks >= 0,
            $"ai builds a barracks (state={barracksState})");
        Expect(failures,
            military > 0,
            $"ai produces military units (military={military})");
        Expect(failures,
            HasGatheringVillager(sim, 1),
            "ai keeps villagers gathering");
    }

    private static void CheckAttack(List<string> failures)
    {
        SimulationServer server = Build(702, AiDifficulty.普通, rich: true, out GameSim sim);
        Advance(server, 1000);

        long enemyTownCenter = FindBuilding(sim, 0, BuildingTypes.TownCenter);
        Expect(failures, enemyTownCenter >= 0, "enemy town center still present");
        long remainingHp = sim.World.GetValue(
            enemyTownCenter, SimComponents.Health, SimComponents.Hp);
        Expect(failures,
            remainingHp < BuildingTypes.MaxHp(BuildingTypes.TownCenter),
            $"ai attacks the enemy base (enemy hp={remainingHp})");
    }

    private static void CheckDeterminism(List<string> failures)
    {
        long first = DeterminismRun(703, AiDifficulty.普通, 400, out int firstVillagers);
        long second = DeterminismRun(703, AiDifficulty.普通, 400, out int secondVillagers);
        Expect(failures, first == second, "same seed and ai decisions share checksum");
        Expect(failures, firstVillagers == secondVillagers, "same seed reaches same villager count");
    }

    private static long DeterminismRun(long seed, AiDifficulty difficulty, int ticks, out int villagers)
    {
        SimulationServer server = Build(seed, difficulty, rich: true, out GameSim sim);
        long checksum = Advance(server, ticks);
        villagers = CountVillagers(sim, 1);
        return checksum;
    }

    private static void CheckDifficultyDiffers(List<string> failures)
    {
        AiDifficulty[] tiers =
        {
            AiDifficulty.最易, AiDifficulty.简单, AiDifficulty.普通,
            AiDifficulty.困难, AiDifficulty.最难,
        };
        // 五档各跑一局，独立服务器/种子，同样可并行；结果按档位下标写回，比较阶段仍按顺序。
        (long 校验和, int 村民数)[] 各档结果 = new (long, int)[tiers.Length];
        System.Threading.Tasks.Parallel.For(0, tiers.Length, 档位 =>
        {
            long 档校验和 = DeterminismRun(704, tiers[档位], 600, out int 档村民数);
            各档结果[档位] = (档校验和, 档村民数);
        });
        long 最易校验和 = 各档结果[0].校验和;
        int 最易村民数 = 各档结果[0].村民数;
        var 已见 = new System.Collections.Generic.HashSet<long>();
        已见.Add(最易校验和);
        int 上一档村民数 = 最易村民数;
        for (int 档位 = 1; 档位 < tiers.Length; 档位++)
        {
            long 校验和 = 各档结果[档位].校验和;
            int 村民数 = 各档结果[档位].村民数;
            Expect(failures, 校验和 != 最易校验和,
                $"difficulty {tiers[档位]} changes the match outcome from the easiest tier");
            Expect(failures, !已见.Contains(校验和),
                $"difficulty {tiers[档位]} is distinguishable from every tier below");
            已见.Add(校验和);
            上一档村民数 = 村民数;
        }
        Expect(failures, 上一档村民数 > 最易村民数,
            "hardest difficulty fields a larger economy than the easiest");
    }

    private static void CheckAgeUpAndResearch(List<string> failures)
    {
        SimulationServer server = Build(705, AiDifficulty.困难, rich: true, out GameSim sim);
        Advance(server, 2600);

        long age = sim.PlayerAge(1);
        int researched = sim.PlayerResearch(1).计数;
        Expect(failures,
            age >= TechCatalog.AgeCastle,
            $"ai advances to castle age (age={TechCatalog.AgeName(age)})");
        Expect(failures,
            researched > 0,
            $"ai researches technologies (researched={researched})");
        Expect(failures,
            HasCompleteBuildingType(sim, 1, BuildingTypes.ArcheryRange)
                && HasCompleteBuildingType(sim, 1, BuildingTypes.Stable),
            "ai raises feudal production buildings for the age requirement");
    }

    private static void CheckMultiBuildingProduction(List<string> failures)
    {
        SimulationServer server = Build(706, AiDifficulty.困难, rich: true, out GameSim sim);
        Advance(server, 1900);

        int militaryBuildingTypes = 0;
        foreach (long type in new[]
        {
            BuildingTypes.Barracks, BuildingTypes.ArcheryRange,
            BuildingTypes.Stable, BuildingTypes.SiegeWorkshop, BuildingTypes.Castle,
        })
        {
            if (HasCompleteBuildingType(sim, 1, type))
            {
                militaryBuildingTypes += 1;
            }
        }
        Expect(failures,
            militaryBuildingTypes >= 3,
            $"ai raises multiple military building types (types={militaryBuildingTypes})");
        Expect(failures,
            HasAdvancedUnit(sim, 1),
            "ai produces units beyond the three basic infantry/archer types");
    }

    private static bool HasCompleteBuildingType(GameSim sim, long team, long type)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != type)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasAdvancedUnit(GameSim sim, long team)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat)
                || sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            long unitType = sim.World.GetValue(id, SimComponents.Combat, SimComponents.UnitType);
            if (unitType != UnitDefs.Swordsman && unitType != UnitDefs.Spearman
                && unitType != UnitDefs.Archer && unitType != UnitDefs.Villager)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>陆图：困难 AI 应在城堡阶段补出市场、修道院与城墙，并让贸易车队跑起来。</summary>
    private static void 检查市场修院城墙(List<string> 失败列表)
    {
        SimulationServer 服务器 = Build(731, AiDifficulty.困难, rich: true, out GameSim 模拟);
        // 村民现已可被击杀，被动对手会被 AI 清空单位从而提前结束对局；本用例只验证 AI 的建造行为，故关掉胜负结算。
        模拟.Match = null;
        Advance(服务器, 5000);

        Expect(失败列表, HasCompleteBuildingType(模拟, 1, BuildingTypes.Market),
            "ai builds a market");
        Expect(失败列表, HasCompleteBuildingType(模拟, 1, BuildingTypes.Monastery),
            "ai builds a monastery");
        Expect(失败列表, HasCompleteBuildingType(模拟, 1, BuildingTypes.Wall),
            "ai raises a defensive wall");
        Expect(失败列表, 统计完工数(模拟, 1, BuildingTypes.Tower) >= 2,
            "ai raises extra towers");
    }

    private static int 统计完工数(GameSim 模拟, long 队伍, long 类型)
    {
        int 数量 = 0;
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(编号) || !模拟.World.HasComponent(编号, SimComponents.Building))
            {
                continue;
            }
            if (模拟.World.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != 队伍
                || 模拟.World.GetValue(编号, SimComponents.Building, SimComponents.BuildingType) != 类型
                || 模拟.World.GetValue(编号, SimComponents.Building, SimComponents.State) != 建筑系统.StateComplete)
            {
                continue;
            }
            数量 += 1;
        }
        return 数量;
    }

    private static bool 已有贸易路线(GameSim 模拟, long 队伍)
    {
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(编号) || !模拟.World.HasComponent(编号, SimComponents.Trade))
            {
                continue;
            }
            if (!模拟.World.HasComponent(编号, SimComponents.Team)
                || 模拟.World.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != 队伍)
            {
                continue;
            }
            if (模拟.World.GetValue(编号, SimComponents.Trade, SimComponents.TradeHome) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>受控陆图：预置两座市场，验证 AI 会产出贸易车并为其设定往返路线，随后靠贸易产金。</summary>
    private static void 检查市场贸易(List<string> 失败列表)
    {
        const int 宽 = 40;
        const int 高 = 24;
        TerrainGrid 地形 = TerrainGrid.Flat(宽, 高);
        var 导航 = new NavGrid(宽, 高);
        long 种子 = 741;
        GameSim 模拟 = new(导航, 种子, 2, 6, null, 地形);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            模拟.AddResource(1, 资源种类, 2000);
        }
        模拟.AddPopulationCap(1, 20);
        模拟.SpawnCompletedBuilding(4, 4, 1, BuildingTypes.TownCenter);
        模拟.SpawnCompletedBuilding(4, 12, 1, BuildingTypes.Market);
        模拟.SpawnCompletedBuilding(30, 12, 1, BuildingTypes.Market);
        模拟.SpawnCompletedBuilding(14, 4, 1, BuildingTypes.Barracks);
        for (int 序号 = 0; 序号 < 3; 序号++)
        {
            模拟.生成村民(8 + 序号, 9, 1, 0.2, 10, 0.5);
        }
        模拟.SpawnCompletedBuilding(34, 4, 0, BuildingTypes.TownCenter);
        var 出生点 = new List<PlayerStart>
        {
            new(1, 4, 4),
            new(0, 34, 4),
        };
        long 启动前金矿 = 模拟.Resource(1, GameSim.ResourceGold);
        var 服务器 = new SimulationServer(模拟);
        服务器.AddComputerPlayer(new ComputerPlayer(模拟, 1, AiDifficulty.普通, 出生点, 种子));
        Advance(服务器, 1400);

        Expect(失败列表, 已有贸易路线(模拟, 1), "ai routes a trade cart between two markets");
        Expect(失败列表, 模拟.Resource(1, GameSim.ResourceGold) > 启动前金矿,
            "ai trade cart generates gold along its route");
    }

    /// <summary>
    /// 水图：两侧陆地夹一条水道的受控场景，验证 AI 造渔船采鱼、并靠运输船把地面部队渡到对岸。
    /// </summary>
    private static void 检查水图渔业登陆(List<string> 失败列表)
    {
        运行水图场景(761, out GameSim 模拟, out long 首条鱼);
        Expect(失败列表, 统计水面采集者(模拟, 1) > 0, "ai trains fishing ships on a water map");
        Expect(失败列表,
            首条鱼 >= 0 && 模拟.World.IsAlive(首条鱼)
                && 模拟.World.GetValue(首条鱼, SimComponents.ResourceNode, SimComponents.Remaining)
                    < 500,
            "ai fishing ships actually harvest a fish node");
        Expect(失败列表, 统计敌岛陆军(模拟, 1) > 0,
            "ai ferries ground troops onto the enemy island");
    }

    private static void 运行水图场景(long 种子, out GameSim 模拟, out long 首条鱼)
    {
        const int 宽 = 32;
        const int 高 = 16;
        TerrainGrid 地形 = TerrainGrid.Flat(宽, 高);
        var 导航 = new NavGrid(宽, 高);
        for (int 行 = 0; 行 < 高; 行++)
        {
            for (int 列 = 10; 列 <= 21; 列++)
            {
                地形.Set(列, 行, TerrainGrid.TypeWater, 0);
                导航.SetBlocked(列, 行, true);
            }
        }
        模拟 = new GameSim(导航, 种子, 2, 6, null, 地形);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            模拟.AddResource(1, 资源种类, 6000);
        }
        模拟.AddPopulationCap(1, 30);
        模拟.SpawnCompletedBuilding(4, 6, 1, BuildingTypes.TownCenter);
        模拟.SpawnCompletedBuilding(7, 3, 1, BuildingTypes.Dock);
        模拟.SpawnCompletedBuilding(3, 2, 1, BuildingTypes.Barracks);
        for (int 序号 = 0; 序号 < 4; 序号++)
        {
            模拟.生成村民(3 + 序号, 11, 1, 0.2, 10, 0.5);
        }
        for (int 序号 = 0; 序号 < 5; 序号++)
        {
            模拟.SpawnUnit(4 + 序号, 12, 1, UnitDefs.Swordsman, CombatStance.Aggressive);
        }
        首条鱼 = 模拟.SpawnResourceNode(18, 4, GameSim.ResourceFood, 500);
        模拟.SpawnResourceNode(19, 7, GameSim.ResourceFood, 500);
        模拟.SpawnResourceNode(18, 10, GameSim.ResourceFood, 500);
        模拟.SpawnCompletedBuilding(26, 6, 0, BuildingTypes.TownCenter);
        var 出生点 = new List<PlayerStart>
        {
            new(1, 4, 6),
            new(0, 26, 6),
        };
        var 服务器 = new SimulationServer(模拟);
        服务器.AddComputerPlayer(new ComputerPlayer(模拟, 1, AiDifficulty.困难, 出生点, 种子));
        Advance(服务器, 5000);
    }

    private static int 统计水面采集者(GameSim 模拟, long 队伍)
    {
        int 数量 = 0;
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(编号) || !模拟.World.HasComponent(编号, SimComponents.Gather))
            {
                continue;
            }
            if (!模拟.World.HasComponent(编号, SimComponents.Team)
                || 模拟.World.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != 队伍)
            {
                continue;
            }
            if (Traversal.DomainOf(模拟.World, 编号) == MovementDomain.Water)
            {
                数量 += 1;
            }
        }
        return 数量;
    }

    /// <summary>同一回合多个 AI 决策只遍历一次世界，各自拿到按队伍过滤的扫描视图。</summary>
    private static void 检查共享索引(List<string> 失败列表)
    {
        const int 玩家数 = 4;
        MapData 地图 = MapGenerator.For(MapType.Arabia, MapWidth, MapHeight).Generate(781, 玩家数);
        GameSim 模拟 = MapSetup.BuildGeneratedMatch(地图, 781, 玩家数);
        var 索引 = new ComputerPlayer.回合世界索引(模拟);
        long 遍历前 = 模拟.World.实体全量遍历次数;
        for (int 队伍 = 0; 队伍 < 玩家数; 队伍++)
        {
            var 玩家 = new ComputerPlayer(模拟, 队伍, AiDifficulty.困难, 地图.Starts, 781);
            玩家.Think(0, 索引);
        }
        long 遍历次数 = 模拟.World.实体全量遍历次数 - 遍历前;
        Expect(失败列表, 遍历次数 == 1,
            $"same turn ai decisions share one world scan (traversals={遍历次数})");

        long 下回合前 = 模拟.World.实体全量遍历次数;
        var 再决策 = new ComputerPlayer(模拟, 0, AiDifficulty.困难, 地图.Starts, 781);
        再决策.Think(1, 索引);
        long 下回合遍历 = 模拟.World.实体全量遍历次数 - 下回合前;
        Expect(失败列表, 下回合遍历 == 1,
            $"next turn rebuilds shared world scan (traversals={下回合遍历})");
    }

    /// <summary>没有完工城镇中心、只剩城镇中心地基时，AI 仍以该地基作锚点继续决策。</summary>
    private static void 检查城镇中心地基锚点(List<string> 失败列表)
    {
        const int 宽 = 32;
        const int 高 = 24;
        TerrainGrid 地形 = TerrainGrid.Flat(宽, 高);
        var 导航 = new NavGrid(宽, 高);
        long 种子 = 771;
        GameSim 模拟 = new(导航, 种子, 2, 6, null, 地形);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            模拟.AddResource(1, 资源种类, 2000);
        }
        模拟.AddPopulationCap(1, 20);
        long 城镇中心地基 = 模拟.IssuePlaceBuilding(BuildingTypes.TownCenter, 4, 4, 1);
        Expect(失败列表, 城镇中心地基 >= 0, "town center foundation placed");
        var 玩家 = new ComputerPlayer(模拟, 1, AiDifficulty.普通, null, 种子);
        List<LockstepCommand> 指令 = 玩家.Think(0);
        bool 已训练村民 = false;
        foreach (LockstepCommand 命令 in 指令)
        {
            if (命令.Kind == LockstepCommand.KindTrain
                && 命令.Entity == 城镇中心地基
                && 命令.Aux == UnitDefs.Villager)
            {
                已训练村民 = true;
            }
        }
        Expect(失败列表, 已训练村民,
            "ai anchors on town center foundation and keeps training villagers");
    }

    private static int 统计敌岛陆军(GameSim 模拟, long 队伍)
    {
        int 数量 = 0;
        foreach (long 编号 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(编号) || !模拟.World.HasComponent(编号, SimComponents.Combat)
                || 模拟.World.HasComponent(编号, SimComponents.Building)
                || !模拟.World.HasComponent(编号, SimComponents.Position))
            {
                continue;
            }
            if (!模拟.World.HasComponent(编号, SimComponents.Team)
                || 模拟.World.GetValue(编号, SimComponents.Team, SimComponents.TeamId) != 队伍
                || Traversal.DomainOf(模拟.World, 编号) != MovementDomain.Land)
            {
                continue;
            }
            int 格X = (int)Fixed.ToInt(
                模拟.World.GetValue(编号, SimComponents.Position, SimComponents.X));
            if (格X >= 22)
            {
                数量 += 1;
            }
        }
        return 数量;
    }
}
