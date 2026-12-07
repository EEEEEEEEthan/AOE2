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

    private readonly Dictionary<long, EntitySnapshot> _previous = new();
    private readonly HashSet<long> _currentIds = new();
    private readonly List<EntitySnapshot> _changed = new();
    private readonly List<ulong> _masks = new();
    private readonly List<long> _removed = new();
    private EntitySnapshot[] _changedArray = System.Array.Empty<EntitySnapshot>();
    private ulong[] _masksArray = System.Array.Empty<ulong>();
    private long[] _removedArray = System.Array.Empty<long>();
    private PlayerSnapshot[] _previousPlayers = System.Array.Empty<PlayerSnapshot>();
    private long[] _previousTeams = System.Array.Empty<long>();
    private long[] _previousRelations = System.Array.Empty<long>();
    private byte[]? _vision;
    private long _visionVersion = -1;
    private int _historyCount = -1;
    private long _historyLastTick = -1;

    /// <summary>丢弃已发送状态：下一次 <see cref="Build"/> 强制关键帧（慢客户端丢帧或重连时调用）。</summary>
    public void Reset()
    {
        _previous.Clear();
        _previousPlayers = System.Array.Empty<PlayerSnapshot>();
        _previousTeams = System.Array.Empty<long>();
        _previousRelations = System.Array.Empty<long>();
        _vision = null;
        _visionVersion = -1;
        _historyCount = -1;
        _historyLastTick = -1;
    }

    public SnapshotFrame Build(SnapshotFrame current)
    {
        bool keyframe = _previous.Count == 0;
        _currentIds.Clear();
        _changed.Clear();
        _masks.Clear();
        _removed.Clear();
        foreach (EntitySnapshot entity in current.Entities)
        {
            _currentIds.Add(entity.Id);
            if (keyframe)
            {
                _changed.Add(entity);
                _masks.Add(AllFields);
                continue;
            }
            if (!_previous.TryGetValue(entity.Id, out EntitySnapshot previous))
            {
                _changed.Add(entity);
                _masks.Add(AllFields);
            }
            else if (previous.TryDiff(entity, out ulong mask))
            {
                _changed.Add(entity);
                _masks.Add(mask);
            }
        }
        if (!keyframe)
        {
            foreach (long id in _previous.Keys)
            {
                if (!_currentIds.Contains(id))
                {
                    _removed.Add(id);
                }
            }
        }
        foreach (EntitySnapshot entity in _changed)
        {
            _previous[entity.Id] = entity;
        }
        foreach (long id in _removed)
        {
            _previous.Remove(id);
        }
        bool playersChanged = keyframe || !SamePlayers(_previousPlayers, current.Players);
        if (playersChanged)
        {
            _previousPlayers = (PlayerSnapshot[])current.Players.Clone();
        }
        bool teamsChanged = keyframe || !SameLongs(_previousTeams, current.PlayerTeams);
        if (teamsChanged)
        {
            _previousTeams = (long[])current.PlayerTeams.Clone();
        }
        bool relationsChanged = keyframe || !SameLongs(_previousRelations, current.PlayerRelations);
        if (relationsChanged)
        {
            _previousRelations = (long[])current.PlayerRelations.Clone();
        }
        bool visionChanged = false;
        byte[] visionStates = System.Array.Empty<byte>();
        if (current.HasVision)
        {
            if (current.VisionSource != null)
            {
                visionChanged = keyframe
                    || _vision == null
                    || _visionVersion != current.VisionVersion;
                if (visionChanged)
                {
                    visionStates = current.VisionSource.States();
                    _vision = visionStates;
                    _visionVersion = current.VisionVersion;
                }
            }
            else
            {
                visionChanged = keyframe
                    || _vision == null
                    || !SameBytes(_vision, current.VisionStates);
                if (visionChanged)
                {
                    visionStates = current.VisionStates;
                    _vision = visionStates;
                }
            }
        }
        long historyLastTick = current.HistoryTicks.Length > 0
            ? current.HistoryTicks[current.HistoryTicks.Length - 1]
            : -1;
        bool historyChanged = keyframe
            || current.HistoryTicks.Length != _historyCount
            || historyLastTick != _historyLastTick;
        if (historyChanged)
        {
            _historyCount = current.HistoryTicks.Length;
            _historyLastTick = historyLastTick;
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
            Players = playersChanged ? current.Players : System.Array.Empty<PlayerSnapshot>(),
            PlayerTeams = teamsChanged ? current.PlayerTeams : System.Array.Empty<long>(),
            PlayerRelations = relationsChanged ? current.PlayerRelations : System.Array.Empty<long>(),
            HasHistory = historyChanged,
            HistoryTicks = historyChanged ? current.HistoryTicks : System.Array.Empty<long>(),
            HistoryScores = historyChanged ? current.HistoryScores : System.Array.Empty<long[]>(),
            Delta = !keyframe,
            Entities = CopyToReusableArray(_changed, ref _changedArray),
            EntityMasks = CopyToReusableArray(_masks, ref _masksArray),
            RemovedEntities = CopyToReusableArray(_removed, ref _removedArray),
            VisionWidth = current.VisionWidth,
            VisionHeight = current.VisionHeight,
            HasVision = visionChanged,
            VisionStates = visionStates,
        };
    }

    private static T[] CopyToReusableArray<T>(List<T> source, ref T[] cache)
    {
        if (cache.Length != source.Count)
        {
            cache = new T[source.Count];
        }
        source.CopyTo(cache);
        return cache;
    }

    private static bool SameLongs(long[] left, long[] right) =>
        left.AsSpan().SequenceEqual(right);

    private static bool SamePlayers(PlayerSnapshot[] left, PlayerSnapshot[] right) =>
        left.Length == right.Length
        && MemoryMarshal.AsBytes(left.AsSpan()).SequenceEqual(MemoryMarshal.AsBytes(right.AsSpan()));

    private static bool SameBytes(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (int index = 0; index < left.Length; index++)
        {
            if (left[index] != right[index])
            {
                return false;
            }
        }
        return true;
    }
}
