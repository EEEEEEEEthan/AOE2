using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>冲车驻军：容量随升级、只有本队步兵可上车、驻军提速、卸载恢复、车毁乘员随车损失与快照同步。</summary>
public static partial class KernelSelfTest
{
    private static void CheckRamGarrison(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 611, 2, 6);
        long ram = sim.SpawnUnit(5, 5, 0, UnitDefs.BatteringRam);
        Expect(failures, ram >= 0, "ram spawns");
        Expect(failures,
            sim.World.HasComponent(ram, SimComponents.Garrison),
            "ram gains garrison ledger");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Garrison, SimComponents.Capacity) == 4,
            "base ram capacity is four");
        Expect(failures,
            RamGarrisonSystem.CapacityFor(UnitDefs.CappedRam) == 5
                && RamGarrisonSystem.CapacityFor(UnitDefs.SiegeRam) == 6,
            "ram capacity rises with upgrade line");

        long baseSpeed = sim.World.GetValue(ram, SimComponents.Move, SimComponents.Speed);

        long archer = sim.SpawnUnit(6, 5, 0, UnitDefs.Archer);
        Expect(failures, !sim.IssueGarrison(archer, ram), "archer is not infantry and cannot board");

        long enemy = sim.SpawnUnit(4, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        Expect(failures, !sim.IssueGarrison(enemy, ram), "enemy infantry cannot board own ram");

        var cells = new (int X, int Y)[] { (5, 6), (6, 5), (4, 5), (5, 4), (6, 6) };
        var soldiers = new long[cells.Length];
        for (int index = 0; index < cells.Length; index++)
        {
            soldiers[index] = sim.SpawnUnit(cells[index].X, cells[index].Y, 0, UnitDefs.Swordsman);
        }
        int boarded = 0;
        foreach (long soldier in soldiers)
        {
            if (sim.IssueGarrison(soldier, ram))
            {
                boarded += 1;
            }
        }
        Expect(failures, boarded == 4, "ram rejects boarding beyond capacity");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Garrison, SimComponents.Count) == 4,
            "garrison count reaches capacity");
        Expect(failures,
            !sim.World.HasComponent(soldiers[0], SimComponents.Position),
            "boarded infantry leaves the world position");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Move, SimComponents.Speed) == baseSpeed * 140 / 100,
            "ram speed rises with four passengers");

        Expect(failures, sim.IssueUngarrison(soldiers[0]), "one passenger unloads");
        Expect(failures,
            sim.World.HasComponent(soldiers[0], SimComponents.Position),
            "unloaded infantry regains world position");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Garrison, SimComponents.Count) == 3,
            "garrison count drops after unload");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Move, SimComponents.Speed) == baseSpeed * 130 / 100,
            "ram speed reflects remaining passengers");

        Expect(failures, sim.IssueUngarrisonBuilding(ram) == 3, "release-all empties the ram");
        Expect(failures,
            sim.World.GetValue(ram, SimComponents.Move, SimComponents.Speed) == baseSpeed,
            "ram speed restores to base when empty");

        SnapshotFrame frame = SnapshotFrame.Build(sim.World, 0);
        bool snapshotOk = false;
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == ram)
            {
                snapshotOk = entity.GarrisonCapacity == 4 && entity.GarrisonCount == 0;
            }
        }
        Expect(failures, snapshotOk, "snapshot carries ram garrison capacity");

        var destroy = new GameSim(new NavGrid(24, 24), 612, 2, 6);
        long doomed = destroy.SpawnUnit(5, 5, 0, UnitDefs.BatteringRam);
        long passenger = destroy.SpawnUnit(5, 6, 0, UnitDefs.Swordsman);
        Expect(failures, destroy.IssueGarrison(passenger, doomed), "infantry boards doomed ram");
        long attacker = destroy.SpawnUnit(6, 5, 1, UnitDefs.Swordsman);
        destroy.World.SetValue(doomed, SimComponents.Health, SimComponents.Hp, 1);
        destroy.IssueAttack(attacker, doomed);
        for (int tick = 0; tick < 200 && destroy.World.IsAlive(doomed); tick++)
        {
            destroy.SimulateTick();
        }
        Expect(failures, !destroy.World.IsAlive(doomed), "ram is destroyed by attack");
        Expect(failures, !destroy.World.IsAlive(passenger), "passengers die with the destroyed ram");
    }
}
