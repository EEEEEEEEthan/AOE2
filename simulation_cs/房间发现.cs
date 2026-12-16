using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace AoeSim;

/// <summary>
/// 局域网房间发现协议：客户端向广播地址发送查询报文，服务器单播回一条房间元数据。
/// 应答只携带房主名、地图、模式、人数、是否有密码与 TCP 游戏端口，不泄露密码明文。
/// 固定发现端口与 TCP 游戏端口分开，避免与手动直连端口冲突。
/// </summary>
public static class 房间发现
{
    /// <summary>默认的 UDP 房间发现端口，与大厅 TCP 默认端口 27015 错开。</summary>
    public const int 默认发现端口 = 27016;

    /// <summary>一次查询默认等待应答的时间。</summary>
    public const int 默认等待毫秒 = 600;

    /// <summary>发现协议版本；魔数或版本不匹配的报文直接丢弃。</summary>
    public const int 协议版本 = 1;

    /// <summary>单条发现报文的最大字节数，防止异常大包拖垮解码。</summary>
    public const int 最大报文长度 = 1024;

    /// <summary>报文头魔数（ASCII "AOE2"）。</summary>
    public const int 魔数 = 0x414F4532;

    /// <summary>报文类型：客户端查询。</summary>
    public const byte 报文类型查询 = 0;

    /// <summary>报文类型：服务器应答。</summary>
    public const byte 报文类型应答 = 1;

    /// <summary>构造固定长度的查询报文。</summary>
    public static byte[] 生成查询报文()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(魔数);
            writer.Write(协议版本);
            writer.Write(报文类型查询);
        }
        return stream.ToArray();
    }

    /// <summary>校验一条报文是否为当前版本的查询报文。</summary>
    public static bool 是否为查询报文(byte[] data)
    {
        if (data == null || data.Length != 9)
        {
            return false;
        }
        try
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
            return reader.ReadInt32() == 魔数
                && reader.ReadInt32() == 协议版本
                && reader.ReadByte() == 报文类型查询;
        }
        catch (EndOfStreamException)
        {
            return false;
        }
    }

    /// <summary>
    /// 向多个目标地址（局域网广播或 127.0.0.1 单播）发送查询并在限定时间内收集应答；
    /// 按「来源地址:游戏端口」去重。网络异常一律吞掉，返回已经收集到的结果。
    /// </summary>
    public static List<房间发现应答> 查询(
        IReadOnlyList<string> 目标地址,
        int 发现端口,
        int 等待毫秒 = 默认等待毫秒)
    {
        var 结果 = new List<房间发现应答>();
        if (目标地址 == null || 目标地址.Count == 0
            || 发现端口 <= 0 || 发现端口 > 65535 || 等待毫秒 <= 0)
        {
            return 结果;
        }
        var 已见 = new HashSet<string>(StringComparer.Ordinal);
        try
        {
            using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
            socket.EnableBroadcast = true;
            socket.Bind(new IPEndPoint(IPAddress.Any, 0));
            byte[] 查询包 = 生成查询报文();
            bool 已发送 = false;
            foreach (string 地址 in 目标地址)
            {
                if (!IPAddress.TryParse(地址, out IPAddress? 目标))
                {
                    continue;
                }
                try
                {
                    socket.SendTo(查询包, new IPEndPoint(目标, 发现端口));
                    已发送 = true;
                }
                catch (SocketException)
                {
                    // 某个网卡或广播地址不可用时仍尝试其余目标。
                }
            }
            if (!已发送)
            {
                return 结果;
            }
            long 截止 = Environment.TickCount64 + 等待毫秒;
            byte[] 缓冲 = new byte[最大报文长度];
            while (true)
            {
                long 剩余 = 截止 - Environment.TickCount64;
                if (剩余 <= 0)
                {
                    break;
                }
                try
                {
                    socket.ReceiveTimeout = (int)Math.Min(剩余, int.MaxValue);
                    EndPoint 远端 = new IPEndPoint(IPAddress.Any, 0);
                    int 长度 = socket.ReceiveFrom(缓冲, ref 远端);
                    if (长度 <= 0 || 长度 > 缓冲.Length)
                    {
                        continue;
                    }
                    byte[] 副本 = new byte[长度];
                    Buffer.BlockCopy(缓冲, 0, 副本, 0, 长度);
                    if (!房间发现应答.尝试解码(副本, out 房间发现应答? 应答) || 应答 == null)
                    {
                        continue;
                    }
                    if (远端 is IPEndPoint 端点)
                    {
                        应答.地址 = 端点.Address.ToString();
                    }
                    // 同一台机器同时经 127.0.0.1 与局域网广播查询时会收到同一房间的两份应答，
                    // 优先按服务器实例标识去重，避免同机演示时列表出现重复房间。
                    string 去重键 = 应答.房间标识.Length > 0
                        ? $"id:{应答.房间标识}"
                        : 应答.键;
                    if (已见.Add(去重键))
                    {
                        结果.Add(应答);
                    }
                }
                catch (SocketException 异常)
                {
                    if (异常.SocketErrorCode == SocketError.TimedOut
                        || 异常.SocketErrorCode == SocketError.WouldBlock)
                    {
                        break;
                    }
                    // ICMP 不可达等临时错误：继续等到截止时间。
                    Thread.Sleep(1);
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
            }
        }
        catch (Exception)
        {
            // 防火墙或网络不可用时返回空列表，由界面显示空列表提示。
        }
        return 结果;
    }
}

