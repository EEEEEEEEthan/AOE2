namespace AoeSim;

/// <summary>读取一个实体快照字段的委托；以 in 传参避免逐列复制结构体。</summary>
public delegate long 快照字段读取器(in EntitySnapshot 快照);

/// <summary>
/// 单个快照字段的投影契约：投影键、是否定点、读取委托。
/// 表现层经由 <see cref="快照投影契约.全部投影列"/> 遍历，无需接触内核内部的列定义与写入器。
/// </summary>
public readonly struct 快照投影列
{
    public readonly string 投影键;
    public readonly bool 定点;
    public readonly 快照字段读取器 读取;

    internal 快照投影列(string 投影键, bool 定点, 快照字段读取器 读取)
    {
        this.投影键 = 投影键;
        this.定点 = 定点;
        this.读取 = 读取;
    }
}

/// <summary>
/// 快照投影对表现层公开的唯一入口：只暴露参与投影的列。
/// 既保住内核列清单的唯一来源，又避免表现层程序集依赖 internal 类型。
/// </summary>
public static class 快照投影契约
{
    public static readonly 快照投影列[] 全部投影列 = 构建投影列();

    private static 快照投影列[] 构建投影列()
    {
        var 结果 = new System.Collections.Generic.List<快照投影列>();
        foreach (实体快照列.列定义 列 in 实体快照列.全部)
        {
            if (!列.参与投影)
            {
                continue;
            }
            结果.Add(new 快照投影列(
                列.投影键,
                列.投影类型 == 实体快照列.投影类型.定点,
                (in EntitySnapshot 快照) => 列.读取(in 快照)));
        }
        return 结果.ToArray();
    }
}
