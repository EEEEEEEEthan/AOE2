using System.Collections.Generic;
using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    private static EntitySnapshot ReadEntity(BinaryReader reader, long id, in EntitySnapshot baseline)
    {
        ulong mask = reader.ReadUInt64();
        long x = baseline.X;
        long y = baseline.Y;
        long team = baseline.Team;
        long kind = baseline.Kind;
        long hp = baseline.Hp;
        long nodeType = baseline.NodeType;
        long nodeSubtype = baseline.NodeSubtype;
        long nodeRemaining = baseline.NodeRemaining;
        long gatherState = baseline.GatherState;
        long carryType = baseline.CarryType;
        long carryAmount = baseline.CarryAmount;
        long carryCapacity = baseline.CarryCapacity;
        long buildingType = baseline.BuildingType;
        long width = baseline.Width;
        long height = baseline.Height;
        long buildingState = baseline.BuildingState;
        long buildingProgress = baseline.BuildingProgress;
        long buildingMaxProgress = baseline.BuildingMaxProgress;
        long garrisonCount = baseline.GarrisonCount;
        long garrisonCapacity = baseline.GarrisonCapacity;
        long repairState = baseline.RepairState;
        long repairTarget = baseline.RepairTarget;
        long gateState = baseline.GateState;
        long unitType = baseline.UnitType;
        long maxHp = baseline.MaxHp;
        long prodUnitType = baseline.ProdUnitType;
        long prodTicksLeft = baseline.ProdTicksLeft;
        long prodTicksTotal = baseline.ProdTicksTotal;
        long prodQueueCount = baseline.ProdQueueCount;
        long prodRepeat = baseline.ProdRepeat;
        long transportCount = baseline.TransportCount;
        long transportCapacity = baseline.TransportCapacity;
        long trebuchetState = baseline.TrebuchetState;
        long damage = baseline.Damage;
        long armorMelee = baseline.ArmorMelee;
        long armorPierce = baseline.ArmorPierce;
        long armorSiege = baseline.ArmorSiege;
        long rangeMin = baseline.RangeMin;
        long rangeMax = baseline.RangeMax;
        long cooldown = baseline.Cooldown;
        long speed = baseline.Speed;
        long researchKind = baseline.ResearchKind;
        long researchTarget = baseline.ResearchTarget;
        long researchProgress = baseline.ResearchProgress;
        long researchMaxProgress = baseline.ResearchMaxProgress;
        long towerLevel = baseline.TowerLevel;
        long moving = baseline.Moving;
        long constructing = baseline.Constructing;
        long rallyX = baseline.RallyX;
        long rallyY = baseline.RallyY;
        long rallyTarget = baseline.RallyTarget;
        long idle = baseline.Idle;
        long sight = baseline.Sight;
        long stance = baseline.Stance;
        if ((mask & 1ul) != 0) x = reader.ReadInt64();
        if ((mask & (1ul << 1)) != 0) y = reader.ReadInt64();
        if ((mask & (1ul << 2)) != 0) team = reader.ReadInt64();
        if ((mask & (1ul << 3)) != 0) kind = reader.ReadInt64();
        if ((mask & (1ul << 4)) != 0) hp = reader.ReadInt64();
        if ((mask & (1ul << 5)) != 0) nodeType = reader.ReadInt64();
        if ((mask & (1ul << 6)) != 0) nodeSubtype = reader.ReadInt64();
        if ((mask & (1ul << 7)) != 0) nodeRemaining = reader.ReadInt64();
        if ((mask & (1ul << 8)) != 0) gatherState = reader.ReadInt64();
        if ((mask & (1ul << 9)) != 0) carryType = reader.ReadInt64();
        if ((mask & (1ul << 10)) != 0) carryAmount = reader.ReadInt64();
        if ((mask & (1ul << 11)) != 0) buildingType = reader.ReadInt64();
        if ((mask & (1ul << 12)) != 0) width = reader.ReadInt64();
        if ((mask & (1ul << 13)) != 0) height = reader.ReadInt64();
        if ((mask & (1ul << 14)) != 0) buildingState = reader.ReadInt64();
        if ((mask & (1ul << 15)) != 0) buildingProgress = reader.ReadInt64();
        if ((mask & (1ul << 16)) != 0) buildingMaxProgress = reader.ReadInt64();
        if ((mask & (1ul << 17)) != 0) garrisonCount = reader.ReadInt64();
        if ((mask & (1ul << 18)) != 0) garrisonCapacity = reader.ReadInt64();
        if ((mask & (1ul << 19)) != 0) repairState = reader.ReadInt64();
        if ((mask & (1ul << 20)) != 0) repairTarget = reader.ReadInt64();
        if ((mask & (1ul << 21)) != 0) gateState = reader.ReadInt64();
        if ((mask & (1ul << 22)) != 0) unitType = reader.ReadInt64();
        if ((mask & (1ul << 23)) != 0) maxHp = reader.ReadInt64();
        if ((mask & (1ul << 24)) != 0) prodUnitType = reader.ReadInt64();
        if ((mask & (1ul << 25)) != 0) prodTicksLeft = reader.ReadInt64();
        if ((mask & (1ul << 26)) != 0) prodTicksTotal = reader.ReadInt64();
        if ((mask & (1ul << 27)) != 0) prodQueueCount = reader.ReadInt64();
        if ((mask & (1ul << 28)) != 0) prodRepeat = reader.ReadInt64();
        if ((mask & (1ul << 29)) != 0) transportCount = reader.ReadInt64();
        if ((mask & (1ul << 30)) != 0) transportCapacity = reader.ReadInt64();
        if ((mask & (1ul << 31)) != 0) trebuchetState = reader.ReadInt64();
        if ((mask & (1ul << 32)) != 0) damage = reader.ReadInt64();
        if ((mask & (1ul << 33)) != 0) armorMelee = reader.ReadInt64();
        if ((mask & (1ul << 34)) != 0) armorPierce = reader.ReadInt64();
        if ((mask & (1ul << 35)) != 0) armorSiege = reader.ReadInt64();
        if ((mask & (1ul << 36)) != 0) rangeMin = reader.ReadInt64();
        if ((mask & (1ul << 37)) != 0) rangeMax = reader.ReadInt64();
        if ((mask & (1ul << 38)) != 0) cooldown = reader.ReadInt64();
        if ((mask & (1ul << 39)) != 0) speed = reader.ReadInt64();
        if ((mask & (1ul << 40)) != 0) researchKind = reader.ReadInt64();
        if ((mask & (1ul << 41)) != 0) researchTarget = reader.ReadInt64();
        if ((mask & (1ul << 42)) != 0) researchProgress = reader.ReadInt64();
        if ((mask & (1ul << 43)) != 0) researchMaxProgress = reader.ReadInt64();
        if ((mask & (1ul << 44)) != 0) towerLevel = reader.ReadInt64();
        if ((mask & (1ul << 45)) != 0) moving = reader.ReadInt64();
        if ((mask & (1ul << 46)) != 0) constructing = reader.ReadInt64();
        if ((mask & (1ul << 47)) != 0) rallyX = reader.ReadInt64();
        if ((mask & (1ul << 48)) != 0) rallyY = reader.ReadInt64();
        if ((mask & (1ul << 49)) != 0) rallyTarget = reader.ReadInt64();
        if ((mask & (1ul << 50)) != 0) idle = reader.ReadInt64();
        if ((mask & (1ul << 51)) != 0) sight = reader.ReadInt64();
        if ((mask & (1ul << 52)) != 0) stance = reader.ReadInt64();
        if ((mask & (1ul << 53)) != 0) carryCapacity = reader.ReadInt64();
        return new EntitySnapshot(
            id, x, y, team, kind, hp, nodeType, nodeSubtype, nodeRemaining,
            gatherState, carryType, carryAmount, carryCapacity, buildingType, width, height,
            buildingState, buildingProgress, buildingMaxProgress, garrisonCount,
            garrisonCapacity, repairState, repairTarget, gateState, unitType, maxHp,
            prodUnitType, prodTicksLeft, prodTicksTotal, prodQueueCount, prodRepeat,
            transportCount, transportCapacity, trebuchetState, damage, armorMelee,
            armorPierce, armorSiege, rangeMin, rangeMax, cooldown, speed,
            researchKind, researchTarget, researchProgress, researchMaxProgress, towerLevel,
            moving, constructing, rallyX, rallyY, rallyTarget, idle, sight, stance);
    }

    /// <summary>
    /// 解码快照。增量帧的字段掩码需要基线恢复：<paramref name="previous"/> 必须是客户端上一帧合并后的
    /// 完整快照；关键帧（Delta=false）可传 null。
    /// </summary>
    public static SnapshotFrame Decode(byte[] data, SnapshotFrame? previous = null)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new SnapshotFrame
        {
            Tick = reader.ReadInt64(),
            Turn = reader.ReadInt64(),
            Phase = reader.ReadInt64(),
            WinnerTeam = reader.ReadInt64(),
            Reason = reader.ReadInt64(),
            EndTick = reader.ReadInt64(),
            RuleMask = reader.ReadInt64(),
            WonderHoldTicks = reader.ReadInt64(),
            RelicHoldTicks = reader.ReadInt64(),
            ScoreTickLimit = reader.ReadInt64(),
            Delta = reader.ReadBoolean(),
        };
        Dictionary<long, EntitySnapshot>? baselines = null;
        if (frame.Delta && previous != null)
        {
            baselines = new Dictionary<long, EntitySnapshot>(previous.Entities.Length);
            foreach (EntitySnapshot entity in previous.Entities)
            {
                baselines[entity.Id] = entity;
            }
        }
        int playerCount = reader.ReadInt32();
        var players = new PlayerSnapshot[playerCount];
        for (int index = 0; index < playerCount; index++)
        {
            players[index] = 玩家快照编解码.读取(reader);
        }
        frame.Players = players;
        int teamCount = reader.ReadInt32();
        if (teamCount < 0)
        {
            throw new InvalidDataException("快照队伍映射长度非法");
        }
        var playerTeams = new long[teamCount];
        for (int index = 0; index < teamCount; index++)
        {
            playerTeams[index] = reader.ReadInt64();
        }
        frame.PlayerTeams = playerTeams;
        int relationCount = reader.ReadInt32();
        if (relationCount < 0)
        {
            throw new InvalidDataException("快照外交关系矩阵长度非法");
        }
        var playerRelations = new long[relationCount];
        for (int index = 0; index < relationCount; index++)
        {
            playerRelations[index] = reader.ReadInt64();
        }
        frame.PlayerRelations = playerRelations;
        int count = reader.ReadInt32();
        var entities = new EntitySnapshot[count];
        for (int index = 0; index < count; index++)
        {
            long id = reader.ReadInt64();
            EntitySnapshot baseline = default;
            if (baselines != null)
            {
                baselines.TryGetValue(id, out baseline);
            }
            entities[index] = ReadEntity(reader, id, baseline);
        }
        frame.Entities = entities;
        int removedCount = reader.ReadInt32();
        var removed = new long[removedCount];
        for (int index = 0; index < removedCount; index++)
        {
            removed[index] = reader.ReadInt64();
        }
        frame.RemovedEntities = removed;
        frame.VisionWidth = reader.ReadInt64();
        frame.VisionHeight = reader.ReadInt64();
        frame.HasVision = reader.ReadBoolean();
        frame.VisionStates = frame.HasVision ? ReadVisionStates(reader) : System.Array.Empty<byte>();
        frame.HasHistory = reader.ReadBoolean();
        if (frame.HasHistory)
        {
            int samples = reader.ReadInt32();
            frame.HistoryTicks = new long[samples];
            frame.HistoryScores = new long[samples][];
            for (int index = 0; index < samples; index++)
            {
                frame.HistoryTicks[index] = reader.ReadInt64();
                int scores = reader.ReadInt32();
                var values = new long[scores];
                for (int scoreIndex = 0; scoreIndex < scores; scoreIndex++)
                {
                    values[scoreIndex] = reader.ReadInt64();
                }
                frame.HistoryScores[index] = values;
            }
        }
        return frame;
    }

    /// <summary>把增量帧合并到上一帧完整快照：替换变化实体、删除消失实体；视野未下发时沿用上一帧。</summary>
    public SnapshotFrame Merge(SnapshotFrame previous)
    {
        if (!Delta)
        {
            return this;
        }
        var removed = new HashSet<long>(RemovedEntities);
        var changed = new Dictionary<long, EntitySnapshot>(Entities.Length);
        foreach (EntitySnapshot entity in Entities)
        {
            changed[entity.Id] = entity;
        }
        var merged = new EntitySnapshot[previous.Entities.Length + Entities.Length];
        int count = 0;
        foreach (EntitySnapshot entity in previous.Entities)
        {
            if (removed.Contains(entity.Id))
            {
                continue;
            }
            merged[count++] = changed.TryGetValue(entity.Id, out EntitySnapshot updated) ? updated : entity;
            changed.Remove(entity.Id);
        }
        foreach (EntitySnapshot entity in changed.Values)
        {
            merged[count++] = entity;
        }
        System.Array.Resize(ref merged, count);
        return new SnapshotFrame
        {
            Tick = Tick,
            Turn = Turn,
            Phase = Phase,
            WinnerTeam = WinnerTeam,
            Reason = Reason,
            EndTick = EndTick,
            RuleMask = RuleMask,
            WonderHoldTicks = WonderHoldTicks,
            RelicHoldTicks = RelicHoldTicks,
            ScoreTickLimit = ScoreTickLimit,
            Players = Players.Length > 0 ? Players : previous.Players,
            PlayerTeams = PlayerTeams.Length > 0 ? PlayerTeams : previous.PlayerTeams,
            PlayerRelations = PlayerRelations.Length > 0 ? PlayerRelations : previous.PlayerRelations,
            HasHistory = HasHistory || previous.HasHistory,
            HistoryTicks = HasHistory ? HistoryTicks : previous.HistoryTicks,
            HistoryScores = HasHistory ? HistoryScores : previous.HistoryScores,
            Entities = merged,
            VisionWidth = HasVision ? VisionWidth : previous.VisionWidth,
            VisionHeight = HasVision ? VisionHeight : previous.VisionHeight,
            HasVision = HasVision || previous.HasVision,
            VisionStates = HasVision ? VisionStates : previous.VisionStates,
        };
    }
}
