namespace AoeSim;

/// <summary>按玩家承载时代与已研究科技的进度实体；研究位图分低段/高段两列存储。</summary>
public sealed class PlayerProgress
{
    private readonly SimWorld _world;

    public PlayerProgress(SimWorld world, long entity, long team)
    {
        _world = world;
        Entity = entity;
        Team = team;
    }

    public long Entity { get; }
    public long Team { get; }

    public long Age
    {
        get => _world.GetValue(Entity, SimComponents.PlayerProgress, SimComponents.Age);
        set => _world.SetValue(Entity, SimComponents.PlayerProgress, SimComponents.Age, value);
    }

    /// <summary>自动重播开关：开启后己方空田在木材足够时自动续种。</summary>
    public bool AutoReseed
    {
        get => _world.GetValue(Entity, SimComponents.PlayerProgress, SimComponents.AutoReseed) != 0;
        set => _world.SetValue(Entity, SimComponents.PlayerProgress, SimComponents.AutoReseed, value ? 1 : 0);
    }

    public 研究位图 Research
    {
        get => new(
            _world.GetValue(Entity, SimComponents.PlayerProgress, SimComponents.Research),
            _world.GetValue(Entity, SimComponents.PlayerProgress, SimComponents.ResearchHigh));
        set
        {
            _world.SetValue(Entity, SimComponents.PlayerProgress, SimComponents.Research, value.低段);
            _world.SetValue(Entity, SimComponents.PlayerProgress, SimComponents.ResearchHigh, value.高段);
        }
    }

    /// <summary>所属文明 id；缺省为通用文明。写入后随校验和同步。</summary>
    public long Civ
    {
        get => _world.GetValue(Entity, SimComponents.PlayerProgress, SimComponents.Civ);
        set => _world.SetValue(Entity, SimComponents.PlayerProgress, SimComponents.Civ, value);
    }

    public static long FindEntity(SimWorld world, long team)
    {
        if (world.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out long indexed))
        {
            return indexed;
        }
        ComponentStore store = world.Store(SimComponents.PlayerProgress);
        if (store.Count == 0)
        {
            return -1;
        }
        foreach (long id in world.Entities())
        {
            if (!store.Has(id))
            {
                continue;
            }
            if (world.GetValue(id, SimComponents.Team, SimComponents.TeamId) == team)
            {
                world.RegisterPlayerEntity(SimComponents.PlayerProgress, team, id);
                return id;
            }
        }
        return -1;
    }
}
