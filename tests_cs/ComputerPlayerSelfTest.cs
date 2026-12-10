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
            ("市场修院城墙", CheckMarketMonasteryWall),
            ("市场贸易", CheckTradeRoute),
            ("水图渔业登陆", CheckWaterFishingAndLanding),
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

    private static int CountMilitary(GameSim sim, long team) =>
        CountTeamEntities(sim, team, SimComponents.Combat, excludeBuildings: true);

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
        int military = CountMilitary(sim, 1);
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
    private static void CheckMarketMonasteryWall(List<string> failures)
    {
        SimulationServer server = Build(731, AiDifficulty.困难, rich: true, out GameSim sim);
        Advance(server, 5000);

        Expect(failures, HasCompleteBuildingType(sim, 1, BuildingTypes.Market),
            "ai builds a market");
        Expect(failures, HasCompleteBuildingType(sim, 1, BuildingTypes.Monastery),
            "ai builds a monastery");
        Expect(failures, HasCompleteBuildingType(sim, 1, BuildingTypes.Wall),
            "ai raises a defensive wall");
        Expect(failures, CountComplete(sim, 1, BuildingTypes.Tower) >= 2,
            "ai raises extra towers");
    }

    private static int CountComplete(GameSim sim, long team, long type)
    {
        int count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team
                || sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != type
                || sim.World.GetValue(id, SimComponents.Building, SimComponents.State) != 建筑系统.StateComplete)
            {
                continue;
            }
            count += 1;
        }
        return count;
    }

    private static bool HasTradeRoute(GameSim sim, long team)
    {
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Trade))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Trade, SimComponents.TradeHome) >= 0)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>受控陆图：预置两座市场，验证 AI 会产出贸易车并为其设定往返路线，随后靠贸易产金。</summary>
    private static void CheckTradeRoute(List<string> failures)
    {
        const int width = 40;
        const int height = 24;
        TerrainGrid terrain = TerrainGrid.Flat(width, height);
        var nav = new NavGrid(width, height);
        long seed = 741;
        GameSim sim = new(nav, seed, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(1, kind, 2000);
        }
        sim.AddPopulationCap(1, 20);
        sim.SpawnCompletedBuilding(4, 4, 1, BuildingTypes.TownCenter);
        sim.SpawnCompletedBuilding(4, 12, 1, BuildingTypes.Market);
        sim.SpawnCompletedBuilding(30, 12, 1, BuildingTypes.Market);
        sim.SpawnCompletedBuilding(14, 4, 1, BuildingTypes.Barracks);
        for (int index = 0; index < 3; index++)
        {
            sim.SpawnVillager(8 + index, 9, 1, 0.2, 10, 0.5);
        }
        sim.SpawnCompletedBuilding(34, 4, 0, BuildingTypes.TownCenter);
        var starts = new List<PlayerStart>
        {
            new(1, 4, 4),
            new(0, 34, 4),
        };
        long goldBefore = sim.Resource(1, GameSim.ResourceGold);
        var server = new SimulationServer(sim);
        server.AddComputerPlayer(new ComputerPlayer(sim, 1, AiDifficulty.普通, starts, seed));
        Advance(server, 1400);

        Expect(failures, HasTradeRoute(sim, 1), "ai routes a trade cart between two markets");
        Expect(failures, sim.Resource(1, GameSim.ResourceGold) > goldBefore,
            "ai trade cart generates gold along its route");
    }

    /// <summary>
    /// 水图：两侧陆地夹一条水道的受控场景，验证 AI 造渔船采鱼、并靠运输船把地面部队渡到对岸。
    /// </summary>
    private static void CheckWaterFishingAndLanding(List<string> failures)
    {
        RunWaterScenario(761, out GameSim sim, out long firstFish);
        Expect(failures, CountWaterGatherer(sim, 1) > 0, "ai trains fishing ships on a water map");
        Expect(failures,
            firstFish >= 0 && sim.World.IsAlive(firstFish)
                && sim.World.GetValue(firstFish, SimComponents.ResourceNode, SimComponents.Remaining)
                    < 500,
            "ai fishing ships actually harvest a fish node");
        Expect(failures, CountLandUnitsOnEnemyIsland(sim, 1) > 0,
            "ai ferries ground troops onto the enemy island");
    }

    private static void RunWaterScenario(long seed, out GameSim sim, out long firstFish)
    {
        const int width = 32;
        const int height = 16;
        TerrainGrid terrain = TerrainGrid.Flat(width, height);
        var nav = new NavGrid(width, height);
        for (int y = 0; y < height; y++)
        {
            for (int x = 10; x <= 21; x++)
            {
                terrain.Set(x, y, TerrainGrid.TypeWater, 0);
                nav.SetBlocked(x, y, true);
            }
        }
        sim = new GameSim(nav, seed, 2, 6, null, terrain);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(1, kind, 6000);
        }
        sim.AddPopulationCap(1, 30);
        sim.SpawnCompletedBuilding(4, 6, 1, BuildingTypes.TownCenter);
        sim.SpawnCompletedBuilding(7, 3, 1, BuildingTypes.Dock);
        sim.SpawnCompletedBuilding(3, 2, 1, BuildingTypes.Barracks);
        for (int index = 0; index < 4; index++)
        {
            sim.SpawnVillager(3 + index, 11, 1, 0.2, 10, 0.5);
        }
        for (int index = 0; index < 5; index++)
        {
            sim.SpawnUnit(4 + index, 12, 1, UnitDefs.Swordsman, CombatStance.Aggressive);
        }
        firstFish = sim.SpawnResourceNode(18, 4, GameSim.ResourceFood, 500);
        sim.SpawnResourceNode(19, 7, GameSim.ResourceFood, 500);
        sim.SpawnResourceNode(18, 10, GameSim.ResourceFood, 500);
        sim.SpawnCompletedBuilding(26, 6, 0, BuildingTypes.TownCenter);
        var starts = new List<PlayerStart>
        {
            new(1, 4, 6),
            new(0, 26, 6),
        };
        var server = new SimulationServer(sim);
        server.AddComputerPlayer(new ComputerPlayer(sim, 1, AiDifficulty.困难, starts, seed));
        Advance(server, 5000);
    }

    private static int CountWaterGatherer(GameSim sim, long team)
    {
        int count = 0;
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
            if (Traversal.DomainOf(sim.World, id) == MovementDomain.Water)
            {
                count += 1;
            }
        }
        return count;
    }

    private static int CountLandUnitsOnEnemyIsland(GameSim sim, long team)
    {
        int count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Combat)
                || sim.World.HasComponent(id, SimComponents.Building)
                || !sim.World.HasComponent(id, SimComponents.Position))
            {
                continue;
            }
            if (!sim.World.HasComponent(id, SimComponents.Team)
                || sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team
                || Traversal.DomainOf(sim.World, id) != MovementDomain.Land)
            {
                continue;
            }
            int cellX = (int)Fixed.ToInt(
                sim.World.GetValue(id, SimComponents.Position, SimComponents.X));
            if (cellX >= 22)
            {
                count += 1;
            }
        }
        return count;
    }
}
