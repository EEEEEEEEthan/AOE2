using System;
using System.Net.Sockets;

namespace AoeSim;

public static class NetFrameType
{
    public const byte Command = 0;
    public const byte Snapshot = 1;
    public const byte StaticMap = 2;
    public const byte Welcome = 3;
    public const byte Lobby = 4;
    public const byte Ping = 5;
    public const byte Echo = 6;
    public const byte 聊天 = 7;
    public const byte 地图信号 = 8;
}

/// <summary>长度前缀分帧：[type:1][len:4 LE][payload:len]。</summary>
public static class NetFraming
{
    public static void WriteFrame(NetworkStream stream, byte frameType, byte[] payload) =>
        WriteFrame(stream, frameType, payload, payload.Length);

    public static void WriteFrame(NetworkStream stream, byte frameType, byte[] payload, int length)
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

    public static bool TryReadFrame(NetworkStream stream, out byte frameType, out byte[] payload)
    {
        frameType = 0;
        payload = System.Array.Empty<byte>();
        byte[]? header = ReadExact(stream, 5);
        if (header == null)
        {
            return false;
        }
        frameType = header[0];
        int length = header[1] | (header[2] << 8) | (header[3] << 16) | (header[4] << 24);
        byte[]? body = ReadExact(stream, length);
        if (body == null)
        {
            return false;
        }
        payload = body;
        return true;
    }

    private static byte[]? ReadExact(NetworkStream stream, int count)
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

