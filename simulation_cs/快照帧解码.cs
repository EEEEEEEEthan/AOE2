using System.Collections.Generic;
using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    private static EntitySnapshot ReadEntity(BinaryReader reader, long id, in EntitySnapshot baseline)
    {
        ulong mask = reader.ReadUInt64();
        实体快照构建器 构建器 = default;
        // 先用基线填满全部字段，再按掩码覆盖变化字段，缺字段名称与顺序由字段表唯一定义。
        foreach (实体快照列.列定义 列 in 实体快照列.全部)
        {
            列.写入(ref 构建器, 列.读取(baseline));
        }
        foreach (实体快照列.列定义 列 in 实体快照列.线上序列)
        {
            if ((mask & (1ul << 列.掩码位)) != 0)
            {
                列.写入(ref 构建器, reader.ReadInt64());
            }
        }
        return 构建器.构建(id);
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
            frame.军事分数历史 = new long[samples][];
            frame.经济分数历史 = new long[samples][];
            frame.科技分数历史 = new long[samples][];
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
                frame.军事分数历史[index] = 读分类曲线(reader);
                frame.经济分数历史[index] = 读分类曲线(reader);
                frame.科技分数历史[index] = 读分类曲线(reader);
            }
        }
        frame.CampaignMissionId = reader.ReadString();
        frame.CampaignTitle = reader.ReadString();
        frame.CampaignHint = reader.ReadString();
        int campaignObjectiveCount = reader.ReadInt32();
        frame.CampaignObjectives = new CampaignObjectiveSnapshot[campaignObjectiveCount];
        for (int index = 0; index < campaignObjectiveCount; index++)
        {
            frame.CampaignObjectives[index] = new CampaignObjectiveSnapshot
            {
                Id = reader.ReadString(),
                Text = reader.ReadString(),
                Kind = reader.ReadInt64(),
                Progress = reader.ReadInt64(),
                Target = reader.ReadInt64(),
                Done = reader.ReadInt64(),
            };
        }
        int campaignTriggerCount = reader.ReadInt32();
        frame.CampaignTriggerFired = new long[campaignTriggerCount];
        for (int index = 0; index < campaignTriggerCount; index++)
        {
            frame.CampaignTriggerFired[index] = reader.ReadInt64();
        }
        return frame;
    }

    /// <summary>读取一条分类分数曲线（逐队/逐玩家）。</summary>
    private static long[] 读分类曲线(BinaryReader reader)
    {
        int 长度 = reader.ReadInt32();
        var 数值 = new long[长度];
        for (int 下标 = 0; 下标 < 长度; 下标++)
        {
            数值[下标] = reader.ReadInt64();
        }
        return 数值;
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
            CampaignMissionId = CampaignMissionId,
            CampaignTitle = CampaignTitle,
            CampaignHint = CampaignHint,
            CampaignObjectives = CampaignObjectives,
            CampaignTriggerFired = CampaignTriggerFired,
            Players = Players.Length > 0 ? Players : previous.Players,
            PlayerTeams = PlayerTeams.Length > 0 ? PlayerTeams : previous.PlayerTeams,
            PlayerRelations = PlayerRelations.Length > 0 ? PlayerRelations : previous.PlayerRelations,
            HasHistory = HasHistory || previous.HasHistory,
            HistoryTicks = HasHistory ? HistoryTicks : previous.HistoryTicks,
            HistoryScores = HasHistory ? HistoryScores : previous.HistoryScores,
            军事分数历史 = HasHistory ? 军事分数历史 : previous.军事分数历史,
            经济分数历史 = HasHistory ? 经济分数历史 : previous.经济分数历史,
            科技分数历史 = HasHistory ? 科技分数历史 : previous.科技分数历史,
            Entities = merged,
            VisionWidth = HasVision ? VisionWidth : previous.VisionWidth,
            VisionHeight = HasVision ? VisionHeight : previous.VisionHeight,
            HasVision = HasVision || previous.HasVision,
            VisionStates = HasVision ? VisionStates : previous.VisionStates,
        };
    }
}
