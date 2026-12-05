using System.IO;

namespace AoeSim;

public struct PlayerSnapshot
{
    public long Team;
    public long Defeated;
    public long Winner;
    public long Score;
    public long Participants;
    public long Age;
    public long Research;
    /// <summary>科技编号 ≥64 的高位研究位图，与 <see cref="Research"/> 合并为完整研究位图。</summary>
    public long ResearchHigh;
    public long ResearchKind;
    public long ResearchTarget;
    public long ResearchProgress;
    public long ResearchMaxProgress;
    public long Wood;
    public long Food;
    public long Gold;
    public long Stone;
    public long MarketWood;
    public long MarketFood;
    public long MarketGold;
    public long MarketStone;
    public long PopulationUsed;
    public long PopulationCap;
    public long Kills;
    public long Losses;
    public long Gathered;
    public long ScoreMilitary;
    public long ScoreEconomy;
    public long ScoreTech;
    public long WonderHold;
    public long RelicHold;
    public long KingAlive;
    public long HadKing;
    /// <summary>玩家级自动重播开关：1 开启 / 0 关闭，供表现层显示按钮状态。</summary>
    public long AutoReseed;
    /// <summary>本局人口上限档位，供表现层提示当前档位；未配置对局时为 0。</summary>
    public long PopulationCapMax;
    /// <summary>投入木材采集的村民数（采集与返程状态均计入），供顶栏资源悬停提示。</summary>
    public long WoodGatherers;
    /// <summary>投入食物采集的村民数（采集与返程状态均计入）。</summary>
    public long FoodGatherers;
    /// <summary>投入黄金采集的村民数（采集与返程状态均计入）。</summary>
    public long GoldGatherers;
    /// <summary>投入石料采集的村民数（采集与返程状态均计入）。</summary>
    public long StoneGatherers;
    /// <summary>木材采集速率，单位 0.1 资源/秒；0.1 精度，避免浮点进入协议。</summary>
    public long WoodGatherRate;
    /// <summary>食物采集速率，单位 0.1 资源/秒。</summary>
    public long FoodGatherRate;
    /// <summary>黄金采集速率，单位 0.1 资源/秒。</summary>
    public long GoldGatherRate;
    /// <summary>石料采集速率，单位 0.1 资源/秒。</summary>
    public long StoneGatherRate;
}

/// <summary>
/// 玩家快照的线格式字段表：字段顺序在此唯一定义，编码与解码共用同一序列，
/// 新增或调整字段只改这一处，杜绝编码/解码两套手写顺序错位。
/// </summary>
internal static class 玩家快照编解码
{
    private delegate long 字段读取器(in PlayerSnapshot 快照);
    private delegate void 字段写入器(ref PlayerSnapshot 快照, long 值);

