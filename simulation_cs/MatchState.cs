namespace AoeSim;

/// <summary>一次击杀归属：在伤害结算时捕获双方队伍，避免停用时实体解散后丢失阵营信息。</summary>
public readonly struct KillEvent
{
    public readonly long Victim;
    public readonly long KillerTeam;
    public readonly long VictimTeam;

    public KillEvent(long victim, long killerTeam, long victimTeam)
    {
        Victim = victim;
        KillerTeam = killerTeam;
        VictimTeam = victimTeam;
    }
}

[System.Flags]
public enum VictoryCondition
{
    None = 0,
    Conquest = 1,
    Regicide = 2,
    Wonder = 4,
    Relic = 8,
    Score = 16,
}

public static class VictoryReason
{
    public const long None = -1;
    public const long Conquest = 0;
    public const long Regicide = 1;
    public const long Wonder = 2;
    public const long Relic = 3;
    public const long Score = 4;
    public const long Surrender = 5;
    public const long Draw = 6;
    public const long Tutorial = 7;
    public const long 战役 = 8;
}

/// <summary>开局「显示地图」档位：普通战争迷雾、已探索全图地形、全部可见。</summary>
public enum VisionMode
{
    Normal = 0,
    Explored = 1,
    Full = 2,
}

/// <summary>
/// 对局游戏模式：成套改变起始资源、起始时代与胜利条件的预设身份。
/// 具体预设数值由表现层设置界面套用后写入各字段，本枚举只负责让模式随大厅、存档、录像流转。
/// </summary>
public enum GameMode
{
    Standard = 0,
    DeathMatch = 1,
    WonderRace = 2,
    Regicide = 3,
}

public sealed class MatchConfig
{
    /// <summary>本局游戏模式；实际生效的资源/时代/胜利条件仍以各自字段为准。</summary>
    public GameMode Mode { get; init; } = GameMode.Standard;

    public VictoryCondition Rules { get; init; } = VictoryCondition.Conquest;

    /// <summary>本局显示地图档位，开局时决定各玩家视野网格的揭示程度。</summary>
    public VisionMode Visibility { get; init; } = VisionMode.Normal;

    /// <summary>本局人口上限档位，开局时写入各玩家人口账本的 CapMax，房屋与城镇中心在其上累加。</summary>
    public long PopulationCapMax { get; init; } = PopulationSystem.DefaultCapMax;

    /// <summary>全科技开关：开启后文明禁用位图失效，但全局禁用位图与独特科技归属仍生效。</summary>
    public bool 全科技 { get; init; }

    public long WonderHoldTicks { get; init; } = 900;
    public long RelicHoldTicks { get; init; } = 900;
    public long ScoreTickLimit { get; init; } = 27000;

    /// <summary>战役任务编号；非空时由战役剧本推进目标与触发器并接管胜负结算。</summary>
    public string 战役任务编号 { get; init; } = "";

    /// <summary>
    /// 当前可实际达成的胜利条件：弑君已具备开局生成国王与淘汰结算链路，
    /// 圣物已具备常规地图生成与结算链路，均纳入可选集合。大厅与单人设置都以本集合为准。
    /// </summary>
    public const VictoryCondition 可达胜利条件 =
        VictoryCondition.Conquest
        | VictoryCondition.Regicide
        | VictoryCondition.Wonder
        | VictoryCondition.Relic
        | VictoryCondition.Score;

    /// <summary>常规对局的默认规则：不主动启用弑君，避免标准对局默认生成国王。</summary>
    public const VictoryCondition 默认胜利条件 =
        VictoryCondition.Conquest
        | VictoryCondition.Wonder
        | VictoryCondition.Relic
        | VictoryCondition.Score;

    /// <summary>常规对局的默认配置，默认规则不包含弑君。</summary>
    public static MatchConfig Standard => new()
    {
        Rules = 默认胜利条件,
    };
}

