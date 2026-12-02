using System.Collections.Generic;
using AoeSim;
using static AOE2Framework.SelfTestBase;

namespace AOE2Framework;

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
}
