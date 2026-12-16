using System.IO;

namespace AoeSim;

public sealed partial class SnapshotFrame
{
    private static void 写入视野状态(BinaryWriter writer, byte[] 状态)
    {
        writer.Write(状态.Length);
        if (状态.Length == 0)
        {
            return;
        }
        int 段数 = 0;
        for (int 索引 = 0; 索引 < 状态.Length;)
        {
            byte 值 = 状态[索引];
            while (索引 < 状态.Length && 状态[索引] == 值)
            {
                索引++;
            }
            段数++;
        }
        bool 使用游程编码 = 段数 * 5 < 状态.Length;
        writer.Write(使用游程编码);
        if (!使用游程编码)
        {
            writer.Write(状态);
            return;
        }
        writer.Write(段数);
        for (int 索引 = 0; 索引 < 状态.Length;)
        {
            byte 值 = 状态[索引];
            int 段起点 = 索引;
            while (索引 < 状态.Length && 状态[索引] == 值)
            {
                索引++;
            }
            writer.Write(值);
            writer.Write(索引 - 段起点);
        }
    }

    private static byte[] 读取视野状态(BinaryReader reader)
    {
        int 长度 = reader.ReadInt32();
        if (长度 == 0)
        {
            return System.Array.Empty<byte>();
        }
        if (!reader.ReadBoolean())
        {
            return reader.ReadBytes(长度);
        }
        var 状态 = new byte[长度];
        int 段数 = reader.ReadInt32();
        int 偏移 = 0;
        for (int 段 = 0; 段 < 段数; 段++)
        {
            byte 值 = reader.ReadByte();
            int 数量 = reader.ReadInt32();
            System.Array.Fill(状态, 值, 偏移, 数量);
            偏移 += 数量;
        }
        return 状态;
    }
}