/// <summary>对局状态里不落在 ECS 的累计数据：击杀/采集/分数与分数历史，读档时必须一并恢复。</summary>
public sealed class MatchRuntimeState
{
    public long[] Kills = System.Array.Empty<long>();
    public long[] Losses = System.Array.Empty<long>();
    public long[] Gathered = System.Array.Empty<long>();
    public long[] SocietyScore = System.Array.Empty<long>();
    public long[] EconomyScore = System.Array.Empty<long>();
    public long[] MilitaryScore = System.Array.Empty<long>();
    public long[] TechScore = System.Array.Empty<long>();
    public long HistoryInterval = MatchState.HistoryInitialInterval;
    public System.Collections.Generic.List<long> HistoryTicks = new();
    public System.Collections.Generic.List<long[]> HistoryScores = new();
    public System.Collections.Generic.List<long[]> 军事分数历史 = new();
    public System.Collections.Generic.List<long[]> 经济分数历史 = new();
    public System.Collections.Generic.List<long[]> 科技分数历史 = new();
}

/// <summary>对局状态存放在 ECS 世界内，随全局校验和与存档一起确定性推进。</summary>
public sealed class MatchState
{
    public const long PhaseSetup = 0;
    public const long PhaseRunning = 1;
    public const long PhaseEnded = 2;

    /// <summary>分数曲线采样间隔（tick）与容量上限；超限时按整倍下采样，保持曲线平滑。</summary>
    public const long HistoryInitialInterval = 300;
    public const int HistoryMaxSamples = 120;

    public SimWorld World { get; }
    public long Entity { get; }
    public MatchConfig Config { get; }

    /// <summary>玩家到队伍的映射；胜负、冠军与记分按队伍合并。</summary>
    public TeamAlliance Teams => World.Teams;

    /// <summary>结算统计：逐队累计击杀、损失与资源采集量，以及四项分数分项。</summary>
    public long[] Kills { get; }
    public long[] Losses { get; }
    public long[] Gathered { get; }
    public long[] SocietyScore { get; }
    public long[] EconomyScore { get; }
    public long[] MilitaryScore { get; }
    public long[] TechScore { get; }

    /// <summary>分数曲线：按固定间隔采样总分与军事/经济/科技分项，随快照下发供结算界面绘制。</summary>
    public long HistoryInterval { get; internal set; } = HistoryInitialInterval;
    public System.Collections.Generic.List<long> HistoryTicks { get; } = new();
    public System.Collections.Generic.List<long[]> HistoryScores { get; } = new();
    public System.Collections.Generic.List<long[]> 军事分数历史 { get; } = new();
    public System.Collections.Generic.List<long[]> 经济分数历史 { get; } = new();
    public System.Collections.Generic.List<long[]> 科技分数历史 { get; } = new();

    private readonly long[] _playerEntities;

    internal readonly long[] 参与者缓冲;
    internal readonly long[] 资源缓冲;
    internal readonly bool[] 奇观完成缓冲;
    internal readonly bool[] 存活国王缓冲;
    internal readonly long[] 时代缓冲;
    internal readonly 研究位图[] 研究缓冲;
    internal readonly long[] 圣物归属缓冲;
    internal readonly long[] 上一刻奇观保持缓冲;
    internal readonly long[] 上一刻圣物保持缓冲;
    internal readonly bool[] 上一刻曾有王缓冲;

    private MatchState(SimWorld world, long entity, long[] playerEntities, MatchConfig config)
    {
        World = world;
        Entity = entity;
        _playerEntities = playerEntities;
        Config = config;
        int count = playerEntities.Length;
        Kills = new long[count];
        Losses = new long[count];
        Gathered = new long[count];
        SocietyScore = new long[count];
        EconomyScore = new long[count];
        MilitaryScore = new long[count];
        TechScore = new long[count];
        参与者缓冲 = new long[count];
        资源缓冲 = new long[count];
        奇观完成缓冲 = new bool[count];
        存活国王缓冲 = new bool[count];
        时代缓冲 = new long[count];
        研究缓冲 = new 研究位图[count];
        圣物归属缓冲 = new long[count];
        上一刻奇观保持缓冲 = new long[count];
        上一刻圣物保持缓冲 = new long[count];
        上一刻曾有王缓冲 = new bool[count];
    }

