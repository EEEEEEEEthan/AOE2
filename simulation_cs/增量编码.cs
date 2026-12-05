using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 每条连接一份的增量编码器：首次下发关键帧，其后只下发新增/变化实体（按字段掩码）、消失实体 id，
/// 视野位图仅在内容变化时附带。变化检测只做整数比较，不改变模拟状态。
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
    private byte[]? _vision;
    private int _historyCount = -1;
    private long _historyLastTick = -1;

    /// <summary>丢弃已发送状态：下一次 <see cref="Build"/> 强制关键帧（慢客户端丢帧或重连时调用）。</summary>
    public void Reset()
    {
        _previous.Clear();
        _vision = null;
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
            else if (!previous.SameAs(entity))
            {
                _changed.Add(entity);
                _masks.Add(DiffMask(previous, entity));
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
        bool visionChanged = current.HasVision
            && (keyframe || _vision == null || !SameBytes(_vision, current.VisionStates));
        if (visionChanged)
        {
            _vision = current.VisionStates;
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
            Players = current.Players,
            PlayerTeams = current.PlayerTeams,
            PlayerRelations = current.PlayerRelations,
            HasHistory = historyChanged,
            HistoryTicks = historyChanged ? current.HistoryTicks : System.Array.Empty<long>(),
            HistoryScores = historyChanged ? current.HistoryScores : System.Array.Empty<long[]>(),
            Delta = !keyframe,
            Entities = _changed.ToArray(),
            EntityMasks = _masks.ToArray(),
            RemovedEntities = _removed.ToArray(),
            VisionWidth = current.VisionWidth,
            VisionHeight = current.VisionHeight,
            HasVision = visionChanged,
            VisionStates = visionChanged ? _vision! : System.Array.Empty<byte>(),
        };
    }

    private static ulong DiffMask(in EntitySnapshot previous, in EntitySnapshot current)
    {
        ulong mask = 0;
        if (current.X != previous.X) mask |= 1ul;
        if (current.Y != previous.Y) mask |= 1ul << 1;
        if (current.Team != previous.Team) mask |= 1ul << 2;
        if (current.Kind != previous.Kind) mask |= 1ul << 3;
        if (current.Hp != previous.Hp) mask |= 1ul << 4;
        if (current.NodeType != previous.NodeType) mask |= 1ul << 5;
        if (current.NodeSubtype != previous.NodeSubtype) mask |= 1ul << 6;
        if (current.NodeRemaining != previous.NodeRemaining) mask |= 1ul << 7;
        if (current.GatherState != previous.GatherState) mask |= 1ul << 8;
        if (current.CarryType != previous.CarryType) mask |= 1ul << 9;
        if (current.CarryAmount != previous.CarryAmount) mask |= 1ul << 10;
        if (current.BuildingType != previous.BuildingType) mask |= 1ul << 11;
        if (current.Width != previous.Width) mask |= 1ul << 12;
        if (current.Height != previous.Height) mask |= 1ul << 13;
        if (current.BuildingState != previous.BuildingState) mask |= 1ul << 14;
        if (current.BuildingProgress != previous.BuildingProgress) mask |= 1ul << 15;
        if (current.BuildingMaxProgress != previous.BuildingMaxProgress) mask |= 1ul << 16;
        if (current.GarrisonCount != previous.GarrisonCount) mask |= 1ul << 17;
        if (current.GarrisonCapacity != previous.GarrisonCapacity) mask |= 1ul << 18;
        if (current.RepairState != previous.RepairState) mask |= 1ul << 19;
        if (current.RepairTarget != previous.RepairTarget) mask |= 1ul << 20;
        if (current.GateState != previous.GateState) mask |= 1ul << 21;
        if (current.UnitType != previous.UnitType) mask |= 1ul << 22;
        if (current.MaxHp != previous.MaxHp) mask |= 1ul << 23;
        if (current.ProdUnitType != previous.ProdUnitType) mask |= 1ul << 24;
        if (current.ProdTicksLeft != previous.ProdTicksLeft) mask |= 1ul << 25;
        if (current.ProdTicksTotal != previous.ProdTicksTotal) mask |= 1ul << 26;
        if (current.ProdQueueCount != previous.ProdQueueCount) mask |= 1ul << 27;
        if (current.ProdRepeat != previous.ProdRepeat) mask |= 1ul << 28;
        if (current.TransportCount != previous.TransportCount) mask |= 1ul << 29;
        if (current.TransportCapacity != previous.TransportCapacity) mask |= 1ul << 30;
        if (current.TrebuchetState != previous.TrebuchetState) mask |= 1ul << 31;
        if (current.Damage != previous.Damage) mask |= 1ul << 32;
        if (current.ArmorMelee != previous.ArmorMelee) mask |= 1ul << 33;
        if (current.ArmorPierce != previous.ArmorPierce) mask |= 1ul << 34;
        if (current.ArmorSiege != previous.ArmorSiege) mask |= 1ul << 35;
        if (current.RangeMin != previous.RangeMin) mask |= 1ul << 36;
        if (current.RangeMax != previous.RangeMax) mask |= 1ul << 37;
        if (current.Cooldown != previous.Cooldown) mask |= 1ul << 38;
        if (current.Speed != previous.Speed) mask |= 1ul << 39;
        if (current.ResearchKind != previous.ResearchKind) mask |= 1ul << 40;
        if (current.ResearchTarget != previous.ResearchTarget) mask |= 1ul << 41;
        if (current.ResearchProgress != previous.ResearchProgress) mask |= 1ul << 42;
        if (current.ResearchMaxProgress != previous.ResearchMaxProgress) mask |= 1ul << 43;
        if (current.TowerLevel != previous.TowerLevel) mask |= 1ul << 44;
        if (current.Moving != previous.Moving) mask |= 1ul << 45;
        if (current.Constructing != previous.Constructing) mask |= 1ul << 46;
        if (current.RallyX != previous.RallyX) mask |= 1ul << 47;
        if (current.RallyY != previous.RallyY) mask |= 1ul << 48;
        if (current.RallyTarget != previous.RallyTarget) mask |= 1ul << 49;
        if (current.Idle != previous.Idle) mask |= 1ul << 50;
        if (current.Sight != previous.Sight) mask |= 1ul << 51;
        if (current.Stance != previous.Stance) mask |= 1ul << 52;
        if (current.CarryCapacity != previous.CarryCapacity) mask |= 1ul << 53;
        return mask;
    }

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
