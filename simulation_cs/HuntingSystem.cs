namespace AoeSim;

/// <summary>
/// 狩猎：动物死亡后转为可采集尸体，尸体随时间腐烂或采空后消失。
/// 死亡判定在 <see cref="GameSim.ResolveDeaths"/> 里切进来，这里只负责腐烂计时。
/// </summary>
public static class HuntingSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct HuntingLayout
    {
        public readonly 战斗列 战斗;
        public readonly 尸体列 尸体;
        public readonly 生命列 生命;
        public readonly 猎物列 猎物;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;

        public HuntingLayout(SimWorld world)
        {
            战斗 = new 战斗列(world);
            尸体 = new 尸体列(world);
            生命 = new 生命列(world);
            猎物 = new 猎物列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
        }
    }

    /// <summary>把刚被击杀的动物实体原地转成食物尸体资源点，供普通采集系统复用。</summary>
    public static void TurnIntoCorpse(SimWorld world, long id)
    {
        var l = new HuntingLayout(world);
        if (!world.IsAlive(id) || !l.猎物.组件.Has(id))
        {
            return;
        }
        long species = l.猎物.组件.Get(id, l.猎物.Species);
        long meat = l.猎物.组件.Get(id, l.猎物.Meat);
        if (meat <= 0)
        {
            meat = AnimalSpecies.Meat(species);
        }
        l.猎物.组件.Detach(id);
        if (l.战斗.组件.Has(id))
        {
            l.战斗.组件.Detach(id);
        }
        if (l.生命.组件.Has(id))
        {
            l.生命.组件.Detach(id);
        }
        if (l.阵营.组件.Has(id))
        {
            l.阵营.组件.Detach(id);
        }
        l.资源节点.组件.Attach(id);
        l.资源节点.组件.Set(id, l.资源节点.NodeType, GameSim.ResourceFood);
        l.资源节点.组件.Set(id, l.资源节点.Subtype, ResourceSubtype.Corpse);
        l.资源节点.组件.Set(id, l.资源节点.Remaining, meat);
        l.尸体.组件.Attach(id);
        l.尸体.组件.Set(id, l.尸体.RotTicks, AnimalSpecies.RotTicks(species));
    }

    /// <summary>每 tick 推进尸体腐烂；采空或腐烂归零就移除。</summary>
    public static void Step(SimWorld world)
    {
        var l = new HuntingLayout(world);
        ComponentStore corpses = l.尸体.组件.Store;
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
            long remaining = l.资源节点.组件.Has(id)
                ? l.资源节点.组件.Get(id, l.资源节点.Remaining)
                : 0;
            long rot = l.尸体.组件.Get(id, l.尸体.RotTicks) - 1;
            if (rot <= 0 || remaining <= 0)
            {
                expired.Add(id);
                continue;
            }
            l.尸体.组件.Set(id, l.尸体.RotTicks, rot);
        }
        foreach (long id in expired)
        {
            world.Despawn(id);
        }
    }
}
