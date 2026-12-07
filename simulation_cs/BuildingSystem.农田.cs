using System.Collections.Generic;

namespace AoeSim;

public static partial class BuildingSystem
{
    /// <summary>
    /// 空田重播：只对已完工且已耗尽的农田生效，重置食物节点剩余量。
    /// 扣费与归属校验放在 <see cref="GameSim.IssueReseedFarm"/>。
    /// </summary>
    public static bool ReseedFarm(SimWorld world, long id)
    {
        var l = new BuildingLayout(world);
        if (!world.IsAlive(id) || !l.建筑.组件.Has(id))
        {
            return false;
        }
        if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
        {
            return false;
        }
        if (l.资源节点.组件.Has(id)
            && l.资源节点.组件.Get(id, l.资源节点.Remaining) > 0)
        {
            return false;
        }
        AttachFoodNode(world, l, id);
        return true;
    }

    /// <summary>
    /// 逐 tick 自动重播：已开启自动重播的玩家，本方已完工且耗尽的农田按实体 id 升序检查，
    /// 木材足够则扣 60 木材并重填食物节点，不足则跳过并保持空田，绝不吞资源。
    /// </summary>
    public static void StepAutoReseed(GameSim sim)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        ComponentStore buildingStore = l.建筑.组件.Store;
        if (buildingStore.Count == 0)
        {
            return;
        }
        // ActiveIds 升序，保证多块空田按实体 id 确定性续种。
        foreach (long id in buildingStore.ActiveIds())
        {
            if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Farm
                || l.建筑.组件.Get(id, l.建筑.State) != StateComplete)
            {
                continue;
            }
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            if (!sim.PlayerAutoReseed(team))
            {
                continue;
            }
            if (!l.资源节点.组件.Has(id)
                || l.资源节点.组件.Get(id, l.资源节点.Remaining) > 0)
            {
                continue;
            }
            if (sim.Resource(team, GameSim.ResourceWood) < BuildingTypes.FarmReseedCost)
            {
                continue;
            }
            if (!ReseedFarm(world, id))
            {
                continue;
            }
            sim.AddResource(team, GameSim.ResourceWood, -BuildingTypes.FarmReseedCost);
        }
    }

    /// <summary>空田手动重播：仅本方已完工且耗尽的农田可用，扣木材后重填食物节点。</summary>
    public static bool IssueReseedFarm(GameSim sim, long building, long player)
    {
        SimWorld world = sim.World;
        var l = new BuildingLayout(world);
        if (!world.IsAlive(building) || !l.建筑.组件.Has(building))
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.BuildingType)
            != BuildingTypes.Farm)
        {
            return false;
        }
        if (l.建筑.组件.Get(building, l.建筑.State) != StateComplete)
        {
            return false;
        }
        if (l.阵营.组件.Get(building, l.阵营.TeamId) != player)
        {
            return false;
        }
        if (!l.资源节点.组件.Has(building))
        {
            return false;
        }
        if (l.资源节点.组件.Get(building, l.资源节点.Remaining) > 0)
        {
            return false;
        }
        if (sim.Resource(player, GameSim.ResourceWood) < BuildingTypes.FarmReseedCost)
        {
            return false;
        }
        if (!ReseedFarm(world, building))
        {
            return false;
        }
        sim.AddResource(player, GameSim.ResourceWood, -BuildingTypes.FarmReseedCost);
        return true;
    }

}
