using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>攻城塔：攻城武器工厂可训练、无主动攻击、容量 4、装载步兵、紧邻城墙卸载越墙、被毁乘员随车损失与快照同步。</summary>
public static partial class KernelSelfTest
{
    private static void CheckSiegeTower(List<string> failures)
    {
        Expect(failures, UnitDefs.DisplayName(UnitDefs.SiegeTower) == "攻城塔", "siege tower has display name");
        Expect(failures,
            UnitDefs.Cost(UnitDefs.SiegeTower).Wood == 200
                && UnitDefs.Cost(UnitDefs.SiegeTower).Gold == 160,
            "siege tower cost matches 200 wood 160 gold");
        Expect(failures,
            UnitDefs.IsSiegeTower(UnitDefs.SiegeTower)
                && !UnitDefs.IsRam(UnitDefs.SiegeTower)
                && UnitDefs.IsGarrisonCarrier(UnitDefs.SiegeTower)
                && UnitDefs.IsRepairableUnitType(UnitDefs.SiegeTower),
            "siege tower is a repairable garrison carrier, not a ram");
        Expect(failures,
            UnitCatalog.是否可训练(生产模拟(623), 0, BuildingTypes.SiegeWorkshop, UnitDefs.SiegeTower),
            "siege workshop can train siege tower");
        Expect(failures,
            System.Array.IndexOf(UnitCatalog.建筑可训练单位(BuildingTypes.SiegeWorkshop, CivilizationCatalog.Generic),
                UnitDefs.SiegeTower) >= 0,
            "siege workshop trainable list includes siege tower");
        Expect(failures,
            UnitCatalog.Ticks(UnitDefs.SiegeTower) > 0
                && UnitCatalog.Population(UnitDefs.SiegeTower) == 1,
            "siege tower has positive training time and one population");

        CheckSiegeTowerTraining(failures);
        CheckSiegeTowerGarrison(failures);
        CheckSiegeTowerWallCrossing(failures);
        CheckSiegeTowerDestroyed(failures);
    }

    private static GameSim 生产模拟(long seed)
    {
        var sim = new GameSim(new NavGrid(24, 24), seed, 2, 6);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        sim.AddPopulationCap(0, 50);
        return sim;
    }

