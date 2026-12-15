namespace AoeSim;

/// <summary>
/// 按玩家的人口账本。每个已配置上限的玩家拥有一条不带 POSITION 的 POPULATION 实体，
/// 所以寻路、战斗、视野与快照都会自然跳过它；单位用 POP 组件记下自身占用。
/// 没有账本的玩家视为无上限，这样旧场景与旧测试直接生成单位时行为不变。
/// </summary>
public static class PopulationSystem
{
    public const long DefaultCapMax = 200;

    /// <summary>对局可选的人口上限档位，沿用原作标准选项。</summary>
    public static readonly long[] 可选档位 = { 75, 125, 150, 200, 250, 300, 500 };

    /// <summary>把外来人口上限归一到合法档位：命中档位原样返回，否则回退默认值。</summary>
    public static long NormalizeCapMax(long value) =>
        System.Array.IndexOf(可选档位, value) >= 0 ? value : DefaultCapMax;

    public static long EnsurePlayer(SimWorld world, long team)
    {
        long existing = FindLedger(world, team);
        if (existing >= 0)
        {
            return existing;
        }
        long id = world.Spawn();
        world.Attach(id, SimComponents.Population);
        world.Attach(id, SimComponents.Team);
        world.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        world.SetValue(id, SimComponents.Population, SimComponents.Used, 0);
        world.SetValue(id, SimComponents.Population, SimComponents.Cap, 0);
        world.SetValue(id, SimComponents.Population, SimComponents.CapMax, world.PopulationCapMax);
        world.RegisterPlayerEntity(SimComponents.Population, team, id);
        return id;
    }

    public static long FindLedger(SimWorld world, long team)
    {
        if (world.TryGetPlayerEntity(SimComponents.Population, team, out long indexed))
        {
            return indexed;
        }
        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id) || !world.HasComponent(id, SimComponents.Population))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Team, SimComponents.TeamId) == team)
            {
                world.RegisterPlayerEntity(SimComponents.Population, team, id);
                return id;
            }
        }
        return -1;
    }

    public static bool HasLedger(SimWorld world, long team) => FindLedger(world, team) >= 0;

    public static long Used(SimWorld world, long team)
    {
        long id = FindLedger(world, team);
        return id < 0 ? 0 : world.GetValue(id, SimComponents.Population, SimComponents.Used);
    }

    public static long Cap(SimWorld world, long team)
    {
        long id = FindLedger(world, team);
        if (id < 0)
        {
            return 0;
        }
        // 游牧：已研究文明不再依赖房屋提供人口上限，直接按当前对局上限封顶。
        if (HasNomads(world, team))
        {
            return world.GetValue(id, SimComponents.Population, SimComponents.CapMax);
        }
        return world.GetValue(id, SimComponents.Population, SimComponents.Cap);
    }

    private static bool HasNomads(SimWorld world, long team) =>
        TechCatalog.TeamResearched(world, team, TechCatalog.TechCivMongolsNomads);

    /// <summary>游牧研究完成：把人口上限直接抬到当前对局上限，已有房屋保留但不影响上限。</summary>
    public static void ApplyNomads(SimWorld world, long team)
    {
        long id = EnsurePlayer(world, team);
        long capMax = world.GetValue(id, SimComponents.Population, SimComponents.CapMax);
        world.SetValue(id, SimComponents.Population, SimComponents.Cap, capMax);
    }

    public static long CapMax(SimWorld world, long team)
    {
        long id = FindLedger(world, team);
        return id < 0 ? 0 : world.GetValue(id, SimComponents.Population, SimComponents.CapMax);
    }

    /// <summary>累加人口上限并 clamp 到 CAP_MAX（原作封顶 200）；返回新的上限。</summary>
    public static long AddCap(SimWorld world, long team, long amount)
    {
        long id = EnsurePlayer(world, team);
        if (HasNomads(world, team))
        {
            // 游牧后房屋/城镇中心的增减都不再改变上限，始终钉在当前对局上限。
            long nomadCapMax = world.GetValue(id, SimComponents.Population, SimComponents.CapMax);
            world.SetValue(id, SimComponents.Population, SimComponents.Cap, nomadCapMax);
            return nomadCapMax;
        }
        long cap = world.GetValue(id, SimComponents.Population, SimComponents.Cap) + amount;
        long capMax = world.GetValue(id, SimComponents.Population, SimComponents.CapMax);
        if (cap < 0)
        {
            cap = 0;
        }
        if (cap > capMax)
        {
            cap = capMax;
        }
        world.SetValue(id, SimComponents.Population, SimComponents.Cap, cap);
        return cap;
    }

    /// <summary>人口余量是否够生成：无账本的玩家不受限；cost &lt;= 0 恒可生成。</summary>
    public static bool CanSpawn(SimWorld world, long team, long cost)
    {
        if (cost <= 0)
        {
            return true;
        }
        long id = FindLedger(world, team);
        if (id < 0)
        {
            return true;
        }
        long used = world.GetValue(id, SimComponents.Population, SimComponents.Used);
        long cap = HasNomads(world, team)
            ? world.GetValue(id, SimComponents.Population, SimComponents.CapMax)
            : world.GetValue(id, SimComponents.Population, SimComponents.Cap);
        return used + cost <= cap;
    }

    public static void Reserve(SimWorld world, long team, long cost)
    {
        if (cost <= 0)
        {
            return;
        }
        long id = FindLedger(world, team);
        if (id < 0)
        {
            return;
        }
        long used = world.GetValue(id, SimComponents.Population, SimComponents.Used) + cost;
        world.SetValue(id, SimComponents.Population, SimComponents.Used, used);
    }

    /// <summary>在实体被 world.Despawn 之前调用，按 POP.COST 归还其占用。</summary>
    public static void Release(SimWorld world, long entity)
    {
        if (!world.HasComponent(entity, SimComponents.Pop))
        {
            return;
        }
        long cost = world.GetValue(entity, SimComponents.Pop, SimComponents.PopCost);
        long team = world.GetValue(entity, SimComponents.Team, SimComponents.TeamId);
        long id = FindLedger(world, team);
        if (id < 0)
        {
            return;
        }
        long used = world.GetValue(id, SimComponents.Population, SimComponents.Used) - cost;
        if (used < 0)
        {
            used = 0;
        }
        world.SetValue(id, SimComponents.Population, SimComponents.Used, used);
    }
}
