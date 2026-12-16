using System.Collections.Generic;
using System.IO;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>全科技开关：只放开本文明禁用位图，保留全局禁用与独特科技归属，并贯通协议、快照、存档与录像。</summary>
public static class 全科技自测
{
    private const long 测试种子 = 426426;
    private const int 玩家数量 = 2;

    public static List<string> 运行()
    {
        var 失败项 = new List<string>();
        检查默认值(失败项);
        检查科技可用性(失败项);
        检查研究与确定性(失败项);
        检查大厅消息往返(失败项);
        检查快照往返(失败项);
        检查存档往返(失败项);
        检查录像往返(失败项);
        return 失败项;
    }

    private static void 检查默认值(List<string> 失败项)
    {
        Expect(失败项, !MatchConfig.Standard.全科技, "标准对局默认关闭全科技");
        Expect(失败项, !new LobbyRules().全科技, "大厅规则默认关闭全科技");
    }

    private static void 检查科技可用性(List<string> 失败项)
    {
        Expect(失败项,
            !CivilizationCatalog.IsTechEnabled(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail),
            "全科技关闭时文明禁用科技不可研究");
        Expect(失败项,
            CivilizationCatalog.IsTechEnabled(CivilizationCatalog.Longbow, TechCatalog.TechScaleMail, true),
            "全科技开启时放开文明禁用科技");
        Expect(失败项,
            !TechCatalog.IsAvailable(
                CivilizationCatalog.Generic, TechCatalog.TechCivGenericMilitiaDrill, true)
                && !TechCatalog.IsAvailable(
                    CivilizationCatalog.Longbow, TechCatalog.TechCivGenericMilitiaDrill, true),
            "全科技仍尊重全局禁用位图");
        Expect(失败项,
            TechCatalog.IsAvailable(CivilizationCatalog.Generic, TechCatalog.TechBombardTower, true)
                && TechCatalog.IsAvailable(
                    CivilizationCatalog.Longbow, TechCatalog.TechBombardTower, true),
            "炮塔科技已解除全局禁用");
        Expect(失败项,
            !TechCatalog.IsAvailable(CivilizationCatalog.Franks, TechCatalog.TechCivBritonsYeomen, true)
                && TechCatalog.IsAvailable(CivilizationCatalog.Longbow, TechCatalog.TechCivBritonsYeomen, true),
            "全科技仍限制独特科技归属");
    }

    private static void 检查研究与确定性(List<string> 失败项)
    {
        var 开启配置 = new MatchConfig { Rules = VictoryCondition.Wonder, 全科技 = true };
        GameSim 开启场景 = 构建研究场景(开启配置, 测试种子);
        Expect(失败项, 开启场景.Research(0, TechCatalog.TechScaleMail),
            "全科技开启后不列颠可研究被禁用的锁甲");
        AdvanceTicks(开启场景, (int)TechCatalog.TechResearchTicksFor(TechCatalog.TechScaleMail) + 5);
        Expect(失败项, 开启场景.IsResearched(0, TechCatalog.TechScaleMail),
            "全科技开启时被禁用科技可完成研究");

        GameSim 关闭场景 = 构建研究场景(
            new MatchConfig { Rules = VictoryCondition.Wonder }, 测试种子);
        Expect(失败项, !关闭场景.Research(0, TechCatalog.TechScaleMail),
            "全科技关闭时不列颠仍不可研究锁甲");

        GameSim 左侧场景 = 构建研究场景(开启配置, 测试种子 + 1);
        GameSim 右侧场景 = 构建研究场景(开启配置, 测试种子 + 1);
        Expect(失败项,
            左侧场景.Research(0, TechCatalog.TechScaleMail) && 右侧场景.Research(0, TechCatalog.TechScaleMail),
            "全科技确定性场景双方研究同时开始");
        bool 确定性一致 = true;
        for (int 刻 = 0; 刻 < 120; 刻++)
        {
            左侧场景.SimulateTick();
            右侧场景.SimulateTick();
            if (左侧场景.World.Checksum() != 右侧场景.World.Checksum())
            {
                确定性一致 = false;
                break;
            }
        }
        Expect(失败项, 确定性一致, "全科技对局相同种子与指令下校验和一致");
        Expect(失败项, 左侧场景.IsResearched(0, TechCatalog.TechScaleMail),
            "全科技确定性场景研究已生效");
    }