    private static void CheckSiegeTowerTraining(List<string> failures)
    {
        var sim = 生产模拟(621);
        long siege = sim.SpawnCompletedBuilding(8, 2, 0, BuildingTypes.SiegeWorkshop);
        long woodBefore = sim.Resource(0, GameSim.ResourceWood);
        long goldBefore = sim.Resource(0, GameSim.ResourceGold);
        Expect(failures, sim.Train(siege, UnitDefs.SiegeTower), "siege tower training accepted");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceWood) == woodBefore - 200
                && sim.Resource(0, GameSim.ResourceGold) == goldBefore - 160,
            "siege tower cost paid on enqueue");
        AdvanceTicks(sim, (int)UnitCatalog.Ticks(UnitDefs.SiegeTower) + 1);
        long tower = 查找单位类型(sim, 0, UnitDefs.SiegeTower);
        Expect(failures, tower >= 0, "siege tower spawns after training");
        Expect(failures,
            tower >= 0 && sim.World.GetValue(tower, SimComponents.Combat, SimComponents.Damage) == 0,
            "siege tower has no attack damage");
        Expect(failures,
            tower >= 0
                && sim.World.GetValue(tower, SimComponents.Combat, SimComponents.Stance)
                    == CombatStance.NoAttack,
            "siege tower spawns in no-attack stance");
    }

    private static void CheckSiegeTowerGarrison(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 622, 2, 6);
        long tower = sim.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        Expect(failures, tower >= 0, "siege tower spawns");
        Expect(failures,
            RamGarrisonSystem.IsCarrier(sim.World, tower)
                && sim.World.GetValue(tower, SimComponents.Garrison, SimComponents.Capacity) == 4,
            "siege tower carries a capacity-4 garrison ledger");
        long baseSpeed = sim.World.GetValue(tower, SimComponents.Move, SimComponents.Speed);
        long archer = sim.SpawnUnit(6, 5, 0, UnitDefs.Archer);
        Expect(failures, !sim.IssueGarrison(archer, tower), "archer cannot board siege tower");
        long enemy = sim.SpawnUnit(4, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        Expect(failures, !sim.IssueGarrison(enemy, tower), "enemy infantry cannot board siege tower");
        var cells = new (int X, int Y)[] { (5, 6), (6, 5), (4, 5), (5, 4), (6, 6) };
        int boarded = 0;
        foreach ((int x, int y) in cells)
        {
            long soldier = sim.SpawnUnit(x, y, 0, UnitDefs.Swordsman);
            if (sim.IssueGarrison(soldier, tower))
            {
                boarded += 1;
            }
        }
        Expect(failures, boarded == 4, "siege tower boards exactly four infantry");
        Expect(failures,
            sim.World.GetValue(tower, SimComponents.Move, SimComponents.Speed) == baseSpeed,
            "siege tower speed is unaffected by passengers");
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, 0);
        bool snapshotOk = false;
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == tower)
            {
                snapshotOk = entity.GarrisonCapacity == 4 && entity.GarrisonCount == 4;
            }
        }
        Expect(failures, snapshotOk, "snapshot carries siege tower garrison count and capacity");
    }

    private static void CheckSiegeTowerWallCrossing(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 623, 2, 6);
        long wall = sim.SpawnCompletedBuilding(8, 5, 0, BuildingTypes.Wall);
        Expect(failures, wall >= 0, "wall placed");
        long tower = sim.SpawnUnit(7, 5, 0, UnitDefs.SiegeTower);
        Expect(failures, tower >= 0, "siege tower spawned beside wall");
        var cells = new (int X, int Y)[] { (6, 5), (7, 6), (7, 4), (6, 4) };
        var soldiers = new long[cells.Length];
        for (int index = 0; index < cells.Length; index++)
        {
            soldiers[index] = sim.SpawnUnit(cells[index].X, cells[index].Y, 0, UnitDefs.Swordsman);
            Expect(failures, sim.IssueGarrison(soldiers[index], tower), "infantry boards siege tower");
        }
        Expect(failures, sim.IssueUngarrisonBuilding(tower) == 4, "siege tower unloads all passengers");
        bool allAcross = true;
        foreach (long soldier in soldiers)
        {
            if (!sim.World.HasComponent(soldier, SimComponents.Position))
            {
                allAcross = false;
                continue;
            }
            long x = Fixed.ToInt(sim.World.GetValue(soldier, SimComponents.Position, SimComponents.X));
            long y = Fixed.ToInt(sim.World.GetValue(soldier, SimComponents.Position, SimComponents.Y));
            if (x <= 8 || y < 3 || y > 7)
            {
                allAcross = false;
            }
        }
        Expect(failures, allAcross, "passengers land on the far side of the wall");

        var open = new GameSim(new NavGrid(24, 24), 624, 2, 6);
        long openTower = open.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        long lone = open.SpawnUnit(6, 5, 0, UnitDefs.Swordsman);
        Expect(failures, open.IssueGarrison(lone, openTower), "infantry boards tower away from walls");
        Expect(failures, open.IssueUngarrisonBuilding(openTower) == 1, "tower unloads away from walls");
        long loneX = Fixed.ToInt(open.World.GetValue(lone, SimComponents.Position, SimComponents.X));
        long loneY = Fixed.ToInt(open.World.GetValue(lone, SimComponents.Position, SimComponents.Y));
        Expect(failures,
            System.Math.Abs(loneX - 5) <= 2 && System.Math.Abs(loneY - 5) <= 2,
            "without wall passengers land around the tower as usual");
    }

    private static void CheckSiegeTowerDestroyed(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 625, 2, 6);
        long tower = sim.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        long passenger = sim.SpawnUnit(5, 6, 0, UnitDefs.Swordsman);
        Expect(failures, sim.IssueGarrison(passenger, tower), "infantry boards doomed siege tower");
        long attacker = sim.SpawnUnit(6, 5, 1, UnitDefs.Swordsman);
        sim.World.SetValue(tower, SimComponents.Health, SimComponents.Hp, 1);
        sim.IssueAttack(attacker, tower);
        for (int tick = 0; tick < 400 && sim.World.IsAlive(tower); tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, !sim.World.IsAlive(tower), "siege tower is destroyed by attack");
        Expect(failures, !sim.World.IsAlive(passenger), "passengers die with the destroyed siege tower");
    }
}
