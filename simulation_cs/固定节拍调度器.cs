using System;

namespace AoeSim;

/// <summary>
/// 固定时间基准的节拍调度：截止时刻按固定步长累加而非每轮重新起算，
/// 落后时连续补跑追平墙钟，并设单轮补跑上限防止长时间卡顿后一次性狂跑雪崩。
/// </summary>
public sealed class 固定节拍调度器
{
    private readonly Func<long> 时钟;
    private readonly int 每tick毫秒;
    private readonly int 单轮最大补跑;
    private long 下次截止时刻;

    public 固定节拍调度器(Func<long> 时钟, int 每tick毫秒, int 单轮最大补跑 = 5)
    {
        this.时钟 = 时钟;
        this.每tick毫秒 = Math.Max(1, 每tick毫秒);
        this.单轮最大补跑 = Math.Max(1, 单轮最大补跑);
        下次截止时刻 = 时钟() + this.每tick毫秒;
    }

    /// <summary>超过单轮补跑上限而被丢弃对齐的累计欠账毫秒，用于观测漂移。</summary>
    public long 累计丢弃漂移毫秒 { get; private set; }

    /// <summary>
    /// 本轮应推进的 tick 数：0 表示尚未到期，调用方应休眠 <see cref="距下次截止毫秒"/> 后再问；
    /// 落后超过上限时只返回上限并把截止时刻对齐到当前墙钟，缺口计入漂移。
    /// </summary>
    public int 取本轮应推进tick数()
    {
        long 当前时刻 = 时钟();
        int 到期数 = 0;
        while (当前时刻 >= 下次截止时刻)
        {
            到期数 += 1;
            下次截止时刻 += 每tick毫秒;
        }
        if (到期数 <= 单轮最大补跑)
        {
            return 到期数;
        }
        累计丢弃漂移毫秒 += (long)(到期数 - 单轮最大补跑) * 每tick毫秒;
        下次截止时刻 = 当前时刻 + 每tick毫秒;
        return 单轮最大补跑;
    }

    /// <summary>距下次截止的毫秒数：为正可休眠，非正表示已到期。</summary>
    public long 距下次截止毫秒() => 下次截止时刻 - 时钟();
}
