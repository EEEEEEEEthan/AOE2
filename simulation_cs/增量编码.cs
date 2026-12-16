using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace AoeSim;

/// <summary>
/// 每条连接一份的增量编码器：首次下发关键帧，其后只下发新增/变化实体（按字段掩码）、消失实体 id，
/// 视野位图仅在内容变化时附带。变化检测只做整数比较，不改变模拟状态。
/// 输出数组在下一帧复用以减少每次快照的托管分配，调用方须在下次 <see cref="Build"/> 前完成编码。
/// </summary>
public sealed class SnapshotDelta
{
    /// <summary>实体全部 54 个可变字段的掩码（Id 恒写，不占位）。</summary>
    public const ulong AllFields = (1ul << 54) - 1ul;

    private readonly Dictionary<long, EntitySnapshot> _上一帧 = new();
    private readonly HashSet<long> _当前实体集合 = new();
    private readonly List<EntitySnapshot> _变化实体 = new();
    private readonly List<ulong> _字段掩码 = new();
    private readonly List<long> _删除实体 = new();
    private EntitySnapshot[] _变化实体数组 = System.Array.Empty<EntitySnapshot>();
    private ulong[] _字段掩码数组 = System.Array.Empty<ulong>();
    private long[] _删除实体数组 = System.Array.Empty<long>();
    private PlayerSnapshot[] _上一帧玩家 = System.Array.Empty<PlayerSnapshot>();
    private long[] _上一帧队伍 = System.Array.Empty<long>();
    private long[] _上一帧关系 = System.Array.Empty<long>();
    private byte[]? _视野;
    private long _视野版本 = -1;
    private int _历史样本数 = -1;
    private long _历史末tick = -1;

    /// <summary>丢弃已发送状态：下一次 <see cref="Build"/> 强制关键帧（慢客户端丢帧或重连时调用）。</summary>
    public void Reset()
    {
        _上一帧.Clear();
        _上一帧玩家 = System.Array.Empty<PlayerSnapshot>();
        _上一帧队伍 = System.Array.Empty<long>();
        _上一帧关系 = System.Array.Empty<long>();
        _视野 = null;
        _视野版本 = -1;
        _历史样本数 = -1;
        _历史末tick = -1;
    }

