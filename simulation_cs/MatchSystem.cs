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
        var participants = new long[playerCount];
        var resources = new long[playerCount];
        var wondersComplete = new bool[playerCount];
        var kingsAlive = new bool[playerCount];
        var ages = new long[playerCount];
        var research = new long[playerCount];
        long relicTotal = 0;
        var relicsHeld = new long[playerCount];

        foreach (long id in world.Entities())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long owner = TeamOf(world, l, id);
            bool hasTeam = owner >= 0 && owner < playerCount;
            if (hasTeam)
            {
                if (IsParticipant(world, l, id))
                {
                    participants[owner] += 1;
                }
                if (l.国王.组件.Has(id))
                {
                    kingsAlive[owner] = true;
                }
                if (l.奇观.组件.Has(id)
                    && l.奇观.组件.Get(id, l.奇观.Complete) != 0)
                {
                    wondersComplete[owner] = true;
                }
                if (l.资源.组件.Has(id))
                {
                    foreach (ColumnSlot column in l.资源.ResourceColumns)
                    {
                        resources[owner] += l.资源.组件.Get(id, column);
                    }
                }
                if (l.玩家进度.组件.Has(id))
                {
                    ages[owner] = l.玩家进度.组件.Get(id, l.玩家进度.Age);
                    research[owner] = l.玩家进度.组件.Get(id, l.玩家进度.Research);
                }
            }
            // 圣物归属按玩家记录，用于同队共享「集齐全部圣物」判定。
            if (l.圣物.组件.Has(id))
            {
                relicTotal += 1;
                long holder = l.圣物.组件.Get(id, l.圣物.HolderTeam);
                if (holder >= 0 && holder < playerCount)
                {
                    relicsHeld[holder] += 1;
                }
            }
        }

        TeamAlliance teams = match.Teams;
        // 先快照上一 tick 的计时与「曾有王」，同队统一以旧值取最大后再回写，
        // 避免后处理的队友读到本 tick 已被 +1 的值导致重复累加。
        var previousWonderHold = new long[playerCount];
        var previousRelicHold = new long[playerCount];
        var previousHadKing = new bool[playerCount];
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
                long mateTech = ages[mate] * 100 + PopCount(research[mate]) * 30;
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
                bool kingLost = match.Config.Rules.HasFlag(VictoryCondition.Regicide)
                    && groupHadKing
                    && !groupKingsAlive;
                if (eliminated || kingLost)
                {
                    playerState.Defeated = true;
                }
            }
            playerState.WonderHold = !playerState.Defeated
                && groupWonder
                && match.Config.Rules.HasFlag(VictoryCondition.Wonder)
                    ? groupWonderHold + 1
                    : 0;
            bool holdsAllRelics = relicTotal > 0 && groupRelics == relicTotal;
            playerState.RelicHold = !playerState.Defeated
                && holdsAllRelics
                && match.Config.Rules.HasFlag(VictoryCondition.Relic)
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

    private static long PopCount(long value)
    {
        long count = 0;
        ulong bits = (ulong)value;
        while (bits != 0)
        {
            bits &= bits - 1;
            count += 1;
        }
        return count;
    }

    private static void ResolveDirectVictory(MatchState match)
    {
        // 同队玩家共享奇观/圣物计时，按队伍去重后只判一次，避免重复触发。
        var checkedGroups = new System.Collections.Generic.HashSet<long>();
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!checkedGroups.Add(group))
            {
                continue;
            }
            PlayerState playerState = match.Player(player);
            if (playerState.Defeated)
            {
                continue;
            }
            if (match.Config.Rules.HasFlag(VictoryCondition.Wonder)
                && match.Config.WonderHoldTicks > 0
                && playerState.WonderHold >= match.Config.WonderHoldTicks)
            {
                match.End(group, VictoryReason.Wonder);
                return;
            }
            if (match.Config.Rules.HasFlag(VictoryCondition.Relic)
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
        if (!match.Config.Rules.HasFlag(VictoryCondition.Score)
            || match.Config.ScoreTickLimit <= 0
            || match.World.Tick < match.Config.ScoreTickLimit)
        {
            return;
        }
        // 同队分数相同，按队伍去重比较，避免同队互判平局。
        long bestTeam = -1;
        long bestScore = -1;
        bool tied = false;
        var seenGroups = new System.Collections.Generic.HashSet<long>();
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!seenGroups.Add(group))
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
        var seenGroups = new System.Collections.Generic.HashSet<long>();
        for (long player = 0; player < match.PlayerCount; player++)
        {
            long group = match.Teams.TeamOf(player);
            if (!seenGroups.Add(group))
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
        else if (match.Config.Rules.HasFlag(VictoryCondition.Regicide) && match.AnyPlayerHadKing())
        {
            reason = VictoryReason.Regicide;
        }
        else if (match.Config.Rules.HasFlag(VictoryCondition.Conquest))
        {
            reason = VictoryReason.Conquest;
        }
        if (reason != VictoryReason.None)
        {
            match.End(lastTeam, reason);
        }
    }

    private static long TeamOf(SimWorld world, in MatchLayout l, long id) =>
        l.阵营.组件.Has(id)
            ? l.阵营.组件.Get(id, l.阵营.TeamId)
            : -1;

    private static bool IsParticipant(SimWorld world, in MatchLayout l, long id)
    {
        if (l.建筑.组件.Has(id))
        {
            return l.建筑.组件.Get(id, l.建筑.State)
                != BuildingSystem.StateRuins;
        }
        return l.战斗.组件.Has(id)
            || l.采集.组件.Has(id)
            || l.国王.组件.Has(id);
    }
}
