using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>采集经济语义。</summary>
public static partial class KernelSelfTest
{
    private static void CheckGather(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 42);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, 100);
        long drop = sim.SpawnDropSite(10, 5, 0b1111);
        long villager = sim.SpawnVillager(4, 5, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
        }
        long inventory = sim.Resource(0, GameSim.ResourceWood);
        long carry = sim.World.GetValue(villager, SimComponents.Gather, SimComponents.CarryAmount);
        long remaining = sim.World.GetValue(node, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, inventory > 0, "gather delivers to inventory");
        Expect(failures, inventory + carry + remaining == 100, "gather conserves resources");
    }

    private static void CheckSnapshotBusyFlags(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(12, 12), 404);
        long villager = sim.SpawnVillager(5, 5, 0, 0.2, 4, 1.0);
        SnapshotFrame idle = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        SnapshotFrame idleDecoded = SnapshotFrame.Decode(idle.Encode());
        Expect(failures, BusyFlags(idleDecoded, villager) == (0, 0), "idle villager has no busy flags in snapshot");

        sim.World.SetValue(villager, SimComponents.Move, SimComponents.Active, 1);
        sim.World.Attach(villager, SimComponents.Construct);
        SnapshotFrame busy = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        SnapshotFrame busyDecoded = SnapshotFrame.Decode(busy.Encode());
        Expect(failures, BusyFlags(busyDecoded, villager) == (1, 1), "moving and constructing flags survive snapshot round-trip");

        var delta = new SnapshotDelta();
        SnapshotFrame key = delta.Build(idle);
        SnapshotFrame outgoing = delta.Build(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn));
        SnapshotFrame merged = SnapshotFrame.Decode(outgoing.Encode(), key).Merge(key);
        Expect(failures, BusyFlags(merged, villager) == (1, 1), "busy flags survive delta snapshot round-trip");
    }

    private static (long Moving, long Constructing) BusyFlags(SnapshotFrame frame, long id)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == id)
            {
                return (entity.Moving, entity.Constructing);
            }
        }
        return (-1, -1);
    }

    /// <summary>闲置军事标记：无指令、无攻击/交战目标、未移动的战斗单位才算闲置，且经快照往返不丢。</summary>
    private static void CheckIdleMilitarySnapshot(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 406);
        long sword = sim.SpawnUnit(4, 4, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long villager = sim.SpawnVillager(6, 6, 0, 0.2, 4, 1.0);
        SnapshotFrame idle = SnapshotFrame.Decode(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn).Encode());
        Expect(failures, IdleFlag(idle, sword) == 1, "idle combat unit flagged idle in snapshot round-trip");
        Expect(failures, IdleFlag(idle, villager) == 0, "villager never flagged idle military");

        sim.IssueMove(sword, 12, 12);
        SnapshotFrame moving = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        Expect(failures, IdleFlag(moving, sword) == 0, "moving combat unit not idle");

        var engage = new GameSim(new NavGrid(16, 16), 407);
        long defender = engage.SpawnUnit(4, 4, 0, UnitDefs.Swordsman, CombatStance.Aggressive);
        engage.SpawnUnit(5, 4, 1, UnitDefs.Swordsman, CombatStance.Aggressive);
        AdvanceTicks(engage, 5);
        SnapshotFrame fighting = SnapshotFrame.Build(engage.World, engage.Lockstep.Turn);
        Expect(failures, IdleFlag(fighting, defender) == 0, "engaged combat unit not idle");

        var deltaSim = new GameSim(new NavGrid(16, 16), 408);
        long marcher = deltaSim.SpawnUnit(4, 4, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        var delta = new SnapshotDelta();
        SnapshotFrame key = delta.Build(SnapshotFrame.Build(deltaSim.World, deltaSim.Lockstep.Turn));
        Expect(failures, IdleFlag(key, marcher) == 1, "keyframe carries idle flag");
        deltaSim.IssueMove(marcher, 12, 12);
        SnapshotFrame outgoing = delta.Build(SnapshotFrame.Build(deltaSim.World, deltaSim.Lockstep.Turn));
        SnapshotFrame merged = SnapshotFrame.Decode(outgoing.Encode(), key).Merge(key);
        Expect(failures, IdleFlag(merged, marcher) == 0, "idle flag change survives delta snapshot round-trip");
    }

    private static long IdleFlag(SnapshotFrame frame, long id)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == id)
            {
                return entity.Idle;
            }
        }
        return -1;
    }

    private static void CheckRallySnapshot(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 909);
        long building = sim.SpawnBuilding(4, 4, 0, 100);
        SnapshotFrame none = SnapshotFrame.Decode(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn).Encode());
        Expect(failures, Rally(none, building) == (-1, -1, -1), "building without rally carries sentinel");

        sim.IssueSetRally(building, 10, 11, -1);
        SnapshotFrame set = SnapshotFrame.Decode(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn).Encode());
        Expect(failures, Rally(set, building) == (10, 11, -1), "rally point survives full snapshot round-trip");

        var delta = new SnapshotDelta();
        SnapshotFrame key = delta.Build(none);
        SnapshotFrame outgoing = delta.Build(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn));
        SnapshotFrame merged = SnapshotFrame.Decode(outgoing.Encode(), key).Merge(key);
        Expect(failures, Rally(merged, building) == (10, 11, -1), "rally point survives delta snapshot round-trip");
    }

    private static (long X, long Y, long Target) Rally(SnapshotFrame frame, long id)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == id)
            {
                return (entity.RallyX, entity.RallyY, entity.RallyTarget);
            }
        }
        return (-2, -2, -2);
    }
}
