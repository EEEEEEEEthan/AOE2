using System.IO;

namespace AoeSim;

public static class EntityKind
{
    public const long Unit = 0;
    public const long Villager = 1;
    public const long ResourceNode = 2;
    public const long DropSite = 3;
    public const long Inventory = 4;
    public const long Monk = 5;
    public const long Relic = 6;
    public const long RelicSlot = 7;
    public const long Building = 8;
    public const long TradeCart = 9;
    public const long HuntingAnimal = 10;
    public const long TransportShip = 11;

    /// <summary>水面贸易船：与陆路贸易车共用 Trade 组件，按通行域区分。</summary>
    public const long TradeShip = 12;
}

/// <summary>网络协议版本：静态地图帧携带，握手时校验两端一致。</summary>
public static class NetProtocol
{
    public const int Version = 20;
}

/// <summary>
/// 观战视角帧：观战者上行请求切换观察方（-1 全图或玩家下标），服务器下行回执实际生效视角与玩家数。
/// 只影响该观战者收到的快照裁剪，不改变模拟，也不接受非观战连接使用。
/// </summary>
public sealed class 观战视角帧
{
    public long 观察方 = -1;
    public long 玩家数;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(观察方);
            writer.Write(玩家数);
        }
        return stream.ToArray();
    }

    public static 观战视角帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new 观战视角帧
        {
            观察方 = reader.ReadInt64(),
            玩家数 = reader.ReadInt64(),
        };
    }
}

/// <summary>聊天频道：全体广播所有连接，队伍只在同队玩家之间转发。</summary>
public static class 社交频道
{
    public const long 全体 = 0;
    public const long 队伍 = 1;
}

/// <summary>聊天帧：发送方由服务器按连接身份覆写，正文为纯表现层文本，不进入锁步模拟。</summary>
public sealed class 聊天帧
{
    public const int 正文上限 = 200;

    public long 频道 = 社交频道.全体;
    public long 发送者 = -1;
    public string 发送者名称 = "";
    public string 正文 = "";

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(频道);
            writer.Write(发送者);
            writer.Write(发送者名称);
            writer.Write(正文);
        }
        return stream.ToArray();
    }

    public static 聊天帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new 聊天帧
        {
            频道 = reader.ReadInt64(),
            发送者 = reader.ReadInt64(),
            发送者名称 = reader.ReadString(),
            正文 = reader.ReadString(),
        };
    }
}

/// <summary>地图信号帧：以格坐标标记位置，服务器只转发给同队连接；不改变模拟。</summary>
public sealed class 地图信号帧
{
    public long 发送者 = -1;
    public long 格子X;
    public long 格子Y;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(发送者);
            writer.Write(格子X);
            writer.Write(格子Y);
        }
        return stream.ToArray();
    }

    public static 地图信号帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new 地图信号帧
        {
            发送者 = reader.ReadInt64(),
            格子X = reader.ReadInt64(),
            格子Y = reader.ReadInt64(),
        };
    }
}

/// <summary>
/// 对局内不变的静态地图数据，连接建立时下发一次；之后每帧快照不再重复携带地形。
/// </summary>
public sealed class StaticMapFrame
{
    public int Version = NetProtocol.Version;
    public long Width;
    public long Height;
    public byte[] TerrainTypes = System.Array.Empty<byte>();
    public byte[] TerrainVertexHeights = System.Array.Empty<byte>();

    public static StaticMapFrame FromTerrain(TerrainGrid terrain) => new()
    {
        Width = terrain.Width,
        Height = terrain.Height,
        TerrainTypes = (byte[])terrain.Types.Clone(),
        TerrainVertexHeights = (byte[])terrain.VertexHeights.Clone(),
    };

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Version);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write(TerrainTypes.Length);
            writer.Write(TerrainTypes);
            writer.Write(TerrainVertexHeights.Length);
            writer.Write(TerrainVertexHeights);
        }
        return stream.ToArray();
    }

    public static StaticMapFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = reader.ReadInt32();
        if (version != NetProtocol.Version)
        {
            throw new InvalidDataException($"protocol version mismatch: {version}");
        }
        return new StaticMapFrame
        {
            Version = version,
            Width = reader.ReadInt64(),
            Height = reader.ReadInt64(),
            TerrainTypes = reader.ReadBytes(reader.ReadInt32()),
            TerrainVertexHeights = reader.ReadBytes(reader.ReadInt32()),
        };
    }
}

/// <summary>
/// 握手帧：服务器按接入顺序给该连接分配观察方 team，并下发对局节奏，
/// 客户端据此渲染自己的视野并把 RTT 换算成输入提前量。
/// </summary>
public sealed class WelcomeFrame
{
    public long ViewerTeam;
    public int TicksPerTurn = 6;
    public int TicksPerSecond = 30;

    /// <summary>玩家到队伍的映射（下标=玩家 id，值=队伍 id），供表现层显示同盟与队伍颜色。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();

    /// <summary>该连接是否为只读观战者；观战者不占玩家位，不能下发会影响模拟的指令。</summary>
    public bool 观战者;

    /// <summary>观战者当前观察方：-1 表示全图，>=0 表示按该玩家视野裁剪；非观战者忽略。</summary>
    public long 观战视角 = -1;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(ViewerTeam);
            writer.Write(TicksPerTurn);
            writer.Write(TicksPerSecond);
            writer.Write(PlayerTeams.Length);
            foreach (long team in PlayerTeams)
            {
                writer.Write(team);
            }
            writer.Write(观战者);
            writer.Write(观战视角);
        }
        return stream.ToArray();
    }

    public static WelcomeFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new WelcomeFrame
        {
            ViewerTeam = reader.ReadInt64(),
            TicksPerTurn = reader.ReadInt32(),
            TicksPerSecond = reader.ReadInt32(),
        };
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("握手帧队伍映射长度非法");
        }
        var teams = new long[count];
        for (int index = 0; index < count; index++)
        {
            teams[index] = reader.ReadInt64();
        }
        frame.PlayerTeams = teams;
        if (stream.Position < stream.Length)
        {
            frame.观战者 = reader.ReadBoolean();
        }
        if (stream.Position < stream.Length)
        {
            frame.观战视角 = reader.ReadInt64();
        }
        return frame;
    }
}

/// <summary>
/// 往返采样帧（Ping/Echo 共用载荷）：客户端填本地序号与本端平滑 RTT，服务器据此掌握每条连接的延迟，
/// 原样回显后客户端再据回显时刻算新的 RTT。往返毫秒为 -1 表示尚无有效样本。
/// </summary>
public sealed class 往返采样帧
{
    public long 序号;

    /// <summary>客户端上报的平滑往返毫秒；服务器按连接保存并转发给表现层。</summary>
    public long 往返毫秒 = -1;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(序号);
            writer.Write(往返毫秒);
        }
        return stream.ToArray();
    }

    public static 往返采样帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new 往返采样帧 { 序号 = reader.ReadInt64() };
        if (stream.Position < stream.Length)
        {
            frame.往返毫秒 = reader.ReadInt64();
        }
        return frame;
    }
}
