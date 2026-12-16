using System.Collections.Generic;

namespace AoeSim;

/// <summary>战役目标的判定方式：击杀、采集、建造、到达区域、守护奇观与坚守时间。</summary>
public enum 战役目标种类
{
    击杀敌军 = 0,
    采集资源 = 1,
    建造建筑 = 2,
    到达区域 = 3,
    守护奇观 = 4,
    坚守时间 = 5,
}

/// <summary>一条战役目标：文案、判定方式、关联类型与目标值。</summary>
public sealed class 战役目标定义
{
    public 战役目标定义(
        string 编号, string 文案, 战役目标种类 种类, long 类型, int 目标值, int 区域半径 = 0)
    {
        this.编号 = 编号;
        this.文案 = 文案;
        this.种类 = 种类;
        this.类型 = 类型;
        this.目标值 = 目标值;
        this.区域半径 = 区域半径;
    }

    public string 编号 { get; }
    public string 文案 { get; }
    public 战役目标种类 种类 { get; }
    public long 类型 { get; }
    public int 目标值 { get; }
    /// <summary>到达区域目标以地图中心为圆心、该值为切比雪夫半径；0 表示不适用。</summary>
    public int 区域半径 { get; }
}

/// <summary>触发事件的触发条件。</summary>
public enum 战役触发条件种类
{
    定时 = 0,
    目标完成 = 1,
    进入区域 = 2,
}

/// <summary>一次援军投放：阵营、兵种与数量，落到该阵营城镇中心旁。</summary>
public sealed class 战役援军定义
{
    public 战役援军定义(long 阵营, long 兵种, int 数量)
    {
        this.阵营 = 阵营;
        this.兵种 = 兵种;
        this.数量 = 数量;
    }

    public long 阵营 { get; }
    public long 兵种 { get; }
    public int 数量 { get; }
}

/// <summary>一条战役触发事件：条件满足时只触发一次，可提示剧情、投放援军或判定失败。</summary>
public sealed class 战役触发定义
{
    public 战役触发定义(
        string 编号,
        战役触发条件种类 条件,
        long 触发刻度,
        string 目标编号,
        int 区域半径,
        string 提示文案,
        bool 判负,
        params 战役援军定义[] 援军)
    {
        this.编号 = 编号;
        this.条件 = 条件;
        this.触发刻度 = 触发刻度;
        this.目标编号 = 目标编号;
        this.区域半径 = 区域半径;
        this.提示文案 = 提示文案;
        this.判负 = 判负;
        this.援军 = 援军;
    }

    public string 编号 { get; }
    public 战役触发条件种类 条件 { get; }
    public long 触发刻度 { get; }
    public string 目标编号 { get; }
    public int 区域半径 { get; }
    public string 提示文案 { get; }
    public bool 判负 { get; }
    public 战役援军定义[] 援军 { get; }
}

/// <summary>单个战役关卡的目标、触发事件与简介。</summary>
public sealed class 战役任务定义
{
    public 战役任务定义(
        string 编号, string 名称, string 简介, 战役目标定义[] 目标, 战役触发定义[] 触发)
    {
        this.编号 = 编号;
        this.名称 = 名称;
        this.简介 = 简介;
        this.目标 = 目标;
        this.触发 = 触发;
    }

    public string 编号 { get; }
    public string 名称 { get; }
    public string 简介 { get; }
    public 战役目标定义[] 目标 { get; }
    public 战役触发定义[] 触发 { get; }
}

/// <summary>三关新手战役的剧本定义，全部数据在此集中，模拟层与表现层共用同一份目标与触发。</summary>
public static class 战役任务目录
{
    public const string 第一关 = "campaign_novice_1";
    public const string 第二关 = "campaign_novice_2";
    public const string 第三关 = "campaign_novice_3";

    public static 战役任务定义? 查找(string 编号) => 编号 switch
    {
        第一关 => 第一关定义(),
        第二关 => 第二关定义(),
        第三关 => 第三关定义(),
        _ => null,
    };