    public static MatchState Create(SimWorld world, long playerCount, MatchConfig config)
    {
        long entity = world.Spawn();
        world.Attach(entity, SimComponents.Match);
        world.SetValue(entity, SimComponents.Match, SimComponents.Phase, PhaseSetup);
        world.SetValue(entity, SimComponents.Match, SimComponents.WinnerTeam, -1);
        world.SetValue(entity, SimComponents.Match, SimComponents.VictoryReason, VictoryReason.None);
        world.SetValue(entity, SimComponents.Match, SimComponents.EndTick, -1);
        world.SetValue(entity, SimComponents.Match, SimComponents.RuleMask, (long)config.Rules);
        world.SetValue(entity, SimComponents.Match, SimComponents.WonderHoldTicks, config.WonderHoldTicks);
        world.SetValue(entity, SimComponents.Match, SimComponents.RelicHoldTicks, config.RelicHoldTicks);
        world.SetValue(entity, SimComponents.Match, SimComponents.ScoreTickLimit, config.ScoreTickLimit);
        var playerEntities = new long[playerCount];
        for (long team = 0; team < playerCount; team++)
        {
            long playerEntity = world.Spawn();
            world.Attach(playerEntity, SimComponents.PlayerState);
            world.Attach(playerEntity, SimComponents.Team);
            world.SetValue(playerEntity, SimComponents.Team, SimComponents.TeamId, team);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.Defeated, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.Winner, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.Score, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.Participants, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.WonderHold, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.RelicHold, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.HadKing, 0);
            world.SetValue(playerEntity, SimComponents.PlayerState, SimComponents.Surrendered, 0);
            playerEntities[team] = playerEntity;
        }
        return new MatchState(world, entity, playerEntities, config);
    }

    /// <summary>
    /// 读档专用：不新建实体，只在已恢复的 SimWorld 里找回对局实体与各玩家状态实体，
    /// 重建 MatchState 包装。找不到对局实体时返回 null。
    /// </summary>
    public static MatchState? Rebind(SimWorld world, long playerCount, MatchConfig config)
    {
        long matchEntity = -1;
        ComponentStore matchStore = world.Store(SimComponents.Match);
        ComponentStore playerStore = world.Store(SimComponents.PlayerState);
        var playerEntities = new long[playerCount];
        for (long team = 0; team < playerCount; team++)
        {
            playerEntities[team] = -1;
        }
        foreach (long id in world.Entities())
        {
            if (matchEntity < 0 && matchStore.Has(id))
            {
                matchEntity = id;
            }
            if (playerStore.Has(id))
            {
                long team = world.GetValue(id, SimComponents.Team, SimComponents.TeamId);
                if (team >= 0 && team < playerCount)
                {
                    playerEntities[team] = id;
                }
            }
        }
        if (matchEntity < 0)
        {
            return null;
        }
        return new MatchState(world, matchEntity, playerEntities, config);
    }

    /// <summary>导出 ECS 之外的累计数据，供对局存档保存。</summary>
    public MatchRuntimeState CaptureRuntime() => new()
    {
        Kills = (long[])Kills.Clone(),
        Losses = (long[])Losses.Clone(),
        Gathered = (long[])Gathered.Clone(),
        SocietyScore = (long[])SocietyScore.Clone(),
        EconomyScore = (long[])EconomyScore.Clone(),
        MilitaryScore = (long[])MilitaryScore.Clone(),
        TechScore = (long[])TechScore.Clone(),
        HistoryInterval = HistoryInterval,
        HistoryTicks = new System.Collections.Generic.List<long>(HistoryTicks),
        HistoryScores = HistoryScores.ConvertAll(sample => (long[])sample.Clone()),
        军事分数历史 = 军事分数历史.ConvertAll(sample => (long[])sample.Clone()),
        经济分数历史 = 经济分数历史.ConvertAll(sample => (long[])sample.Clone()),
        科技分数历史 = 科技分数历史.ConvertAll(sample => (long[])sample.Clone()),
    };

    /// <summary>读档时把累计数据复位到存档时点，避免分数从 0 重新累计。</summary>
    public void RestoreRuntime(MatchRuntimeState state)
    {
        CopyInto(state.Kills, Kills);
        CopyInto(state.Losses, Losses);
        CopyInto(state.Gathered, Gathered);
        CopyInto(state.SocietyScore, SocietyScore);
        CopyInto(state.EconomyScore, EconomyScore);
        CopyInto(state.MilitaryScore, MilitaryScore);
        CopyInto(state.TechScore, TechScore);
        HistoryInterval = state.HistoryInterval;
        HistoryTicks.Clear();
        HistoryTicks.AddRange(state.HistoryTicks);
        HistoryScores.Clear();
        foreach (long[] sample in state.HistoryScores)
        {
            HistoryScores.Add((long[])sample.Clone());
        }
        恢复分类历史(state.军事分数历史, 军事分数历史);
        恢复分类历史(state.经济分数历史, 经济分数历史);
        恢复分类历史(state.科技分数历史, 科技分数历史);
    }

    /// <summary>恢复分类曲线；旧存档无此数据时按总分样本数补零，保持与总曲线等长。</summary>
    private void 恢复分类历史(
        System.Collections.Generic.List<long[]> 来源,
        System.Collections.Generic.List<long[]> 目标)
    {
        目标.Clear();
        if (来源.Count > 0)
        {
            foreach (long[] 样本 in 来源)
            {
                目标.Add((long[])样本.Clone());
            }
            return;
        }
        foreach (long[] 样本 in HistoryScores)
        {
            目标.Add(new long[样本.Length]);
        }
    }

    private static void CopyInto(long[] source, long[] target)
    {
        int count = System.Math.Min(source.Length, target.Length);
        System.Array.Copy(source, target, count);
        for (int index = count; index < target.Length; index++)
        {
            target[index] = 0;
        }
    }

    public int PlayerCount => _playerEntities.Length;

    public long Phase
    {
        get => World.GetValue(Entity, SimComponents.Match, SimComponents.Phase);
        internal set => World.SetValue(Entity, SimComponents.Match, SimComponents.Phase, value);
    }

    public long WinnerTeam
    {
        get => World.GetValue(Entity, SimComponents.Match, SimComponents.WinnerTeam);
        private set => World.SetValue(Entity, SimComponents.Match, SimComponents.WinnerTeam, value);
    }

    public long Reason
    {
        get => World.GetValue(Entity, SimComponents.Match, SimComponents.VictoryReason);
        private set => World.SetValue(Entity, SimComponents.Match, SimComponents.VictoryReason, value);
    }

    public long EndTick
    {
        get => World.GetValue(Entity, SimComponents.Match, SimComponents.EndTick);
        private set => World.SetValue(Entity, SimComponents.Match, SimComponents.EndTick, value);
    }

    public bool Ended => Phase == PhaseEnded;

    public PlayerState Player(long team) => new(World, _playerEntities[team], team);

    public bool AnyPlayerHadKing()
    {
        for (long team = 0; team < _playerEntities.Length; team++)
        {
            if (Player(team).HadKing)
            {
                return true;
            }
        }
        return false;
    }

    public bool AnyPlayerSurrendered()
    {
        for (long team = 0; team < _playerEntities.Length; team++)
        {
            if (Player(team).Surrendered)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>记一次击杀胜负：击杀方 +1 击杀，被击杀方 +1 损失；无关实体的队伍已在上游过滤。</summary>
    public void RecordKill(long killerTeam, long victimTeam)
    {
        if (killerTeam >= 0 && killerTeam < Kills.Length)
        {
            Kills[killerTeam] += 1;
        }
        if (victimTeam >= 0 && victimTeam < Losses.Length)
        {
            Losses[victimTeam] += 1;
        }
    }

    public void RecordGathered(long team, long amount)
    {
        if (team >= 0 && team < Gathered.Length && amount > 0)
        {
            Gathered[team] += amount;
        }
    }

    /// <summary>
    /// 按固定间隔把各方当前总分与分类分压入曲线。非强制的非采样 tick 直接返回；
    /// 样本超容量时移除奇数下标并让采样间隔翻倍，曲线仍覆盖全局时间且长度有界。
    /// </summary>
    public void SampleScoreHistory(long tick, bool force)
    {
        if (!force && (HistoryInterval <= 0 || tick % HistoryInterval != 0))
        {
            return;
        }
        if (HistoryTicks.Count > 0 && HistoryTicks[HistoryTicks.Count - 1] == tick)
        {
            return;
        }
        int 数量 = _playerEntities.Length;
        var scores = new long[数量];
        var 军事 = new long[数量];
        var 经济 = new long[数量];
        var 科技 = new long[数量];
        for (long team = 0; team < 数量; team++)
        {
            scores[team] = Player(team).Score;
            军事[team] = MilitaryScore[team];
            经济[team] = EconomyScore[team];
            科技[team] = TechScore[team];
        }
        HistoryTicks.Add(tick);
        HistoryScores.Add(scores);
        军事分数历史.Add(军事);
        经济分数历史.Add(经济);
        科技分数历史.Add(科技);
        while (HistoryTicks.Count > HistoryMaxSamples)
        {
            DownsampleHistory();
        }
    }

    private void DownsampleHistory()
    {
        int kept = (HistoryTicks.Count + 1) / 2;
        var ticks = new System.Collections.Generic.List<long>(kept);
        var scores = new System.Collections.Generic.List<long[]>(kept);
        var 军事 = new System.Collections.Generic.List<long[]>(kept);
        var 经济 = new System.Collections.Generic.List<long[]>(kept);
        var 科技 = new System.Collections.Generic.List<long[]>(kept);
        for (int index = 0; index < HistoryTicks.Count; index += 2)
        {
            ticks.Add(HistoryTicks[index]);
            scores.Add(HistoryScores[index]);
            军事.Add(军事分数历史[index]);
            经济.Add(经济分数历史[index]);
            科技.Add(科技分数历史[index]);
        }
        if (HistoryTicks.Count > 0 && (HistoryTicks.Count - 1) % 2 != 0)
        {
            ticks[ticks.Count - 1] = HistoryTicks[HistoryTicks.Count - 1];
            scores[scores.Count - 1] = HistoryScores[HistoryScores.Count - 1];
            军事[军事.Count - 1] = 军事分数历史[军事分数历史.Count - 1];
            经济[经济.Count - 1] = 经济分数历史[经济分数历史.Count - 1];
            科技[科技.Count - 1] = 科技分数历史[科技分数历史.Count - 1];
        }
        HistoryTicks.Clear();
        HistoryTicks.AddRange(ticks);
        HistoryScores.Clear();
        HistoryScores.AddRange(scores);
        军事分数历史.Clear();
        军事分数历史.AddRange(军事);
        经济分数历史.Clear();
        经济分数历史.AddRange(经济);
        科技分数历史.Clear();
        科技分数历史.AddRange(科技);
        HistoryInterval *= 2;
    }

    internal void End(long winnerTeam, long reason)
    {
        Phase = PhaseEnded;
        WinnerTeam = winnerTeam;
        Reason = reason;
        EndTick = World.Tick;
        for (long player = 0; player < _playerEntities.Length; player++)
        {
            Player(player).Winner = winnerTeam >= 0 && Teams.TeamOf(player) == winnerTeam;
        }
    }
}

public readonly struct PlayerState
{
    private readonly SimWorld _world;

    public PlayerState(SimWorld world, long entity, long team)
    {
        _world = world;
        Entity = entity;
        Team = team;
    }

    public long Entity { get; }
    public long Team { get; }

    private long Read(string column) => _world.GetValue(Entity, SimComponents.PlayerState, column);

    private void Write(string column, long value) =>
        _world.SetValue(Entity, SimComponents.PlayerState, column, value);

    public bool Defeated
    {
        get => Read(SimComponents.Defeated) != 0;
        set => Write(SimComponents.Defeated, value ? 1 : 0);
    }

    public bool Winner
    {
        get => Read(SimComponents.Winner) != 0;
        set => Write(SimComponents.Winner, value ? 1 : 0);
    }

    public long Score
    {
        get => Read(SimComponents.Score);
        set => Write(SimComponents.Score, value);
    }

    public long Participants
    {
        get => Read(SimComponents.Participants);
        set => Write(SimComponents.Participants, value);
    }

    public long WonderHold
    {
        get => Read(SimComponents.WonderHold);
        set => Write(SimComponents.WonderHold, value);
    }

    public long RelicHold
    {
        get => Read(SimComponents.RelicHold);
        set => Write(SimComponents.RelicHold, value);
    }

    public bool HadKing
    {
        get => Read(SimComponents.HadKing) != 0;
        set => Write(SimComponents.HadKing, value ? 1 : 0);
    }

    public bool Surrendered
    {
        get => Read(SimComponents.Surrendered) != 0;
        set => Write(SimComponents.Surrendered, value ? 1 : 0);
    }
}
