namespace AoeSim;

/// <summary>
/// 时代/科技研究：每项研究挂在承载实体的 RESEARCH_SLOT 组件上，同一承载实体同时只容纳一项研究，
/// 不同建筑可并行研究、各自计时与扣费。时代研究每玩家全局仍只允许一项，承载建筑优先取空闲城镇中心，
/// 没有城镇中心时回落到玩家进度实体。取消或承载建筑被毁/转废墟时按该项已付资源退款，不影响其它建筑。
/// </summary>
public static class ResearchSystem
{
    public const long KindNone = 0;
    public const long KindAge = 1;
    public const long KindTech = 2;

    /// <summary>承载实体当前是否正在研究。</summary>
    public static bool IsResearching(SimWorld world, long entity) =>
        entity >= 0 && world.IsAlive(entity) && world.HasComponent(entity, SimComponents.ResearchSlot);

    /// <summary>玩家第一项进行中研究的类别；没有则返回 KindNone。用于单槽时代的兼容查询。</summary>
    public static long ActiveKind(SimWorld world, long team)
    {
        long entity = FirstActiveEntity(world, team);
        return entity < 0 ? KindNone : Read(world, entity, SimComponents.ResearchKind);
    }

    /// <summary>玩家第一项进行中研究的目标；没有则返回 -1。</summary>
    public static long ActiveTarget(SimWorld world, long team)
    {
        long entity = FirstActiveEntity(world, team);
        return entity < 0 ? -1 : Read(world, entity, SimComponents.ResearchTarget);
    }

    /// <summary>玩家第一项进行中研究的完整状态，供快照按玩家聚合展示。</summary>
    public static bool TryGetActive(
        SimWorld world,
        long team,
        out long kind,
        out long target,
        out long progress,
        out long maxProgress)
    {
        long entity = FirstActiveEntity(world, team);
        if (entity < 0)
        {
            kind = KindNone;
            target = 0;
            progress = 0;
            maxProgress = 0;
            return false;
        }
        kind = Read(world, entity, SimComponents.ResearchKind);
        target = Read(world, entity, SimComponents.ResearchTarget);
        progress = Read(world, entity, SimComponents.ResearchProgress);
        maxProgress = Read(world, entity, SimComponents.ResearchMaxProgress);
        return true;
    }

    public static bool TryStartAge(GameSim sim, long team, long targetAge)
    {
        SimWorld world = sim.World;
        long progressEntity = sim.Progress(team).Entity;
        if (HasActiveKind(world, team, KindAge))
        {
            return false;
        }
        long requiredBuildings = TechCatalog.RequiredBuildings(targetAge);
        if (requiredBuildings > 0
            && CompletedBuildingsOfAge(sim, team, targetAge - 1) < requiredBuildings)
        {
            return false;
        }
        long food = TechCatalog.AgeFoodCostOf(targetAge);
        long gold = TechCatalog.AgeGoldCostOf(targetAge);
        long carrier = FindFreeBuilding(sim, team, BuildingTypes.TownCenter);
        if (carrier < 0)
        {
            carrier = progressEntity;
        }
        if (!Pay(sim, team, food, gold))
        {
            return false;
        }
        Begin(
            world,
            carrier,
            KindAge,
            targetAge,
            TechCatalog.AgeResearchTicksFor(targetAge),
            food,
            gold);
        return true;
    }

    public static bool TryStartTech(GameSim sim, long team, long techId)
    {
        SimWorld world = sim.World;
        if (TechCatalog.IsResearched(sim.PlayerResearch(team), techId)
            || !TechCatalog.IsAvailable(sim.Civ(team), techId)
            || sim.PlayerAge(team) < TechCatalog.RequiredAge(techId))
        {
            return false;
        }
        // 同一科技不能在两处并行研究：完成位图只挡已完成，挡不住重复进行。
        if (HasActiveTech(world, team, techId))
        {
            return false;
        }
        long building = FindFreeBuilding(sim, team, TechCatalog.RequiredBuilding(techId));
        if (building < 0)
        {
            return false;
        }
        long food = TechCatalog.TechFoodCostOf(techId);
        long gold = TechCatalog.TechGoldCostOf(techId);
        if (!Pay(sim, team, food, gold))
        {
            return false;
        }
        Begin(world, building, KindTech, techId, TechCatalog.TechResearchTicksFor(techId), food, gold);
        return true;
    }