/// <summary>一条发现应答及其来源地址；游戏端口用于随后建立 TCP 大厅连接。</summary>
public sealed class 房间发现应答
{
    /// <summary>服务器实例标识：用于把同机经不同网卡/回环地址返回的同一房间合并为一条。</summary>
    public string 房间标识 = "";
    public string 房主名 = "";
    public string 地图名 = "";
    public long 地图类型;
    public long 游戏模式;
    public int 当前人数;
    public int 最大人数;
    public bool 有密码;
    public int 游戏端口;

    /// <summary>应答来源 IP，由查询方从 UDP 报文的远端地址回填。</summary>
    public string 地址 = "";

    /// <summary>去重键：来源地址 + 游戏端口。</summary>
    public string 键 => $"{地址}:{游戏端口}";

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(房间发现.魔数);
            writer.Write(房间发现.协议版本);
            writer.Write(房间发现.报文类型应答);
            writer.Write(房间标识 ?? "");
            writer.Write(房主名 ?? "");
            writer.Write(地图名 ?? "");
            writer.Write(地图类型);
            writer.Write(游戏模式);
            writer.Write(当前人数);
            writer.Write(最大人数);
            writer.Write(有密码);
            writer.Write(游戏端口);
        }
        return stream.ToArray();
    }

    /// <summary>严格校验报文头与长度；任何格式错误返回 false 而不是抛异常。</summary>
    public static bool 尝试解码(byte[] data, out 房间发现应答? 应答)
    {
        应答 = null;
        if (data == null || data.Length < 12 || data.Length > 房间发现.最大报文长度)
        {
            return false;
        }
        try
        {
            using var stream = new MemoryStream(data);
            using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);
            if (reader.ReadInt32() != 房间发现.魔数
                || reader.ReadInt32() != 房间发现.协议版本
                || reader.ReadByte() != 房间发现.报文类型应答)
            {
                return false;
            }
            var 结果 = new 房间发现应答
            {
                房间标识 = reader.ReadString(),
                房主名 = reader.ReadString(),
                地图名 = reader.ReadString(),
                地图类型 = reader.ReadInt64(),
                游戏模式 = reader.ReadInt64(),
                当前人数 = reader.ReadInt32(),
                最大人数 = reader.ReadInt32(),
                有密码 = reader.ReadBoolean(),
                游戏端口 = reader.ReadInt32(),
            };
            if (结果.游戏端口 <= 0 || 结果.游戏端口 > 65535)
            {
                return false;
            }
            应答 = 结果;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }
}

/// <summary>
/// 房间发现应答器：后台 UDP 线程监听发现端口，收到查询后调用快照回调取当前房间元数据并单播应答。
/// 回调返回 null（对局已开始或房间关闭）时保持沉默；任何网络错误都不影响服务器主循环。
/// </summary>
public sealed class 房间发现应答器 : IDisposable
{
    private readonly int _配置端口;
    private readonly Func<房间发现应答?> _生成应答;
    private readonly byte[] _查询包 = 房间发现.生成查询报文();
    private Socket? _socket;
    private Thread? _线程;
    private volatile bool _运行;

    public 房间发现应答器(int 发现端口, Func<房间发现应答?> 生成应答)
    {
        _配置端口 = 发现端口;
        _生成应答 = 生成应答;
    }

    /// <summary>实际绑定的 UDP 端口；传入 0 时由系统分配，测试据此查询。</summary>
    public int Port { get; private set; } = -1;

    public void Start()
    {
        if (_运行)
        {
            return;
        }
        var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        try
        {
            socket.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            socket.Bind(new IPEndPoint(IPAddress.Any, _配置端口));
            socket.ReceiveTimeout = 200;
        }
        catch (Exception)
        {
            socket.Dispose();
            throw;
        }
        _socket = socket;
        Port = ((IPEndPoint)socket.LocalEndPoint!).Port;
        _运行 = true;
        _线程 = new Thread(接收循环) { IsBackground = true };
        _线程.Start();
    }

    private void 接收循环()
    {
        byte[] 缓冲 = new byte[房间发现.最大报文长度];
        while (_运行)
        {
            Socket? socket = _socket;
            if (socket == null)
            {
                return;
            }
            try
            {
                EndPoint 远端 = new IPEndPoint(IPAddress.Any, 0);
                int 长度 = socket.ReceiveFrom(缓冲, ref 远端);
                if (长度 <= 0 || 长度 > 缓冲.Length)
                {
                    continue;
                }
                byte[] 副本 = new byte[长度];
                Buffer.BlockCopy(缓冲, 0, 副本, 0, 长度);
                if (!房间发现.是否为查询报文(副本)
                    || 副本.Length != _查询包.Length)
                {
                    continue;
                }
                房间发现应答? 应答 = _生成应答();
                if (应答 == null)
                {
                    continue;
                }
                socket.SendTo(应答.Encode(), 远端);
            }
            catch (SocketException 异常)
            {
                if (!_运行)
                {
                    return;
                }
                if (异常.SocketErrorCode == SocketError.TimedOut
                    || 异常.SocketErrorCode == SocketError.WouldBlock
                    || 异常.SocketErrorCode == SocketError.Interrupted)
                {
                    continue;
                }
                // 单条坏包或临时网络错误不终止应答线程。
            }
            catch (ObjectDisposedException)
            {
                return;
            }
            catch (Exception)
            {
                if (!_运行)
                {
                    return;
                }
            }
        }
    }

    public void Stop()
    {
        _运行 = false;
        try
        {
            _socket?.Close();
        }
        catch (Exception)
        {
            // 已关闭时重复 Stop 视为成功。
        }
        _socket = null;
        if (_线程 != null && _线程 != Thread.CurrentThread)
        {
            _线程.Join(500);
        }
        _线程 = null;
        Port = -1;
    }

    public void Dispose() => Stop();
}
