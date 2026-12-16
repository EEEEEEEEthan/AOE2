using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>战役剧本的目标判定、触发事件、胜负结算、快照/存档/录像携带与确定性自测。</summary>
public static class 战役自测
{
    private const long 随机种子 = 20261216;

    public static List<string> 运行()
    {
        var 失败项 = new List<string>();
        检查挂载与开场提示(失败项);
        检查目标援军与胜利(失败项);
        检查城镇中心失守判负(失败项);
        检查到达区域与触发(失败项);
        检查守护奇观目标(失败项);
        检查确定性与快照往返(失败项);
        检查存档与录像携带状态(失败项);
        return 失败项;
    }

    private static GameSim 构建战役(string 任务编号, int 玩家数 = 2, int 宽 = 64, int 高 = 64)
    {
        MapData 地图 = MapGenerator.For(MapType.Arabia, 宽, 高).Generate(随机种子, 玩家数);
        var 配置 = new MatchConfig
        {
            Rules = MatchConfig.Standard.Rules,
            战役任务编号 = 任务编号,
        };
        return MapSetup.BuildGeneratedMatch(地图, 随机种子, 玩家数, 6, 配置, null, null, null, 0);
    }

    private static void 检查挂载与开场提示(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第一关, 2, 48, 48);
        Expect(失败项, 模拟.战役 != null, "战役任务应挂载剧本运行时");
        Expect(失败项, 模拟.Match?.Config.战役任务编号 == 战役任务目录.第一关,
            "对局配置应携带战役任务编号");
        Expect(失败项, 模拟.Match != null && !模拟.Match.Ended, "战役开局不应立即结束");
        战役目标快照[] 目标 = 战役剧本.读取快照(模拟.World, 模拟.Match!).目标;
        Expect(失败项, 目标.Length == 4, "首关应暴露四条目标");
        foreach (战役目标快照 条目 in 目标)
        {
            if (条目.进度 != 0 || 条目.已完成 != 0)
            {
                失败项.Add($"战役目标 {条目.编号} 初始应未完成");
            }
        }
        AdvanceTicks(模拟, 70);
        战役目标快照[] 后续目标 = 战役剧本.读取快照(模拟.World, 模拟.Match!).目标;
        Expect(失败项, 后续目标.Length == 4, "推进后目标列表仍应完整");
        string 提示 = 战役剧本.读取快照(模拟.World, 模拟.Match!).提示;
        Expect(失败项, 提示.Contains("侦察兵报告"), "定时开场触发应写入提示");
        long[] 触发 = 战役剧本.读取快照(模拟.World, 模拟.Match!).触发已发生;
        Expect(失败项, 触发.Length > 0 && 触发[0] == 1, "开场触发应标记为已发生");
    }

    private static void 检查目标援军与胜利(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第一关, 2, 48, 48);
        if (模拟.Match == null)
        {
            失败项.Add("缺少战役对局状态");
            return;
        }
        long 剑士之前 = 统计单位(模拟, 0, UnitDefs.Swordsman);
        寻找空地(模拟.Grid, BuildingTypes.SizeWidth(BuildingTypes.Barracks),
            BuildingTypes.SizeHeight(BuildingTypes.Barracks), out int 横坐标, out int 纵坐标);
        模拟.SpawnCompletedBuilding(横坐标, 纵坐标, 0, BuildingTypes.Barracks);
        AdvanceTicks(模拟, 2);
        战役快照数据 状态 = 战役剧本.读取快照(模拟.World, 模拟.Match);
        Expect(失败项, 目标已完成(状态, "build_barracks"), "建造兵营应完成对应目标");
        Expect(失败项, 状态.触发已发生.Length > 1 && 状态.触发已发生[1] == 1,
            "兵营完成应触发对应事件");
        Expect(失败项, 统计单位(模拟, 0, UnitDefs.Swordsman) == 剑士之前 + 2,
            "兵营触发应投放两名剑士援军");
        Expect(失败项, 状态.提示.Contains("兵营落成"), "兵营触发应更新提示");

        模拟.Match.RecordGathered(0, 300);
        for (int 序号 = 0; 序号 < 3; 序号++)
        {
            模拟.Match.RecordKill(0, 1);
        }
        AdvanceTicks(模拟, 2);
        状态 = 战役剧本.读取快照(模拟.World, 模拟.Match);
        Expect(失败项, 目标已完成(状态, "gather_supplies"), "采集资源应完成采集目标");
        Expect(失败项, 目标已完成(状态, "defeat_enemies"), "击杀敌军应完成击杀目标");
        Expect(失败项, !模拟.Match.Ended, "坚守时间未到前战役不应结束");
        AdvanceTicks(模拟, 900);
        Expect(失败项, 模拟.Match.Ended, "全部目标完成后战役应结束");
        Expect(失败项, 模拟.Match.WinnerTeam == 战役剧本.玩家阵营,
            "战役胜利应归属玩家阵营");
        Expect(失败项, 模拟.Match.Reason == VictoryReason.战役,
            "战役胜利应使用战役结算原因");
    }

    private static void 检查城镇中心失守判负(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第一关, 2, 48, 48);
        if (模拟.Match == null)
        {
            失败项.Add("缺少用于判负校验的战役对局状态");
            return;
        }
        long 城镇中心 = 查找建筑(模拟, 0, BuildingTypes.TownCenter);
        Expect(失败项, 城镇中心 >= 0, "战役玩家开局应有城镇中心");
        if (城镇中心 < 0)
        {
            return;
        }
        模拟.World.Despawn(城镇中心);
        AdvanceTicks(模拟, 1);
        Expect(失败项, 模拟.Match.Ended, "失去城镇中心应结束战役");
        Expect(失败项, 模拟.Match.WinnerTeam == 战役剧本.敌方阵营,
            "城镇中心失守应判敌方阵营获胜");
        Expect(失败项, 模拟.Match.Reason == VictoryReason.战役,
            "城镇中心失守应使用战役结算原因");
    }

    private static void 检查到达区域与触发(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第二关, 3, 64, 64);
        if (模拟.Match == null)
        {
            失败项.Add("缺少第二关战役对局状态");
            return;
        }
        long 长枪兵之前 = 统计单位(模拟, 1, UnitDefs.Spearman);
        long 侦察兵 = 查找单位(模拟, 0);
        Expect(失败项, 侦察兵 >= 0, "战役玩家应有可派往中央的单位");
        if (侦察兵 < 0)
        {
            return;
        }
        int 中心横坐标 = 模拟.Grid.Width / 2;
        int 中心纵坐标 = 模拟.Grid.Height / 2;
        模拟.World.SetValue(侦察兵, SimComponents.Position, SimComponents.X,
            Fixed.Add(Fixed.FromInt(中心横坐标), Fixed.Half));
        模拟.World.SetValue(侦察兵, SimComponents.Position, SimComponents.Y,
            Fixed.Add(Fixed.FromInt(中心纵坐标), Fixed.Half));
        AdvanceTicks(模拟, 2);
        战役快照数据 状态 = 战役剧本.读取快照(模拟.World, 模拟.Match);
        Expect(失败项, 目标已完成(状态, "reach_center"), "单位抵达中央应完成到达目标");
        Expect(失败项, 状态.触发已发生.Length > 1 && 状态.触发已发生[1] == 1,
            "抵达中央应触发援军事件");
        Expect(失败项, 统计单位(模拟, 1, UnitDefs.Spearman) == 长枪兵之前 + 3,
            "中央触发应投放三名敌方长枪兵");
        Expect(失败项, 状态.提示.Contains("集会点"), "中央触发应更新提示");
    }

    private static void 检查守护奇观目标(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第三关, 4, 96, 96);
        if (模拟.Match == null)
        {
            失败项.Add("缺少第三关战役对局状态");
            return;
        }
        寻找空地(模拟.Grid, BuildingTypes.SizeWidth(BuildingTypes.Wonder),
            BuildingTypes.SizeHeight(BuildingTypes.Wonder), out int 横坐标, out int 纵坐标);
        模拟.SpawnCompletedBuilding(横坐标, 纵坐标, 0, BuildingTypes.Wonder);
        AdvanceTicks(模拟, 2);
        战役快照数据 状态 = 战役剧本.读取快照(模拟.World, 模拟.Match);
        Expect(失败项, 目标已完成(状态, "build_wonder"), "奇观完工应完成建造目标");
        Expect(失败项, !目标已完成(状态, "hold_wonder"), "守护奇观目标不应立即完成");
        long 之前进度 = 读取目标进度(状态, "hold_wonder");
        Expect(失败项, 之前进度 > 0 && 之前进度 < 600, "守护奇观目标应累计刻度");
        AdvanceTicks(模拟, 600);
        Expect(失败项, !模拟.Match.Ended, "奇观关卡仍应等待其余目标");
        模拟.Match.RecordGathered(0, 800);
        for (int 序号 = 0; 序号 < 6; 序号++)
        {
            模拟.Match.RecordKill(0, 1);
        }
        AdvanceTicks(模拟, 1);
        Expect(失败项, 模拟.Match.Ended && 模拟.Match.WinnerTeam == 战役剧本.玩家阵营,
            "完成奇观关卡全部目标应获胜");
    }

    private static void 检查确定性与快照往返(List<string> 失败项)
    {
        GameSim 第一局 = 构建战役(战役任务目录.第二关, 3, 64, 64);
        GameSim 第二局 = 构建战役(战役任务目录.第二关, 3, 64, 64);
        AdvanceTicks(第一局, 90);
        AdvanceTicks(第二局, 90);
        Expect(失败项, 第一局.Checksum() == 第二局.Checksum(),
            "两局相同战役运行应得到相同校验和");
        Expect(失败项, 第一局.World.Checksum() == 第二局.World.Checksum(),
            "战役状态应纳入世界校验和");

        SnapshotFrame 帧 = SnapshotFrame.Build(第一局.World, 第一局.Lockstep.Turn, 第一局.Match);
        Expect(失败项, 帧.战役任务编号 == 战役任务目录.第二关,
            "快照应携带战役任务编号");
        Expect(失败项, 帧.战役目标列表.Length == 3,
            "快照应携带战役目标列表");
        Expect(失败项, 帧.战役触发已发生.Length == 4,
            "快照应携带战役触发状态");
        Expect(失败项, 帧.战役提示.Length > 0, "快照应携带最新战役提示");
        SnapshotFrame 解码帧 = SnapshotFrame.Decode(帧.Encode());
        Expect(失败项, 解码帧.战役任务编号 == 帧.战役任务编号,
            "快照编码往返应还原战役任务编号");
        Expect(失败项, 解码帧.战役名称 == 帧.战役名称,
            "快照编码往返应还原战役名称");
        Expect(失败项, 解码帧.战役提示 == 帧.战役提示,
            "快照编码往返应还原战役提示");
        Expect(失败项, 解码帧.战役目标列表.Length == 帧.战役目标列表.Length,
            "快照编码往返应还原战役目标列表");
        for (int 序号 = 0; 序号 < 帧.战役目标列表.Length
            && 序号 < 解码帧.战役目标列表.Length; 序号++)
        {
            战役目标快照 左侧 = 帧.战役目标列表[序号];
            战役目标快照 右侧 = 解码帧.战役目标列表[序号];
            if (左侧.编号 != 右侧.编号 || 左侧.文案 != 右侧.文案 || 左侧.进度 != 右侧.进度
                || 左侧.目标值 != 右侧.目标值 || 左侧.已完成 != 右侧.已完成 || 左侧.种类 != 右侧.种类)
            {
                失败项.Add($"快照战役目标 {序号} 往返后不一致");
            }
        }
    }

    private static void 检查存档与录像携带状态(List<string> 失败项)
    {
        GameSim 模拟 = 构建战役(战役任务目录.第一关, 2, 48, 48);
        if (模拟.Match == null)
        {
            失败项.Add("缺少用于存档校验的战役对局状态");
            return;
        }
        AdvanceTicks(模拟, 70);
        long 存档校验和 = 模拟.World.Checksum();
        MapData 地图 = MapGenerator.For(MapType.Arabia, 48, 48).Generate(随机种子, 2);
        MatchSaveData 存档数据 = MatchSaveData.Build(模拟, 地图, "战役存档", 1);
        Expect(失败项, 存档数据.Config.战役任务编号 == 战役任务目录.第一关,
            "存档头应携带战役任务编号");
        string 存档路径 = Path.Combine(Path.GetTempPath(), $"aoe2_campaign_{System.Guid.NewGuid():N}.aoe2match");
        try
        {
            存档数据.Save(存档路径);
            MatchSaveData 读取数据 = MatchSaveData.Load(存档路径);
            GameSim 恢复局 = 读取数据.Restore();
            Expect(失败项, 恢复局.Match?.Config.战役任务编号 == 战役任务目录.第一关,
                "读档后应保留战役任务编号");
            Expect(失败项, 恢复局.战役 != null, "读档后应重挂战役剧本");
            Expect(失败项, 恢复局.World.Checksum() == 存档校验和,
                "读档后战役校验和应与存档一致");
            for (int 刻度 = 0; 刻度 < 60; 刻度++)
            {
                模拟.SimulateTick();
                恢复局.SimulateTick();
                if (模拟.World.Checksum() != 恢复局.World.Checksum())
                {
                    失败项.Add($"读档后战役在继续推进的第 {刻度} 刻出现分歧");
                    break;
                }
            }
        }
        finally
        {
            if (File.Exists(存档路径))
            {
                File.Delete(存档路径);
            }
        }

        GameSim 录像模拟 = 构建战役(战役任务目录.第一关, 2, 48, 48);
        if (录像模拟.Match == null)
        {
            return;
        }
        MapData 录像地图 = MapGenerator.For(MapType.Arabia, 48, 48).Generate(随机种子, 2);
        var 会话 = new LocalSession(录像模拟);
        var 录制器 = new ReplayRecorder(
            录像地图, 随机种子, 2, 录像模拟.Lockstep.TicksPerTurn, 录像模拟.Match.Config);
        会话.Server.Recorder = 录制器;
        for (int 刻度 = 0; 刻度 < 90; 刻度++)
        {
            会话.Step();
            录制器.NoteTick(录像模拟.World.Tick);
        }
        string 录像路径 = Path.Combine(Path.GetTempPath(), $"aoe2_campaign_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            录制器.Build(会话.Checksum()).Save(录像路径);
            ReplayData 录像数据 = ReplayData.Load(录像路径);
            Expect(失败项, 录像数据.Config.战役任务编号 == 战役任务目录.第一关,
                "录像头应携带战役任务编号");
            var 回放 = new ReplaySession(录像数据);
            int 保护计数 = 300;
            while (!回放.Finished && 保护计数-- > 0)
            {
                回放.Step();
            }
            Expect(失败项, !回放.ChecksumMismatch,
                "战役回放校验和应与录制一致");
            Expect(失败项, 回放.Client.Latest?.战役任务编号 == 战役任务目录.第一关,
                "战役回放快照应携带任务编号");
            Expect(失败项, 回放.Server.Sim.战役 != null,
                "战役回放应重建战役剧本");
        }
        finally
        {
            if (File.Exists(录像路径))
            {
                File.Delete(录像路径);
            }
        }
    }

    private static bool 目标已完成(战役快照数据 状态, string 编号)
    {
        foreach (战役目标快照 条目 in 状态.目标)
        {
            if (条目.编号 == 编号)
            {
                return 条目.已完成 != 0;
            }
        }
        return false;
    }

    private static long 读取目标进度(战役快照数据 状态, string 编号)
    {
        foreach (战役目标快照 条目 in 状态.目标)
        {
            if (条目.编号 == 编号)
            {
                return 条目.进度;
            }
        }
        return -1;
    }

    private static long 统计单位(GameSim 模拟, long 阵营, long 兵种)
    {
        long 数量 = 0;
        foreach (long 实体 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(实体) || !模拟.World.HasComponent(实体, SimComponents.Combat)
                || !模拟.World.HasComponent(实体, SimComponents.Team))
            {
                continue;
            }
            if (模拟.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) != 阵营)
            {
                continue;
            }
            if (模拟.World.GetValue(实体, SimComponents.Combat, SimComponents.UnitType) == 兵种)
            {
                数量 += 1;
            }
        }
        return 数量;
    }

    private static long 查找单位(GameSim 模拟, long 阵营)
    {
        foreach (long 实体 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(实体) || !模拟.World.HasComponent(实体, SimComponents.Combat)
                || !模拟.World.HasComponent(实体, SimComponents.Team)
                || 模拟.World.HasComponent(实体, SimComponents.Building))
            {
                continue;
            }
            if (模拟.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) == 阵营)
            {
                return 实体;
            }
        }
        return -1;
    }

    private static long 查找建筑(GameSim 模拟, long 阵营, long 建筑类型)
    {
        foreach (long 实体 in 模拟.World.Entities())
        {
            if (!模拟.World.IsAlive(实体) || !模拟.World.HasComponent(实体, SimComponents.Building)
                || !模拟.World.HasComponent(实体, SimComponents.Team))
            {
                continue;
            }
            if (模拟.World.GetValue(实体, SimComponents.Team, SimComponents.TeamId) != 阵营)
            {
                continue;
            }
            if (模拟.World.GetValue(实体, SimComponents.Building, SimComponents.BuildingType) == 建筑类型)
            {
                return 实体;
            }
        }
        return -1;
    }

    private static void 寻找空地(NavGrid 寻路, int 宽, int 高, out int 横坐标, out int 纵坐标)
    {
        for (int 格纵 = 2; 格纵 + 高 <= 寻路.Height; 格纵++)
        {
            for (int 格横 = 2; 格横 + 宽 <= 寻路.Width; 格横++)
            {
                bool 空闲 = true;
                for (int 偏移纵 = 0; 偏移纵 < 高 && 空闲; 偏移纵++)
                {
                    for (int 偏移横 = 0; 偏移横 < 宽; 偏移横++)
                    {
                        if (寻路.IsBlocked(格横 + 偏移横, 格纵 + 偏移纵))
                        {
                            空闲 = false;
                            break;
                        }
                    }
                }
                if (空闲)
                {
                    横坐标 = 格横;
                    纵坐标 = 格纵;
                    return;
                }
            }
        }
        横坐标 = 2;
        纵坐标 = 2;
    }
}
