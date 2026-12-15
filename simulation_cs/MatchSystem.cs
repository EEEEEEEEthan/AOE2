namespace AoeSim;

/// <summary>每 tick 末尾做一次确定性胜负结算：统计存活、判定淘汰、检查各胜利条件。</summary>
public static class MatchSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct MatchLayout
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

        public MatchLayout(SimWorld world)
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
        var l = new MatchLayout(world);
        if (match.Ended)
        {
            return;
        }
        if (match.Phase == MatchState.PhaseSetup)
        {
            match.Phase = MatchState.PhaseRunning;
        }

        int playerCount = match.PlayerCount;
        long[] participants = match.参与者缓冲;
        long[] resources = match.资源缓冲;
        bool[] wondersComplete = match.奇观完成缓冲;
        bool[] kingsAlive = match.存活国王缓冲;
        long[] ages = match.时代缓冲;
        研究位图[] research = match.研究缓冲;
        long[] relicsHeld = match.圣物归属缓冲;
        System.Array.Clear(participants, 0, playerCount);
        System.Array.Clear(resources, 0, playerCount);
        System.Array.Clear(wondersComplete, 0, playerCount);
        System.Array.Clear(kingsAlive, 0, playerCount);
        System.Array.Clear(ages, 0, playerCount);
        System.Array.Clear(research, 0, playerCount);
        System.Array.Clear(relicsHeld, 0, playerCount);
        long relicTotal = 0;

        // 建筑参与者：未成废墟建筑按阵营计入；后续单位类组件若同时挂有建筑组件，
        // 沿用 IsParticipant 的建筑优先口径，避免同一实体重复计数。
        ComponentStore buildingStore = l.建筑.组件.Store;
        foreach (long id in buildingStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount)
            {
                continue;
            }
            if (l.建筑.组件.Get(id, l.建筑.State) != 建筑系统.StateRuins)
            {
                participants[owner] += 1;
            }
        }
        ComponentStore combatStore = l.战斗.组件.Store;
        foreach (long id in combatStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount || l.建筑.组件.Has(id))
            {
                continue;
            }
            participants[owner] += 1;
        }
        ComponentStore gatherStore = l.采集.组件.Store;
        foreach (long id in gatherStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount
                || l.建筑.组件.Has(id) || combatStore.Has(id))
            {
                continue;
            }
            participants[owner] += 1;
        }
        ComponentStore kingStore = l.国王.组件.Store;
        foreach (long id in kingStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount)
            {
                continue;
            }
            kingsAlive[owner] = true;
            if (!l.建筑.组件.Has(id) && !combatStore.Has(id) && !gatherStore.Has(id))
            {
                participants[owner] += 1;
            }
        }
        ComponentStore wonderStore = l.奇观.组件.Store;
        foreach (long id in wonderStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount)
            {
                continue;
            }
            if (l.奇观.组件.Get(id, l.奇观.Complete) != 0)
            {
                wondersComplete[owner] = true;
            }
        }
        ComponentStore resourceStore = l.资源.组件.Store;
        foreach (long id in resourceStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount)
            {
                continue;
            }
            foreach (ColumnSlot column in l.资源.ResourceColumns)
            {
                resources[owner] += l.资源.组件.Get(id, column);
            }
        }
        ComponentStore progressStore = l.玩家进度.组件.Store;
        foreach (long id in progressStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            if (owner < 0 || owner >= playerCount)
            {
                continue;
            }
            ages[owner] = l.玩家进度.组件.Get(id, l.玩家进度.Age);
            research[owner] = new 研究位图(
                l.玩家进度.组件.Get(id, l.玩家进度.Research),
                l.玩家进度.组件.Get(id, l.玩家进度.ResearchHigh));
        }
        // 圣物归属按玩家记录，用于同队共享「集齐全部圣物」判定。
        ComponentStore relicStore = l.圣物.组件.Store;
        foreach (long id in relicStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            relicTotal += 1;
            long holder = l.圣物.组件.Get(id, l.圣物.HolderTeam);
            if (holder >= 0 && holder < playerCount)
            {
                relicsHeld[holder] += 1;
            }
        }

        TeamAlliance teams = match.Teams;
        // 先快照上一 tick 的计时与「曾有王」，同队统一以旧值取最大后再回写，
        // 避免后处理的队友读到本 tick 已被 +1 的值导致重复累加。
        long[] previousWonderHold = match.上TICK奇观保持缓冲;
        long[] previousRelicHold = match.上TICK圣物保持缓冲;
        bool[] previousHadKing = match.上TICK曾有王缓冲;
        for (long player = 0; player < playerCount; player++)
        {
            PlayerState previous = match.Player(player);
            previousWonderHold[player] = previous.WonderHold;
            previousRelicHold[player] = previous.RelicHold;
            previousHadKing[player] = previous.HadKing;
        }
        for (long player = 0; player < playerCount; player++)
        {
            long group = teams.TeamOf(player);
            // 把同队玩家的生存、王、奇观、资源与战果合并成一份队伍统计。
            long groupParticipants = 0;
            long groupResources = 0;
            long groupRelics = 0;
            long groupKills = 0;
            long groupGathered = 0;
            long groupTech = 0;
            long groupWonderHold = 0;
            long groupRelicHold = 0;
            bool groupKingsAlive = false;
            bool groupWonder = false;
            bool groupHadKing = false;
            for (long mate = 0; mate < playerCount; mate++)
            {
                if (teams.TeamOf(mate) != group)
                {
                    continue;
                }
                groupParticipants += participants[mate];
                groupResources += resources[mate];
                groupRelics += relicsHeld[mate];
                groupKills += match.Kills[mate];
                groupGathered += match.Gathered[mate];
                groupKingsAlive |= kingsAlive[mate];
                groupWonder |= wondersComplete[mate];
                groupHadKing |= previousHadKing[mate];
                groupWonderHold = System.Math.Max(groupWonderHold, previousWonderHold[mate]);
                groupRelicHold = System.Math.Max(groupRelicHold, previousRelicHold[mate]);
                long mateTech = ages[mate] * 100 + research[mate].计数 * 30;
                groupTech = System.Math.Max(groupTech, mateTech);
            }

            PlayerState playerState = match.Player(player);
            playerState.Participants = groupParticipants;
            long society = groupParticipants * 10;
            long economy = groupGathered + groupResources;
            long military = groupKills * 10;
            match.SocietyScore[player] = society;
            match.EconomyScore[player] = economy;
            match.MilitaryScore[player] = military;
            match.TechScore[player] = groupTech;
            playerState.Score = society + economy + military + groupTech;
            if (groupKingsAlive)
            {
                playerState.HadKing = true;
            }
            if (!playerState.Defeated)
            {
                bool eliminated = groupParticipants == 0;
                bool kingLost = ((match.Config.Rules & VictoryCondition.Regicide) != 0)
                    && groupHadKing
                    && !groupKingsAlive;
                if (eliminated || kingLost)
                {
                    playerState.Defeated = true;
                }
            }
            playerState.WonderHold = !playerState.Defeated
                && groupWonder
                && ((match.Config.Rules & VictoryCondition.Wonder) != 0)
                    ? groupWonderHold + 1
                    : 0;
            bool holdsAllRelics = relicTotal > 0 && groupRelics == relicTotal;
            playerState.RelicHold = !playerState.Defeated
                && holdsAllRelics
                && ((match.Config.Rules & VictoryCondition.Relic) != 0)
                    ? groupRelicHold + 1
                    : 0;
        }

        ResolveDirectVictory(match);
        if (!match.Ended)
        {
            ResolveLastStanding(match);
        }
        if (!match.Ended)
        {
            ResolveScoreVictory(match);
        }
        match.SampleScoreHistory(world.Tick, match.Ended);
    }

    private static void ResolveDirectVictory(MatchState match)
    {
        // 同队玩家共享奇观/圣物计时，按队伍去重后只判一次，避免重复触发。
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!是否首个同队玩家(match, player))
            {
                continue;
            }
            PlayerState playerState = match.Player(player);
            if (playerState.Defeated)
            {
                continue;
            }
            if (((match.Config.Rules & VictoryCondition.Wonder) != 0)
                && match.Config.WonderHoldTicks > 0
                && playerState.WonderHold >= match.Config.WonderHoldTicks)
            {
                match.End(group, VictoryReason.Wonder);
                return;
            }
            if (((match.Config.Rules & VictoryCondition.Relic) != 0)
                && match.Config.RelicHoldTicks > 0
                && playerState.RelicHold >= match.Config.RelicHoldTicks)
            {
                match.End(group, VictoryReason.Relic);
                return;
            }
        }
    }

    private static void ResolveScoreVictory(MatchState match)
    {
        if (((match.Config.Rules & VictoryCondition.Score) == 0)
            || match.Config.ScoreTickLimit <= 0
            || match.World.Tick < match.Config.ScoreTickLimit)
        {
            return;
        }
        // 同队分数相同，按队伍去重比较，避免同队互判平局。
        long bestTeam = -1;
        long bestScore = -1;
        bool tied = false;
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!是否首个同队玩家(match, player))
            {
                continue;
            }
            if (match.Player(player).Defeated)
            {
                continue;
            }
            long score = match.Player(player).Score;
            if (score > bestScore)
            {
                bestScore = score;
                bestTeam = group;
                tied = false;
            }
            else if (score == bestScore)
            {
                tied = true;
            }
        }
        if (bestTeam < 0)
        {
            match.End(-1, VictoryReason.Draw);
        }
        else if (tied)
        {
            match.End(-1, VictoryReason.Draw);
        }
        else
        {
            match.End(bestTeam, VictoryReason.Score);
        }
    }

    private static void ResolveLastStanding(MatchState match)
    {
        long lastTeam = -1;
        long aliveTeams = 0;
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!是否首个同队玩家(match, player))
            {
                continue;
            }
            if (!match.Player(player).Defeated)
            {
                aliveTeams += 1;
                lastTeam = group;
            }
        }
        if (aliveTeams == 0)
        {
            match.End(-1, VictoryReason.Draw);
            return;
        }
        if (aliveTeams != 1)
        {
            return;
        }
        long reason = VictoryReason.None;
        if (match.AnyPlayerSurrendered())
        {
            reason = VictoryReason.Surrender;
        }
        else if (((match.Config.Rules & VictoryCondition.Regicide) != 0) && match.AnyPlayerHadKing())
        {
            reason = VictoryReason.Regicide;
        }
        else if (((match.Config.Rules & VictoryCondition.Conquest) != 0))
        {
            reason = VictoryReason.Conquest;
        }
        if (reason != VictoryReason.None)
        {
            match.End(lastTeam, reason);
        }
    }

    private static bool 是否首个同队玩家(MatchState match, long player)
    {
        long group = match.Teams.TeamOf(player);
        for (long previous = 0; previous < player; previous++)
        {
            if (match.Teams.TeamOf(previous) == group)
            {
                return false;
            }
        }
        return true;
    }

    private static long TeamOf(SimWorld world, in MatchLayout l, long id) =>
        l.阵营.组件.Has(id)
            ? l.阵营.组件.Get(id, l.阵营.TeamId)
            : -1;
}