    private static 战役任务定义 第一关定义() => new(
        第一关,
        "初出茅庐",
        "在阿拉伯的荒野站稳脚跟，击败唯一的对手。",
        new[]
        {
            new 战役目标定义("build_barracks", "建造一座兵营", 战役目标种类.建造建筑, BuildingTypes.Barracks, 1),
            new 战役目标定义("gather_supplies", "累计采集 300 单位资源", 战役目标种类.采集资源, 0, 300),
            new 战役目标定义("defeat_enemies", "击败 3 名敌军", 战役目标种类.击杀敌军, 0, 3),
            new 战役目标定义("hold_ground", "坚守阵地 30 秒", 战役目标种类.坚守时间, 0, 900),
        },
        new[]
        {
            new 战役触发定义(
                "intro", 战役触发条件种类.定时, 60, "", 0,
                "侦察兵报告：敌军在东北方扎营。先建造兵营、采集资源，并守住基地 30 秒。", false),
            new 战役触发定义(
                "barracks_done", 战役触发条件种类.目标完成, 0, "build_barracks", 0,
                "兵营落成！援军已抵达，继续训练部队。", false,
                new 战役援军定义(0, UnitDefs.Swordsman, 2)),
            new 战役触发定义(
                "enemy_raid", 战役触发条件种类.定时, 1200, "", 0,
                "敌军侦察队正在逼近你的城镇中心！", false,
                new 战役援军定义(1, UnitDefs.Scout, 2)),
            new 战役触发定义(
                "supplies_ready", 战役触发条件种类.目标完成, 0, "gather_supplies", 0,
                "物资充足，全军出击，击败 3 名敌军！", false),
        });

    private static 战役任务定义 第二关定义() => new(
        第二关,
        "拓土开疆",
        "在更大的阿拉伯地图上，同时抵挡两名对手。",
        new[]
        {
            new 战役目标定义("reach_center", "派一名单位抵达地图中央的集会点", 战役目标种类.到达区域, 0, 1, 5),
            new 战役目标定义("defeat_enemies", "击败 8 名敌军", 战役目标种类.击杀敌军, 0, 8),
            new 战役目标定义("gather_supplies", "累计采集 600 单位资源", 战役目标种类.采集资源, 0, 600),
        },
        new[]
        {
            new 战役触发定义(
                "intro", 战役触发条件种类.定时, 60, "", 0,
                "两名对手盘踞四方。派单位抵达地图中央的集会点，并扩充军队。", false),
            new 战役触发定义(
                "center_reached", 战役触发条件种类.目标完成, 0, "reach_center", 0,
                "集会点已探明！敌军援军正从东面赶来，准备迎战。", false,
                new 战役援军定义(1, UnitDefs.Spearman, 3)),
            new 战役触发定义(
                "second_wave", 战役触发条件种类.定时, 1800, "", 0,
                "第二名对手出兵增援，守住阵地！", false,
                new 战役援军定义(2, UnitDefs.Archer, 3)),
            new 战役触发定义(
                "enemies_broken", 战役触发条件种类.目标完成, 0, "defeat_enemies", 0,
                "敌军主力已被击溃，胜利在望！", false,
                new 战役援军定义(0, UnitDefs.Swordsman, 2)),
        });

    private static 战役任务定义 第三关定义() => new(
        第三关,
        "帝国崛起",
        "在黑森林深处修建奇观，成就一代帝国。",
        new[]
        {
            new 战役目标定义("gather_supplies", "累计采集 800 单位资源", 战役目标种类.采集资源, 0, 800),
            new 战役目标定义("defeat_enemies", "击败 6 名敌军", 战役目标种类.击杀敌军, 0, 6),
            new 战役目标定义("build_wonder", "修建一座奇观", 战役目标种类.建造建筑, BuildingTypes.Wonder, 1),
            new 战役目标定义("hold_wonder", "守护奇观 20 秒", 战役目标种类.守护奇观, BuildingTypes.Wonder, 600),
        },
        new[]
        {
            new 战役触发定义(
                "intro", 战役触发条件种类.定时, 60, "", 0,
                "黑森林资源丰厚但强敌环伺。积累资源、修建奇观，并守护它 20 秒。", false),
            new 战役触发定义(
                "supplies_ready", 战役触发条件种类.目标完成, 0, "gather_supplies", 0,
                "资源充足，可以开始筹备奇观了。", false,
                new 战役援军定义(0, UnitDefs.Swordsman, 2)),
            new 战役触发定义(
                "three_way_raid", 战役触发条件种类.定时, 2700, "", 0,
                "三路敌军同时来犯，务必守住奇观！", false,
                new 战役援军定义(1, UnitDefs.Swordsman, 2),
                new 战役援军定义(2, UnitDefs.Archer, 2)),
            new 战役触发定义(
                "wonder_done", 战役触发条件种类.目标完成, 0, "build_wonder", 0,
                "奇观已落成！守住它直到帝国崛起！", false,
                new 战役援军定义(1, UnitDefs.Spearman, 2),
                new 战役援军定义(2, UnitDefs.Spearman, 2)),
        });
}

