namespace AOE2Framework;

/// <summary>
/// 查询职责的纯变换集合：把模拟/快照的只读数据投影成表现层可直接消费的字典数组。
/// 全部为无状态静态方法，不触碰会话字段，便于单独测试与复用。
/// </summary>
internal static class GameQueries
{
    /// <summary>
    /// 只读科技树数据：按科技 id 顺序给出名称、时代、前置建筑、造价、研发 tick
    /// 与本文明是否可用，供表现层渲染，不触及对局状态。
    /// </summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> TechTree(long civ, bool 全科技 = false)
    {
        var entries = new System.Collections.Generic.List<Godot.Collections.Dictionary>();
        for (long techId = 0; techId < AoeSim.TechCatalog.TechCount; techId++)
        {
            if (AoeSim.TechCatalog.是否全局禁用(techId))
            {
                continue;
            }
            long requiredAge = AoeSim.TechCatalog.RequiredAge(techId);
            long requiredBuilding = AoeSim.TechCatalog.RequiredBuilding(techId);
            long prerequisite = AoeSim.TechCatalog.PrerequisiteTech(techId);
            entries.Add(new Godot.Collections.Dictionary
            {
                { "id", techId },
                { "name", AoeSim.TechCatalog.TechName(techId) },
                { "description", AoeSim.TechCatalog.TechDescription(techId) },
                { "required_age", requiredAge },
                { "required_age_name", AoeSim.TechCatalog.AgeName(requiredAge) },
                { "required_building", requiredBuilding },
                { "required_building_name", AoeSim.BuildingTypes.DisplayName(requiredBuilding) },
                { "prerequisite_tech", prerequisite },
                { "prerequisite_tech_name", prerequisite >= 0 ? AoeSim.TechCatalog.TechName(prerequisite) : "" },
                { "food", AoeSim.TechCatalog.TechFoodCostOf(techId) },
                { "gold", AoeSim.TechCatalog.TechGoldCostOf(techId) },
                { "research_ticks", AoeSim.TechCatalog.TechResearchTicksFor(techId) },
                { "available", AoeSim.TechCatalog.IsAvailable(civ, techId, 全科技) },
                { "civ_unique", AoeSim.TechCatalog.IsCivUnique(techId) },
                { "required_civ", AoeSim.TechCatalog.RequiredCiv(techId) },
                { "required_civ_name", AoeSim.TechCatalog.RequiredCivName(techId) },
            });
        }
        // 科技树界面按「时代 → 建筑」顺序连续分组，先稳定排序，避免相邻同组被拆成多列。
        entries.Sort((left, right) =>
        {
            int byAge = ((long)left["required_age"]).CompareTo((long)right["required_age"]);
            if (byAge != 0)
            {
                return byAge;
            }
            int byBuilding = ((long)left["required_building"]).CompareTo((long)right["required_building"]);
            return byBuilding != 0 ? byBuilding : ((long)left["id"]).CompareTo((long)right["id"]);
        });
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (Godot.Collections.Dictionary entry in entries)
        {
            result.Add(entry);
        }
        return result;
    }