    /// <summary>取消玩家第一项进行中的研究（承载实体 id 升序），供无目标的旧指令使用。</summary>
    public static bool Cancel(GameSim sim, long team)
    {
        long carrier = FirstActiveEntity(sim.World, team);
        return carrier >= 0 && CancelAt(sim, team, carrier);
    }

    /// <summary>取消指定承载实体上的研究，只退还该项已付资源，不影响其它建筑。</summary>
    public static bool CancelAt(GameSim sim, long team, long carrier)
    {
        SimWorld world = sim.World;
        if (!IsResearching(world, carrier) || TeamOf(world, carrier) != team)
        {
            return false;
        }
        Refund(sim, carrier);
        world.Detach(carrier, SimComponents.ResearchSlot);
        return true;
    }

    /// <summary>承载实体即将被销毁时结算退款：建筑删除/拆除先调用，避免研究资源随实体消失。</summary>
    public static void RefundBeforeRemoval(GameSim sim, long carrier)
    {
        if (!IsResearching(sim.World, carrier))
        {
            return;
        }
        Refund(sim, carrier);
        sim.World.Detach(carrier, SimComponents.ResearchSlot);
    }

    public static void Step(GameSim sim)
    {
        SimWorld world = sim.World;
        ComponentStore store = world.Store(SimComponents.ResearchSlot);
        if (store.Count == 0)
        {
            return;
        }
        foreach (long entity in world.Entities())
        {
            if (!store.Has(entity) || !world.IsAlive(entity))
            {
                continue;
            }
            // 承载建筑转废墟或失去完工状态即中止并退款；玩家进度实体不参与该判定。
            if (world.HasComponent(entity, SimComponents.Building)
                && world.GetValue(entity, SimComponents.Building, SimComponents.State)
                    != BuildingSystem.StateComplete)
            {
                Refund(sim, entity);
                world.Detach(entity, SimComponents.ResearchSlot);
                continue;
            }
            long progress = Read(world, entity, SimComponents.ResearchProgress) + 1;
            long maxProgress = Read(world, entity, SimComponents.ResearchMaxProgress);
            if (progress < maxProgress)
            {
                world.SetValue(
                    entity, SimComponents.ResearchSlot, SimComponents.ResearchProgress, progress);
                continue;
            }
            Complete(sim, entity, Read(world, entity, SimComponents.ResearchKind));
        }
    }

    private static void Complete(GameSim sim, long carrier, long kind)
    {
        SimWorld world = sim.World;
        long team = TeamOf(world, carrier);
        long target = Read(world, carrier, SimComponents.ResearchTarget);
        PlayerProgress progress = sim.Progress(team);
        long oldAge = progress.Age;
        long oldResearch = progress.Research;
        long newAge = oldAge;
        long newResearch = oldResearch;
        if (kind == KindAge)
        {
            newAge = target;
            progress.Age = newAge;
        }
        else
        {
            newResearch = oldResearch | TechCatalog.ResearchBit(target);
            progress.Research = newResearch;
        }
        world.Detach(carrier, SimComponents.ResearchSlot);
        sim.ApplyProgressDelta(team, oldAge, oldResearch, newAge, newResearch);
        if (kind == KindTech)
        {
            // 升级科技只做单位替换：把现存同家族单位原地升到新等级。
            sim.ApplyUnitUpgrades(team, newResearch);
        }
    }