/// <summary>快照与界面共用的一条目标实时状态。</summary>
public sealed class 战役目标进度
{
    public 战役目标进度(战役目标定义 定义, long 进度)
    {
        this.定义 = 定义;
        this.进度 = 进度;
    }

    public 战役目标定义 定义 { get; }
    public long 进度 { get; }
    public bool 已完成 => 进度 >= 定义.目标值;
}

/// <summary>从世界与任务定义导出的只读战役状态，供快照构建使用。</summary>
public sealed class 战役快照数据
{
    public string 任务编号 = "";
    public string 名称 = "";
    public string 提示 = "";
    public CampaignObjectiveSnapshot[] 目标 = System.Array.Empty<CampaignObjectiveSnapshot>();
    public long[] 触发已发生 = System.Array.Empty<long>();
}

/// <summary>
/// 战役剧本运行时：目标进度与触发器状态落在对局实体上的 campaign 组件里，
/// 随全局校验和、快照与存档一起确定性推进；胜负由剧本覆盖标准胜利条件。
/// </summary>
public sealed class 战役剧本
{
    public const long 玩家阵营 = 0;
    public const long 敌方阵营 = 1;
    public static readonly int 最大目标数 = SimComponents.CampaignObjectiveColumns.Length;
    public static readonly int 最大触发数 = SimComponents.CampaignTriggerColumns.Length;

    private readonly long _对局实体;

    private 战役剧本(战役任务定义 任务, long 对局实体)
    {
        this.任务 = 任务;
        _对局实体 = 对局实体;
    }

    public 战役任务定义 任务 { get; }

    /// <summary>新开局时挂载剧本：创建状态组件并清零目标进度与触发标记。</summary>
    public static 战役剧本? 挂载(GameSim sim, string 任务编号)
    {
        战役任务定义? 任务 = 战役任务目录.查找(任务编号);
        if (任务 == null || sim.Match == null
            || 任务.目标.Length > 最大目标数 || 任务.触发.Length > 最大触发数)
        {
            return null;
        }
        long 实体 = sim.Match.Entity;
        SimWorld world = sim.World;
        world.Attach(实体, SimComponents.Campaign);
        world.SetValue(实体, SimComponents.Campaign, SimComponents.CampaignStartTick, world.Tick);
        world.SetValue(实体, SimComponents.Campaign, SimComponents.CampaignHintTrigger, -1);
        for (int 下标 = 0; 下标 < 任务.目标.Length; 下标++)
        {
            world.SetValue(实体, SimComponents.Campaign, SimComponents.CampaignObjectiveColumns[下标], 0);
        }
        for (int 下标 = 0; 下标 < 任务.触发.Length; 下标++)
        {
            world.SetValue(实体, SimComponents.Campaign, SimComponents.CampaignTriggerColumns[下标], 0);
        }
        return new 战役剧本(任务, 实体);
    }

    /// <summary>读档后恢复剧本运行时不重置组件，沿用存档里已恢复的进度与触发标记。</summary>
    public static 战役剧本? 恢复(GameSim sim, string 任务编号)
    {
        战役任务定义? 任务 = 战役任务目录.查找(任务编号);
        if (任务 == null || sim.Match == null)
        {
            return null;
        }
        return new 战役剧本(任务, sim.Match.Entity);
    }

