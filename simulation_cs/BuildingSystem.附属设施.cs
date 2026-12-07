using System.Collections.Generic;

namespace AoeSim;

public static partial class BuildingSystem
{
    /// <summary>解绑所有正在施工这座地基的村民，避免他们继续对着已删除的目标推进。</summary>
    private static void DetachBuilders(SimWorld world, in BuildingLayout l, long buildingId)
    {
        ComponentStore store = l.施工.组件.Store;
        if (store.Count == 0)
        {
            return;
        }
        var builders = new List<long>();
        foreach (long worker in store.ActiveIds())
        {
            if (l.施工.组件.Get(worker, l.施工.TargetBase) == buildingId)
            {
                builders.Add(worker);
            }
        }
        foreach (long worker in builders)
        {
            l.施工.组件.Detach(worker);
        }
    }

    /// <summary>完工后按建筑类型挂载投放能力；未完工的施工现场不提供投放点。</summary>
    private static void AttachDropSite(SimWorld world, in BuildingLayout l, long id)
    {
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long mask = BuildingTypes.DropMask(type);
        if (mask == 0)
        {
            return;
        }
        if (!l.投放点.组件.Has(id))
        {
            l.投放点.组件.Attach(id);
        }
        l.投放点.组件.Set(id, l.投放点.AcceptMask, mask);
    }

    /// <summary>
    /// 完工的修道院具备圣物槽：可直接作为「存放圣物」的目标并按周期产金。
    /// 只在完工时挂载，地基与其它建筑不提供存放点。
    /// </summary>
    private static void AttachRelicSlot(SimWorld world, in BuildingLayout l, long id)
    {
        if (l.建筑.组件.Get(id, l.建筑.BuildingType) != BuildingTypes.Monastery)
        {
            return;
        }
        var slot = new 圣物槽列(world);
        if (!slot.组件.Has(id))
        {
            slot.组件.Attach(id);
        }
        long team = l.阵营.组件.Get(id, l.阵营.TeamId);
        slot.组件.Set(id, slot.TeamId, team);
        slot.组件.Set(id, slot.GoldRate, BuildingTypes.MonasteryGoldRate);
        slot.组件.Set(id, slot.GoldPeriod, BuildingTypes.MonasteryGoldPeriod);
        slot.组件.Set(id, slot.GoldProgress, 0);
    }

    private static void AttachFoodNode(SimWorld world, in BuildingLayout l, long id)
    {
        long type = l.建筑.组件.Get(id, l.建筑.BuildingType);
        long amount;
        long subtype;
        if (type == BuildingTypes.Farm)
        {
            // 农田储量 = 基础 175 + 挽具/重犁/作物轮作加成；只在落成或重播时结算，
            // 已建成农田不追溯，符合原作行为。
            long team = l.阵营.组件.Get(id, l.阵营.TeamId);
            amount = TechCatalog.TeamTechStat(
                world, team, TechCatalog.StatFarmFoodAmount,
                BuildingTypes.FarmFoodAmount, TechCatalog.TargetBuilding);
            subtype = ResourceSubtype.None;
        }
        else if (type == BuildingTypes.FishTrap)
        {
            amount = BuildingTypes.FishTrapFoodAmount;
            // 鱼群子类型让渔船沿用既有采集节奏与鱼群表现。
            subtype = ResourceSubtype.Fish;
        }
        else
        {
            return;
        }
        if (!l.资源节点.组件.Has(id))
        {
            l.资源节点.组件.Attach(id);
        }
        l.资源节点.组件.Set(id, l.资源节点.NodeType, GameSim.ResourceFood);
        // 农田子类型为 None，等同默认值；不写可避免为纯农田局创建空列、扰动既有校验和。
        if (subtype != ResourceSubtype.None)
        {
            l.资源节点.组件.Set(id, l.资源节点.Subtype, subtype);
        }
        l.资源节点.组件.Set(id, l.资源节点.Remaining, amount);
    }

}