    /// <summary>玩家可选文明列表（不含内部通用基础文明）：id 与名称，供大厅、对局设置、科技树下拉。</summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> 可选文明列表()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (long civ in AoeSim.CivilizationCatalog.可选文明编号列表)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", civ },
                { "name", AoeSim.CivilizationCatalog.Name(civ) },
            });
        }
        return result;
    }

    /// <summary>
    /// 文明百科只读数据：按玩家可选文明池顺序给出名称、独特单位、文明加成、禁用科技与
    /// 独特科技，供场外「历史 / 文明百科」页浏览。通用基础文明与全局禁用科技不展示。
    /// 数据全部来自 CivilizationCatalog / TechCatalog / UnitDefs，表现层不再手抄文明元数据。
    /// </summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> Civilizations()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (long civ in AoeSim.CivilizationCatalog.可选文明编号列表)
        {
            AoeSim.CivilizationDef def = AoeSim.CivilizationCatalog.Get(civ);
            var bonuses = new Godot.Collections.Array<Godot.Collections.Dictionary>();
            foreach (AoeSim.CivilizationBonus bonus in AoeSim.CivilizationCatalog.Bonuses(civ))
            {
                long displayAmount = bonus.Stat == AoeSim.TechCatalog.StatTrainingSpeed
                    ? bonus.Amount * 100 / AoeSim.Fixed.Scale
                    : bonus.Amount;
                bonuses.Add(new Godot.Collections.Dictionary
                {
                    { "stat", bonus.Stat },
                    { "target", bonus.Target },
                    { "target_name", AoeSim.TechCatalog.效果对象名称(bonus.Target) },
                    { "name", StatName(bonus.Stat) },
                    { "amount", displayAmount },
                });
            }
            var disabledTechs = new Godot.Collections.Array<string>();
            var uniqueTechs = new Godot.Collections.Array<string>();
            for (long techId = 0; techId < AoeSim.TechCatalog.TechCount; techId++)
            {
                if (AoeSim.TechCatalog.是否全局禁用(techId))
                {
                    continue;
                }
                if (def.DisabledTechMask.含(techId))
                {
                    disabledTechs.Add(AoeSim.TechCatalog.TechName(techId));
                }
                if (AoeSim.TechCatalog.RequiredCiv(techId) == civ)
                {
                    uniqueTechs.Add(AoeSim.TechCatalog.TechName(techId));
                }
            }
            bool hasUniqueUnit = def.UniqueUnit >= 0;
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", civ },
                { "name", def.Name },
                { "has_unique_unit", hasUniqueUnit },
                { "unique_unit_name", hasUniqueUnit ? AoeSim.UnitDefs.DisplayName(def.UniqueUnit) : "" },
                { "bonuses", bonuses },
                { "team_bonus", def.TeamBonus },
                { "team_bonus_implemented", def.TeamBonusImplemented },
                { "history", def.History },
                { "has_history", !string.IsNullOrEmpty(def.History) },
                { "disabled_techs", disabledTechs },
                { "unique_techs", uniqueTechs },
            });
        }
        return result;
    }

    private static string StatName(long stat) => stat switch
    {
        AoeSim.TechCatalog.StatMaxHp => "最大生命",
        AoeSim.TechCatalog.StatDamage => "攻击力",
        AoeSim.TechCatalog.StatRangeMax => "射程",
        AoeSim.TechCatalog.StatCooldown => "攻击间隔",
        AoeSim.TechCatalog.StatArmorMelee => "近战护甲",
        AoeSim.TechCatalog.StatArmorPierce => "远程护甲",
        AoeSim.TechCatalog.StatArmorSiege => "攻城护甲",
        AoeSim.TechCatalog.StatSpeed => "移动速度",
        AoeSim.TechCatalog.StatTrainingSpeed => "训练速度(%)",
        AoeSim.TechCatalog.属性训练速度百分比 => "训练速度(%)",
        AoeSim.CivilizationCatalog.StatCostPercent => "造价(%)",
        _ => "",
    };

    public static Godot.Collections.Array<Godot.Collections.Dictionary> PlayerStates(
        AoeSim.SnapshotFrame? frame, string[]? 玩家名称, long[]? 玩家文明)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (frame == null)
        {
            return result;
        }
        // 按队伍统计「计入升时代」的上一时代已完工建筑数，供升时代按钮置灰与缺建筑提示。
        var 计入建筑数 = new System.Collections.Generic.Dictionary<long, long[]>();
        foreach (AoeSim.EntitySnapshot 实体 in frame.Entities)
        {
            if (实体.Kind != AoeSim.EntityKind.Building
                || 实体.BuildingState != AoeSim.建筑系统.StateComplete
                || !AoeSim.BuildingTypes.是否计入升时代建筑(实体.BuildingType))
            {
                continue;
            }
            if (!计入建筑数.TryGetValue(实体.Team, out long[]? 分时代))
            {
                分时代 = new long[AoeSim.TechCatalog.MaxAge + 1];
                计入建筑数[实体.Team] = 分时代;
            }
            分时代[AoeSim.BuildingTypes.AgeOf(实体.BuildingType)] += 1;
        }
        foreach (AoeSim.PlayerSnapshot player in frame.Players)
        {
            long 玩家编号 = player.Team;
            string 名称 = 玩家名称 != null
                && 玩家编号 >= 0 && 玩家编号 < 玩家名称.Length
                && !string.IsNullOrEmpty(玩家名称[玩家编号])
                ? 玩家名称[玩家编号]
                : $"玩家 {玩家编号 + 1}";
            long 文明 = 玩家文明 != null && 玩家编号 >= 0 && 玩家编号 < 玩家文明.Length
                ? 玩家文明[玩家编号]
                : AoeSim.CivilizationCatalog.Generic;
            long[] 本队建筑数 = 计入建筑数.TryGetValue(玩家编号, out long[]? 分桶)
                ? 分桶
                : new long[AoeSim.TechCatalog.MaxAge + 1];
            var 建筑数数组 = new Godot.Collections.Array<long>();
            foreach (long 数量 in 本队建筑数)
            {
                建筑数数组.Add(数量);
            }
            result.Add(new Godot.Collections.Dictionary
            {
                { "team", player.Team },
                { "name", 名称 },
                { "civ", 文明 },
                { "civ_name", AoeSim.CivilizationCatalog.Name(文明) },
                { "defeated", player.Defeated },
                { "winner", player.Winner },
                { "score", player.Score },
                { "participants", player.Participants },
                { "age", player.Age },
                { "research", player.Research },
                { "research_high", player.ResearchHigh },
                { "research_kind", player.ResearchKind },
                { "research_target", player.ResearchTarget },
                { "research_progress", player.ResearchProgress },
                { "research_max_progress", player.ResearchMaxProgress },
                { "计入升时代建筑数", 建筑数数组 },
                { "wood", player.Wood },
                { "food", player.Food },
                { "gold", player.Gold },
                { "stone", player.Stone },
                { "market_wood", player.MarketWood },
                { "market_food", player.MarketFood },
                { "market_gold", player.MarketGold },
                { "market_stone", player.MarketStone },
                { "population_used", player.PopulationUsed },
                { "population_cap", player.PopulationCap },
                { "population_cap_max", player.PopulationCapMax },
                { "kills", player.Kills },
                { "losses", player.Losses },
                { "gathered", player.Gathered },
                { "score_military", player.ScoreMilitary },
                { "score_economy", player.ScoreEconomy },
                { "score_tech", player.ScoreTech },
                { "wonder_hold", player.WonderHold },
                { "relic_hold", player.RelicHold },
                { "king_alive", player.KingAlive },
                { "had_king", player.HadKing },
                { "wood_gatherers", player.WoodGatherers },
                { "food_gatherers", player.FoodGatherers },
                { "gold_gatherers", player.GoldGatherers },
                { "stone_gatherers", player.StoneGatherers },
                { "wood_gather_rate", player.WoodGatherRate },
                { "food_gather_rate", player.FoodGatherRate },
                { "gold_gather_rate", player.GoldGatherRate },
                { "stone_gather_rate", player.StoneGatherRate },
            });
        }
        return result;
    }

    /// <summary>本局胜利规则与阈值，供目标面板展示胜利条件与实时进度。</summary>
    public static Godot.Collections.Dictionary MatchRules(AoeSim.SnapshotFrame? frame)
    {
        var result = new Godot.Collections.Dictionary();
        if (frame == null)
        {
            return result;
        }
        result["rule_mask"] = frame.RuleMask;
        result["wonder_hold_ticks"] = frame.WonderHoldTicks;
        result["relic_hold_ticks"] = frame.RelicHoldTicks;
        result["score_tick_limit"] = frame.ScoreTickLimit;
        result["tick"] = frame.Tick;
        result["winner_team"] = frame.WinnerTeam;
        return result;
    }

    /// <summary>分数曲线：由服务器按固定间隔采样，随快照下发；每项为 {tick, scores, scores_military, scores_economy, scores_tech}。</summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> ScoreTimeline(
        AoeSim.SnapshotFrame? frame)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (frame == null || !frame.HasHistory)
        {
            return result;
        }
        for (int index = 0; index < frame.HistoryTicks.Length; index++)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "tick", frame.HistoryTicks[index] },
                { "scores", 转数组(frame.HistoryScores, index) },
                { "scores_military", 转数组(frame.军事分数历史, index) },
                { "scores_economy", 转数组(frame.经济分数历史, index) },
                { "scores_tech", 转数组(frame.科技分数历史, index) },
            });
        }
        return result;
    }

    private static Godot.Collections.Array<long> 转数组(long[][] 曲线数组, int 下标)
    {
        var 数值 = new Godot.Collections.Array<long>();
        if (下标 < 曲线数组.Length)
        {
            foreach (long value in 曲线数组[下标])
            {
                数值.Add(value);
            }
        }
        return 数值;
    }

    public static Godot.Collections.Array<Godot.Collections.Dictionary> BuildingOptions()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        for (long type = AoeSim.BuildingTypes.TownCenter; type <= AoeSim.BuildingTypes.MaxKnown; type++)
        {
            AoeSim.ResourceCost cost = AoeSim.BuildingTypes.Cost(type);
            long 所需科技 = AoeSim.BuildingTypes.所需科技(type);
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", type },
                { "name", AoeSim.BuildingTypes.DisplayName(type) },
                { "width", AoeSim.BuildingTypes.SizeWidth(type) },
                { "height", AoeSim.BuildingTypes.SizeHeight(type) },
                { "age", AoeSim.BuildingTypes.AgeOf(type) },
                { "requires_tech", 所需科技 },
                { "requires_tech_name", 所需科技 >= 0 ? AoeSim.TechCatalog.TechName(所需科技) : "" },
                { "wood", cost.Wood },
                { "food", cost.Food },
                { "gold", cost.Gold },
                { "stone", cost.Stone },
            });
        }
        return result;
    }

    public static Godot.Collections.Array<Godot.Collections.Dictionary> UnitOptions()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        long[] types =
        {
            AoeSim.UnitDefs.Villager,
            AoeSim.UnitDefs.Swordsman,
            AoeSim.UnitDefs.Spearman,
            AoeSim.UnitDefs.Archer,
            AoeSim.UnitDefs.Skirmisher,
            AoeSim.UnitDefs.Scout,
            AoeSim.UnitDefs.Hussar,
            AoeSim.UnitDefs.Knight,
            AoeSim.UnitDefs.Camel,
            AoeSim.UnitDefs.HeavyCamel,
            AoeSim.UnitDefs.TransportShip,
            AoeSim.UnitDefs.FishingShip,
            AoeSim.UnitDefs.Warship,
            AoeSim.UnitDefs.FireShip,
            AoeSim.UnitDefs.DemolitionShip,
            AoeSim.UnitDefs.Monk,
            AoeSim.UnitDefs.TradeCart,
            AoeSim.UnitDefs.TradeShip,
            AoeSim.UnitDefs.BatteringRam,
            AoeSim.UnitDefs.CappedRam,
            AoeSim.UnitDefs.SiegeRam,
            AoeSim.UnitDefs.Mangonel,
            AoeSim.UnitDefs.Onager,
            AoeSim.UnitDefs.SiegeOnager,
            AoeSim.UnitDefs.Scorpion,
            AoeSim.UnitDefs.HeavyScorpion,
            AoeSim.UnitDefs.CavalryArcher,
            AoeSim.UnitDefs.HeavyCavalryArcher,
            AoeSim.UnitDefs.HandCannoneer,
            AoeSim.UnitDefs.BombardCannon,
            AoeSim.UnitDefs.CannonGalleon,
            AoeSim.UnitDefs.Petard,
            AoeSim.UnitDefs.SiegeTower,
        };
        foreach (long type in types)
        {
            result.Add(UnitOption(AoeSim.CivilizationCatalog.Generic, type, AoeSim.研究位图.空));
        }
        return result;
    }

    /// <summary>
    /// 选中某类建筑时可训练的单位列表：与模拟层 <see cref="AoeSim.UnitCatalog.建筑可训练单位"/>
    /// 同源，附带名称与造价，供表现层动态生成训练按钮。联机时按本地席位的文明过滤独特单位。
    /// 造价按已研发科技结算，保证造船匠折扣同步到界面。
    /// </summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> TrainableUnits(
        long buildingType, long civ, AoeSim.研究位图 researchMask)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        foreach (long type in AoeSim.UnitCatalog.建筑可训练单位(buildingType, civ, researchMask))
        {
            result.Add(UnitOption(civ, type, researchMask));
        }
        return result;
    }

    /// <summary>
    /// 选中某类建筑时可研究的科技列表：与模拟层 <see cref="AoeSim.TechCatalog.RequiredBuilding"/>
    /// 同源，只给出该文明可用、且承载建筑匹配的科技，附带名称、描述、时代、造价与研发 tick，
    /// 供表现层随所选建筑动态生成研究按钮。联机时按本地席位文明过滤。
    /// </summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> ResearchableTechs(
        long buildingType, long civ, bool 全科技 = false)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        for (long techId = 0; techId < AoeSim.TechCatalog.TechCount; techId++)
        {
            if (AoeSim.TechCatalog.RequiredBuilding(techId) != buildingType
                || !AoeSim.TechCatalog.IsAvailable(civ, techId, 全科技))
            {
                continue;
            }
            result.Add(TechOption(techId));
        }
        return result;
    }

    private static Godot.Collections.Dictionary TechOption(long techId)
    {
        long requiredAge = AoeSim.TechCatalog.RequiredAge(techId);
        long prerequisite = AoeSim.TechCatalog.PrerequisiteTech(techId);
        return new Godot.Collections.Dictionary
        {
            { "id", techId },
            { "name", AoeSim.TechCatalog.TechName(techId) },
            { "description", AoeSim.TechCatalog.TechDescription(techId) },
            { "required_age", requiredAge },
            { "required_age_name", AoeSim.TechCatalog.AgeName(requiredAge) },
            { "prerequisite_tech", prerequisite },
            { "prerequisite_tech_name", prerequisite >= 0 ? AoeSim.TechCatalog.TechName(prerequisite) : "" },
            { "wood", 0 },
            { "food", AoeSim.TechCatalog.TechFoodCostOf(techId) },
            { "gold", AoeSim.TechCatalog.TechGoldCostOf(techId) },
            { "stone", 0 },
            { "research_ticks", AoeSim.TechCatalog.TechResearchTicksFor(techId) },
            { "civ_unique", AoeSim.TechCatalog.IsCivUnique(techId) },
            { "required_civ_name", AoeSim.TechCatalog.RequiredCivName(techId) },
        };
    }

    /// <summary>
    /// 单位对各护甲类的克制附加伤害（只读，与战斗结算同源）：仅返回非零项，
    /// target 为护甲类编号（<see cref="AoeSim.UnitArmorClass"/>），bonus 为附加伤害，
    /// 供选择面板与悬停提示展示「对骑兵 +N」这类克制信息。
    /// </summary>
    public static Godot.Collections.Array<Godot.Collections.Dictionary> 单位克制附加伤害(long unitType)
    {
        var entries = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (unitType < 0)
        {
            return entries;
        }
        for (long armorClass = 0; armorClass <= AoeSim.UnitArmorClass.CavalryArcher; armorClass++)
        {
            long bonus = AoeSim.UnitDefs.BonusDamage(unitType, armorClass);
            if (bonus <= 0)
            {
                continue;
            }
            entries.Add(new Godot.Collections.Dictionary
            {
                { "target", armorClass },
                { "bonus", bonus },
            });
        }
        return entries;
    }

    private static Godot.Collections.Dictionary UnitOption(
        long civ, long type, AoeSim.研究位图 researchMask)
    {
        return new Godot.Collections.Dictionary
        {
            { "id", type },
            { "name", AoeSim.UnitDefs.DisplayName(type) },
            { "wood", AoeSim.TechCatalog.UnitCostAmount(civ, type, AoeSim.GameSim.ResourceWood, researchMask) },
            { "food", AoeSim.TechCatalog.UnitCostAmount(civ, type, AoeSim.GameSim.ResourceFood, researchMask) },
            { "gold", AoeSim.TechCatalog.UnitCostAmount(civ, type, AoeSim.GameSim.ResourceGold, researchMask) },
            { "stone", AoeSim.TechCatalog.UnitCostAmount(civ, type, AoeSim.GameSim.ResourceStone, researchMask) },
        };
    }
}
