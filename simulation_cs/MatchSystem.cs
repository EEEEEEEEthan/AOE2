namespace AoeSim;

/// <summary>每 tick 末尾做一次确定性胜负结算：统计存活、判定淘汰、检查各胜利条件。</summary>
public static class MatchSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct 对局布局
    {
        public readonly 建筑列 建筑;
        public readonly 战斗列 战斗;
        public readonly 采集列 采集;
        public readonly 国王列 国王;
        public readonly 玩家进度列 玩家进度;
        public readonly 圣物列 圣物;
        public readonly 资源列 资源;
        public readonly 阵营列 阵营;
        public readonly 奇观列 奇观;

        public 对局布局(SimWorld world)
        {
            建筑 = new 建筑列(world);
            战斗 = new 战斗列(world);
            采集 = new 采集列(world);
            国王 = new 国王列(world);
            玩家进度 = new 玩家进度列(world);
            圣物 = new 圣物列(world);
            资源 = new 资源列(world);
            阵营 = new 阵营列(world);
            奇观 = new 奇观列(world);
        }
    }

    public static void Step(SimWorld world, MatchState match)
    {
        var 布局 = new 对局布局(world);
        if (match.Ended)
        {
            return;
        }
        if (match.Phase == MatchState.PhaseSetup)
        {
            match.Phase = MatchState.PhaseRunning;
        }

        int 玩家数 = match.PlayerCount;
        long[] 参与者 = match.参与者缓冲;
        long[] 资源统计 = match.资源缓冲;
        bool[] 奇观完成 = match.奇观完成缓冲;
        bool[] 存活国王 = match.存活国王缓冲;
        long[] 时代统计 = match.时代缓冲;
        研究位图[] 研究统计 = match.研究缓冲;
        long[] 圣物归属 = match.圣物归属缓冲;
        System.Array.Clear(参与者, 0, 玩家数);
        System.Array.Clear(资源统计, 0, 玩家数);
        System.Array.Clear(奇观完成, 0, 玩家数);
        System.Array.Clear(存活国王, 0, 玩家数);
        System.Array.Clear(时代统计, 0, 玩家数);
        System.Array.Clear(研究统计, 0, 玩家数);
        System.Array.Clear(圣物归属, 0, 玩家数);
        long 圣物总数 = 0;

        // 建筑参与者：未成废墟建筑按阵营计入；后续单位类组件若同时挂有建筑组件，
        // 沿用建筑优先口径，避免同一实体重复计数。
        ComponentStore 建筑存储 = 布局.建筑.组件.Store;
        foreach (long 实体编号 in 建筑存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数)
            {
                continue;
            }
            if (布局.建筑.组件.Get(实体编号, 布局.建筑.State) != 建筑系统.StateRuins)
            {
                参与者[阵营编号] += 1;
            }
        }
        ComponentStore 战斗存储 = 布局.战斗.组件.Store;
        foreach (long 实体编号 in 战斗存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数 || 布局.建筑.组件.Has(实体编号))
            {
                continue;
            }
            参与者[阵营编号] += 1;
        }
        ComponentStore 采集存储 = 布局.采集.组件.Store;
        foreach (long 实体编号 in 采集存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数
                || 布局.建筑.组件.Has(实体编号) || 战斗存储.Has(实体编号))
            {
                continue;
            }
            参与者[阵营编号] += 1;
        }
        ComponentStore 国王存储 = 布局.国王.组件.Store;
        foreach (long 实体编号 in 国王存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数)
            {
                continue;
            }
            存活国王[阵营编号] = true;
            if (!布局.建筑.组件.Has(实体编号) && !战斗存储.Has(实体编号) && !采集存储.Has(实体编号))
            {
                参与者[阵营编号] += 1;
            }
        }
        ComponentStore 奇观存储 = 布局.奇观.组件.Store;
        foreach (long 实体编号 in 奇观存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数)
            {
                continue;
            }
            if (布局.奇观.组件.Get(实体编号, 布局.奇观.Complete) != 0)
            {
                奇观完成[阵营编号] = true;
            }
        }
        ComponentStore 资源存储 = 布局.资源.组件.Store;
        foreach (long 实体编号 in 资源存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数)
            {
                continue;
            }
            foreach (ColumnSlot 资源列 in 布局.资源.ResourceColumns)
            {
                资源统计[阵营编号] += 布局.资源.组件.Get(实体编号, 资源列);
            }
        }
        ComponentStore 玩家进度存储 = 布局.玩家进度.组件.Store;
        foreach (long 实体编号 in 玩家进度存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            long 阵营编号 = 所属阵营(world, 布局, 实体编号);
            if (阵营编号 < 0 || 阵营编号 >= 玩家数)
            {
                continue;
            }
            时代统计[阵营编号] = 布局.玩家进度.组件.Get(实体编号, 布局.玩家进度.Age);
            研究统计[阵营编号] = new 研究位图(
                布局.玩家进度.组件.Get(实体编号, 布局.玩家进度.Research),
                布局.玩家进度.组件.Get(实体编号, 布局.玩家进度.ResearchHigh));
        }
        // 圣物归属按玩家记录，用于同队共享「集齐全部圣物」判定。
        ComponentStore 圣物存储 = 布局.圣物.组件.Store;
        foreach (long 实体编号 in 圣物存储.ActiveIds())
        {
            if (!world.IsAlive(实体编号))
            {
                continue;
            }
            圣物总数 += 1;
            long 持有阵营 = 布局.圣物.组件.Get(实体编号, 布局.圣物.HolderTeam);
            if (持有阵营 >= 0 && 持有阵营 < 玩家数)
            {
                圣物归属[持有阵营] += 1;
            }
        }

        TeamAlliance 队伍关系 = match.Teams;
        // 先快照上一 tick 的计时与「曾有王」，同队统一以旧值取最大后再回写，
        // 避免后处理的队友读到本 tick 已被 +1 的值导致重复累加。
        long[] 上一刻奇观保持 = match.上一刻奇观保持缓冲;
        long[] 上一刻圣物保持 = match.上一刻圣物保持缓冲;
        bool[] 上一刻曾有王 = match.上一刻曾有王缓冲;
        for (long 玩家 = 0; 玩家 < 玩家数; 玩家++)
        {
            PlayerState 上一状态 = match.Player(玩家);
            上一刻奇观保持[玩家] = 上一状态.WonderHold;
            上一刻圣物保持[玩家] = 上一状态.RelicHold;
            上一刻曾有王[玩家] = 上一状态.HadKing;
        }
        for (long 玩家 = 0; 玩家 < 玩家数; 玩家++)
        {
            long 队伍 = 队伍关系.TeamOf(玩家);
            // 把同队玩家的生存、王、奇观、资源与战果合并成一份队伍统计。
            long 队内参与者 = 0;
            long 队内资源 = 0;
            long 队内圣物 = 0;
            long 队内击杀 = 0;
            long 队内采集 = 0;
            long 队内科技 = 0;
            long 队内奇观保持 = 0;
            long 队内圣物保持 = 0;
            bool 队内有国王 = false;
            bool 队内有奇观 = false;
            bool 队内曾有王 = false;
            for (long 队友 = 0; 队友 < 玩家数; 队友++)
            {
                if (队伍关系.TeamOf(队友) != 队伍)
                {
                    continue;
                }
                队内参与者 += 参与者[队友];
                队内资源 += 资源统计[队友];
                队内圣物 += 圣物归属[队友];
                队内击杀 += match.Kills[队友];
                队内采集 += match.Gathered[队友];
                队内有国王 |= 存活国王[队友];
                队内有奇观 |= 奇观完成[队友];
                队内曾有王 |= 上一刻曾有王[队友];
                队内奇观保持 = System.Math.Max(队内奇观保持, 上一刻奇观保持[队友]);
                队内圣物保持 = System.Math.Max(队内圣物保持, 上一刻圣物保持[队友]);
                long 队友科技 = 时代统计[队友] * 100 + 研究统计[队友].计数 * 30;
                队内科技 = System.Math.Max(队内科技, 队友科技);
            }

            PlayerState 玩家状态 = match.Player(玩家);
            玩家状态.Participants = 队内参与者;
            long 社会分 = 队内参与者 * 10;
            long 经济分 = 队内采集 + 队内资源;
            long 军事分 = 队内击杀 * 10;
            match.SocietyScore[玩家] = 社会分;
            match.EconomyScore[玩家] = 经济分;
            match.MilitaryScore[玩家] = 军事分;
            match.TechScore[玩家] = 队内科技;
            玩家状态.Score = 社会分 + 经济分 + 军事分 + 队内科技;
            if (队内有国王)
            {
                玩家状态.HadKing = true;
            }
            if (!玩家状态.Defeated)
            {
                bool 已淘汰 = 队内参与者 == 0;
                bool 失去国王 = ((match.Config.Rules & VictoryCondition.Regicide) != 0)
                    && 队内曾有王
                    && !队内有国王;
                if (已淘汰 || 失去国王)
                {
                    玩家状态.Defeated = true;
                }
            }
            玩家状态.WonderHold = !玩家状态.Defeated
                && 队内有奇观
                && ((match.Config.Rules & VictoryCondition.Wonder) != 0)
                    ? 队内奇观保持 + 1
                    : 0;
            bool 集齐全部圣物 = 圣物总数 > 0 && 队内圣物 == 圣物总数;
            玩家状态.RelicHold = !玩家状态.Defeated
                && 集齐全部圣物
                && ((match.Config.Rules & VictoryCondition.Relic) != 0)
                    ? 队内圣物保持 + 1
                    : 0;
        }

        if (string.IsNullOrEmpty(match.Config.CampaignMissionId))
        {
            结算直接胜利(match);
            if (!match.Ended)
            {
                结算最后存续(match);
            }
            if (!match.Ended)
            {
                结算分数胜利(match);
            }
        }
        match.SampleScoreHistory(world.Tick, match.Ended);
    }

    private static void 结算直接胜利(MatchState match)
    {
        // 同队玩家共享奇观/圣物计时，按队伍去重后只判一次，避免重复触发。
        for (long 玩家 = 0; 玩家 < match.PlayerCount; 玩家++)
        {
            long 队伍 = match.Teams.TeamOf(玩家);
            if (!是否首个同队玩家(match, 玩家))
            {
                continue;
            }
            PlayerState 玩家状态 = match.Player(玩家);
            if (玩家状态.Defeated)
            {
                continue;
            }
            if (((match.Config.Rules & VictoryCondition.Wonder) != 0)
                && match.Config.WonderHoldTicks > 0
                && 玩家状态.WonderHold >= match.Config.WonderHoldTicks)
            {
                match.End(队伍, VictoryReason.Wonder);
                return;
            }
            if (((match.Config.Rules & VictoryCondition.Relic) != 0)
                && match.Config.RelicHoldTicks > 0
                && 玩家状态.RelicHold >= match.Config.RelicHoldTicks)
            {
                match.End(队伍, VictoryReason.Relic);
                return;
            }
        }
    }

    private static void 结算分数胜利(MatchState match)
    {
        if (((match.Config.Rules & VictoryCondition.Score) == 0)
            || match.Config.ScoreTickLimit <= 0
            || match.World.Tick < match.Config.ScoreTickLimit)
        {
            return;
        }
        // 同队分数相同，按队伍去重比较，避免同队互判平局。
        long 最佳队伍 = -1;
        long 最高分数 = -1;
        bool 平局 = false;
        for (long 玩家 = 0; 玩家 < match.PlayerCount; 玩家++)
        {
            long 队伍 = match.Teams.TeamOf(玩家);
            if (!是否首个同队玩家(match, 玩家))
            {
                continue;
            }
            if (match.Player(玩家).Defeated)
            {
                continue;
            }
            long 分数 = match.Player(玩家).Score;
            if (分数 > 最高分数)
            {
                最高分数 = 分数;
                最佳队伍 = 队伍;
                平局 = false;
            }
            else if (分数 == 最高分数)
            {
                平局 = true;
            }
        }
        if (最佳队伍 < 0)
        {
            match.End(-1, VictoryReason.Draw);
        }
        else if (平局)
        {
            match.End(-1, VictoryReason.Draw);
        }
        else
        {
            match.End(最佳队伍, VictoryReason.Score);
        }
    }

    private static void 结算最后存续(MatchState match)
    {
        long 最后存续队伍 = -1;
        long 存活队伍数 = 0;
        for (long 玩家 = 0; 玩家 < match.PlayerCount; 玩家++)
        {
            long 队伍 = match.Teams.TeamOf(玩家);
            if (!是否首个同队玩家(match, 玩家))
            {
                continue;
            }
            if (!match.Player(玩家).Defeated)
            {
                存活队伍数 += 1;
                最后存续队伍 = 队伍;
            }
        }
        if (存活队伍数 == 0)
        {
            match.End(-1, VictoryReason.Draw);
            return;
        }
        if (存活队伍数 != 1)
        {
            return;
        }
        long 胜利原因 = VictoryReason.None;
        if (match.AnyPlayerSurrendered())
        {
            胜利原因 = VictoryReason.Surrender;
        }
        else if (((match.Config.Rules & VictoryCondition.Regicide) != 0) && match.AnyPlayerHadKing())
        {
            胜利原因 = VictoryReason.Regicide;
        }
        else if (((match.Config.Rules & VictoryCondition.Conquest) != 0))
        {
            胜利原因 = VictoryReason.Conquest;
        }
        if (胜利原因 != VictoryReason.None)
        {
            match.End(最后存续队伍, 胜利原因);
        }
    }

    private static bool 是否首个同队玩家(MatchState match, long 玩家)
    {
        long 队伍 = match.Teams.TeamOf(玩家);
        for (long 前一玩家 = 0; 前一玩家 < 玩家; 前一玩家++)
        {
            if (match.Teams.TeamOf(前一玩家) == 队伍)
            {
                return false;
            }
        }
        return true;
    }

    private static long 所属阵营(SimWorld world, in 对局布局 布局, long 实体编号) =>
        布局.阵营.组件.Has(实体编号)
            ? 布局.阵营.组件.Get(实体编号, 布局.阵营.TeamId)
            : -1;
}
