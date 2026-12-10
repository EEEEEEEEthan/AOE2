#if DEBUG
using System.Collections.Generic;
using AoeSim;

namespace AOE2Framework;

/// <summary>
/// 表现层自测：快照投影把每建筑研究四字段带进单实体字典与批量列。
/// 依赖 Godot 集合类型，故随表现层程序集编译，不进纯内核自测。
/// </summary>
public static class ProjectionSelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckResearchProjection(failures);
        CheckVillagerCarryProjection(failures);
        CheckCounterBonusQuery(failures);
        return failures;
    }

    /// <summary>克制查询自测：长枪兵对骑兵、散兵对弓兵、冲车对建筑都要给出非零附加伤害。</summary>
    private static void CheckCounterBonusQuery(List<string> failures)
    {
        Expect(failures,
            HasBonus(GameQueries.UnitBonusDamages(UnitDefs.Spearman), UnitArmorClass.Cavalry),
            "counter bonus: spearman counters cavalry");
        Expect(failures,
            HasBonus(GameQueries.UnitBonusDamages(UnitDefs.Skirmisher), UnitArmorClass.Archer),
            "counter bonus: skirmisher counters archer");
        Expect(failures,
            HasBonus(GameQueries.UnitBonusDamages(UnitDefs.BatteringRam), UnitArmorClass.Building),
            "counter bonus: battering ram counters building");
    }

    private static bool HasBonus(
        Godot.Collections.Array<Godot.Collections.Dictionary> entries, long target)
    {
        foreach (Godot.Collections.Dictionary entry in entries)
        {
            if (entry["target"].AsInt64() == target && entry["bonus"].AsInt64() > 0)
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckVillagerCarryProjection(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 713, 2, 6);
        long villager = sim.SpawnVillager(5, 5, 0, 0.2, 20, 1.0);
        sim.World.SetValue(villager, SimComponents.Gather, SimComponents.CarryType, GameSim.ResourceWood);
        sim.World.SetValue(villager, SimComponents.Gather, SimComponents.CarryAmount, 14);
        sim.World.SetValue(villager, SimComponents.Gather, SimComponents.GatherState, GatherSystem.GatherStateGathering);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);

        var projector = new SnapshotProjector();
        Godot.Collections.Dictionary batch = projector.ProjectBatch(frame);
        long[] ids = batch["ids"].AsInt64Array();
        long[] gatherStates = batch["gather_state"].AsInt64Array();
        long[] carryTypes = batch["carry_type"].AsInt64Array();
        long[] carryAmounts = batch["carry_amount"].AsInt64Array();
        long[] carryCapacities = batch["carry_capacity"].AsInt64Array();
        int index = System.Array.IndexOf(ids, villager);
        Expect(failures, index >= 0, "projection: villager present in batch");
        if (index >= 0)
        {
            Expect(failures,
                gatherStates[index] == GatherSystem.GatherStateGathering
                && carryTypes[index] == GameSim.ResourceWood
                && carryAmounts[index] == 14
                && carryCapacities[index] == 20,
                "projection: batch carries villager gather and carry columns");
        }

        Godot.Collections.Array<Godot.Collections.Dictionary> entities = projector.Project(frame);
        bool found = false;
        foreach (Godot.Collections.Dictionary entity in entities)
        {
            if (entity["id"].AsInt64() != villager)
            {
                continue;
            }
            found = true;
            Expect(failures,
                entity["carry_type"].AsInt64() == GameSim.ResourceWood
                && entity["carry_amount"].AsInt64() == 14
                && entity["carry_capacity"].AsInt64() == 20,
                "projection: single entity carries villager carry fields");
        }
        Expect(failures, found, "projection: villager present in single pass");
    }

    private static void CheckResearchProjection(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 712, 2, 6);
        sim.Progress(0).Age = TechCatalog.AgeFeudal;
        sim.AddResource(0, GameSim.ResourceFood, 2000);
        long blacksmith = SpawnCompleteBuilding(sim, BuildingTypes.Blacksmith, 6, 6, 0);
        Expect(failures, sim.Research(0, TechCatalog.TechForging), "projection: research starts");
        AdvanceTicks(sim, 7);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);

        var projector = new SnapshotProjector();
        Godot.Collections.Dictionary batch = projector.ProjectBatch(frame);
        long[] ids = batch["ids"].AsInt64Array();
        long[] kinds = batch["research_kind"].AsInt64Array();
        long[] targets = batch["research_target"].AsInt64Array();
        long[] progress = batch["research_progress"].AsInt64Array();
        long[] maxProgress = batch["research_max_progress"].AsInt64Array();
        int index = System.Array.IndexOf(ids, blacksmith);
        Expect(failures, index >= 0, "projection: building present in batch");
        if (index >= 0)
        {
            Expect(failures,
                kinds[index] == ResearchSystem.KindTech
                && targets[index] == TechCatalog.TechForging
                && progress[index] > 0
                && maxProgress[index] >= progress[index],
                "projection: batch carries in-progress research columns");
        }

        Godot.Collections.Array<Godot.Collections.Dictionary> entities = projector.Project(frame);
        bool found = false;
        foreach (Godot.Collections.Dictionary entity in entities)
        {
            if (entity["id"].AsInt64() != blacksmith)
            {
                continue;
            }
            found = true;
            Expect(failures,
                entity["research_kind"].AsInt64() == ResearchSystem.KindTech
                && entity["research_target"].AsInt64() == TechCatalog.TechForging
                && entity["research_progress"].AsInt64() > 0
                && entity["research_max_progress"].AsInt64() > 0,
                "projection: single entity carries in-progress research fields");
        }
        Expect(failures, found, "projection: building present in single pass");
    }

    private static void Expect(List<string> failures, bool condition, string message)
    {
        if (!condition)
        {
            failures.Add(message);
        }
    }

    private static void AdvanceTicks(GameSim sim, int ticks)
    {
        for (int tick = 0; tick < ticks; tick++)
        {
            sim.SimulateTick();
        }
    }

    private static long SpawnCompleteBuilding(GameSim sim, long type, int cellX, int cellY, long team)
    {
        ResourceCost cost = BuildingTypes.Cost(type);
        for (long resourceKind = GameSim.ResourceWood; resourceKind <= GameSim.ResourceStone; resourceKind++)
        {
            sim.AddResource(team, resourceKind, cost.AmountOf(resourceKind));
        }
        long id = sim.IssuePlaceBuilding(type, cellX, cellY, team);
        sim.World.SetValue(id, SimComponents.Building, SimComponents.Progress, BuildingTypes.BuildTicks(type));
        sim.World.SetValue(id, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        return id;
    }
}
#endif
