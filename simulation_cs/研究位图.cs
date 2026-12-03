namespace AoeSim;

/// <summary>
/// 已研究/禁用科技位图：低段与高段各 64 位，支持超过 64 项的科技编号。
/// 全部为整数运算，无浮点、无随机，随校验和确定性同步。
/// </summary>
public readonly struct 研究位图 : System.IEquatable<研究位图>
{
    /// <summary>科技编号 0..63 对应的位。</summary>
    public readonly long 低段;

    /// <summary>科技编号 64..127 对应的位。</summary>
    public readonly long 高段;

    public 研究位图(long 低段, long 高段)
    {
        this.低段 = 低段;
        this.高段 = 高段;
    }

    /// <summary>只有低段的位图，用于兼容旧的单个 long 调用点。</summary>
    public 研究位图(long 低段) : this(低段, 0)
    {
    }

    public static readonly 研究位图 空 = new(0, 0);

    /// <summary>科技编号对应的单位位；64 及以上的编号落在高段。</summary>
    public static 研究位图 位(long 科技编号) =>
        科技编号 < 64
            ? new(1L << (int)科技编号, 0)
            : new(0, 1L << (int)(科技编号 - 64));

    public bool 含(long 科技编号) =>
        科技编号 < 64
            ? (低段 & (1L << (int)科技编号)) != 0
            : (高段 & (1L << (int)(科技编号 - 64))) != 0;

    public 研究位图 置位(long 科技编号) =>
        科技编号 < 64
            ? new(低段 | (1L << (int)科技编号), 高段)
            : new(低段, 高段 | (1L << (int)(科技编号 - 64)));

    /// <summary>已置位的科技总数，供对局科技分统计。</summary>
    public int 计数 =>
        System.Numerics.BitOperations.PopCount((ulong)低段)
        + System.Numerics.BitOperations.PopCount((ulong)高段);

    public static 研究位图 operator |(研究位图 甲, 研究位图 乙) =>
        new(甲.低段 | 乙.低段, 甲.高段 | 乙.高段);

    public static 研究位图 operator &(研究位图 甲, 研究位图 乙) =>
        new(甲.低段 & 乙.低段, 甲.高段 & 乙.高段);

    public static 研究位图 operator ~(研究位图 值) => new(~值.低段, ~值.高段);

    public static bool operator ==(研究位图 甲, 研究位图 乙) =>
        甲.低段 == 乙.低段 && 甲.高段 == 乙.高段;

    public static bool operator !=(研究位图 甲, 研究位图 乙) => !(甲 == 乙);

    public static implicit operator 研究位图(long 低段) => new(低段, 0);

    public bool Equals(研究位图 其它) => this == 其它;

    public override bool Equals(object? 对象) => 对象 is 研究位图 其它 && this == 其它;

    public override int GetHashCode() => System.HashCode.Combine(低段, 高段);
}
