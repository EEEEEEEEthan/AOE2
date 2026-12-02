namespace AoeSim;

/// <summary>
/// 时代/科技研究：每项研究挂在承载实体的 RESEARCH_SLOT 组件上，同一承载实体同时只容纳一项研究，
/// 不同建筑可并行研究、各自计时与扣费。时代研究每玩家全局仍只允许一项，承载建筑优先取空闲城镇中心，
/// 没有城镇中心时回落到玩家进度实体。取消或承载建筑被毁/转废墟时按该项已付资源退款，不影响其它建筑。
/// </summary>
public static class ResearchSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct ResearchLayout
    {
        public readonly 建筑列 建筑;
        public readonly 研究槽列 研究槽;
        public readonly 阵营列 阵营;

        public ResearchLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            研究槽 = new 研究槽列(world);
            阵营 = new 阵营列(world);
        }
    }

    public const long KindNone = 0;
    public const long KindAge = 1;
    public const long KindTech = 2;

    /// <summary>承载实体当前是否正在研究。</summary>
    public static bool IsResearching(SimWorld world, long entity)
    {
        var l = new ResearchLayout(world);
        return entity >= 0 && world.IsAlive(entity) && l.研究槽.组件.Has(entity);
    }

    /// <summary>玩家第一项进行中研究的类别；没有则返回 KindNone。用于单槽时代的兼容查询。</summary>
    public static long ActiveKind(SimWorld world, long team)
    {
        var l = new ResearchLayout(world);
        long entity = FirstActiveEntity(world, l, team);
        return entity < 0 ? KindNone : Read(world, l, entity, l.研究槽.ResearchKind);
    }

    /// <summary>玩家第一项进行中研究的目标；没有则返回 -1。</summary>
    public static long ActiveTarget(SimWorld world, long team)
    {
        var l = new ResearchLayout(world);
        long entity = FirstActiveEntity(world, l, team);
        return entity < 0 ? -1 : Read(world, l, entity, l.研究槽.ResearchTarget);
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
        var l = new ResearchLayout(world);
        long entity = FirstActiveEntity(world, l, team);
        if (entity < 0)
        {
            kind = KindNone;
            target = 0;
            progress = 0;
            maxProgress = 0;
            return false;
        }
        kind = Read(world, l, entity, l.研究槽.ResearchKind);
        target = Read(world, l, entity, l.研究槽.ResearchTarget);
        progress = Read(world, l, entity, l.研究槽.ResearchProgress);
        maxProgress = Read(world, l, entity, l.研究槽.ResearchMaxProgress);
        return true;
    }

    public static bool TryStartAge(GameSim sim, long team, long targetAge)
    {
        SimWorld world = sim.World;
        var l = new ResearchLayout(world);
        long progressEntity = sim.Progress(team).Entity;
        if (HasActiveKind(world, l, team, KindAge))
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
            l,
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
        var l = new ResearchLayout(world);
        long research = sim.PlayerResearch(team);
        long researchHigh = sim.PlayerResearchHigh(team);
        if (TechCatalog.IsResearched(research, researchHigh, techId)
            || !TechCatalog.IsAvailable(sim.Civ(team), techId)
            || sim.PlayerAge(team) < TechCatalog.RequiredAge(techId))
        {
            return false;
        }
        // 塔升级与攻城升级逐级研究：缺少前置科技时拒绝，避免跳级直接吃到更高等级。
        long prerequisite = TechCatalog.PrerequisiteTech(techId);
        if (prerequisite >= 0
            && !TechCatalog.IsResearched(research, researchHigh, prerequisite))
        {
            return false;
        }
        // 同一科技不能在两处并行研究：完成位图只挡已完成，挡不住重复进行。
        if (HasActiveTech(world, l, team, techId))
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
        Begin(world, l, building, KindTech, techId, TechCatalog.TechResearchTicksFor(techId), food, gold);
        return true;
    }

    /// <summary>取消玩家第一项进行中的研究（承载实体 id 升序），供无目标的旧指令使用。</summary>
    public static bool Cancel(GameSim sim, long team)
    {
        var l = new ResearchLayout(sim.World);
        long carrier = FirstActiveEntity(sim.World, l, team);
        return carrier >= 0 && CancelAt(sim, team, carrier);
    }

    /// <summary>取消指定承载实体上的研究，只退还该项已付资源，不影响其它建筑。</summary>
    public static bool CancelAt(GameSim sim, long team, long carrier)
    {
        SimWorld world = sim.World;
        var l = new ResearchLayout(world);
        if (!IsResearching(world, carrier) || TeamOf(world, l, carrier) != team)
        {
            return false;
        }
        Refund(sim, carrier);
        l.研究槽.组件.Detach(carrier);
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
        var l = new ResearchLayout(sim.World);
        l.研究槽.组件.Detach(carrier);
    }

    public static void Step(GameSim sim)
    {
        SimWorld world = sim.World;
        var l = new ResearchLayout(world);
        ComponentStore store = l.研究槽.组件.Store;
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
            if (l.建筑.组件.Has(entity)
                && l.建筑.组件.Get(entity, l.建筑.State)
                    != BuildingSystem.StateComplete)
            {
                Refund(sim, entity);
                l.研究槽.组件.Detach(entity);
                continue;
            }
            long progress = Read(world, l, entity, l.研究槽.ResearchProgress) + 1;
            long maxProgress = Read(world, l, entity, l.研究槽.ResearchMaxProgress);
            if (progress < maxProgress)
            {
                l.研究槽.组件.Set(entity, l.研究槽.ResearchProgress, progress);
                continue;
            }
            Complete(sim, entity, Read(world, l, entity, l.研究槽.ResearchKind));
        }
    }

    private static void Complete(GameSim sim, long carrier, long kind)
    {
        SimWorld world = sim.World;
        var l = new ResearchLayout(world);
        long team = TeamOf(world, l, carrier);
        long target = Read(world, l, carrier, l.研究槽.ResearchTarget);
        PlayerProgress progress = sim.Progress(team);
        long oldResearch = progress.Research;
        long oldResearchHigh = progress.ResearchHigh;
        long newResearch = oldResearch;
        long newResearchHigh = oldResearchHigh;
        if (kind == KindAge)
        {
            progress.Age = target;
        }
        else if (target < TechCatalog.ResearchWordBits)
        {
            newResearch = oldResearch | TechCatalog.ResearchBit(target);
            progress.Research = newResearch;
        }
        else
        {
            newResearchHigh = oldResearchHigh | TechCatalog.ResearchBitHigh(target);
            progress.ResearchHigh = newResearchHigh;
        }
        l.研究槽.组件.Detach(carrier);
        sim.ApplyProgressDelta(team, oldResearch, newResearch, oldResearchHigh, newResearchHigh);
        if (kind == KindTech)
        {
            // 升级科技只做单位替换：把现存同家族单位原地升到新等级。
            sim.ApplyUnitUpgrades(team, newResearch, newResearchHigh);
            // 塔升级同步重写现存箭塔的血量/攻击/射程与驻军容量。
            if (TechCatalog.IsTowerUpgrade(target))
            {
                sim.ApplyTowerUpgrades(team, newResearch);
            }
        }
    }

    private static void Begin(
        SimWorld world, in ResearchLayout l,
        long carrier,
        long kind,
        long target,
        long maxProgress,
        long paidFood,
        long paidGold)
    {
        if (!l.研究槽.组件.Has(carrier))
        {
            l.研究槽.组件.Attach(carrier);
        }
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchKind, kind);
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchTarget, target);
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchProgress, 0);
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchMaxProgress, maxProgress);
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchPaidFood, paidFood);
        l.研究槽.组件.Set(carrier, l.研究槽.ResearchPaidGold, paidGold);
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
        var l = new ResearchLayout(world);
        long team = TeamOf(world, l, carrier);
        long paidFood = Read(world, l, carrier, l.研究槽.ResearchPaidFood);
        long paidGold = Read(world, l, carrier, l.研究槽.ResearchPaidGold);
        sim.AddResource(team, GameSim.ResourceFood, paidFood);
        sim.AddResource(team, GameSim.ResourceGold, paidGold);
    }

    private static long FirstActiveEntity(SimWorld world, in ResearchLayout l, long team)
    {
        ComponentStore store = l.研究槽.组件.Store;
        if (store.Count == 0)
        {
            return -1;
        }
        foreach (long id in world.Entities())
        {
            if (!store.Has(id) || !world.IsAlive(id) || TeamOf(world, l, id) != team)
            {
                continue;
            }
            return id;
        }
        return -1;
    }

    private static bool HasActiveKind(SimWorld world, in ResearchLayout l, long team, long kind)
    {
        ComponentStore store = l.研究槽.组件.Store;
        if (store.Count == 0)
        {
            return false;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || TeamOf(world, l, id) != team)
            {
                continue;
            }
            if (Read(world, l, id, l.研究槽.ResearchKind) == kind)
            {
                return true;
            }
        }
        return false;
    }

    private static bool HasActiveTech(SimWorld world, in ResearchLayout l, long team, long techId)
    {
        ComponentStore store = l.研究槽.组件.Store;
        if (store.Count == 0)
        {
            return false;
        }
        foreach (long id in store.ActiveIds())
        {
            if (!world.IsAlive(id) || TeamOf(world, l, id) != team)
            {
                continue;
            }
            if (Read(world, l, id, l.研究槽.ResearchKind) == KindTech
                && Read(world, l, id, l.研究槽.ResearchTarget) == techId)
            {
                return true;
            }
        }
        return false;
    }

    private static long CompletedBuildingsOfAge(GameSim sim, long team, long age)
    {
        SimWorld world = sim.World;
        var l = new ResearchLayout(world);
        ComponentStore store = l.建筑.组件.Store;
        long count = 0;
        foreach (long id in store.ActiveIds())
        {
            if (!IsCompleteBuilding(world, l, id)
                || l.阵营.组件.Get(id, l.阵营.TeamId) != team)
            {
                continue;
            }
            if (BuildingTypes.AgeOf(l.建筑.组件.Get(id, l.建筑.BuildingType)) == age)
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
        var l = new ResearchLayout(world);
        ComponentStore store = l.建筑.组件.Store;
        foreach (long id in store.ActiveIds())
        {
            if (!IsCompleteBuilding(world, l, id)
                || l.阵营.组件.Get(id, l.阵营.TeamId) != team
                || l.建筑.组件.Get(id, l.建筑.BuildingType) != type
                || l.研究槽.组件.Has(id))
            {
                continue;
            }
            return id;
        }
        return -1;
    }

    private static long TeamOf(SimWorld world, in ResearchLayout l, long entity) =>
        l.阵营.组件.Has(entity)
            ? l.阵营.组件.Get(entity, l.阵营.TeamId)
            : -1;

    private static bool IsCompleteBuilding(SimWorld world, in ResearchLayout l, long id) =>
        world.IsAlive(id)
        && l.建筑.组件.Has(id)
        && l.建筑.组件.Get(id, l.建筑.State) == BuildingSystem.StateComplete;

    private static long Read(SimWorld world, in ResearchLayout l, long entity, ColumnSlot column) =>
        l.研究槽.组件.Get(entity, column);
}
