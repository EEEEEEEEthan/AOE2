using System.IO;

namespace AoeSim;

/// <summary>
/// 延迟快照帧：服务器定期把每条连接的往返毫秒与在线状态广播给大厅与对局内的所有客户端，
/// 供大厅槽位与玩家列表显示延迟。纯展示数据，不参与锁步模拟。
/// </summary>
public sealed class 延迟帧
{
    /// <summary>在线但尚未测到样本。</summary>
    public const long 连接中 = -1;

    /// <summary>电脑座位没有网络往返，用独立标记与真人区分。</summary>
    public const long 电脑 = -2;

    public readonly struct 条目
    {
        public readonly long 座位;
        public readonly long 往返毫秒;
        public readonly bool 在线;

        public 条目(long 座位, long 往返毫秒, bool 在线)
        {
            this.座位 = 座位;
            this.往返毫秒 = 往返毫秒;
            this.在线 = 在线;
        }
    }

    public 条目[] 条目列表 = System.Array.Empty<条目>();

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(条目列表.Length);
            foreach (条目 entry in 条目列表)
            {
                writer.Write(entry.座位);
                writer.Write(entry.往返毫秒);
                writer.Write(entry.在线);
            }
        }
        return stream.ToArray();
    }

    public static 延迟帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int count = reader.ReadInt32();
        var entries = new 条目[count];
        for (int index = 0; index < count; index++)
        {
            entries[index] = new 条目(reader.ReadInt64(), reader.ReadInt64(), reader.ReadBoolean());
        }
        return new 延迟帧 { 条目列表 = entries };
    }
}