    public static 战役快照数据 读取快照(SimWorld world, MatchState match)
    {
        string 编号 = match.Config.CampaignMissionId;
        战役任务定义? 任务 = 编号.Length > 0 ? 战役任务目录.查找(编号) : null;
        if (任务 == null)
        {
            return new 战役快照数据();
        }
        var 数据 = new 战役快照数据
        {
            任务编号 = 任务.编号,
            名称 = 任务.名称,
            目标 = new CampaignObjectiveSnapshot[任务.目标.Length],
            触发已发生 = new long[任务.触发.Length],
        };
        bool 有状态 = world.HasComponent(match.Entity, SimComponents.Campaign);
        long 提示序号 = 有状态
            ? world.GetValue(match.Entity, SimComponents.Campaign, SimComponents.CampaignHintTrigger)
            : -1;
        for (int 下标 = 0; 下标 < 任务.目标.Length; 下标++)
        {
            战役目标定义 定义 = 任务.目标[下标];
            long 进度 = 有状态
                ? world.GetValue(match.Entity, SimComponents.Campaign,
                    SimComponents.CampaignObjectiveColumns[下标])
                : 0;
            数据.目标[下标] = new CampaignObjectiveSnapshot
            {
                Id = 定义.编号,
                Text = 定义.文案,
                Kind = (long)定义.种类,
                Progress = 进度,
                Target = 定义.目标值,
                Done = 进度 >= 定义.目标值 ? 1 : 0,
            };
        }
        for (int 下标 = 0; 下标 < 任务.触发.Length; 下标++)
        {
            数据.触发已发生[下标] = 有状态
                ? world.GetValue(match.Entity, SimComponents.Campaign,
                    SimComponents.CampaignTriggerColumns[下标])
                : 0;
        }
        if (提示序号 >= 0 && 提示序号 < 任务.触发.Length)
        {
            数据.提示 = 任务.触发[提示序号].提示文案;
        }
        return 数据;
    }

    /// <summary>每 tick 末推进：先刷新目标进度，再触发事件，最后结算失败与胜利。</summary>
    public void 推进(GameSim sim)
    {
        MatchState? 对局 = sim.Match;
        if (对局 == null || 对局.Ended)
        {
            return;
        }
        SimWorld world = sim.World;
        long 起始刻度 = world.GetValue(_对局实体, SimComponents.Campaign, SimComponents.CampaignStartTick);
        刷新目标进度(sim, world, 对局, 起始刻度);
        触发事件(sim, world, 对局, 起始刻度);
        if (对局.Ended)
        {
            return;
        }
        if (!存在完工城镇中心(sim, 玩家阵营))
        {
            对局.End(敌方阵营, VictoryReason.Campaign);
            return;
        }
        if (全部目标完成(world))
        {
            对局.End(玩家阵营, VictoryReason.Campaign);
        }
    }

    private void 刷新目标进度(GameSim sim, SimWorld world, MatchState 对局, long 起始刻度)
    {
        for (int 下标 = 0; 下标 < 任务.目标.Length; 下标++)
        {
            战役目标定义 定义 = 任务.目标[下标];
            string 列 = SimComponents.CampaignObjectiveColumns[下标];
            long 旧进度 = world.GetValue(_对局实体, SimComponents.Campaign, 列);
            long 新进度;
            switch (定义.种类)
            {
                case 战役目标种类.击杀敌军:
                    新进度 = 玩家阵营 < 对局.Kills.Length ? 对局.Kills[玩家阵营] : 0;
                    新进度 = System.Math.Max(旧进度, 新进度);
                    break;
                case 战役目标种类.采集资源:
                    新进度 = 玩家阵营 < 对局.Gathered.Length ? 对局.Gathered[玩家阵营] : 0;
                    新进度 = System.Math.Max(旧进度, 新进度);
                    break;
                case 战役目标种类.建造建筑:
                    新进度 = System.Math.Max(旧进度, 统计完工建筑(sim, 玩家阵营, 定义.类型));
                    break;
                case 战役目标种类.到达区域:
                    新进度 = 旧进度 >= 定义.目标值
                        ? 旧进度
                        : (有玩家单位在区域(sim, 定义) ? 定义.目标值 : 旧进度);
                    break;
                case 战役目标种类.守护奇观:
                    if (旧进度 >= 定义.目标值)
                    {
                        新进度 = 旧进度;
                    }
                    else
                    {
                        新进度 = 存在完工建筑(sim, 玩家阵营, 定义.类型) ? 旧进度 + 1 : 0;
                    }
                    break;
                case 战役目标种类.坚守时间:
                    新进度 = System.Math.Max(旧进度, world.Tick - 起始刻度);
                    break;
                default:
                    新进度 = 旧进度;
                    break;
            }
            world.SetValue(_对局实体, SimComponents.Campaign, 列, 新进度);
        }
    }