    private static GameSim 构建研究场景(MatchConfig 对局配置, long 种子)
    {
        var 模拟 = new GameSim(
            new NavGrid(24, 24),
            种子,
            玩家数量,
            6,
            对局配置,
            null,
            GameSim.DefaultFieldCacheCapacity,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic },
            new long[] { 0, 1 });
        模拟.Progress(0).Age = TechCatalog.RequiredAge(TechCatalog.TechScaleMail);
        模拟.AddResource(0, GameSim.ResourceFood, 500);
        模拟.AddResource(0, GameSim.ResourceGold, 500);
        模拟.SpawnCompletedBuilding(6, 6, 0, TechCatalog.RequiredBuilding(TechCatalog.TechScaleMail));
        return 模拟;
    }

    private static void 检查大厅消息往返(List<string> 失败项)
    {
        var 消息 = new LobbyMessage
        {
            Kind = LobbyMessage.KindRules,
            MapType = (long)MapType.Arabia,
            RuleMask = (long)MatchConfig.Standard.Rules,
            MapWidth = 64,
            MapHeight = 64,
            Seed = 测试种子,
            StartingWood = 200,
            StartingFood = 200,
            StartingGold = 100,
            StartingStone = 100,
            StartingAge = (int)TechCatalog.AgeDark,
            全科技 = 1,
        };
        LobbyMessage 解码消息 = LobbyMessage.Decode(消息.Encode());
        Expect(失败项, 解码消息.全科技 == 1, "大厅规则帧携带全科技开启");

        消息.全科技 = 0;
        LobbyMessage 关闭消息 = LobbyMessage.Decode(消息.Encode());
        Expect(失败项, 关闭消息.全科技 == 0, "大厅规则帧携带全科技关闭");
        Expect(失败项, new LobbyMessage().全科技 == -1, "大厅规则帧默认不修改全科技");
    }

    private static void 检查快照往返(List<string> 失败项)
    {
        var 开启配置 = new MatchConfig { Rules = MatchConfig.Standard.Rules, 全科技 = true };
        var 开启模拟 = new GameSim(new NavGrid(12, 12), 测试种子, 玩家数量, 6, 开启配置);
        SnapshotFrame 快照 = SnapshotFrame.Build(开启模拟.World, 开启模拟.Lockstep.Turn, 开启模拟.Match);
        Expect(失败项, 快照.全科技, "开启全科技的对局快照标记全科技");
        SnapshotFrame 解码快照 = SnapshotFrame.Decode(快照.Encode());
        Expect(失败项, 解码快照.全科技, "开启全科技的快照编解码往返保留标记");

        var 关闭模拟 = new GameSim(new NavGrid(12, 12), 测试种子, 玩家数量, 6, MatchConfig.Standard);
        SnapshotFrame 关闭快照 = SnapshotFrame.Decode(
            SnapshotFrame.Build(关闭模拟.World, 关闭模拟.Lockstep.Turn, 关闭模拟.Match).Encode());
        Expect(失败项, !关闭快照.全科技, "关闭全科技的快照编解码往返保持关闭");
    }

    private static void 检查存档往返(List<string> 失败项)
    {
        MapData 地图 = MapGenerator.Generate(MapType.Arabia, 测试种子 + 2, 玩家数量);
        var 对局配置 = new MatchConfig { Rules = MatchConfig.Standard.Rules, 全科技 = true };
        GameSim 原始对局 = MapSetup.BuildGeneratedMatch(
            地图, 测试种子 + 2, 玩家数量, 6, 对局配置,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        MatchSaveData 存档 = MatchSaveData.Build(原始对局, 地图, "全科技存档", 1);
        Expect(失败项, 存档.Config.全科技, "存档记录全科技设置");

        string 路径 = Path.Combine(
            Path.GetTempPath(), $"全科技存档_{System.Guid.NewGuid():N}.aoe2save");
        try
        {
            存档.Save(路径);
            GameSim 恢复对局 = MatchSaveData.Load(路径).Restore();
            Expect(失败项, 恢复对局.全科技, "读档后对局保留全科技设置");
            Expect(失败项, 恢复对局.Match?.Config.全科技 == true, "读档后对局配置保留全科技设置");
        }
        finally
        {
            if (File.Exists(路径))
            {
                File.Delete(路径);
            }
        }
    }

    private static void 检查录像往返(List<string> 失败项)
    {
        MapData 地图 = MapGenerator.Generate(MapType.Arabia, 测试种子 + 3, 玩家数量);
        var 对局配置 = new MatchConfig { Rules = MatchConfig.Standard.Rules, 全科技 = true };
        GameSim 模拟 = MapSetup.BuildGeneratedMatch(
            地图, 测试种子 + 3, 玩家数量, 6, 对局配置,
            new long[] { CivilizationCatalog.Longbow, CivilizationCatalog.Generic });
        var 会话 = new LocalSession(模拟);
        var 录制器 = new ReplayRecorder(
            地图, 测试种子 + 3, 玩家数量, 模拟.Lockstep.TicksPerTurn, 模拟.Match!.Config,
            new[] { (int)CivilizationCatalog.Longbow, (int)CivilizationCatalog.Generic });
        会话.Server.Recorder = 录制器;
        for (int 刻 = 0; 刻 < 12; 刻++)
        {
            会话.Step();
            录制器.NoteTick(模拟.World.Tick);
        }

        string 路径 = Path.Combine(
            Path.GetTempPath(), $"全科技录像_{System.Guid.NewGuid():N}.aoe2rep");
        try
        {
            录制器.Build(会话.Checksum()).Save(路径);
            ReplayData 已载入 = ReplayData.Load(路径);
            Expect(失败项, 已载入.Config.全科技, "录像记录全科技设置");
            var 回放 = new ReplaySession(已载入);
            Expect(失败项, 回放.Server.Sim.全科技, "回放重建的对局保留全科技设置");
            int 保护计数 = (int)已载入.FinalTick + 30;
            while (!回放.Finished && 保护计数-- > 0)
            {
                回放.Step();
            }
            Expect(失败项, !回放.ChecksumMismatch, "全科技录像回放校验和一致");
        }
        finally
        {
            if (File.Exists(路径))
            {
                File.Delete(路径);
            }
        }
    }
}
