namespace AoeSim;

public sealed partial class GameSim
{
    public PlayerProgress Progress(long team)
    {
        if (!_progressIndex.TryGet(team, out long entity))
        {
            if (!World.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out entity))
            {
                entity = World.Spawn();
                World.Attach(entity, SimComponents.PlayerProgress);
                World.Attach(entity, SimComponents.Team);
                World.SetValue(entity, SimComponents.Team, SimComponents.TeamId, team);
                World.SetValue(entity, SimComponents.PlayerProgress, SimComponents.Age, TechCatalog.AgeDark);
                World.SetValue(entity, SimComponents.PlayerProgress, SimComponents.Research, 0);
                World.SetValue(entity, SimComponents.PlayerProgress, SimComponents.ResearchHigh, 0);
                World.RegisterPlayerEntity(SimComponents.PlayerProgress, team, entity);
            }
            _progressIndex.Set(team, entity);
        }
        return new PlayerProgress(World, entity, team);
    }

    /// <summary>该玩家的自动重播开关；尚未建立进度实体的玩家视为关闭，不创建实体。</summary>
    public bool PlayerAutoReseed(long team)
    {
        if (!_progressIndex.TryGet(team, out long entity)
            && !World.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out entity))
        {
            return false;
        }
        return World.GetValue(entity, SimComponents.PlayerProgress, SimComponents.AutoReseed) != 0;
    }

    /// <summary>
    /// 设置玩家级自动重播开关。指令携带明确的目标值，UI 只负责发起，模拟层落地并进入快照/校验和。
    /// </summary>
    public bool IssueSetAutoReseed(long player, bool enabled)
    {
        if (player < 0 || player >= Lockstep.PlayerCount)
        {
            return false;
        }
        Progress(player).AutoReseed = enabled;
        return true;
    }

    public long PlayerAge(long team) =>
        _progressIndex.TryGet(team, out long entity)
        || World.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out entity)
            ? World.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Age)
            : TechCatalog.AgeDark;

    public 研究位图 PlayerResearch(long team) =>
        _progressIndex.TryGet(team, out long entity)
        || World.TryGetPlayerEntity(SimComponents.PlayerProgress, team, out entity)
            ? TechCatalog.ReadResearch(World, entity)
            : 研究位图.空;

    public bool IsResearched(long team, long techId) =>
        TechCatalog.IsResearched(PlayerResearch(team), techId);

    public bool AgeUp(long team, long targetAge)
    {
        if (team < 0 || team >= Lockstep.PlayerCount || !TechCatalog.IsValidAge(targetAge))
        {
            return false;
        }
        if (targetAge != PlayerAge(team) + 1)
        {
            return false;
        }
        return ResearchSystem.TryStartAge(this, team, targetAge);
    }

    public bool Research(long team, long techId)
    {
        if (team < 0 || team >= Lockstep.PlayerCount || !TechCatalog.IsValidTech(techId))
        {
            return false;
        }
        return ResearchSystem.TryStartTech(this, team, techId);
    }

    public bool CancelResearch(long team)
    {
        if (team < 0 || team >= Lockstep.PlayerCount)
        {
            return false;
        }
        return ResearchSystem.Cancel(this, team);
    }

    /// <summary>取消指定承载建筑上的研究；carrier 小于 0 时退回取消该玩家第一项进行中研究。</summary>
    public bool CancelResearch(long team, long carrier)
    {
        if (team < 0 || team >= Lockstep.PlayerCount)
        {
            return false;
        }
        return carrier >= 0
            ? ResearchSystem.CancelAt(this, team, carrier)
            : ResearchSystem.Cancel(this, team);
    }

    /// <summary>
    /// 时代推进或科技完成时，按「属性 + 作用对象」对玩家现存单位、建筑、村民、僧侣逐项补差，
    /// 只把科技前后两次的加成差值写回，避免全量重算覆盖已损失血量或运行中状态。
    /// 升时代只写时代标记，不再给任何单位回补属性。
    /// </summary>
    internal void ApplyProgressDelta(long team, 研究位图 oldResearch, 研究位图 newResearch)
    {
        foreach (long id in World.Entities())
        {
            if (!World.IsAlive(id)
                || !World.HasComponent(id, SimComponents.Team)
                || World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            long target = EffectTargetOfEntity(id);
            if (target < 0)
            {
                continue;
            }
            long 火药目标 = EffectGunpowderTargetOfEntity(id);
            for (long stat = 0; stat < TechCatalog.StatCount; stat++)
            {
                if (stat == TechCatalog.StatGatherRate)
                {
                    应用采集速率加成差(id, target, oldResearch, newResearch);
                    continue;
                }
                long delta = TechCatalog.TechBonus(newResearch, stat, target)
                    - TechCatalog.TechBonus(oldResearch, stat, target);
                if (火药目标 >= 0)
                {
                    delta += TechCatalog.专属对象科技加成(newResearch, stat, 火药目标)
                        - TechCatalog.专属对象科技加成(oldResearch, stat, 火药目标);
                }
                if (delta != 0)
                {
                    ApplyEntityStat(id, stat, delta);
                }
            }
        }
    }

    /// <summary>实体归类到科技效果作用对象；建筑优先于其战斗组件，村民与渔船按采集组件与通行域区分。</summary>
    private long EffectTargetOfEntity(long id)
    {
        bool onWater = Traversal.DomainOf(World, id) == MovementDomain.Water;
        if (World.HasComponent(id, SimComponents.Building))
        {
            return TechCatalog.建筑效果对象(
                World.GetValue(id, SimComponents.Building, SimComponents.BuildingType));
        }
        if (World.HasComponent(id, SimComponents.Monk))
        {
            return TechCatalog.TargetMonk;
        }
        if (World.HasComponent(id, SimComponents.Gather))
        {
            return onWater ? TechCatalog.TargetFishingShip : TechCatalog.TargetVillager;
        }
        if (World.HasComponent(id, SimComponents.Combat))
        {
            return TechCatalog.兵种效果对象(
                World.GetValue(id, SimComponents.Combat, SimComponents.UnitType),
                World.GetValue(id, SimComponents.Combat, SimComponents.ArmorClass));
        }
        // 运输船、贸易船等无战斗组件的水面单位，按船只归类以吃移速类科技。
        return onWater ? TechCatalog.TargetShip : -1;
    }

    /// <summary>火药兵种在主归类之外额外吃火药标签科技；非火药实体返回 -1。</summary>
    private long EffectGunpowderTargetOfEntity(long id)
    {
        if (!World.HasComponent(id, SimComponents.Combat))
        {
            return -1;
        }
        long unitType = World.GetValue(id, SimComponents.Combat, SimComponents.UnitType);
        return TechCatalog.是否火药兵种(unitType) ? TechCatalog.目标火药 : -1;
    }

    private void ApplyEntityStat(long id, long stat, long delta)
    {
        switch (stat)
        {
            case TechCatalog.StatMaxHp:
                if (World.HasComponent(id, SimComponents.Health))
                {
                    long maxHp = World.GetValue(id, SimComponents.Health, SimComponents.MaxHp) + delta;
                    long hp = World.GetValue(id, SimComponents.Health, SimComponents.Hp) + delta;
                    World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, maxHp);
                    World.SetValue(id, SimComponents.Health, SimComponents.Hp, System.Math.Max(0, hp));
                }
                break;
            case TechCatalog.StatDamage:
                if (World.HasComponent(id, SimComponents.Combat))
                {
                    long damage = World.GetValue(id, SimComponents.Combat, SimComponents.Damage) + delta;
                    World.SetValue(id, SimComponents.Combat, SimComponents.Damage, System.Math.Max(0, damage));
                }
                // 只有建筑用驻军账本记箭矢基础伤害；冲车账本只记人数，不吃这条。
                if (World.HasComponent(id, SimComponents.Garrison)
                    && World.HasComponent(id, SimComponents.Building))
                {
                    long baseDamage = World.GetValue(id, SimComponents.Garrison, SimComponents.BaseDamage) + delta;
                    World.SetValue(id, SimComponents.Garrison, SimComponents.BaseDamage, System.Math.Max(0, baseDamage));
                }
                break;
            case TechCatalog.StatRangeMax:
                if (World.HasComponent(id, SimComponents.Combat))
                {
                    long rangeMin = World.GetValue(id, SimComponents.Combat, SimComponents.RangeMin);
                    long rangeMax = World.GetValue(id, SimComponents.Combat, SimComponents.RangeMax) + delta;
                    World.SetValue(
                        id, SimComponents.Combat, SimComponents.RangeMax, System.Math.Max(rangeMin, rangeMax));
                }
                break;
            case TechCatalog.StatMinRange:
                if (World.HasComponent(id, SimComponents.Combat))
                {
                    long rangeMin = World.GetValue(id, SimComponents.Combat, SimComponents.RangeMin) + delta;
                    World.SetValue(
                        id, SimComponents.Combat, SimComponents.RangeMin, System.Math.Max(0, rangeMin));
                }
                break;
            case TechCatalog.StatCooldown:
                if (World.HasComponent(id, SimComponents.Combat))
                {
                    long cooldown = World.GetValue(id, SimComponents.Combat, SimComponents.Cooldown) + delta;
                    World.SetValue(id, SimComponents.Combat, SimComponents.Cooldown, System.Math.Max(1, cooldown));
                }
                if (World.HasComponent(id, SimComponents.Garrison)
                    && World.HasComponent(id, SimComponents.Building))
                {
                    long baseCooldown = World.GetValue(id, SimComponents.Garrison, SimComponents.BaseCooldown) + delta;
                    World.SetValue(id, SimComponents.Garrison, SimComponents.BaseCooldown, System.Math.Max(1, baseCooldown));
                }
                break;
            case TechCatalog.StatCarryCapacity:
                if (World.HasComponent(id, SimComponents.Gather))
                {
                    long capacity = World.GetValue(id, SimComponents.Gather, SimComponents.CarryCapacity) + delta;
                    capacity = System.Math.Max(0, capacity);
                    World.SetValue(id, SimComponents.Gather, SimComponents.CarryCapacity, capacity);
                    // 携带量上限提高只放宽限制；降低时把在途存量压回新上限，避免超载。
                    long carry = World.GetValue(id, SimComponents.Gather, SimComponents.CarryAmount);
                    if (carry > capacity)
                    {
                        World.SetValue(id, SimComponents.Gather, SimComponents.CarryAmount, capacity);
                    }
                }
                break;
            case TechCatalog.StatArmorMelee:
                ApplyCombatColumn(id, SimComponents.ArmorMelee, delta);
                break;
            case TechCatalog.StatArmorPierce:
                ApplyCombatColumn(id, SimComponents.ArmorPierce, delta);
                break;
            case TechCatalog.StatArmorSiege:
                ApplyCombatColumn(id, SimComponents.ArmorSiege, delta);
                break;
            case TechCatalog.StatSpeed:
                if (World.HasComponent(id, SimComponents.Move))
                {
                    long speed = World.GetValue(id, SimComponents.Move, SimComponents.Speed) + delta;
                    World.SetValue(id, SimComponents.Move, SimComponents.Speed, System.Math.Max(0, speed));
                }
                break;
            case TechCatalog.StatSpeedPercent:
                if (World.HasComponent(id, SimComponents.Move))
                {
                    long baseSpeed = BaseMoveSpeedOf(id);
                    long added = Fixed.Mul(baseSpeed, delta);
                    long speed = World.GetValue(id, SimComponents.Move, SimComponents.Speed) + added;
                    World.SetValue(id, SimComponents.Move, SimComponents.Speed, System.Math.Max(0, speed));
                }
                break;
            case TechCatalog.StatConvertRate:
                应用僧侣列(id, SimComponents.ConvertRate, delta);
                break;
            case TechCatalog.StatHealRate:
                应用僧侣列(id, SimComponents.HealRate, delta);
                break;
            case TechCatalog.StatConversionResistance:
                应用僧侣列(id, SimComponents.ConversionResistance, delta);
                break;
            case TechCatalog.属性招降射程:
                应用僧侣列(id, SimComponents.招降射程, delta);
                break;
            default:
                break;
        }
    }

    /// <summary>按资源种类分别补差采集速度加成，使木材/黄金/石料科技互不影响。</summary>
    private void 应用采集速率加成差(long id, long 作用对象, 研究位图 旧研究, 研究位图 新研究)
    {
        if (!World.HasComponent(id, SimComponents.Gather))
        {
            return;
        }
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            long 差值 = TechCatalog.科技采集速率加成(新研究, 资源种类, 作用对象)
                - TechCatalog.科技采集速率加成(旧研究, 资源种类, 作用对象);
            if (差值 == 0)
            {
                continue;
            }
            string 列名 = SimComponents.采集速率加成列名[(int)资源种类];
            long 数值 = World.GetValue(id, SimComponents.Gather, 列名) + 差值;
            World.SetValue(id, SimComponents.Gather, 列名, System.Math.Max(0, 数值));
        }
    }

    /// <summary>作战单位的基础移速（定点）：比例移速科技以它为基准缩放，避免把百分比当固定增量。</summary>
    private long BaseMoveSpeedOf(long id)
    {
        if (World.HasComponent(id, SimComponents.Combat))
        {
            long unitType = World.GetValue(id, SimComponents.Combat, SimComponents.UnitType);
            return Fixed.FromFloat(UnitDefs.Get(unitType).SpeedTilesPerTick);
        }
        return World.GetValue(id, SimComponents.Move, SimComponents.Speed);
    }

    private void ApplyCombatColumn(long id, string column, long delta)
    {
        if (!World.HasComponent(id, SimComponents.Combat))
        {
            return;
        }
        long value = World.GetValue(id, SimComponents.Combat, column) + delta;
        World.SetValue(id, SimComponents.Combat, column, System.Math.Max(0, value));
    }

    private void 应用僧侣列(long 实体编号, string 列名, long 增量)
    {
        if (!World.HasComponent(实体编号, SimComponents.Monk))
        {
            return;
        }
        long 数值 = World.GetValue(实体编号, SimComponents.Monk, 列名) + 增量;
        World.SetValue(实体编号, SimComponents.Monk, 列名, System.Math.Max(0, 数值));
    }

    /// <summary>累加某玩家的初始人口上限（房屋/城镇中心等上限来源在 AOE-5 接入时调用同一接口）。</summary>
    public long AddPopulationCap(long player, long amount) => PopulationSystem.AddCap(World, player, amount);

    public long PopulationUsed(long player) => PopulationSystem.Used(World, player);

    public long PopulationCap(long player) => PopulationSystem.Cap(World, player);

    public bool CanSpawnPopulation(long player, long cost) => PopulationSystem.CanSpawn(World, player, cost);

    public long Resource(long player, long resourceKind)
    {
        EnsureInventoryInitialized();
        return World.GetValue(
            _inventoryIndex.Get(player),
            SimComponents.Resource,
            SimComponents.ResourceColumns[(int)resourceKind]);
    }

    public void AddResource(long player, long resourceKind, long amount)
    {
        EnsureInventoryInitialized();
        long inventory = _inventoryIndex.Get(player);
        string column = SimComponents.ResourceColumns[(int)resourceKind];
        World.SetValue(
            inventory,
            SimComponents.Resource,
            column,
            World.GetValue(inventory, SimComponents.Resource, column) + amount);
    }

    /// <summary>该玩家是否已有库存实体；指令落地在改世界前据此校验玩家范围。</summary>
    internal bool HasInventory(long player)
    {
        EnsureInventoryInitialized();
        return _inventoryIndex.Contains(player);
    }

    private void EnsureInventoryInitialized()
    {
        if (_inventoryIndex.Count > 0)
        {
            return;
        }
        for (int player = 0; player < Lockstep.PlayerCount; player++)
        {
            long id = World.Spawn();
            World.Attach(id, SimComponents.Resource);
            World.Attach(id, SimComponents.Team);
            World.SetValue(id, SimComponents.Team, SimComponents.TeamId, player);
            foreach (string column in SimComponents.ResourceColumns)
            {
                World.SetValue(id, SimComponents.Resource, column, 0);
            }
            _inventoryIndex.Set(player, id);
        }
    }

    private long InventoryForTeam(long team) =>
        _inventoryIndex.TryGet(team, out long inventory) ? inventory : -1;
}