    private void 触发事件(GameSim sim, SimWorld world, MatchState 对局, long 起始刻度)
    {
        for (int 下标 = 0; 下标 < 任务.触发.Length; 下标++)
        {
            string 列 = SimComponents.CampaignTriggerColumns[下标];
            if (world.GetValue(_对局实体, SimComponents.Campaign, 列) != 0)
            {
                continue;
            }
            战役触发定义 触发 = 任务.触发[下标];
            if (!触发条件满足(sim, world, 触发, 起始刻度))
            {
                continue;
            }
            world.SetValue(_对局实体, SimComponents.Campaign, 列, 1);
            if (触发.提示文案.Length > 0)
            {
                world.SetValue(_对局实体, SimComponents.Campaign,
                    SimComponents.CampaignHintTrigger, 下标);
            }
            foreach (战役援军定义 援军 in 触发.援军)
            {
                投放援军(sim, 援军);
            }
            if (触发.判负)
            {
                对局.End(敌方阵营, VictoryReason.Campaign);
                return;
            }
        }
    }

    private bool 触发条件满足(GameSim sim, SimWorld world, 战役触发定义 触发, long 起始刻度)
    {
        switch (触发.条件)
        {
            case 战役触发条件种类.定时:
                return world.Tick - 起始刻度 >= 触发.触发刻度;
            case 战役触发条件种类.目标完成:
                int 目标下标 = 查找目标(触发.目标编号);
                if (目标下标 < 0)
                {
                    return false;
                }
                战役目标定义 定义 = 任务.目标[目标下标];
                long 进度 = world.GetValue(_对局实体, SimComponents.Campaign,
                    SimComponents.CampaignObjectiveColumns[目标下标]);
                return 进度 >= 定义.目标值;
            case 战役触发条件种类.进入区域:
                return 有玩家单位在区域(sim, 触发.区域半径);
            default:
                return false;
        }
    }

    private int 查找目标(string 编号)
    {
        for (int 下标 = 0; 下标 < 任务.目标.Length; 下标++)
        {
            if (任务.目标[下标].编号 == 编号)
            {
                return 下标;
            }
        }
        return -1;
    }

    private bool 全部目标完成(SimWorld world)
    {
        for (int 下标 = 0; 下标 < 任务.目标.Length; 下标++)
        {
            if (world.GetValue(_对局实体, SimComponents.Campaign,
                    SimComponents.CampaignObjectiveColumns[下标]) < 任务.目标[下标].目标值)
            {
                return false;
            }
        }
        return true;
    }

    private static void 投放援军(GameSim sim, 战役援军定义 援军)
    {
        long 城镇中心 = 查找城镇中心(sim, 援军.阵营);
        int 基准X = sim.Grid.Width / 2;
        int 基准Y = sim.Grid.Height / 2;
        if (城镇中心 >= 0)
        {
            基准X = (int)Fixed.ToInt(sim.World.GetValue(
                城镇中心, SimComponents.Position, SimComponents.X));
            基准Y = (int)Fixed.ToInt(sim.World.GetValue(
                城镇中心, SimComponents.Position, SimComponents.Y));
        }
        var 已用格 = new List<(int X, int Y)>();
        for (int 序号 = 0; 序号 < 援军.数量; 序号++)
        {
            if (寻找可站格(sim, 基准X, 基准Y, 已用格, out int 格X, out int 格Y))
            {
                已用格.Add((格X, 格Y));
                sim.SpawnUnit(格X, 格Y, 援军.阵营, 援军.兵种);
            }
        }
    }

