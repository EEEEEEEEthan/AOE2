using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>经济系统语义与快照暴露自测；返回空列表表示全过。</summary>
public static class EconomySelfTest
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        CheckGatherConservation(failures);
        CheckSnapshotExposesEconomy(failures);
        CheckSnapshotGathererStats(failures);
        检查采集科技按资源独立(failures);
        CheckSnapshotEconomyRoundtrip(failures);
        CheckDepletedNodeEndsCycle(failures);
        CheckRetargetsNearbySameResource(failures);
        CheckRetargetTieBreaksById(failures);
        CheckRetargetSkipsEmptyAndOtherKinds(failures);
        CheckRetargetDeterministic(failures);
        CheckFarmSustainsFood(failures);
        CheckFarmTechCapacity(failures);
        CheckChecksumTracksEconomy(failures);
        CheckDeterministic(failures);
        return failures;
    }

    private static void CheckGatherConservation(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 901, 2, 6);
        long initialAmount = 100;
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, initialAmount);
        long drop = sim.SpawnDropSite(10, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
            Expect(failures, GetGather(sim, villager, SimComponents.CarryAmount) <= 4, "gather carry stays within capacity");
        }
        long inventory = sim.Resource(0, GameSim.ResourceWood);
        long carried = GetGather(sim, villager, SimComponents.CarryAmount);
        long remaining = sim.World.GetValue(node, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, inventory > 0, "gather delivers into player inventory");
        Expect(failures, inventory + carried + remaining == initialAmount, "gather conserves wood");
    }

    private static void CheckSnapshotExposesEconomy(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 902, 2, 6, MatchConfig.Standard);
        long initialAmount = 100;
        sim.SpawnUnit(15, 15, 1, 50, 0, 0.0, 0.0, 0.0);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceGold, initialAmount);
        long drop = sim.SpawnDropSite(10, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 80; tick++)
        {
            sim.SimulateTick();
        }
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        EntitySnapshot nodeSnapshot = FindEntity(frame, node);
        Expect(failures, nodeSnapshot.NodeType == GameSim.ResourceGold, "snapshot carries node type");
        Expect(failures,
            nodeSnapshot.NodeRemaining > 0 && nodeSnapshot.NodeRemaining < initialAmount,
            "snapshot carries decreasing node remaining");
        EntitySnapshot villagerSnapshot = FindEntity(frame, villager);
        Expect(failures,
            villagerSnapshot.GatherState != GatherSystem.GatherStateIdle,
            "snapshot carries villager gather state");
        Expect(failures, frame.Players.Length == 2, "snapshot carries both players");
        Expect(failures, frame.Players[0].Gold > 0, "snapshot carries player gold inventory");
        Expect(failures, frame.Players[1].Gold == 0, "other player inventory stays empty");
    }

    /// <summary>快照按资源归并采集村民数与每秒速率：闲置村民不计，浆果按 1.5 倍速率。</summary>
    private static void CheckSnapshotGathererStats(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 914, 2, 6, MatchConfig.Standard);
        long wood = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, 100, ResourceSubtype.Tree);
        long gold = sim.SpawnResourceNode(4, 8, GameSim.ResourceGold, 100, ResourceSubtype.GoldMine);
        long berry = sim.SpawnResourceNode(8, 8, GameSim.ResourceFood, 100, ResourceSubtype.BerryBush);
        long drop = sim.SpawnDropSite(12, 6, 0b1111);
        long woodFirst = sim.生成村民(4, 5, 0, 0.2, 10, 1.0);
        long woodSecond = sim.生成村民(5, 5, 0, 0.2, 10, 1.0);
        long goldOne = sim.生成村民(4, 8, 0, 0.2, 10, 1.0);
        long berryOne = sim.生成村民(8, 8, 0, 0.2, 10, 1.0);
        sim.生成村民(20, 20, 0, 0.2, 10, 1.0);
        sim.IssueGather(woodFirst, wood, drop);
        sim.IssueGather(woodSecond, wood, drop);
        sim.IssueGather(goldOne, gold, drop);
        sim.IssueGather(berryOne, berry, drop);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        PlayerSnapshot mine = frame.Players[0];
        PlayerSnapshot other = frame.Players[1];
        Expect(failures, mine.WoodGatherers == 2, "snapshot counts wood gatherers");
        Expect(failures, mine.GoldGatherers == 1, "snapshot counts gold gatherers");
        Expect(failures, mine.FoodGatherers == 1, "snapshot counts food gatherers");
        Expect(failures, mine.StoneGatherers == 0, "snapshot keeps stone gatherers at zero");
        // 每秒 0.1 精度：基础 1.0/tick = 30.0/秒 → 300；浆果 1.5 倍 → 450。
        Expect(failures, mine.WoodGatherRate == 600, "snapshot sums wood gather rate");
        Expect(failures, mine.GoldGatherRate == 300, "snapshot sums gold gather rate");
        Expect(failures, mine.FoodGatherRate == 450, "snapshot applies berry gather multiplier");
        Expect(failures, other.WoodGatherers == 0 && other.FoodGatherers == 0, "other player counts stay empty");

        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures,
            decoded.Players[0].WoodGatherers == 2
            && decoded.Players[0].FoodGatherers == 1
            && decoded.Players[0].WoodGatherRate == 600
            && decoded.Players[0].FoodGatherRate == 450,
            "snapshot roundtrip keeps gatherer stats");
    }

    /// <summary>采集科技按资源种类独立结算：木材/黄金/石料科技互不放大其它资源，快照统计同步。</summary>
    private static void 检查采集科技按资源独立(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 915, 2, 6, MatchConfig.Standard);
        sim.SpawnUnit(23, 23, 1, 50, 0, 0.0, 0.0, 0.0);
        sim.Progress(0).Age = TechCatalog.AgeFeudal;
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            sim.AddResource(0, 资源种类, 5000);
        }
        long 伐木场 = sim.SpawnCompletedBuilding(2, 2, 0, BuildingTypes.LumberCamp);
        long 采矿场 = sim.SpawnCompletedBuilding(20, 2, 0, BuildingTypes.MiningCamp);
        long 投放点 = sim.SpawnDropSite(12, 10, 0b1111);
        long 木材节点 = sim.SpawnResourceNode(5, 10, GameSim.ResourceWood, 500, ResourceSubtype.Tree);
        long 食物节点 = sim.SpawnResourceNode(8, 10, GameSim.ResourceFood, 500, ResourceSubtype.BerryBush);
        long 黄金节点 = sim.SpawnResourceNode(15, 10, GameSim.ResourceGold, 500, ResourceSubtype.GoldMine);
        long 石料节点 = sim.SpawnResourceNode(18, 10, GameSim.ResourceStone, 500, ResourceSubtype.StoneMine);
        long 伐木村民 = sim.生成村民(5, 10, 0, 0.2, 10, 1.0);
        long 食物村民 = sim.生成村民(8, 10, 0, 0.2, 10, 1.0);
        long 黄金村民 = sim.生成村民(15, 10, 0, 0.2, 10, 1.0);
        long 石料村民 = sim.生成村民(18, 10, 0, 0.2, 10, 1.0);
        sim.IssueGather(伐木村民, 木材节点, 投放点);
        sim.IssueGather(食物村民, 食物节点, 投放点);
        sim.IssueGather(黄金村民, 黄金节点, 投放点);
        sim.IssueGather(石料村民, 石料节点, 投放点);
        AdvanceTicks(sim, 5);
        Expect(failures, 伐木场 >= 0 && 采矿场 >= 0, "gather tech carriers placed");
        long 基础速率 = sim.World.GetValue(伐木村民, SimComponents.Gather, SimComponents.Rate);

        long 双刃斧加成 = TechCatalog.EffectAmountOf(TechCatalog.TechDoubleBitAxe);
        Expect(failures, sim.Research(0, TechCatalog.TechDoubleBitAxe), "wood gather tech starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechDoubleBitAxe) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechDoubleBitAxe), "wood gather tech completes");
        Expect(failures,
            采集速率(sim, 伐木村民, GameSim.ResourceWood) == 基础速率 + 双刃斧加成
            && 采集速率(sim, 伐木村民, GameSim.ResourceFood) == 基础速率
            && 采集速率(sim, 伐木村民, GameSim.ResourceGold) == 基础速率
            && 采集速率(sim, 伐木村民, GameSim.ResourceStone) == 基础速率,
            "wood tech only accelerates wood gathering");
        long 新伐木村民 = sim.生成村民(6, 10, 0, 0.2, 10, 1.0);
        Expect(failures,
            采集速率(sim, 新伐木村民, GameSim.ResourceWood) == 基础速率 + 双刃斧加成
            && 采集速率(sim, 新伐木村民, GameSim.ResourceGold) == 基础速率,
            "new villagers inherit only the matching resource tech");

        long 金矿加成 = TechCatalog.EffectAmountOf(TechCatalog.TechGoldMining);
        Expect(failures, sim.Research(0, TechCatalog.TechGoldMining), "gold gather tech starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechGoldMining) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechGoldMining), "gold gather tech completes");
        Expect(failures,
            采集速率(sim, 黄金村民, GameSim.ResourceGold) == 基础速率 + 金矿加成
            && 采集速率(sim, 黄金村民, GameSim.ResourceWood) == 基础速率 + 双刃斧加成
            && 采集速率(sim, 黄金村民, GameSim.ResourceFood) == 基础速率
            && 采集速率(sim, 黄金村民, GameSim.ResourceStone) == 基础速率
            && 采集速率(sim, 伐木村民, GameSim.ResourceWood) == 基础速率 + 双刃斧加成
            && 采集速率(sim, 伐木村民, GameSim.ResourceGold) == 基础速率 + 金矿加成
            && 采集速率(sim, 食物村民, GameSim.ResourceFood) == 基础速率,
            "gold tech is independent of wood and food");

        long 石矿加成 = TechCatalog.EffectAmountOf(TechCatalog.TechStoneMining);
        Expect(failures, sim.Research(0, TechCatalog.TechStoneMining), "stone gather tech starts");
        AdvanceTicks(sim, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechStoneMining) + 5);
        Expect(failures, sim.IsResearched(0, TechCatalog.TechStoneMining), "stone gather tech completes");
        Expect(failures,
            采集速率(sim, 石料村民, GameSim.ResourceStone) == 基础速率 + 石矿加成
            && 采集速率(sim, 石料村民, GameSim.ResourceWood) == 基础速率 + 双刃斧加成
            && 采集速率(sim, 石料村民, GameSim.ResourceGold) == 基础速率 + 金矿加成
            && 采集速率(sim, 石料村民, GameSim.ResourceFood) == 基础速率
            && 采集速率(sim, 食物村民, GameSim.ResourceFood) == 基础速率,
            "stone tech is independent of wood, gold and food");

        SnapshotFrame 快照 = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        PlayerSnapshot 我方 = 快照.Players[0];
        long 木材每秒速率 = (基础速率 + 双刃斧加成) * 30 * 10 / Fixed.Scale;
        long 食物每秒速率 = (基础速率 + 基础速率 / 2) * 30 * 10 / Fixed.Scale;
        long 黄金每秒速率 = (基础速率 + 金矿加成) * 30 * 10 / Fixed.Scale;
        long 石料每秒速率 = (基础速率 + 石矿加成) * 30 * 10 / Fixed.Scale;
        Expect(failures,
            我方.WoodGatherRate == 木材每秒速率
            && 我方.FoodGatherRate == 食物每秒速率
            && 我方.GoldGatherRate == 黄金每秒速率
            && 我方.StoneGatherRate == 石料每秒速率,
            "snapshot gather rates use the matching per-resource tech bonus");
    }

    private static long 采集速率(GameSim 模拟, long 村民, long 资源种类) =>
        模拟.World.GetValue(村民, SimComponents.Gather, SimComponents.Rate)
        + 模拟.World.GetValue(
            村民, SimComponents.Gather, SimComponents.采集速率加成列名[(int)资源种类]);

    private static void CheckSnapshotEconomyRoundtrip(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 903, 2, 6, MatchConfig.Standard);
        sim.SpawnUnit(14, 14, 1, 50, 0, 0.0, 0.0, 0.0);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceStone, 50);
        long drop = sim.SpawnDropSite(12, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 3; tick++)
        {
            sim.SimulateTick();
        }
        sim.AddResource(0, GameSim.ResourceStone, 7);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        EntitySnapshot nodeSnapshot = FindEntity(frame, node);
        EntitySnapshot nodeRestored = FindEntity(decoded, node);
        EntitySnapshot villagerSnapshot = FindEntity(frame, villager);
        EntitySnapshot villagerRestored = FindEntity(decoded, villager);
        Expect(failures,
            nodeRestored.NodeType == nodeSnapshot.NodeType
            && nodeRestored.NodeRemaining == nodeSnapshot.NodeRemaining,
            "snapshot roundtrip keeps node type and remaining");
        Expect(failures, villagerSnapshot.CarryAmount > 0, "villager is carrying before roundtrip");
        Expect(failures,
            villagerRestored.CarryAmount == villagerSnapshot.CarryAmount
            && villagerRestored.CarryType == villagerSnapshot.CarryType
            && villagerRestored.CarryCapacity == villagerSnapshot.CarryCapacity
            && villagerRestored.GatherState == villagerSnapshot.GatherState,
            "snapshot roundtrip keeps villager gather fields");
        Expect(failures, villagerSnapshot.CarryCapacity == 10, "snapshot carries villager carry capacity");
        Expect(failures,
            decoded.Players[0].Stone == frame.Players[0].Stone && frame.Players[0].Stone == 7,
            "snapshot roundtrip keeps player inventory");
    }

    private static void CheckDepletedNodeEndsCycle(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 904, 2, 6);
        long initialAmount = 3;
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceStone, initialAmount);
        long drop = sim.SpawnDropSite(9, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(node, SimComponents.ResourceNode, SimComponents.Remaining) == 0,
            "depleted node has no resources left");
        Expect(failures,
            sim.Resource(0, GameSim.ResourceStone) == initialAmount,
            "inventory equals the depleted node amount");
        Expect(failures,
            GetGather(sim, villager, SimComponents.GatherState) == GatherSystem.GatherStateIdle,
            "villager idles after the node is depleted");
        Expect(failures, GetGather(sim, villager, SimComponents.CarryAmount) == 0, "villager unloads before idling");
    }

    /// <summary>节点耗尽后若附近有同类资源应自动转采，而不是原地闲置。</summary>
    private static void CheckRetargetsNearbySameResource(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 910, 2, 6);
        long depleted = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, 2);
        long next = sim.SpawnResourceNode(5, 5, GameSim.ResourceWood, 50);
        long drop = sim.SpawnDropSite(10, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, depleted, drop);
        for (int tick = 0; tick < 200; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(depleted, SimComponents.ResourceNode, SimComponents.Remaining) == 0,
            "retarget: first node exhausted");
        Expect(failures,
            sim.World.GetValue(villager, SimComponents.Gather, SimComponents.NodeEntity) == next,
            "villager retargets nearby same resource");
        Expect(failures, sim.Resource(0, GameSim.ResourceWood) > 2, "retarget keeps gathering past first node");
    }

    /// <summary>等距同类节点按实体 id 较小者确定性选取。</summary>
    private static void CheckRetargetTieBreaksById(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 911, 2, 6);
        long depleted = sim.SpawnResourceNode(6, 6, GameSim.ResourceWood, 1);
        long left = sim.SpawnResourceNode(5, 6, GameSim.ResourceWood, 40);
        long right = sim.SpawnResourceNode(7, 6, GameSim.ResourceWood, 40);
        long drop = sim.SpawnDropSite(10, 6, 0b1111);
        long villager = sim.生成村民(6, 6, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, depleted, drop);
        for (int tick = 0; tick < 160; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, left < right, "tie-break fixture keeps left as smaller id");
        Expect(failures,
            sim.World.GetValue(villager, SimComponents.Gather, SimComponents.NodeEntity) == left,
            "equidistant retarget picks the smaller entity id");
    }

    /// <summary>转采跳过余量为 0 的节点与异种资源，只选同类可采集节点。</summary>
    private static void CheckRetargetSkipsEmptyAndOtherKinds(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 912, 2, 6);
        long depleted = sim.SpawnResourceNode(6, 6, GameSim.ResourceWood, 1);
        sim.SpawnResourceNode(5, 6, GameSim.ResourceWood, 0);
        sim.SpawnResourceNode(7, 6, GameSim.ResourceGold, 40);
        long validWood = sim.SpawnResourceNode(8, 6, GameSim.ResourceWood, 40);
        long drop = sim.SpawnDropSite(12, 6, 0b1111);
        long villager = sim.生成村民(6, 6, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, depleted, drop);
        for (int tick = 0; tick < 160; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(villager, SimComponents.Gather, SimComponents.NodeEntity) == validWood,
            "retarget skips depleted nodes and other resource kinds");
    }

    private static void CheckRetargetDeterministic(List<string> failures)
    {
        Expect(failures, RetargetChecksum() == RetargetChecksum(), "retarget path is deterministic");
        Expect(failures, RetargetChecksum() != 0, "retarget checksum is populated");
    }

    private static long RetargetChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 913, 2, 6);
        long depleted = sim.SpawnResourceNode(5, 5, GameSim.ResourceWood, 3);
        sim.SpawnResourceNode(6, 5, GameSim.ResourceWood, 40);
        sim.SpawnResourceNode(6, 6, GameSim.ResourceWood, 40);
        long drop = sim.SpawnDropSite(11, 5, 0b1111);
        long villager = sim.生成村民(5, 5, 0, 0.2, 4, 1.0);
        sim.IssueGather(villager, depleted, drop);
        for (int tick = 0; tick < 150; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckChecksumTracksEconomy(List<string> failures)
    {
        Expect(failures, EconomyChecksum(50) != EconomyChecksum(51), "resource node remaining participates in checksum");
        Expect(failures, EconomyChecksum(50) == EconomyChecksum(50), "economy checksum is reproducible");
        Expect(failures, FarmChecksum(250) != FarmChecksum(100), "farm food remaining participates in checksum");
    }

    private static void CheckFarmSustainsFood(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(20, 20), 907);
        sim.AddResource(0, GameSim.ResourceWood, 500);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        long builder = sim.生成村民(10, 5, 0, 0.5, 20, 0.5);
        sim.IssueConstruct(builder, farm);
        for (int tick = 0; tick < 400; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.NodeType)
                == GameSim.ResourceFood,
            "farm node feeds the harvest loop");
        long drop = sim.SpawnDropSite(10, 10, 0b1111);
        long villager = sim.生成村民(7, 4, 0, 0.2, 10, 1.0);
        sim.IssueGather(villager, farm, drop);
        for (int tick = 0; tick < 60; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.Resource(0, GameSim.ResourceFood) > 0, "farm harvest reaches player inventory");
        long remainingAfterHarvest =
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, remainingAfterHarvest < BuildingTypes.FarmFoodAmount, "harvest drains farm food");
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        long wood = sim.Resource(0, GameSim.ResourceWood);
        Expect(failures, wood >= BuildingTypes.FarmReseedCost, "harvest leaves enough wood to reseed");
        Expect(failures, sim.IssueReseedFarm(farm, 0), "empty farm reseeds");
        Expect(failures,
            sim.World.GetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining)
                == BuildingTypes.FarmFoodAmount,
            "reseeded farm refills to full");
    }

    /// <summary>农田储量按落成/重播时的农田科技结算：175/250/375/550，已建成农田不追溯。</summary>
    private static void CheckFarmTechCapacity(List<string> failures)
    {
        Expect(failures, BuildingTypes.FarmFoodAmount == 175, "farm base food aligns with original 175");
        ExpectFarmFoodAtTech(failures, 研究位图.空, 175, "base farm holds 175 food");
        ExpectFarmFoodAtTech(
            failures,
            TechCatalog.ResearchBit(TechCatalog.TechHorseCollar), 250, "horse collar raises farm to 250");
        ExpectFarmFoodAtTech(
            failures,
            TechCatalog.ResearchBit(TechCatalog.TechHorseCollar)
                | TechCatalog.ResearchBit(TechCatalog.TechHeavyPlow),
            375,
            "heavy plow stacks with horse collar to 375");
        ExpectFarmFoodAtTech(
            failures,
            TechCatalog.ResearchBit(TechCatalog.TechHorseCollar)
                | TechCatalog.ResearchBit(TechCatalog.TechHeavyPlow)
                | TechCatalog.ResearchBit(TechCatalog.TechCropRotation),
            550,
            "crop rotation stacks to the 550 cap");
    }

    private static void ExpectFarmFoodAtTech(
        List<string> failures, 研究位图 research, long expected, string description)
    {
        var sim = new GameSim(new NavGrid(20, 20), 909, 2, 6);
        sim.AddResource(0, GameSim.ResourceWood, 200);
        sim.Progress(0).Research = research;
        long farm = sim.SpawnCompletedBuilding(4, 4, 0, BuildingTypes.Farm);
        long amount = sim.World.GetValue(
            farm, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, amount == expected, description);
        // 重播按当前科技重算；已建成的剩余量不因科技变化而追溯。
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, 0);
        Expect(failures, sim.IssueReseedFarm(farm, 0), "farm reseeds for capacity check");
        long reseeded = sim.World.GetValue(
            farm, SimComponents.ResourceNode, SimComponents.Remaining);
        Expect(failures, reseeded == expected, "reseed uses the same current-tech capacity");
    }

    private static long FarmChecksum(long remaining)
    {
        var sim = new GameSim(new NavGrid(16, 16), 908);
        sim.AddResource(0, GameSim.ResourceWood, 100);
        long farm = sim.IssuePlaceBuilding(BuildingTypes.Farm, 4, 4, 0);
        sim.World.SetValue(
            farm, SimComponents.Building, SimComponents.Progress, BuildingTypes.BuildTicks(BuildingTypes.Farm));
        sim.World.SetValue(
            farm, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        建筑系统.ReseedFarm(sim.World, farm);
        sim.World.SetValue(farm, SimComponents.ResourceNode, SimComponents.Remaining, remaining);
        return sim.World.Checksum();
    }

    private static long EconomyChecksum(long nodeAmount)
    {
        var sim = new GameSim(new NavGrid(16, 16), 905, 2, 6);
        long node = sim.SpawnResourceNode(4, 5, GameSim.ResourceWood, nodeAmount);
        long drop = sim.SpawnDropSite(8, 5, 0b1111);
        long villager = sim.生成村民(4, 5, 0, 0.0, 10, 1.0);
        sim.IssueGather(villager, node, drop);
        for (int tick = 0; tick < 5; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckDeterministic(List<string> failures)
    {
        Expect(failures, EconomyRunChecksum() == EconomyRunChecksum(), "economy run is deterministic");
        Expect(failures, EconomyRunChecksum() != 0, "economy checksum is populated");
    }

    private static long EconomyRunChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 906, 2, 6);
        long wood = sim.SpawnResourceNode(5, 5, GameSim.ResourceWood, 50);
        long gold = sim.SpawnResourceNode(5, 8, GameSim.ResourceGold, 30);
        long drop = sim.SpawnDropSite(10, 6, 0b1111);
        for (int index = 0; index < 4; index++)
        {
            long villager = sim.生成村民(4 + index, 4, 0, 0.2, 5, 1.0);
            sim.IssueGather(villager, index % 2 == 0 ? wood : gold, drop);
        }
        for (int tick = 0; tick < 120; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static long GetGather(GameSim sim, long id, string column) =>
        sim.World.GetValue(id, SimComponents.Gather, column);

    private static EntitySnapshot FindEntity(SnapshotFrame frame, long id)
    {
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id == id)
            {
                return entity;
            }
        }
        return default;
    }
}
