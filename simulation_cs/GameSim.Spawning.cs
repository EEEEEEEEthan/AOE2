namespace AoeSim;

public sealed partial class GameSim
{
    /// <summary>
    /// 按兵种生成单位：HP/攻击/射程/护甲/克制全部取自 <see cref="UnitDefs"/>，
    /// 写进 Combat 列随校验和同步。旧签名继续可用，内部转调同一套底层生成逻辑。
    /// </summary>
    public long SpawnUnit(int cellX, int cellY, long team, long unitType, long stance = CombatStance.Aggressive, long popCost = 0)
    {
        if (!UnitDefs.IsUnitAvailable(Civ(team), unitType))
        {
            return -1;
        }
        UnitDef def = UnitDefs.Get(unitType);
        long target = TechCatalog.兵种效果对象(unitType, def.ArmorClass);
        long id = SpawnUnitCore(
            cellX,
            cellY,
            team,
            def.MaxHp,
            def.AttackDamage,
            def.MinRangeTiles,
            def.MaxRangeTiles,
            def.SpeedTilesPerTick,
            stance,
            popCost,
            target,
            unitType);
        if (id < 0)
        {
            return -1;
        }
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.Cooldown,
            TechCatalog.兵种属性ForTarget(
                Civ(team), PlayerResearch(team),
                TechCatalog.StatCooldown, def.Cooldown, target, unitType));
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, unitType);
        World.SetValue(id, SimComponents.Combat, SimComponents.AttackClass, def.AttackClass);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, def.ArmorClass);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, def.IsRanged ? 1 : 0);
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorMelee,
            TechCatalog.兵种属性ForTarget(
                Civ(team), PlayerResearch(team),
                TechCatalog.StatArmorMelee, def.ArmorMelee, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorPierce,
            TechCatalog.兵种属性ForTarget(
                Civ(team), PlayerResearch(team),
                TechCatalog.StatArmorPierce, def.ArmorPierce, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorSiege,
            TechCatalog.兵种属性ForTarget(
                Civ(team), PlayerResearch(team),
                TechCatalog.StatArmorSiege, def.ArmorSiege, target, unitType));
        if (unitType == UnitDefs.Trebuchet)
        {
            World.Attach(id, SimComponents.Trebuchet);
            World.SetValue(id, SimComponents.Trebuchet, SimComponents.State, TrebuchetSystem.StatePacked);
            World.SetValue(id, SimComponents.Trebuchet, SimComponents.SetupTicksLeft, 0);
        }
        World.SetValue(id, SimComponents.Move, SimComponents.Speed, UnitMoveSpeed(team, unitType, def, target));
        if (UnitDefs.IsRam(unitType))
        {
            RamGarrisonSystem.EnsureRamGarrison(World, id, unitType);
        }
        return id;
    }

    /// <summary>射程按格子配置：rangeMinTiles/rangeMaxTiles 只在生成边界转成格数，相邻格即为近战。</summary>
    public long SpawnUnit(
        int cellX,
        int cellY,
        long team,
        long maxHp,
        long damage,
        double rangeMinTiles,
        double rangeMaxTiles,
        double speedTilesPerTick,
        long stance = CombatStance.Aggressive,
        long popCost = 0)
    {
        long id = SpawnUnitCore(
            cellX,
            cellY,
            team,
            maxHp,
            damage,
            rangeMinTiles,
            rangeMaxTiles,
            speedTilesPerTick,
            stance,
            popCost,
            TechCatalog.TargetAll,
            -1);
        if (id < 0)
        {
            return -1;
        }
        bool ranged = World.GetValue(id, SimComponents.Combat, SimComponents.RangeMax) > 1;
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, UnitDefs.Swordsman);
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.AttackClass,
            ranged ? UnitAttackClass.Pierce : UnitAttackClass.Melee);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.Infantry);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, ranged ? 1 : 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorMelee, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorPierce, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorSiege, 0);
        return id;
    }

    private long SpawnUnitCore(
        int cellX,
        int cellY,
        long team,
        long maxHp,
        long damage,
        double rangeMinTiles,
        double rangeMaxTiles,
        double speedTilesPerTick,
        long stance,
        long popCost,
        long target,
        long 兵种,
        bool 叠加科技 = true)
    {
        if (!PopulationSystem.CanSpawn(World, team, popCost))
        {
            return -1;
        }
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Health);
        World.Attach(id, SimComponents.Combat);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Footprint);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        World.SetValue(id, SimComponents.Move, SimComponents.Speed, Fixed.FromFloat(speedTilesPerTick));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        研究位图 research = PlayerResearch(team);
        long civ = Civ(team);
        long rangeMin = ToRangeCells(rangeMinTiles);
        long effectiveMaxHp = maxHp;
        long effectiveDamage = damage;
        long rangeMax = ToRangeCells(rangeMaxTiles);
        long cooldown = 6;
        long armorMelee = 0;
        long armorPierce = 0;
        long armorSiege = 0;
        if (叠加科技)
        {
            effectiveMaxHp = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatMaxHp, maxHp, target, 兵种);
            effectiveDamage = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatDamage, damage, target, 兵种);
            rangeMax = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatRangeMax, rangeMax, target, 兵种);
            cooldown = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatCooldown, 6, target, 兵种);
            armorMelee = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatArmorMelee, 0, target, 兵种);
            armorPierce = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatArmorPierce, 0, target, 兵种);
            armorSiege = TechCatalog.兵种属性ForTarget(
                civ, research, TechCatalog.StatArmorSiege, 0, target, 兵种);
        }
        if (rangeMax < rangeMin)
        {
            rangeMax = rangeMin;
        }
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, effectiveMaxHp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, effectiveMaxHp);
        World.SetValue(id, SimComponents.Combat, SimComponents.Damage, effectiveDamage);
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMin, rangeMin);
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMax, rangeMax);
        World.SetValue(id, SimComponents.Combat, SimComponents.Cooldown, cooldown);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorMelee, armorMelee);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorPierce, armorPierce);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorSiege, armorSiege);
        World.SetValue(id, SimComponents.Combat, SimComponents.CooldownLeft, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.Stance, stance);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        AccountPopulation(id, team, popCost);
        return id;
    }

    /// <summary>把单位的人口占用记入自身 POP 组件并累加玩家账本。</summary>
    private void AccountPopulation(long id, long team, long popCost)
    {
        if (popCost <= 0)
        {
            return;
        }
        World.Attach(id, SimComponents.Pop);
        World.SetValue(id, SimComponents.Pop, SimComponents.PopCost, popCost);
        PopulationSystem.Reserve(World, team, popCost);
    }

    private static long ToRangeCells(double tiles) =>
        (long)System.Math.Round(tiles, System.MidpointRounding.AwayFromZero);

    /// <summary>
    /// 按基础移速结算单位速度：绝对增量（StatSpeed）直接相加，比例增量（StatSpeedPercent）
    /// 以兵种基础移速为基准缩放，育种/步兵操练的「+10%」因此对快慢骑兵、轻重步兵都保真。
    /// </summary>
    private long UnitMoveSpeed(long team, long 兵种, UnitDef def, long target)
    {
        long civ = Civ(team);
        研究位图 research = PlayerResearch(team);
        long baseSpeed = Fixed.FromFloat(def.SpeedTilesPerTick);
        long absolute = TechCatalog.兵种属性ForTarget(
            civ, research, TechCatalog.StatSpeed, 0, target, 兵种);
        long percent = TechCatalog.兵种属性ForTarget(
            civ, research, TechCatalog.StatSpeedPercent, 0, target, 兵种);
        return baseSpeed + absolute + Fixed.Mul(baseSpeed, percent);
    }

    /// <summary>
    /// 升级科技完成后，把玩家现存该家族单位原地替换到最新等级：同步 UnitType 与 Combat 各列，
    /// 当前血量按新旧上限同比缩放并封顶，避免升级直接回满。建筑、国王与不属于任何家族的
    /// 单位（渔船/运输船/贸易船等）不参与替换；作战舰船已纳入家族，随科技升级。
    /// </summary>
    internal void ApplyUnitUpgrades(long team, 研究位图 researchMask)
    {
        ComponentStore combatStore = World.Store(SimComponents.Combat);
        if (combatStore.Count == 0)
        {
            return;
        }
        foreach (long id in World.Entities())
        {
            if (!World.IsAlive(id) || !combatStore.Has(id))
            {
                continue;
            }
            if (World.HasComponent(id, SimComponents.Building)
                || World.HasComponent(id, SimComponents.King))
            {
                continue;
            }
            if (World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            long currentType = World.GetValue(id, SimComponents.Combat, SimComponents.UnitType);
            if (UnitFamilies.FamilyOf(currentType) < 0)
            {
                continue;
            }
            long newType = UnitFamilies.ResolveUnit(researchMask, currentType);
            if (newType != currentType)
            {
                ReapplyUnitDef(id, newType, team);
            }
        }
    }

    /// <summary>
    /// 塔升级完成后把本队全部已完工箭塔重写到新等级：等级列、血量（按上限同比缩放）、
    /// 攻击/射程/冷却与驻军容量一并更新，等级与属性列随快照与校验和同步。
    /// </summary>
    internal void ApplyTowerUpgrades(long team, 研究位图 researchMask)
    {
        ComponentStore buildingStore = World.Store(SimComponents.Building);
        if (buildingStore.Count == 0)
        {
            return;
        }
        long level = TechCatalog.TowerLevelFor(researchMask);
        foreach (long id in World.Entities())
        {
            if (!World.IsAlive(id) || !buildingStore.Has(id))
            {
                continue;
            }
            if (World.GetValue(id, SimComponents.Building, SimComponents.BuildingType)
                != BuildingTypes.Tower)
            {
                continue;
            }
            if (World.GetValue(id, SimComponents.Team, SimComponents.TeamId) != team)
            {
                continue;
            }
            if (World.GetValue(id, SimComponents.Building, SimComponents.State)
                != 建筑系统.StateComplete)
            {
                continue;
            }
            重算箭塔属性(id, team, level);
        }
    }

    /// <summary>按塔等级与当前科技/文明加成重写单座箭塔；血量按新旧上限比例迁移并封顶。</summary>
    private void 重算箭塔属性(long id, long team, long level)
    {
        研究位图 research = PlayerResearch(team);
        long civ = Civ(team);
        long 目标 = TechCatalog.建筑效果对象(BuildingTypes.Tower);
        long oldMax = World.GetValue(id, SimComponents.Health, SimComponents.MaxHp);
        long oldHp = World.GetValue(id, SimComponents.Health, SimComponents.Hp);
        long newMax = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatMaxHp,
            BuildingTypes.TowerMaxHp(level), 目标);
        long newHp = oldMax > 0 ? oldHp * newMax / oldMax : newMax;
        newHp = System.Math.Clamp(newHp, 0, newMax);
        if (oldHp > 0 && newHp <= 0)
        {
            newHp = 1;
        }
        long damage = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatDamage,
            BuildingTypes.TowerAttackDamage(level), 目标);
        long rangeMax = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatRangeMax,
            BuildingTypes.TowerAttackRange(level), 目标);
        long cooldown = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatCooldown,
            BuildingTypes.TowerAttackCooldown(level), 目标);
        World.SetValue(id, SimComponents.Building, SimComponents.TowerLevel, level);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, newMax);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, newHp);
        if (World.HasComponent(id, SimComponents.Combat))
        {
            World.SetValue(id, SimComponents.Combat, SimComponents.Damage, damage);
            World.SetValue(id, SimComponents.Combat, SimComponents.RangeMax, rangeMax);
            World.SetValue(id, SimComponents.Combat, SimComponents.Cooldown, cooldown);
        }
        if (World.HasComponent(id, SimComponents.Garrison))
        {
            World.SetValue(
                id, SimComponents.Garrison, SimComponents.Capacity,
                BuildingTypes.TowerGarrisonCapacity(level));
            World.SetValue(id, SimComponents.Garrison, SimComponents.BaseDamage, damage);
            World.SetValue(id, SimComponents.Garrison, SimComponents.BaseCooldown, cooldown);
        }
    }

    /// <summary>按兵种定义与当前时代/科技/文明加成重写单位战斗列；血量按上限比例迁移。</summary>
    private void ReapplyUnitDef(long id, long unitType, long team)
    {
        UnitDef def = UnitDefs.Get(unitType);
        研究位图 research = PlayerResearch(team);
        long civ = Civ(team);
        long target = TechCatalog.兵种效果对象(unitType, def.ArmorClass);
        long oldMax = World.GetValue(id, SimComponents.Health, SimComponents.MaxHp);
        long oldHp = World.GetValue(id, SimComponents.Health, SimComponents.Hp);
        long newMax = TechCatalog.兵种属性ForTarget(
            civ, research, TechCatalog.StatMaxHp, def.MaxHp, target, unitType);
        long newHp = oldMax > 0 ? oldHp * newMax / oldMax : newMax;
        newHp = System.Math.Clamp(newHp, 0, newMax);
        if (oldHp > 0 && newHp <= 0)
        {
            newHp = 1;
        }
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, unitType);
        World.SetValue(id, SimComponents.Combat, SimComponents.AttackClass, def.AttackClass);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, def.ArmorClass);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, def.IsRanged ? 1 : 0);
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorMelee,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorMelee, def.ArmorMelee, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorPierce,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorPierce, def.ArmorPierce, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.ArmorSiege,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorSiege, def.ArmorSiege, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.Cooldown,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatCooldown, def.Cooldown, target, unitType));
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.Damage,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatDamage, def.AttackDamage, target, unitType));
        long rangeMin = ToRangeCells(def.MinRangeTiles);
        long rangeMax = TechCatalog.兵种属性ForTarget(
            civ, research, TechCatalog.StatRangeMax, ToRangeCells(def.MaxRangeTiles), target, unitType);
        if (rangeMax < rangeMin)
        {
            rangeMax = rangeMin;
        }
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMin, rangeMin);
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMax, rangeMax);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, newMax);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, newHp);
        if (World.HasComponent(id, SimComponents.Move))
        {
            World.SetValue(id, SimComponents.Move, SimComponents.Speed, UnitMoveSpeed(team, unitType, def, target));
        }
        if (UnitDefs.IsRam(unitType))
        {
            RamGarrisonSystem.RefreshAfterUpgrade(World, id, unitType);
        }
    }

    public long SpawnResourceNode(int cellX, int cellY, long nodeType, long amount, long subtype = ResourceSubtype.None)
    {
        EnsureInventoryInitialized();
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.ResourceNode);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.ResourceNode, SimComponents.NodeType, nodeType);
        World.SetValue(id, SimComponents.ResourceNode, SimComponents.Subtype, subtype);
        World.SetValue(id, SimComponents.ResourceNode, SimComponents.Remaining, amount);
        return id;
    }

    /// <summary>
    /// 生成一只中立（gaia）野生动物：带血量、位置与移动能力，可被玩家显式攻击或被村民驱赶。
    /// 羊、鹿不挂 Combat 因此不会反击；野猪挂 Combat 但初始为禁止还击，受击激怒后才反击追击。
    /// 死亡后由 <see cref="HuntingSystem"/> 转为食物尸体。
    /// </summary>
    public long SpawnHuntingAnimal(int cellX, int cellY, long species)
    {
        if (!AnimalSpecies.IsValid(species))
        {
            return -1;
        }
        long hp = AnimalSpecies.MaxHp(species);
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Health);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.HuntingAnimal);
        World.Attach(id, SimComponents.Beast);
        World.Attach(id, SimComponents.Footprint);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        World.SetValue(
            id,
            SimComponents.Move,
            SimComponents.Speed,
            Fixed.FromFloat(AnimalSpecies.SpeedTilesPerTick(species)));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, hp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, hp);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, GaiaTeam);
        World.SetValue(id, SimComponents.HuntingAnimal, SimComponents.Species, species);
        World.SetValue(id, SimComponents.HuntingAnimal, SimComponents.Meat, AnimalSpecies.Meat(species));
        World.SetValue(id, SimComponents.Beast, SimComponents.HerdOwner, 0);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastRoused, 0);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastLure, -1);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastHomeX, cellX);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastHomeY, cellY);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastFleeTicks, 0);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastLastHp, hp);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastThreatX, cellX);
        World.SetValue(id, SimComponents.Beast, SimComponents.BeastThreatY, cellY);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        if (AnimalSpecies.IsAggressive(species))
        {
            World.Attach(id, SimComponents.Combat);
            World.SetValue(id, SimComponents.Combat, SimComponents.Damage, AnimalSpecies.AttackDamage(species));
            World.SetValue(id, SimComponents.Combat, SimComponents.Cooldown, AnimalSpecies.AttackCooldown(species));
            World.SetValue(id, SimComponents.Combat, SimComponents.CooldownLeft, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.RangeMin, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.RangeMax, 1);
            World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.AttackClass, UnitAttackClass.Melee);
            World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.Infantry);
            World.SetValue(id, SimComponents.Combat, SimComponents.ArmorMelee, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.ArmorPierce, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.ArmorSiege, 0);
            World.SetValue(id, SimComponents.Combat, SimComponents.Stance, CombatStance.NoAttack);
            World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, UnitDefs.Swordsman);
        }
        return id;
    }

    public long SpawnDropSite(int cellX, int cellY, long acceptMask)
    {
        EnsureInventoryInitialized();
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.DropSite);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.DropSite, SimComponents.AcceptMask, acceptMask);
        return id;
    }

    public long 生成村民(
        int cellX,
        int cellY,
        long team,
        double speedTilesPerTick,
        long carryCapacity,
        double gatherRatePerTick,
        long popCost = 0)
    {
        long id = 生成采集单位(
            cellX, cellY, team, speedTilesPerTick, carryCapacity, gatherRatePerTick, popCost,
            TechCatalog.TargetVillager);
        if (id >= 0)
        {
            装配村民防御(id, team);
        }
        return id;
    }

    /// <summary>
    /// 采集型陆地单位通用生成：位置、移动、阵营、采集与占地，携带量与采集速率按村民科技结算。
    /// 村民在此基础上补生命与护甲；渔船复用它但只走渔船采集口径，不继承村民防御。
    /// </summary>
    private long 生成采集单位(
        int cellX,
        int cellY,
        long team,
        double speedTilesPerTick,
        long carryCapacity,
        double gatherRatePerTick,
        long popCost,
        long 采集效果对象)
    {
        if (!PopulationSystem.CanSpawn(World, team, popCost))
        {
            return -1;
        }
        EnsureInventoryInitialized();
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Gather);
        World.Attach(id, SimComponents.Footprint);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        World.SetValue(
            id,
            SimComponents.Move,
            SimComponents.Speed,
            Fixed.Add(
                Fixed.FromFloat(speedTilesPerTick),
                TechCatalog.EffectiveStat(
                    Civ(team), PlayerResearch(team),
                    TechCatalog.StatSpeed, 0, TechCatalog.TargetVillager)));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.Gather, SimComponents.GatherState, GatherSystem.GatherStateIdle);
        World.SetValue(id, SimComponents.Gather, SimComponents.NodeEntity, -1);
        World.SetValue(id, SimComponents.Gather, SimComponents.DropEntity, -1);
        World.SetValue(
            id,
            SimComponents.Gather,
            SimComponents.Rate,
            Fixed.FromFloat(gatherRatePerTick));
        long 采集文明 = Civ(team);
        研究位图 采集研究 = PlayerResearch(team);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            long 加成 = TechCatalog.有效采集速率加成(
                采集文明, 采集研究, 资源种类, 采集效果对象);
            if (加成 != 0)
            {
                World.SetValue(
                    id,
                    SimComponents.Gather,
                    SimComponents.采集速率加成列名[(int)资源种类],
                    加成);
            }
        }
        World.SetValue(id, SimComponents.Gather, SimComponents.CarryType, 0);
        World.SetValue(id, SimComponents.Gather, SimComponents.CarryAmount, 0);
        World.SetValue(
            id,
            SimComponents.Gather,
            SimComponents.CarryCapacity,
            carryCapacity + TechCatalog.EffectiveStat(
                Civ(team), PlayerResearch(team),
                TechCatalog.StatCarryCapacity, 0, TechCatalog.TargetVillager));
        World.SetValue(id, SimComponents.Gather, SimComponents.Progress, 0);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        AccountPopulation(id, team, popCost);
        return id;
    }

    /// <summary>
    /// 给村民挂生命与护甲：可被索敌、受伤、死亡并走既有死亡清理与人口结算。
    /// 战斗组件只承载护甲与受击身份（无攻击力、禁止还击），不参与自主索敌。
    /// </summary>
    private void 装配村民防御(long id, long team)
    {
        long civ = Civ(team);
        研究位图 research = PlayerResearch(team);
        long target = TechCatalog.TargetVillager;
        long maxHp = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatMaxHp, UnitDefs.村民基础最大生命, target);
        World.Attach(id, SimComponents.Health);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, maxHp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, maxHp);
        World.Attach(id, SimComponents.Combat);
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, UnitDefs.Villager);
        World.SetValue(id, SimComponents.Combat, SimComponents.AttackClass, UnitAttackClass.Melee);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.村民);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMin, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.RangeMax, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.Cooldown, 1);
        World.SetValue(id, SimComponents.Combat, SimComponents.CooldownLeft, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.Damage, 0);
        World.SetValue(id, SimComponents.Combat, SimComponents.Stance, CombatStance.NoAttack);
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorMelee,
            TechCatalog.EffectiveStat(civ, research, TechCatalog.StatArmorMelee, 0, target));
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorPierce,
            TechCatalog.EffectiveStat(civ, research, TechCatalog.StatArmorPierce, 0, target));
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorSiege,
            TechCatalog.EffectiveStat(civ, research, TechCatalog.StatArmorSiege, 0, target));
    }

    /// <summary>陆地/水面通行域标记；未挂域组件的实体一律按陆地处理。</summary>
    private void AttachDomain(long id, long domain)
    {
        World.Attach(id, SimComponents.Domain);
        World.SetValue(id, SimComponents.Domain, SimComponents.DomainId, domain);
    }

    /// <summary>渔船：水面移动，对鱼群资源节点采集食物并返回码头投放。</summary>
    public long SpawnFishingShip(
        int cellX,
        int cellY,
        long team,
        double speedTilesPerTick = 0.10,
        long carryCapacity = 10,
        double gatherRatePerTick = 0.45,
        long popCost = 1)
    {
        long id = 生成采集单位(
            cellX, cellY, team, speedTilesPerTick, carryCapacity, gatherRatePerTick, popCost,
            TechCatalog.TargetFishingShip);
        if (id >= 0)
        {
            AttachDomain(id, MovementDomain.Water);
            // 渔船采集只吃刺网等渔船专属科技，不继承村民经济科技；移速仍吃船只通用科技。
            研究位图 research = PlayerResearch(team);
            long civ = Civ(team);
            World.SetValue(
                id, SimComponents.Move, SimComponents.Speed,
                Fixed.Add(
                    Fixed.FromFloat(speedTilesPerTick),
                    TechCatalog.EffectiveStat(
                        civ, research, TechCatalog.StatSpeed, 0, TechCatalog.TargetFishingShip)));
        }
        return id;
    }

    /// <summary>
    /// 水上作战单位通用生成：按舰种从 <see cref="UnitDefs"/> 取当前档位数值，再挂水面通行域。
    /// 所有作战舰统一走此入口，保证护甲类、舰种编号与升级档位一致。
    /// </summary>
    private long SpawnCombatShip(
        int cellX, int cellY, long team, long unitType, long popCost)
    {
        UnitDef def = UnitDefs.Get(unitType);
        long target = TechCatalog.兵种效果对象(unitType, def.ArmorClass);
        long id = SpawnUnitCore(
            cellX, cellY, team, def.MaxHp, def.AttackDamage,
            def.MinRangeTiles, def.MaxRangeTiles, def.SpeedTilesPerTick,
            CombatStance.Aggressive, popCost, target, unitType);
        if (id < 0)
        {
            return -1;
        }
        AttachDomain(id, MovementDomain.Water);
        研究位图 research = PlayerResearch(team);
        long civ = Civ(team);
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, unitType);
        World.SetValue(id, SimComponents.Combat, SimComponents.AttackClass, def.AttackClass);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.Ship);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, def.IsRanged ? 1 : 0);
        World.SetValue(
            id, SimComponents.Combat, SimComponents.Cooldown,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatCooldown, def.Cooldown, target, unitType));
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorMelee,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorMelee, def.ArmorMelee, target, unitType));
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorPierce,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorPierce, def.ArmorPierce, target, unitType));
        World.SetValue(
            id, SimComponents.Combat, SimComponents.ArmorSiege,
            TechCatalog.兵种属性ForTarget(civ, research, TechCatalog.StatArmorSiege, def.ArmorSiege, target, unitType));
        World.SetValue(
            id, SimComponents.Move, SimComponents.Speed,
            UnitMoveSpeed(team, unitType, def, target));
        return id;
    }

    /// <summary>桨帆船：远程对射舰，出生时按玩家研究位图解析到当前档位。</summary>
    public long SpawnWarship(
        int cellX, int cellY, long team, long popCost = 1) =>
        SpawnCombatShip(
            cellX, cellY, team,
            UnitFamilies.ResolveUnit(PlayerResearch(team), UnitDefs.Warship), popCost);

    /// <summary>火船：短射程、高近战伤害，借船体护甲类克制获得对舰附加伤害。</summary>
    public long SpawnFireShip(
        int cellX, int cellY, long team, long popCost = 1) =>
        SpawnCombatShip(
            cellX, cellY, team,
            UnitFamilies.ResolveUnit(PlayerResearch(team), UnitDefs.FireShip), popCost);

    /// <summary>爆破筏：近身接敌后自爆，对周边船只造成一次性范围伤害并自我销毁。</summary>
    public long SpawnDemolitionShip(
        int cellX, int cellY, long team, long popCost = 1) =>
        SpawnCombatShip(
            cellX, cellY, team,
            UnitFamilies.ResolveUnit(PlayerResearch(team), UnitDefs.DemolitionShip), popCost);

    /// <summary>炮船：水面炮击单位，复用战船的远程战斗体系，挂水面通行域。</summary>
    public long SpawnCannonGalleon(
        int cellX, int cellY, long team, long popCost = 1)
    {
        long id = SpawnUnit(
            cellX, cellY, team, UnitDefs.CannonGalleon,
            CombatStance.Aggressive, popCost);
        if (id >= 0)
        {
            AttachDomain(id, MovementDomain.Water);
            World.SetValue(
                id, SimComponents.Move, SimComponents.Speed,
                Fixed.Add(
                    Fixed.FromFloat(UnitDefs.Get(UnitDefs.CannonGalleon).SpeedTilesPerTick),
                    TechCatalog.EffectiveStat(
                        Civ(team), PlayerResearch(team), TechCatalog.StatSpeed, 0, TechCatalog.TargetShip)));
        }
        return id;
    }

    /// <summary>
    /// 运输船：水面移动、无攻击能力，带乘员容量。陆地单位经装载指令上船后随船移动，
    /// 靠岸或临码头时再卸载；被击沉时船上乘员一并损失。
    /// </summary>
    public long SpawnTransportShip(
        int cellX,
        int cellY,
        long team,
        long capacity = TransportSystem.DefaultCapacity,
        long maxHp = 120,
        double speedTilesPerTick = 0.12,
        long popCost = 1)
    {
        if (!PopulationSystem.CanSpawn(World, team, popCost))
        {
            return -1;
        }
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Health);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Footprint);
        World.Attach(id, SimComponents.Transport);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        World.SetValue(id, SimComponents.Move, SimComponents.Speed, Fixed.FromFloat(speedTilesPerTick));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, maxHp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, maxHp);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        World.SetValue(id, SimComponents.Transport, SimComponents.Count, 0);
        World.SetValue(id, SimComponents.Transport, SimComponents.Capacity, capacity);
        AttachDomain(id, MovementDomain.Water);
        World.SetValue(
            id, SimComponents.Move, SimComponents.Speed,
            Fixed.Add(
                Fixed.FromFloat(speedTilesPerTick),
                TechCatalog.EffectiveStat(
                    Civ(team), PlayerResearch(team), TechCatalog.StatSpeed, 0, TechCatalog.TargetShip)));
        AccountPopulation(id, team, popCost);
        return id;
    }

    /// <summary>放置并完工一座码头（临水校验在 <see cref="建筑系统.CanPlace"/>）。</summary>
    public long SpawnDock(int cellX, int cellY, long team)
    {
        long id = 建筑系统.Place(World, Grid, Terrain, BuildingTypes.Dock, cellX, cellY, team);
        if (id >= 0)
        {
            建筑系统.Complete(World, id);
        }
        return id;
    }

    /// <summary>陆路贸易车：无战斗能力，靠市场路线指令往返产金，由市场生产队列产出。</summary>
    public long SpawnTradeCart(int cellX, int cellY, long team, long popCost = 0) =>
        SpawnTradeUnit(
            cellX, cellY, team, TradeSystem.CartSpeedTilesPerTick, MovementDomain.Land, popCost);

    /// <summary>贸易船：无战斗能力，挂水面通行域，靠两座码头的路线指令往返产金。</summary>
    public long SpawnTradeShip(int cellX, int cellY, long team, long popCost = 1) =>
        SpawnTradeUnit(
            cellX, cellY, team, TradeSystem.ShipSpeedTilesPerTick, MovementDomain.Water, popCost);

    private long SpawnTradeUnit(
        int cellX, int cellY, long team, double speedTilesPerTick, long domain, long popCost)
    {
        if (!PopulationSystem.CanSpawn(World, team, popCost))
        {
            return -1;
        }
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Footprint);
        World.Attach(id, SimComponents.Trade);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        World.SetValue(id, SimComponents.Move, SimComponents.Speed, Fixed.FromFloat(speedTilesPerTick));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        World.SetValue(id, SimComponents.Trade, SimComponents.TradeHome, -1);
        World.SetValue(id, SimComponents.Trade, SimComponents.TradeTarget, -1);
        if (domain == MovementDomain.Water)
        {
            AttachDomain(id, MovementDomain.Water);
            World.SetValue(
                id, SimComponents.Move, SimComponents.Speed,
                Fixed.Add(
                    Fixed.FromFloat(speedTilesPerTick),
                    TechCatalog.EffectiveStat(
                        Civ(team), PlayerResearch(team), TechCatalog.StatSpeed, 0, TechCatalog.TargetShip)));
        }
        AccountPopulation(id, team, popCost);
        return id;
    }

    /// <summary>生成国王：独立战斗身份，不进入训练入口，也不吃文明与科技加成。</summary>
    public long SpawnKing(
        int cellX,
        int cellY,
        long team,
        long maxHp,
        long damage,
        double rangeMinTiles,
        double rangeMaxTiles,
        double speedTilesPerTick,
        long popCost = 0)
    {
        long id = SpawnUnitCore(
            cellX,
            cellY,
            team,
            maxHp,
            damage,
            rangeMinTiles,
            rangeMaxTiles,
            speedTilesPerTick,
            CombatStance.Aggressive,
            popCost,
            TechCatalog.TargetAll,
            -1,
            叠加科技: false);
        if (id < 0)
        {
            return -1;
        }
        bool ranged = World.GetValue(id, SimComponents.Combat, SimComponents.RangeMax) > 1;
        World.SetValue(id, SimComponents.Combat, SimComponents.UnitType, UnitDefs.Swordsman);
        World.SetValue(
            id,
            SimComponents.Combat,
            SimComponents.AttackClass,
            ranged ? UnitAttackClass.Pierce : UnitAttackClass.Melee);
        World.SetValue(id, SimComponents.Combat, SimComponents.ArmorClass, UnitArmorClass.Infantry);
        World.SetValue(id, SimComponents.Combat, SimComponents.IsRanged, ranged ? 1 : 0);
        World.Attach(id, SimComponents.King);
        if (Match != null && team >= 0 && team < Match.PlayerCount)
        {
            Match.Player(team).HadKing = true;
        }
        return id;
    }

    public long SpawnBuilding(int cellX, int cellY, long team, long maxHp)
    {
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Health);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Building);
        World.Attach(id, SimComponents.Footprint);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, maxHp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, maxHp);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        World.SetValue(id, SimComponents.Building, SimComponents.BuildingType, BuildingTypes.None);
        World.SetValue(id, SimComponents.Building, SimComponents.SizeWidth, 1);
        World.SetValue(id, SimComponents.Building, SimComponents.SizeHeight, 1);
        World.SetValue(id, SimComponents.Building, SimComponents.Progress, 1);
        World.SetValue(id, SimComponents.Building, SimComponents.MaxProgress, 1);
        World.SetValue(id, SimComponents.Building, SimComponents.State, 建筑系统.StateComplete);
        return id;
    }

    public long SpawnWonder(int cellX, int cellY, long team, long maxHp)
    {
        long id = SpawnBuilding(cellX, cellY, team, maxHp);
        World.Attach(id, SimComponents.Wonder);
        World.SetValue(id, SimComponents.Wonder, SimComponents.Complete, 0);
        return id;
    }

    public long SpawnRelic(int cellX, int cellY)
    {
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Relic);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Relic, SimComponents.HolderTeam, -1);
        World.SetValue(id, SimComponents.Relic, SimComponents.Carrier, -1);
        World.SetValue(id, SimComponents.Relic, SimComponents.StoredIn, -1);
        World.SetValue(id, SimComponents.Relic, SimComponents.SpawnX, Fixed.FromInt(cellX));
        World.SetValue(id, SimComponents.Relic, SimComponents.SpawnY, Fixed.FromInt(cellY));
        return id;
    }

    public long SpawnMonk(
        int cellX,
        int cellY,
        long team,
        long maxHp,
        double speedTilesPerTick,
        long healRate,
        long convertRate,
        long convertRequired,
        double rangeTiles,
        long conversionResistance,
        long popCost = 0)
    {
        if (!PopulationSystem.CanSpawn(World, team, popCost))
        {
            return -1;
        }
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Velocity);
        World.Attach(id, SimComponents.Move);
        World.Attach(id, SimComponents.Health);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.Monk);
        World.Attach(id, SimComponents.Footprint);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Velocity, SimComponents.X, 0);
        World.SetValue(id, SimComponents.Velocity, SimComponents.Y, 0);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetX, cellX);
        World.SetValue(id, SimComponents.Move, SimComponents.TargetY, cellY);
        研究位图 research = PlayerResearch(team);
        long civ = Civ(team);
        long effectiveMaxHp = TechCatalog.EffectiveStat(
            civ, research, TechCatalog.StatMaxHp, maxHp, TechCatalog.TargetMonk);
        World.SetValue(
            id,
            SimComponents.Move,
            SimComponents.Speed,
            Fixed.Add(
                Fixed.FromFloat(speedTilesPerTick),
                TechCatalog.EffectiveStat(
                    civ, research, TechCatalog.StatSpeed, 0, TechCatalog.TargetMonk)));
        World.SetValue(id, SimComponents.Move, SimComponents.Active, 0);
        World.SetValue(id, SimComponents.Health, SimComponents.Hp, effectiveMaxHp);
        World.SetValue(id, SimComponents.Health, SimComponents.MaxHp, effectiveMaxHp);
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        long rangeFixed = Fixed.FromFloat(rangeTiles);
        World.SetValue(id, SimComponents.Monk, SimComponents.State, MonkSystem.StateIdle);
        World.SetValue(id, SimComponents.Monk, SimComponents.TargetEntity, -1);
        World.SetValue(id, SimComponents.Monk, SimComponents.ConvertProgress, 0);
        World.SetValue(
            id,
            SimComponents.Monk,
            SimComponents.ConvertRate,
            TechCatalog.EffectiveStat(
                civ, research, TechCatalog.StatConvertRate, convertRate, TechCatalog.TargetMonk));
        World.SetValue(id, SimComponents.Monk, SimComponents.ConvertRequired, convertRequired);
        World.SetValue(
            id,
            SimComponents.Monk,
            SimComponents.HealRate,
            TechCatalog.EffectiveStat(
                civ, research, TechCatalog.StatHealRate, healRate, TechCatalog.TargetMonk));
        World.SetValue(
            id,
            SimComponents.Monk,
            SimComponents.ConversionResistance,
            TechCatalog.EffectiveStat(
                civ, research, TechCatalog.StatConversionResistance,
                conversionResistance, TechCatalog.TargetMonk));
        World.SetValue(id, SimComponents.Monk, SimComponents.RangeSq, Fixed.Mul(rangeFixed, rangeFixed));
        World.SetValue(
            id,
            SimComponents.Monk,
            SimComponents.招降射程,
            TechCatalog.EffectiveStat(
                civ, research, TechCatalog.属性招降射程, rangeFixed, TechCatalog.TargetMonk));
        World.SetValue(id, SimComponents.Monk, SimComponents.LastHp, effectiveMaxHp);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintWidth, 1);
        World.SetValue(id, SimComponents.Footprint, SimComponents.FootprintHeight, 1);
        AccountPopulation(id, team, popCost);
        return id;
    }

    public long SpawnRelicSlot(int cellX, int cellY, long team, long goldRate, long goldPeriod)
    {
        EnsureInventoryInitialized();
        long id = World.Spawn();
        World.Attach(id, SimComponents.Position);
        World.Attach(id, SimComponents.Team);
        World.Attach(id, SimComponents.RelicSlot);
        World.SetValue(id, SimComponents.Position, SimComponents.X, Fixed.Add(Fixed.FromInt(cellX), Fixed.Half));
        World.SetValue(id, SimComponents.Position, SimComponents.Y, Fixed.Add(Fixed.FromInt(cellY), Fixed.Half));
        World.SetValue(id, SimComponents.Team, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.RelicSlot, SimComponents.TeamId, team);
        World.SetValue(id, SimComponents.RelicSlot, SimComponents.GoldRate, goldRate);
        World.SetValue(id, SimComponents.RelicSlot, SimComponents.GoldPeriod, goldPeriod);
        World.SetValue(id, SimComponents.RelicSlot, SimComponents.GoldProgress, 0);
        return id;
    }

    /// <summary>直接落成一座完工建筑，跳过施工。供测试与演示搭建生产建筑。</summary>
    public long SpawnCompletedBuilding(int cellX, int cellY, long team, long type)
    {
        long id = 建筑系统.Place(World, Grid, Terrain, type, cellX, cellY, team);
        if (id < 0)
        {
            return -1;
        }
        建筑系统.Complete(World, id);
        return id;
    }
}
