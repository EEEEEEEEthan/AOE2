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
        MemoryStream stream = _encodeStream ??= new MemoryStream(64 * 1024);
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
            writer.Write(VisionWidth);
            writer.Write(VisionHeight);
            writer.Write(HasVision);
            if (HasVision)
            {
                WriteVisionStates(writer, VisionStates);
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
                }
            }
        }
        length = (int)stream.Length;
        return stream.GetBuffer();
    }

    /// <summary>按掩码写实体：Id 恒写，其余字段仅写掩码位为 1 的部分，掩码为全量时等价于完整字段。</summary>
    private static void WriteEntity(BinaryWriter writer, in EntitySnapshot entity, ulong mask)
    {
        writer.Write(entity.Id);
        writer.Write(mask);
        if ((mask & 1ul) != 0) writer.Write(entity.X);
        if ((mask & (1ul << 1)) != 0) writer.Write(entity.Y);
        if ((mask & (1ul << 2)) != 0) writer.Write(entity.Team);
        if ((mask & (1ul << 3)) != 0) writer.Write(entity.Kind);
        if ((mask & (1ul << 4)) != 0) writer.Write(entity.Hp);
        if ((mask & (1ul << 5)) != 0) writer.Write(entity.NodeType);
        if ((mask & (1ul << 6)) != 0) writer.Write(entity.NodeSubtype);
        if ((mask & (1ul << 7)) != 0) writer.Write(entity.NodeRemaining);
        if ((mask & (1ul << 8)) != 0) writer.Write(entity.GatherState);
        if ((mask & (1ul << 9)) != 0) writer.Write(entity.CarryType);
        if ((mask & (1ul << 10)) != 0) writer.Write(entity.CarryAmount);
        if ((mask & (1ul << 11)) != 0) writer.Write(entity.BuildingType);
        if ((mask & (1ul << 12)) != 0) writer.Write(entity.Width);
        if ((mask & (1ul << 13)) != 0) writer.Write(entity.Height);
        if ((mask & (1ul << 14)) != 0) writer.Write(entity.BuildingState);
        if ((mask & (1ul << 15)) != 0) writer.Write(entity.BuildingProgress);
        if ((mask & (1ul << 16)) != 0) writer.Write(entity.BuildingMaxProgress);
        if ((mask & (1ul << 17)) != 0) writer.Write(entity.GarrisonCount);
        if ((mask & (1ul << 18)) != 0) writer.Write(entity.GarrisonCapacity);
        if ((mask & (1ul << 19)) != 0) writer.Write(entity.RepairState);
        if ((mask & (1ul << 20)) != 0) writer.Write(entity.RepairTarget);
        if ((mask & (1ul << 21)) != 0) writer.Write(entity.GateState);
        if ((mask & (1ul << 22)) != 0) writer.Write(entity.UnitType);
        if ((mask & (1ul << 23)) != 0) writer.Write(entity.MaxHp);
        if ((mask & (1ul << 24)) != 0) writer.Write(entity.ProdUnitType);
        if ((mask & (1ul << 25)) != 0) writer.Write(entity.ProdTicksLeft);
        if ((mask & (1ul << 26)) != 0) writer.Write(entity.ProdTicksTotal);
        if ((mask & (1ul << 27)) != 0) writer.Write(entity.ProdQueueCount);
        if ((mask & (1ul << 28)) != 0) writer.Write(entity.ProdRepeat);
        if ((mask & (1ul << 29)) != 0) writer.Write(entity.TransportCount);
        if ((mask & (1ul << 30)) != 0) writer.Write(entity.TransportCapacity);
        if ((mask & (1ul << 31)) != 0) writer.Write(entity.TrebuchetState);
        if ((mask & (1ul << 32)) != 0) writer.Write(entity.Damage);
        if ((mask & (1ul << 33)) != 0) writer.Write(entity.ArmorMelee);
        if ((mask & (1ul << 34)) != 0) writer.Write(entity.ArmorPierce);
        if ((mask & (1ul << 35)) != 0) writer.Write(entity.ArmorSiege);
        if ((mask & (1ul << 36)) != 0) writer.Write(entity.RangeMin);
        if ((mask & (1ul << 37)) != 0) writer.Write(entity.RangeMax);
        if ((mask & (1ul << 38)) != 0) writer.Write(entity.Cooldown);
        if ((mask & (1ul << 39)) != 0) writer.Write(entity.Speed);
        if ((mask & (1ul << 40)) != 0) writer.Write(entity.ResearchKind);
        if ((mask & (1ul << 41)) != 0) writer.Write(entity.ResearchTarget);
        if ((mask & (1ul << 42)) != 0) writer.Write(entity.ResearchProgress);
        if ((mask & (1ul << 43)) != 0) writer.Write(entity.ResearchMaxProgress);
        if ((mask & (1ul << 44)) != 0) writer.Write(entity.TowerLevel);
        if ((mask & (1ul << 45)) != 0) writer.Write(entity.Moving);
        if ((mask & (1ul << 46)) != 0) writer.Write(entity.Constructing);
        if ((mask & (1ul << 47)) != 0) writer.Write(entity.RallyX);
        if ((mask & (1ul << 48)) != 0) writer.Write(entity.RallyY);
        if ((mask & (1ul << 49)) != 0) writer.Write(entity.RallyTarget);
        if ((mask & (1ul << 50)) != 0) writer.Write(entity.Idle);
        if ((mask & (1ul << 51)) != 0) writer.Write(entity.Sight);
        if ((mask & (1ul << 52)) != 0) writer.Write(entity.Stance);
        if ((mask & (1ul << 53)) != 0) writer.Write(entity.CarryCapacity);
    }
}