    private static readonly (字段读取器 读取, 字段写入器 写入)[] 字段序列 =
    {
        (static (in PlayerSnapshot 快照) => 快照.Team, static (ref PlayerSnapshot 快照, long 值) => 快照.Team = 值),
        (static (in PlayerSnapshot 快照) => 快照.Defeated, static (ref PlayerSnapshot 快照, long 值) => 快照.Defeated = 值),
        (static (in PlayerSnapshot 快照) => 快照.Winner, static (ref PlayerSnapshot 快照, long 值) => 快照.Winner = 值),
        (static (in PlayerSnapshot 快照) => 快照.Score, static (ref PlayerSnapshot 快照, long 值) => 快照.Score = 值),
        (static (in PlayerSnapshot 快照) => 快照.Participants, static (ref PlayerSnapshot 快照, long 值) => 快照.Participants = 值),
        (static (in PlayerSnapshot 快照) => 快照.Age, static (ref PlayerSnapshot 快照, long 值) => 快照.Age = 值),
        (static (in PlayerSnapshot 快照) => 快照.Research, static (ref PlayerSnapshot 快照, long 值) => 快照.Research = 值),
        (static (in PlayerSnapshot 快照) => 快照.ResearchHigh, static (ref PlayerSnapshot 快照, long 值) => 快照.ResearchHigh = 值),
        (static (in PlayerSnapshot 快照) => 快照.ResearchKind, static (ref PlayerSnapshot 快照, long 值) => 快照.ResearchKind = 值),
        (static (in PlayerSnapshot 快照) => 快照.ResearchTarget, static (ref PlayerSnapshot 快照, long 值) => 快照.ResearchTarget = 值),
        (static (in PlayerSnapshot 快照) => 快照.ResearchProgress, static (ref PlayerSnapshot 快照, long 值) => 快照.ResearchProgress = 值),
        (static (in PlayerSnapshot 快照) => 快照.ResearchMaxProgress, static (ref PlayerSnapshot 快照, long 值) => 快照.ResearchMaxProgress = 值),
        (static (in PlayerSnapshot 快照) => 快照.Wood, static (ref PlayerSnapshot 快照, long 值) => 快照.Wood = 值),
        (static (in PlayerSnapshot 快照) => 快照.Food, static (ref PlayerSnapshot 快照, long 值) => 快照.Food = 值),
        (static (in PlayerSnapshot 快照) => 快照.Gold, static (ref PlayerSnapshot 快照, long 值) => 快照.Gold = 值),
        (static (in PlayerSnapshot 快照) => 快照.Stone, static (ref PlayerSnapshot 快照, long 值) => 快照.Stone = 值),
        (static (in PlayerSnapshot 快照) => 快照.MarketWood, static (ref PlayerSnapshot 快照, long 值) => 快照.MarketWood = 值),
        (static (in PlayerSnapshot 快照) => 快照.MarketFood, static (ref PlayerSnapshot 快照, long 值) => 快照.MarketFood = 值),
        (static (in PlayerSnapshot 快照) => 快照.MarketGold, static (ref PlayerSnapshot 快照, long 值) => 快照.MarketGold = 值),
        (static (in PlayerSnapshot 快照) => 快照.MarketStone, static (ref PlayerSnapshot 快照, long 值) => 快照.MarketStone = 值),
        (static (in PlayerSnapshot 快照) => 快照.PopulationUsed, static (ref PlayerSnapshot 快照, long 值) => 快照.PopulationUsed = 值),
        (static (in PlayerSnapshot 快照) => 快照.PopulationCap, static (ref PlayerSnapshot 快照, long 值) => 快照.PopulationCap = 值),
        (static (in PlayerSnapshot 快照) => 快照.Kills, static (ref PlayerSnapshot 快照, long 值) => 快照.Kills = 值),
        (static (in PlayerSnapshot 快照) => 快照.Losses, static (ref PlayerSnapshot 快照, long 值) => 快照.Losses = 值),
        (static (in PlayerSnapshot 快照) => 快照.Gathered, static (ref PlayerSnapshot 快照, long 值) => 快照.Gathered = 值),
        (static (in PlayerSnapshot 快照) => 快照.ScoreMilitary, static (ref PlayerSnapshot 快照, long 值) => 快照.ScoreMilitary = 值),
        (static (in PlayerSnapshot 快照) => 快照.ScoreEconomy, static (ref PlayerSnapshot 快照, long 值) => 快照.ScoreEconomy = 值),
        (static (in PlayerSnapshot 快照) => 快照.ScoreTech, static (ref PlayerSnapshot 快照, long 值) => 快照.ScoreTech = 值),
        (static (in PlayerSnapshot 快照) => 快照.WonderHold, static (ref PlayerSnapshot 快照, long 值) => 快照.WonderHold = 值),
        (static (in PlayerSnapshot 快照) => 快照.RelicHold, static (ref PlayerSnapshot 快照, long 值) => 快照.RelicHold = 值),
        (static (in PlayerSnapshot 快照) => 快照.KingAlive, static (ref PlayerSnapshot 快照, long 值) => 快照.KingAlive = 值),
        (static (in PlayerSnapshot 快照) => 快照.HadKing, static (ref PlayerSnapshot 快照, long 值) => 快照.HadKing = 值),
        (static (in PlayerSnapshot 快照) => 快照.AutoReseed, static (ref PlayerSnapshot 快照, long 值) => 快照.AutoReseed = 值),
        (static (in PlayerSnapshot 快照) => 快照.PopulationCapMax, static (ref PlayerSnapshot 快照, long 值) => 快照.PopulationCapMax = 值),
        (static (in PlayerSnapshot 快照) => 快照.WoodGatherers, static (ref PlayerSnapshot 快照, long 值) => 快照.WoodGatherers = 值),
        (static (in PlayerSnapshot 快照) => 快照.FoodGatherers, static (ref PlayerSnapshot 快照, long 值) => 快照.FoodGatherers = 值),
        (static (in PlayerSnapshot 快照) => 快照.GoldGatherers, static (ref PlayerSnapshot 快照, long 值) => 快照.GoldGatherers = 值),
        (static (in PlayerSnapshot 快照) => 快照.StoneGatherers, static (ref PlayerSnapshot 快照, long 值) => 快照.StoneGatherers = 值),
        (static (in PlayerSnapshot 快照) => 快照.WoodGatherRate, static (ref PlayerSnapshot 快照, long 值) => 快照.WoodGatherRate = 值),
        (static (in PlayerSnapshot 快照) => 快照.FoodGatherRate, static (ref PlayerSnapshot 快照, long 值) => 快照.FoodGatherRate = 值),
        (static (in PlayerSnapshot 快照) => 快照.GoldGatherRate, static (ref PlayerSnapshot 快照, long 值) => 快照.GoldGatherRate = 值),
        (static (in PlayerSnapshot 快照) => 快照.StoneGatherRate, static (ref PlayerSnapshot 快照, long 值) => 快照.StoneGatherRate = 值),
    };

    public static void 写入(BinaryWriter writer, in PlayerSnapshot 快照)
    {
        foreach (var (读取, _) in 字段序列)
        {
            writer.Write(读取(快照));
        }
    }

    public static PlayerSnapshot 读取(BinaryReader reader)
    {
        PlayerSnapshot 快照 = default;
        foreach (var (_, 写入) in 字段序列)
        {
            long 值 = reader.ReadInt64();
            写入(ref 快照, 值);
        }
        return 快照;
    }
}
