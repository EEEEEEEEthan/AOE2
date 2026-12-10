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
}
