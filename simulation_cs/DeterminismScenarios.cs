namespace AoeSim;

/// <summary>与旧 GDScript 演示一致的确定性场景，供本地局、dedicated server 与黄金校验和共用。</summary>
public static class DeterminismScenarios
{
    public static long RngDigest(long seed, long count)
    {
        var rng = new SimRng(seed);
        long hash = SimWorld.FnvOffset;
        for (long draw = 0; draw < count; draw++)
        {
            hash = SimWorld.HashInt(hash, rng.NextU32());
        }
        return hash;
    }

    public static long DemoChecksum(long ticks)
    {
        GameSim sim = DemoScenario.Build();
        for (long tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    public static long ChecksumScenario(long scenarioId)
    {
        return scenarioId switch
        {
            0 => PathMarch(77, withExtraTeam: false),
            1 => PathMarch(77, withExtraTeam: true),
            2 => CombatBattle(),
            3 => EconomyRun(),
            4 => LockstepTurn(),
            5 => UnitReach(),
            6 => DiagonalStep(),
            7 => GatherDeplete(),
            8 => AttackBattle(),
            9 => OrderBattle(),
            10 => TechProgressRun(),
            11 => FarmCycle(),
            12 => ParallelResearchRun(),
            13 => 编队浮点场景(),
            14 => 生成视野浮点场景(),
            _ => -1,
        };
    }

    /// <summary>
    /// 编队浮点入口：整队编队移动，阵型展开走 <see cref="FormationLayout"/> 的
    /// Math.Sqrt/Math.Ceiling 路径，冻结跨平台黄金校验和以守护整数化前后的偏移一致。
    /// </summary>
    private static long 编队浮点场景()
    {
        var 模拟 = new GameSim(new NavGrid(40, 40), 1301, 2, 6);
        var 编号列表 = new System.Collections.Generic.List<long>();
        for (int 序号 = 0; 序号 < 30; 序号++)
        {
            编号列表.Add(模拟.SpawnUnit(3 + 序号 % 10, 3 + 序号 / 10, 0, 40, 0, 0.0, 0.0, 0.37));
        }
        模拟.IssueFormationMove(编号列表.ToArray(), 28, 28, FormationLayout.Box);
        Run(模拟, 80);
        return 模拟.World.Checksum();
    }

    /// <summary>
    /// 生成/视野浮点入口：单位射程与移速经 <see cref="Fixed.FromFloat"/> 落地，
    /// 视野随移动刷新，冻结跨平台黄金校验和覆盖刷怪与视野边界。
    /// </summary>
    private static long 生成视野浮点场景()
    {
        var 模拟 = new GameSim(new NavGrid(24, 24), 1302, 2, 6);
        模拟.SpawnUnit(6, 6, 0, 80, 5, 0.25, 2.75, 0.213);
        模拟.SpawnUnit(18, 18, 1, 80, 5, 0.25, 2.75, 0.213);
        模拟.SpawnVillager(10, 10, 0, 0.37, 5, 1.0);
        Run(模拟, 30);
        return 模拟.World.Checksum();
    }

    /// <summary>并行研究：不同建筑同时研究各自科技，中途取消一项不影响另一项。</summary>
    private static long ParallelResearchRun()
    {
        var sim = new GameSim(new NavGrid(24, 24), 93, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeFeudal;
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        CompleteBuilding(sim, 0, BuildingTypes.Blacksmith, 4, 4);
        long lumberCamp = CompleteBuilding(sim, 0, BuildingTypes.LumberCamp, 9, 4);
        long mill = CompleteBuilding(sim, 0, BuildingTypes.Mill, 14, 4);
        sim.Research(0, TechCatalog.TechForging);
        sim.Research(0, TechCatalog.TechDoubleBitAxe);
        sim.Research(0, TechCatalog.TechHorseCollar);
        Run(sim, 20);
        // 承载建筑被毁：只退还该建筑研究，另外两项继续。
        sim.World.SetValue(lumberCamp, SimComponents.Building, SimComponents.State, 建筑系统.StateRuins);
        Run(sim, 20);
        sim.CancelResearch(0, mill);
        Run(sim, 120);
        return sim.World.Checksum();
    }

    private static long FarmCycle()
    {
        var sim = new GameSim(new NavGrid(20, 20), 92, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long builder = sim.SpawnVillager(10, 5, 0, 0.4, 20, 0.5);
        sim.IssueConstruct(builder, farm);
        Run(sim, 200);
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 5);
        long drop = sim.SpawnDropSite(10, 10, 0b1111);
        long villager = sim.SpawnVillager(9, 6, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, farm, drop);
        Run(sim, 120);
        sim.IssueReseedFarm(farm, 0);
        Run(sim, 40);
        return sim.World.Checksum();
    }

    private static long TechProgressRun()
    {
        var sim = new GameSim(new NavGrid(20, 20), 88, 2, 6);
        sim.AddResource(0, GameSim.ResourceFood, 5000);
        sim.AddResource(0, GameSim.ResourceGold, 5000);
        sim.AddResource(0, GameSim.ResourceWood, 5000);
        sim.SpawnUnit(2, 2, 0, 50, 5, 1.0, 1.0, 0.2);
        sim.SpawnUnit(2, 5, 1, 50, 5, 1.0, 1.0, 0.2);
        CompleteBuilding(sim, 0, BuildingTypes.Barracks, 14, 14);
        CompleteBuilding(sim, 0, BuildingTypes.Mill, 2, 14);
        sim.AgeUp(0, TechCatalog.AgeFeudal);
        Run(sim, 200);
        CompleteBuilding(sim, 0, BuildingTypes.Blacksmith, 6, 6);
        sim.Research(0, TechCatalog.TechForging);
        Run(sim, 120);
        sim.SpawnUnit(4, 2, 0, 50, 5, 1.0, 2.0, 0.2);
        CompleteBuilding(sim, 0, BuildingTypes.ArcheryRange, 11, 6);
        sim.AgeUp(0, TechCatalog.AgeCastle);
        Run(sim, 260);
        sim.Research(0, TechCatalog.TechFletching);
        Run(sim, 140);
        return sim.World.Checksum();
    }

    private static void Run(GameSim sim, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
    }

    private static long CompleteBuilding(GameSim sim, long team, long type, int cellX, int cellY)
    {
        long id = sim.IssuePlaceBuilding(type, cellX, cellY, team);
        sim.World.SetValue(id, SimComponents.Building, SimComponents.Progress, BuildingTypes.BuildTicks(type));
        sim.World.SetValue(id, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        return id;
    }

    private static long OrderBattle()
    {
        var sim = new GameSim(new NavGrid(24, 24), 309, 2, 6);
        long attacker = sim.SpawnUnit(2, 10, 0, 100, 8, 1.0, 1.0, 0.4);
        sim.SpawnUnit(7, 10, 1, 40, 6, 1.0, 1.0, 0.0);
        long patroller = sim.SpawnUnit(3, 3, 0, 80, 4, 1.0, 1.0, 0.4);
        long guarder = sim.SpawnUnit(4, 5, 0, 80, 4, 1.0, 1.0, 0.4);
        sim.IssueAttackMove(attacker, 20, 10);
        sim.IssuePatrol(patroller, 3, 2, 3, 12);
        sim.IssueGuard(guarder, attacker);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long PathMarch(long seed, bool withExtraTeam)
    {
        var sim = new GameSim(new NavGrid(20, 20), seed);
        for (int index = 0; index < 20; index++)
        {
            long id = sim.SpawnUnit(2 + (index % 4), 3 + (index % 5), 0, 40, 0, 0.0, 0.0, 0.3);
            sim.IssueMove(id, 16, 16);
        }
        if (withExtraTeam)
        {
            sim.SpawnUnit(1, 1, 1, 40, 0, 0.0, 0.0, 0.3);
        }
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long CombatBattle()
    {
        var sim = new GameSim(new NavGrid(20, 20), 24);
        for (int index = 0; index < 12; index++)
        {
            long attacker = sim.SpawnUnit(4, 4 + index, 0, 50, 7, 1.0, 2.0, 0.2);
            sim.IssueMove(attacker, 9, 10);
        }
        for (int index = 0; index < 12; index++)
        {
            long defender = sim.SpawnUnit(15, 4 + index, 1, 50, 7, 1.0, 2.0, 0.2);
            sim.IssueMove(defender, 10, 10);
        }
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long EconomyRun()
    {
        var sim = new GameSim(new NavGrid(24, 24), 44);
        long wood = sim.SpawnResourceNode(5, 5, GameSim.ResourceWood, 50);
        long gold = sim.SpawnResourceNode(5, 8, GameSim.ResourceGold, 30);
        long drop = sim.SpawnDropSite(10, 6, 0b1111);
        for (int index = 0; index < 4; index++)
        {
            long villager = sim.SpawnVillager(4 + index, 4, 0, 0.2, 5, 1.0);
            sim.IssueGather(villager, index % 2 == 0 ? wood : gold, drop);
        }
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long LockstepTurn()
    {
        var sim = new GameSim(new NavGrid(24, 24), 31, 2, 6);
        for (int index = 0; index < 6; index++)
        {
            sim.SpawnUnit(3 + index, 4, 0, 50, 6, 1.0, 2.0, 0.2);
            sim.SpawnUnit(3 + index, 16, 1, 50, 6, 1.0, 2.0, 0.2);
        }
        var playerZero = new System.Collections.Generic.List<LockstepCommand>();
        var playerOne = new System.Collections.Generic.List<LockstepCommand>();
        foreach (long id in sim.World.Entities())
        {
            long team = sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId);
            if (team == 0)
            {
                playerZero.Add(new LockstepCommand(0, LockstepCommand.KindMove, id, 6, 10));
            }
            else
            {
                playerOne.Add(new LockstepCommand(1, LockstepCommand.KindMove, id, 6, 10));
            }
        }
        var server = new SimulationServer(sim);
        server.Enqueue(playerZero);
        server.Enqueue(playerOne);
        for (int step = 0; step < sim.Lockstep.TicksPerTurn; step++)
        {
            server.Step();
        }
        return sim.World.Checksum();
    }

    private static long UnitReach()
    {
        var sim = new GameSim(new NavGrid(16, 16), 11);
        long id = sim.SpawnUnit(2, 2, 0, 50, 0, 0.0, 0.0, 0.5);
        sim.IssueMove(id, 10, 10);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long DiagonalStep()
    {
        var sim = new GameSim(new NavGrid(16, 16), 41);
        long id = sim.SpawnUnit(2, 2, 0, 10, 0, 0.0, 0.0, 0.4);
        sim.IssueMove(id, 3, 3);
        sim.SimulateTick();
        return sim.World.Checksum();
    }

    private static long AttackBattle()
    {
        var sim = new GameSim(new NavGrid(24, 24), 66, 2, 6);
        for (int index = 0; index < 6; index++)
        {
            long attacker = sim.SpawnUnit(3, 4 + index, 0, 60, 8, 1.0, 1.0, 0.2);
            long victim = sim.SpawnUnit(14, 4 + index, 1, 40, 8, 1.0, 1.0, 0.0);
            sim.IssueAttack(attacker, victim);
        }
        for (int tick = 0; tick < 150; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long GatherDeplete()
    {
        var sim = new GameSim(new NavGrid(20, 20), 43);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceStone, 3);
        long drop = sim.SpawnDropSite(9, 5, 0b1111);
        long villager = sim.SpawnVillager(4, 5, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }
}