    private static void Begin(
        SimWorld world,
        long carrier,
        long kind,
        long target,
        long maxProgress,
        long paidFood,
        long paidGold)
    {
        if (!world.HasComponent(carrier, SimComponents.ResearchSlot))
        {
            world.Attach(carrier, SimComponents.ResearchSlot);
        }
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchKind, kind);
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchTarget, target);
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchProgress, 0);
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchMaxProgress, maxProgress);
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchPaidFood, paidFood);
        world.SetValue(carrier, SimComponents.ResearchSlot, SimComponents.ResearchPaidGold, paidGold);
    }

    private static bool Pay(GameSim sim, long team, long food, long gold)
    {
        if (sim.Resource(team, GameSim.ResourceFood) < food
            || sim.Resource(team, GameSim.ResourceGold) < gold)
        {
            return false;
        }
        sim.AddResource(team, GameSim.ResourceFood, -food);
        sim.AddResource(team, GameSim.ResourceGold, -gold);
        return true;
    }

    private static void Refund(GameSim sim, long carrier)
    {
        SimWorld world = sim.World;
        long team = TeamOf(world, carrier);
        long paidFood = Read(world, carrier, SimComponents.ResearchPaidFood);
        long paidGold = Read(world, carrier, SimComponents.ResearchPaidGold);
        sim.AddResource(team, GameSim.ResourceFood, paidFood);
        sim.AddResource(team, GameSim.ResourceGold, paidGold);
    }

    private static long FirstActiveEntity(SimWorld world, long team)
    {
        ComponentStore store = world.Store(SimComponents.ResearchSlot);
        if (store.Count == 0)
        {
            return -1;
        }
        foreach (long id in world.Entities())
        {
            if (!store.Has(id) || !world.IsAlive(id) || TeamOf(world, id) != team)
            {
                continue;
            }
            return id;
        }
        return -1;
    }

    private static bool HasActiveKind(SimWorld world, long team, long kind)
    {
        ComponentStore store = world.Store(SimComponents.ResearchSlot);
        if (store.Count == 0)
        {
            return false;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || TeamOf(world, id) != team)
            {
                continue;
            }
            if (Read(world, id, SimComponents.ResearchKind) == kind)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasActiveTech(SimWorld world, long team, long techId)
    {
        ComponentStore store = world.Store(SimComponents.ResearchSlot);
        if (store.Count == 0)
        {
            return false;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || TeamOf(world, id) != team)
            {
                continue;
            }
            if (Read(world, id, SimComponents.ResearchKind) == KindTech
                && Read(world, id, SimComponents.ResearchTarget) == techId)
            {
                return true;
            }
        }
        return false;
    }

    private static long CompletedBuildingsOfAge(GameSim sim, long team, long age)
    {
        SimWorld world = sim.World;
        ComponentStore store = world.Store(SimComponents.Building);
        long count = 0;
        foreach (long id in store.ActiveIds())
        {
            if (!IsCompleteBuilding(world, id)
                || world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (BuildingTypes.AgeOf(world.GetValue(id, SimComponents.Building, SimComponents.BuildingType)) == age)
            {
                count += 1;
            }
        }
        return count;
    }

    /// <summary>本队某类型已完工且研究槽为空的建筑；按实体 id 升序取第一座，保证确定性。</summary>
    private static long FindFreeBuilding(GameSim sim, long team, long type)
    {
        SimWorld world = sim.World;
        ComponentStore store = world.Store(SimComponents.Building);
        foreach (long id in store.ActiveIds())
        {
            if (!IsCompleteBuilding(world, id)
                || world.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team
                || world.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != type
                || world.HasComponent(id, SimComponents.ResearchSlot))
            {
                continue;
            }
            return id;
        }
        return -1;
    }

    private static long TeamOf(SimWorld world, long entity) =>
        world.HasComponent(entity, SimComponents.Team)
            ? world.GetValue(entity, SimComponents.Team, SimComponents.TeamId)
            : -1;

    private static bool IsCompleteBuilding(SimWorld world, long id) =>
        world.IsAlive(id)
        && world.HasComponent(id, SimComponents.Building)
        && world.GetValue(id, SimComponents.Building, SimComponents.State) == BuildingSystem.StateComplete;

    private static long Read(SimWorld world, long entity, string column) =>
        world.GetValue(entity, SimComponents.ResearchSlot, column);
}
