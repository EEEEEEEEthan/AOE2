namespace AoeSim;

/// <summary>
/// 狩猎：动物死亡后转为可采集尸体，尸体随时间腐烂或采空后消失。
/// 死亡判定在 <see cref="GameSim.ResolveDeaths"/> 里切进来，这里只负责腐烂计时。
/// </summary>
public static class HuntingSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct HuntingLayout
    {
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess Corpse;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess HuntingAnimal;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Corpse_RotTicks;
        public readonly ColumnSlot HuntingAnimal_Meat;
        public readonly ColumnSlot HuntingAnimal_Species;
        public readonly ColumnSlot ResourceNode_NodeType;
        public readonly ColumnSlot ResourceNode_Remaining;
        public readonly ColumnSlot ResourceNode_Subtype;

        public HuntingLayout(SimWorld world)
        {
            Combat = world.Access(SimComponents.Combat);
            Corpse = world.Access(SimComponents.Corpse);
            Health = world.Access(SimComponents.Health);
            HuntingAnimal = world.Access(SimComponents.HuntingAnimal);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            Team = world.Access(SimComponents.Team);
            Corpse_RotTicks = Corpse.Slot(SimComponents.RotTicks);
            HuntingAnimal_Meat = HuntingAnimal.Slot(SimComponents.Meat);
            HuntingAnimal_Species = HuntingAnimal.Slot(SimComponents.Species);
            ResourceNode_NodeType = ResourceNode.Slot(SimComponents.NodeType);
            ResourceNode_Remaining = ResourceNode.Slot(SimComponents.Remaining);
            ResourceNode_Subtype = ResourceNode.Slot(SimComponents.Subtype);
        }
    }

    /// <summary>把刚被击杀的动物实体原地转成食物尸体资源点，供普通采集系统复用。</summary>
    public static void TurnIntoCorpse(SimWorld world, long id)
    {
        var l = new HuntingLayout(world);
        if (!world.IsAlive(id) || !l.HuntingAnimal.Has(id))
        {
            return;
        }
        long species = l.HuntingAnimal.Get(id, l.HuntingAnimal_Species);
        long meat = l.HuntingAnimal.Get(id, l.HuntingAnimal_Meat);
        if (meat <= 0)
        {
            meat = AnimalSpecies.Meat(species);
        }
        l.HuntingAnimal.Detach(id);
        if (l.Combat.Has(id))
        {
            l.Combat.Detach(id);
        }
        if (l.Health.Has(id))
        {
            l.Health.Detach(id);
        }
        if (l.Team.Has(id))
        {
            l.Team.Detach(id);
        }
        l.ResourceNode.Attach(id);
        l.ResourceNode.Set(id, l.ResourceNode_NodeType, GameSim.ResourceFood);
        l.ResourceNode.Set(id, l.ResourceNode_Subtype, ResourceSubtype.Corpse);
        l.ResourceNode.Set(id, l.ResourceNode_Remaining, meat);
        l.Corpse.Attach(id);
        l.Corpse.Set(id, l.Corpse_RotTicks, AnimalSpecies.RotTicks(species));
    }

    /// <summary>每 tick 推进尸体腐烂；采空或腐烂归零就移除。</summary>
    public static void Step(SimWorld world)
    {
        var l = new HuntingLayout(world);
        ComponentStore corpses = l.Corpse.Store;
        if (corpses.Count == 0)
        {
            return;
        }
        var expired = new System.Collections.Generic.List<long>();
        foreach (long id in corpses.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long remaining = l.ResourceNode.Has(id)
                ? l.ResourceNode.Get(id, l.ResourceNode_Remaining)
                : 0;
            long rot = l.Corpse.Get(id, l.Corpse_RotTicks) - 1;
            if (rot <= 0 || remaining <= 0)
            {
                expired.Add(id);
                continue;
            }
            l.Corpse.Set(id, l.Corpse_RotTicks, rot);
        }
        foreach (long id in expired)
        {
            world.Despawn(id);
        }
    }
}