    public SnapshotFrame Build(SnapshotFrame current)
    {
        bool 关键帧 = _上一帧.Count == 0;
        _当前实体集合.Clear();
        _变化实体.Clear();
        _字段掩码.Clear();
        _删除实体.Clear();
        foreach (EntitySnapshot 实体 in current.Entities)
        {
            _当前实体集合.Add(实体.Id);
            if (关键帧)
            {
                _变化实体.Add(实体);
                _字段掩码.Add(AllFields);
                continue;
            }
            if (!_上一帧.TryGetValue(实体.Id, out EntitySnapshot 上一实体))
            {
                _变化实体.Add(实体);
                _字段掩码.Add(AllFields);
            }
            else if (上一实体.尝试差异(实体, out ulong 掩码))
            {
                _变化实体.Add(实体);
                _字段掩码.Add(掩码);
            }
        }
        if (!关键帧)
        {
            foreach (long 实体编号 in _上一帧.Keys)
            {
                if (!_当前实体集合.Contains(实体编号))
                {
                    _删除实体.Add(实体编号);
                }
            }
        }
        foreach (EntitySnapshot 实体 in _变化实体)
        {
            _上一帧[实体.Id] = 实体;
        }
        foreach (long 实体编号 in _删除实体)
        {
            _上一帧.Remove(实体编号);
        }
        bool 玩家已变化 = 关键帧 || !玩家数组相同(_上一帧玩家, current.Players);
        if (玩家已变化)
        {
            _上一帧玩家 = (PlayerSnapshot[])current.Players.Clone();
        }
        bool 队伍已变化 = 关键帧 || !长数组相同(_上一帧队伍, current.PlayerTeams);
        if (队伍已变化)
        {
            _上一帧队伍 = (long[])current.PlayerTeams.Clone();
        }
        bool 关系已变化 = 关键帧 || !长数组相同(_上一帧关系, current.PlayerRelations);
        if (关系已变化)
        {
            _上一帧关系 = (long[])current.PlayerRelations.Clone();
        }
        bool 视野已变化 = false;
        byte[] 视野状态 = System.Array.Empty<byte>();
        if (current.HasVision)
        {
            if (current.视野来源 != null)
            {
                视野已变化 = 关键帧
                    || _视野 == null
                    || _视野版本 != current.视野版本;
                if (视野已变化)
                {
                    视野状态 = current.视野来源.States();
                    _视野 = 视野状态;
                    _视野版本 = current.视野版本;
                }
            }
            else
            {
                视野已变化 = 关键帧
                    || _视野 == null
                    || !字节数组相同(_视野, current.VisionStates);
                if (视野已变化)
                {
                    视野状态 = current.VisionStates;
                    _视野 = 视野状态;
                }
            }
        }
        long 历史末tick = current.HistoryTicks.Length > 0
            ? current.HistoryTicks[current.HistoryTicks.Length - 1]
            : -1;
        bool 历史已变化 = 关键帧
            || current.HistoryTicks.Length != _历史样本数
            || 历史末tick != _历史末tick;
        if (历史已变化)
        {
            _历史样本数 = current.HistoryTicks.Length;
            _历史末tick = 历史末tick;
        }
        return new SnapshotFrame
        {
            Tick = current.Tick,
            Turn = current.Turn,
            Phase = current.Phase,
            WinnerTeam = current.WinnerTeam,
            Reason = current.Reason,
            EndTick = current.EndTick,
            RuleMask = current.RuleMask,
            WonderHoldTicks = current.WonderHoldTicks,
            RelicHoldTicks = current.RelicHoldTicks,
            ScoreTickLimit = current.ScoreTickLimit,
            CampaignMissionId = current.CampaignMissionId,
            CampaignTitle = current.CampaignTitle,
            CampaignHint = current.CampaignHint,
            CampaignObjectives = current.CampaignObjectives,
            CampaignTriggerFired = current.CampaignTriggerFired,
            Players = 玩家已变化 ? current.Players : System.Array.Empty<PlayerSnapshot>(),
            PlayerTeams = 队伍已变化 ? current.PlayerTeams : System.Array.Empty<long>(),
            PlayerRelations = 关系已变化 ? current.PlayerRelations : System.Array.Empty<long>(),
            HasHistory = 历史已变化,
            HistoryTicks = 历史已变化 ? current.HistoryTicks : System.Array.Empty<long>(),
            HistoryScores = 历史已变化 ? current.HistoryScores : System.Array.Empty<long[]>(),
            军事分数历史 = 历史已变化 ? current.军事分数历史 : System.Array.Empty<long[]>(),
            经济分数历史 = 历史已变化 ? current.经济分数历史 : System.Array.Empty<long[]>(),
            科技分数历史 = 历史已变化 ? current.科技分数历史 : System.Array.Empty<long[]>(),
            Delta = !关键帧,
            Entities = 复制到复用数组(_变化实体, ref _变化实体数组),
            EntityMasks = 复制到复用数组(_字段掩码, ref _字段掩码数组),
            RemovedEntities = 复制到复用数组(_删除实体, ref _删除实体数组),
            VisionWidth = current.VisionWidth,
            VisionHeight = current.VisionHeight,
            HasVision = 视野已变化,
            VisionStates = 视野状态,
        };
    }

    private static T[] 复制到复用数组<T>(List<T> 来源, ref T[] 缓存)
    {
        if (缓存.Length != 来源.Count)
        {
            缓存 = new T[来源.Count];
        }
        来源.CopyTo(缓存);
        return 缓存;
    }

    private static bool 长数组相同(long[] 左, long[] 右) =>
        左.AsSpan().SequenceEqual(右);

    private static bool 玩家数组相同(PlayerSnapshot[] 左, PlayerSnapshot[] 右) =>
        左.Length == 右.Length
        && MemoryMarshal.AsBytes(左.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(右.AsSpan()));

    private static bool 字节数组相同(byte[] 左, byte[] 右)
    {
        if (左.Length != 右.Length)
        {
            return false;
        }
        for (int 索引 = 0; 索引 < 左.Length; 索引++)
        {
            if (左[索引] != 右[索引])
            {
                return false;
            }
        }
        return true;
    }
}
