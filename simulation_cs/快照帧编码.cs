using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    public byte[] Encode()
    {
        byte[] buffer = EncodeToBuffer(out int length);
        var result = new byte[length];
        System.Buffer.BlockCopy(buffer, 0, result, 0, length);
        return result;
    }

    /// <summary>写入可复用的内部缓冲，返回起始缓冲与有效长度；调用方须在下一次 EncodeToBuffer 前用完。</summary>
    public byte[] EncodeToBuffer(out int length)
    {
        MemoryStream stream = _编码流 ??= new MemoryStream(64 * 1024);
        stream.SetLength(0);
        stream.Position = 0;
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Tick);
            writer.Write(Turn);
            writer.Write(Phase);
            writer.Write(WinnerTeam);
            writer.Write(Reason);
            writer.Write(EndTick);
            writer.Write(RuleMask);
            writer.Write(WonderHoldTicks);
            writer.Write(RelicHoldTicks);
            writer.Write(ScoreTickLimit);
            writer.Write(全科技);
            writer.Write(Delta);
            writer.Write(Players.Length);
            foreach (PlayerSnapshot player in Players)
            {
                玩家快照编解码.写入(writer, player);
            }
            writer.Write(PlayerTeams.Length);
            foreach (long team in PlayerTeams)
            {
                writer.Write(team);
            }
            writer.Write(PlayerRelations.Length);
            foreach (long relation in PlayerRelations)
            {
                writer.Write(relation);
            }
            writer.Write(Entities.Length);
            for (int index = 0; index < Entities.Length; index++)
            {
                WriteEntity(writer, Entities[index], EntityMasks.Length == Entities.Length ? EntityMasks[index] : SnapshotDelta.AllFields);
            }
            writer.Write(RemovedEntities.Length);
            foreach (long removed in RemovedEntities)
            {
                writer.Write(removed);
            }
            writer.Write(视野宽度);
            writer.Write(视野高度);
            writer.Write(包含视野);
            writer.Write(当前视野版本);
            if (包含视野)
            {
                写入视野状态(writer, 视野状态);
            }
            writer.Write(HasHistory);
            if (HasHistory)
            {
                writer.Write(HistoryTicks.Length);
                for (int index = 0; index < HistoryTicks.Length; index++)
                {
                    writer.Write(HistoryTicks[index]);
                    long[] scores = HistoryScores.Length > index ? HistoryScores[index] : System.Array.Empty<long>();
                    writer.Write(scores.Length);
                    foreach (long score in scores)
                    {
                        writer.Write(score);
                    }
                    写分类曲线(writer, 军事分数历史, index);
                    写分类曲线(writer, 经济分数历史, index);
                    写分类曲线(writer, 科技分数历史, index);
                }
            }
            writer.Write(战役任务编号);
            writer.Write(战役名称);
            writer.Write(战役提示);
            writer.Write(战役目标列表.Length);
            foreach (战役目标快照 目标 in 战役目标列表)
            {
                writer.Write(目标.编号 ?? "");
                writer.Write(目标.文案 ?? "");
                writer.Write(目标.种类);
                writer.Write(目标.进度);
                writer.Write(目标.目标值);
                writer.Write(目标.已完成);
            }
            writer.Write(战役触发已发生.Length);
            foreach (long 已触发 in 战役触发已发生)
            {
                writer.Write(已触发);
            }
        }
        length = (int)stream.Length;
        return stream.GetBuffer();
    }

    /// <summary>按样本下标写入一条分类分数曲线，越界时写空数组占位。</summary>
    private static void 写分类曲线(BinaryWriter writer, long[][] 曲线数组, int 下标)
    {
        long[] 数值 = 曲线数组.Length > 下标 ? 曲线数组[下标] : System.Array.Empty<long>();
        writer.Write(数值.Length);
        foreach (long value in 数值)
        {
            writer.Write(value);
        }
    }

    /// <summary>按掩码写实体：Id 恒写，其余字段仅写掩码位为 1 的部分；字段顺序由 <see cref="实体快照列.线上序列"/> 唯一定义。</summary>
    private static void WriteEntity(BinaryWriter writer, in EntitySnapshot entity, ulong mask)
    {
        writer.Write(entity.Id);
        writer.Write(mask);
        foreach (实体快照列.列定义 列 in 实体快照列.线上序列)
        {
            if ((mask & (1ul << 列.掩码位)) != 0)
            {
                writer.Write(列.读取(entity));
            }
        }
    }
}
