using System.Collections.Generic;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 局域网房间发现协议自测：查询/应答报文校验、编解码往返、回环端口应答与静默/停止后不响应。
/// 用 127.0.0.1 单播规避广播环境差异，不依赖局域网与防火墙配置。
/// </summary>
public static class 房间发现自测
{
    public static List<string> 运行()
    {
        var 失败项 = new List<string>();
        Expect(失败项, 房间发现.是否为查询报文(房间发现.生成查询报文()),
            "discovery query packet is recognized");
        Expect(失败项, !房间发现.是否为查询报文(new byte[3]),
            "short packet is rejected as a query");
        Expect(失败项, !房间发现.是否为查询报文(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9 }),
            "packet with wrong magic is rejected");

        var 原始应答 = new 房间发现应答
        {
            房间标识 = "room-1",
            房主名 = "主机",
            地图名 = "阿拉伯",
            地图类型 = 1,
            游戏模式 = 2,
            当前人数 = 3,
            最大人数 = 8,
            有密码 = true,
            游戏端口 = 27015,
        };
        byte[] 编码 = 原始应答.Encode();
        bool 解码成功 = 房间发现应答.尝试解码(编码, out 房间发现应答? 还原);
        Expect(失败项, 解码成功 && 还原 != null, "discovery answer round-trips");
        if (还原 != null)
        {
            Expect(失败项, 还原.房间标识 == "room-1" && 还原.房主名 == "主机" && 还原.地图名 == "阿拉伯",
                "answer keeps room id, host and map names");
            Expect(失败项, 还原.地图类型 == 1 && 还原.游戏模式 == 2,
                "answer keeps map type and game mode");
            Expect(失败项, 还原.当前人数 == 3 && 还原.最大人数 == 8,
                "answer keeps player counts");
            Expect(失败项, 还原.有密码 && 还原.游戏端口 == 27015,
                "answer keeps password flag and game port");
        }
        Expect(失败项, !房间发现应答.尝试解码(new byte[] { 1, 2, 3 }, out _),
            "corrupt short answer is rejected");
        Expect(失败项, !房间发现应答.尝试解码(new byte[房间发现.最大报文长度 + 1], out _),
            "oversized answer is rejected");

        var 静默应答器 = new 房间发现应答器(0, static () => null);
        静默应答器.Start();
        try
        {
            var 静默结果 = 房间发现.查询(new[] { "127.0.0.1" }, 静默应答器.Port, 150);
            Expect(失败项, 静默结果.Count == 0, "callback returning null keeps responder silent");
        }
        finally
        {
            静默应答器.Stop();
        }

        var 应答器 = new 房间发现应答器(0, () => 原始应答);
        应答器.Start();
        int 发现端口 = 应答器.Port;
        try
        {
            var 结果 = 房间发现.查询(new[] { "127.0.0.1" }, 发现端口, 500);
            Expect(失败项, 结果.Count == 1, "loopback query discovers the room");
            if (结果.Count > 0)
            {
                房间发现应答 应答 = 结果[0];
                Expect(失败项, 应答.地址 == "127.0.0.1" && 应答.游戏端口 == 27015,
                    "discovered room carries source address and game port");
                Expect(失败项, 应答.房主名 == "主机" && 应答.有密码,
                    "discovered room carries host name and password flag");
            }
        }
        finally
        {
            应答器.Stop();
        }

        var 停止后结果 = 房间发现.查询(new[] { "127.0.0.1" }, 发现端口, 150);
        Expect(失败项, 停止后结果.Count == 0, "stopped responder answers nothing");
        return 失败项;
    }
}
