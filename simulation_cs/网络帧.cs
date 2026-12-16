using System;
using System.Net.Sockets;

namespace AoeSim;

public static class 网络帧类型
{
    public const byte 指令 = 0;
    public const byte 快照 = 1;
    public const byte 静态地图 = 2;
    public const byte 欢迎 = 3;
    public const byte 大厅 = 4;
    public const byte 心跳 = 5;
    public const byte 回声 = 6;
    public const byte 聊天 = 7;
    public const byte 地图信号 = 8;
    public const byte 延迟 = 9;
    public const byte 观战视角 = 10;
}

/// <summary>长度前缀分帧：[type:1][len:4 LE][payload:len]。</summary>
public static class 网络分帧
{
    public static void 写入帧(NetworkStream stream, byte frameType, byte[] payload) =>
        写入帧(stream, frameType, payload, payload.Length);

    public static void 写入帧(NetworkStream stream, byte frameType, byte[] payload, int length)
    {
        byte[] header = new byte[5];
        header[0] = frameType;
        header[1] = (byte)(length & 0xFF);
        header[2] = (byte)((length >> 8) & 0xFF);
        header[3] = (byte)((length >> 16) & 0xFF);
        header[4] = (byte)((length >> 24) & 0xFF);
        stream.Write(header, 0, header.Length);
        stream.Write(payload, 0, length);
        stream.Flush();
    }

    public static bool 尝试读取帧(NetworkStream stream, out byte frameType, out byte[] payload)
    {
        frameType = 0;
        payload = System.Array.Empty<byte>();
        byte[]? header = 精确读取(stream, 5);
        if (header == null)
        {
            return false;
        }
        frameType = header[0];
        int length = header[1] | (header[2] << 8) | (header[3] << 16) | (header[4] << 24);
        byte[]? body = 精确读取(stream, length);
        if (body == null)
        {
            return false;
        }
        payload = body;
        return true;
    }

    private static byte[]? 精确读取(NetworkStream stream, int count)
    {
        byte[] buffer = new byte[count];
        int offset = 0;
        while (offset < count)
        {
            int read = stream.Read(buffer, offset, count - offset);
            if (read <= 0)
            {
                return null;
            }
            offset += read;
        }
        return buffer;
    }
}