    private static bool 寻找可站格(
        GameSim sim, int 基准X, int 基准Y, List<(int X, int Y)> 已用格, out int 格X, out int 格Y)
    {
        for (int 半径 = 2; 半径 <= 14; 半径++)
        {
            for (int 偏移Y = -半径; 偏移Y <= 半径; 偏移Y++)
            {
                for (int 偏移X = -半径; 偏移X <= 半径; 偏移X++)
                {
                    if (System.Math.Max(System.Math.Abs(偏移X), System.Math.Abs(偏移Y)) != 半径)
                    {
                        continue;
                    }
                    int 候选X = 基准X + 偏移X;
                    int 候选Y = 基准Y + 偏移Y;
                    if (!sim.Terrain.InBounds(候选X, 候选Y) || sim.Grid.IsBlocked(候选X, 候选Y))
                    {
                        continue;
                    }
                    byte 地形 = sim.Terrain.TypeAt(候选X, 候选Y);
                    if (地形 == TerrainGrid.TypeWater || 地形 == TerrainGrid.TypeCliff)
                    {
                        continue;
                    }
                    bool 已占用 = false;
                    foreach ((int X, int Y) in 已用格)
                    {
                        if (X == 候选X && Y == 候选Y)
                        {
                            已占用 = true;
                            break;
                        }
                    }
                    if (已占用)
                    {
                        continue;
                    }
                    格X = 候选X;
                    格Y = 候选Y;
                    return true;
                }
            }
        }
        格X = 基准X;
        格Y = 基准Y;
        return false;
    }

    private static long 查找城镇中心(GameSim sim, long 阵营)
    {
        foreach (long 实体 in sim.World.Entities())
        {
            if (!sim.World.IsAlive(实体) || !sim.World.HasComponent(实体, SimComponents.Building)
                || !sim.World.HasComponent(实体, SimComponents.Team))
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) != 阵营)
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Building, SimComponents.BuildingType)
                != BuildingTypes.TownCenter)
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete)
            {
                return 实体;
            }
        }
        return -1;
    }

    private static bool 存在完工城镇中心(GameSim sim, long 阵营) => 查找城镇中心(sim, 阵营) >= 0;

    private static long 统计完工建筑(GameSim sim, long 阵营, long 建筑类型)
    {
        long 数量 = 0;
        foreach (long 实体 in sim.World.Entities())
        {
            if (!sim.World.IsAlive(实体) || !sim.World.HasComponent(实体, SimComponents.Building)
                || !sim.World.HasComponent(实体, SimComponents.Team))
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) != 阵营)
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Building, SimComponents.BuildingType) != 建筑类型)
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Building, SimComponents.State)
                == 建筑系统.StateComplete)
            {
                数量 += 1;
            }
        }
        return 数量;
    }

    private static bool 存在完工建筑(GameSim sim, long 阵营, long 建筑类型) =>
        统计完工建筑(sim, 阵营, 建筑类型) > 0;

    private static bool 有玩家单位在区域(GameSim sim, 战役目标定义 定义) =>
        有玩家单位在区域(sim, 定义.区域半径);

    private static bool 有玩家单位在区域(GameSim sim, int 半径)
    {
        if (半径 <= 0)
        {
            return false;
        }
        int 中心X = sim.Grid.Width / 2;
        int 中心Y = sim.Grid.Height / 2;
        foreach (long 实体 in sim.World.Entities())
        {
            if (!sim.World.IsAlive(实体) || !sim.World.HasComponent(实体, SimComponents.Team)
                || !sim.World.HasComponent(实体, SimComponents.Position)
                || sim.World.HasComponent(实体, SimComponents.Building))
            {
                continue;
            }
            if (sim.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) != 玩家阵营)
            {
                continue;
            }
            int 格X = (int)Fixed.ToInt(sim.World.GetValue(
                实体, SimComponents.Position, SimComponents.X));
            int 格Y = (int)Fixed.ToInt(sim.World.GetValue(
                实体, SimComponents.Position, SimComponents.Y));
            if (System.Math.Abs(格X - 中心X) <= 半径 && System.Math.Abs(格Y - 中心Y) <= 半径)
            {
                return true;
            }
        }
        return false;
    }
}
