using System;
using System.IO;
using System.Text.Json;

namespace AoeSim;

/// <summary>建筑表一条记录：占地、血量、造价与投放/驻军等静态参数，运行时由内嵌 JSON 载入。</summary>
internal sealed class 建筑记录
{
    public long 编号 { get; init; }
    public string 名称 { get; init; } = "";
    public long 时代 { get; init; }
    public int 宽 { get; init; }
    public int 高 { get; init; }
    public long 最大生命 { get; init; }
    public long 建造耗时 { get; init; }
    public long 人口上限 { get; init; }
    public long 木材 { get; init; }
    public long 食物 { get; init; }
    public long 黄金 { get; init; }
    public long 石料 { get; init; }
    public double 视野 { get; init; }
    public long 投放掩码 { get; init; }
    public long 驻军容量 { get; init; }
    public long 攻击射程 { get; init; }
    public long 攻击力 { get; init; }
    public long 攻击冷却 { get; init; }
    public long 近战护甲 { get; init; }
    public long 远程护甲 { get; init; }
    public long 攻城护甲 { get; init; }
}

/// <summary>兵种表一条记录：战斗数值与视野，编号为兵种类型 id（含负编号专用单位）。</summary>
internal sealed class 兵种记录
{
    public long 编号 { get; init; }
    public long 最大生命 { get; init; }
    public long 攻击力 { get; init; }
    public long 攻击类型 { get; init; }
    public long 护甲类型 { get; init; }
    public bool 是否远程 { get; init; }
    public double 最小射程 { get; init; }
    public double 最大射程 { get; init; }
    public double 速度 { get; init; }
    public long 冷却 { get; init; }
    public long 近战护甲 { get; init; }
    public long 远程护甲 { get; init; }
    public long 攻城护甲 { get; init; }
    public double 视野 { get; init; }
}

/// <summary>科技的一条附加效果；主效果之外的补充条目。</summary>
internal sealed class 科技效果记录
{
    public long 效果属性 { get; init; }
    public long 效果对象 { get; init; }
    public long 效果数值 { get; init; }
}

/// <summary>科技表一条记录：时代/文明/承载建筑、造价、耗时、效果与展示文案。</summary>
internal sealed class 科技记录
{
    public long 编号 { get; init; }
    public string 名称 { get; init; } = "";
    public string 说明 { get; init; } = "";
    public long 时代 { get; init; }
    public long 文明 { get; init; }
    public long 效果属性 { get; init; }
    public long 效果对象 { get; init; }
    public long 效果数值 { get; init; }
    public 科技效果记录[] 效果条目 { get; init; } = Array.Empty<科技效果记录>();
    public long 承载建筑 { get; init; }
    public long 食物 { get; init; }
    public long 黄金 { get; init; }
    public long 研究耗时 { get; init; }
}

/// <summary>文明的一条定向加成。</summary>
internal sealed class 文明加成记录
{
    public long 属性 { get; init; }
    public long 对象 { get; init; }
    public long 数值 { get; init; }
}

/// <summary>文明表一条记录：独特单位、加成、造价折扣、团队加成与被禁科技。</summary>
internal sealed class 文明记录
{
    public long 编号 { get; init; }
    public string 名称 { get; init; } = "";
    public long 独特兵种 { get; init; }
    public 文明加成记录[] 加成 { get; init; } = Array.Empty<文明加成记录>();
    public long[] 折扣兵种 { get; init; } = Array.Empty<long>();
    public long 折扣百分比 { get; init; } = 100;
    public string 团队加成 { get; init; } = "";
    public bool 团队加成已实现 { get; init; }
    public string 历史 { get; init; } = "";
    public long[] 禁用科技 { get; init; } = Array.Empty<long>();
}

/// <summary>
/// 内嵌数据表读取入口：把 <c>simulation_cs/数据/*.json</c> 解析为强类型记录，
/// 代码只保留规则方法，内容参数全部来自 JSON，便于扩展而无需改逻辑。
/// </summary>
internal static class 目录数据
{
    private static readonly JsonSerializerOptions 序列化选项 = new();

    internal static 建筑记录[] 读取建筑表() => 读取<建筑记录[]>("建筑表.json");

    internal static 兵种记录[] 读取兵种表() => 读取<兵种记录[]>("兵种表.json");

    internal static 科技记录[] 读取科技表() => 读取<科技记录[]>("科技表.json");

    internal static 文明记录[] 读取文明表() => 读取<文明记录[]>("文明表.json");

    private static T 读取<T>(string 文件名)
    {
        var 程序集 = typeof(目录数据).Assembly;
        string 资源后缀 = "." + 文件名;
        string? 资源名 = null;
        foreach (string 候选 in 程序集.GetManifestResourceNames())
        {
            if (候选.EndsWith(资源后缀, StringComparison.Ordinal))
            {
                资源名 = 候选;
                break;
            }
        }
        if (资源名 is null)
        {
            throw new InvalidOperationException("缺少内嵌数据表：" + 文件名);
        }
        using Stream 流 = 程序集.GetManifestResourceStream(资源名)
            ?? throw new InvalidOperationException("无法打开内嵌数据表：" + 文件名);
        return JsonSerializer.Deserialize<T>(流, 序列化选项)
            ?? throw new InvalidOperationException("内嵌数据表为空：" + 文件名);
    }
}
