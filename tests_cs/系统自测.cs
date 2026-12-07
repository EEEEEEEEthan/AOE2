using System.Collections.Generic;
using AoeSim;

using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>
/// 直接回归：绕过 <see cref="GameSim.SimulateTick"/> 的整条 tick 管线，
/// 直接调用 <see cref="MovementSystem.Step"/> 与 <see cref="TradeSystem.Step"/>，
/// 防止这两个关键系统只在其它系统的间接用例里被顺带覆盖。返回空列表表示全过。
/// </summary>
public static class 系统自测
{
    public static List<string> Run()
    {
        var failures = new List<string>();
        检查内核不引用引擎(failures);
        检查移动系统直接推进(failures);
        检查移动系统重复占用(failures);
        检查贸易系统直接结算(failures);
        return failures;
    }

    /// <summary>
    /// 结构测试：内核程序集不得引用或包含任何 Godot 类型，替代 CI 里只能靠人眼 grep 的边界检查。
    /// </summary>
    private static void 检查内核不引用引擎(List<string> failures)
    {
        System.Reflection.Assembly 内核 = typeof(SimWorld).Assembly;
        foreach (System.Reflection.AssemblyName 引用 in 内核.GetReferencedAssemblies())
        {
            string? 名称 = 引用.Name;
            bool 引擎 = 名称 != null
                && 名称.StartsWith("Godot", System.StringComparison.Ordinal);
            Expect(failures, !引擎, $"内核程序集不得引用引擎程序集，发现 {名称}");
        }
        foreach (System.Type 类型 in 内核.GetTypes())
        {
            string? 全名 = 类型.FullName;
            bool 引擎类型 = 全名 != null
                && 全名.StartsWith("Godot", System.StringComparison.Ordinal);
            Expect(failures, !引擎类型, $"内核不得包含引擎类型 {全名}");
        }
    }

    /// <summary>直接逐 tick 推进 MovementSystem.Step，单位应走到目标格中心并停止。</summary>
    private static void 检查移动系统直接推进(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(16, 16), 2001);
        long 单位 = sim.SpawnUnit(2, 2, 0, 50, 0, 0.0, 0.0, 0.5);
        sim.IssueMove(单位, 12, 12);
        for (int tick = 0; tick < 400; tick++)
        {
            MovementSystem.Step(sim.World, sim.Grid, sim.Occupancy, sim.FieldFor);
        }
        long 格X = Fixed.ToInt(sim.World.GetValue(单位, SimComponents.Position, SimComponents.X));
        long 格Y = Fixed.ToInt(sim.World.GetValue(单位, SimComponents.Position, SimComponents.Y));
        Expect(failures, 格X == 12 && 格Y == 12, "MovementSystem.Step 直接推进到目标格");
        Expect(failures,
            sim.World.GetValue(单位, SimComponents.Move, SimComponents.Active) == 0,
            "MovementSystem.Step 到达后清除移动指令");
        Expect(failures,
            sim.World.GetValue(单位, SimComponents.Velocity, SimComponents.X) == 0
            && sim.World.GetValue(单位, SimComponents.Velocity, SimComponents.Y) == 0,
            "MovementSystem.Step 到达后速度归零");
    }

    /// <summary>同格目标的两个单位经 MovementSystem.Step 直接推进后仍不重叠。</summary>
    private static void 检查移动系统重复占用(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(12, 12), 2002);
        long 前驱 = sim.SpawnUnit(2, 5, 0, 40, 0, 0.0, 0.0, 0.4);
        long 后随 = sim.SpawnUnit(3, 5, 0, 40, 0, 0.0, 0.0, 0.4);
        sim.IssueMove(后随, 8, 5);
        sim.IssueMove(前驱, 8, 5);
        for (int tick = 0; tick < 200; tick++)
        {
            MovementSystem.Step(sim.World, sim.Grid, sim.Occupancy, sim.FieldFor);
        }
        long 前驱X = Fixed.ToInt(sim.World.GetValue(前驱, SimComponents.Position, SimComponents.X));
        long 前驱Y = Fixed.ToInt(sim.World.GetValue(前驱, SimComponents.Position, SimComponents.Y));
        long 后随X = Fixed.ToInt(sim.World.GetValue(后随, SimComponents.Position, SimComponents.X));
        long 后随Y = Fixed.ToInt(sim.World.GetValue(后随, SimComponents.Position, SimComponents.Y));
        Expect(failures, 前驱X != 后随X || 前驱Y != 后随Y, "MovementSystem.Step 两单位不重叠");
        Expect(failures,
            (前驱X == 8 && 前驱Y == 5) || (后随X == 8 && 后随Y == 5),
            "MovementSystem.Step 至少一个单位到达目标格");
    }

    /// <summary>直接调用 TradeSystem.Step 与 MovementSystem.Step 往返，商队到站产金并交换航线端点。</summary>
    private static void 检查贸易系统直接结算(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 2003, 2, 6);
        long 起点市场 = 完工市场(sim, 2, 2, 0);
        long 终点市场 = 完工市场(sim, 14, 14, 1);
        long 商队 = sim.SpawnTradeCart(8, 8, 0);
        Expect(failures, 商队 >= 0, "商队生成成功");
        Expect(failures, TradeSystem.IssueRoute(sim.World, 商队, 起点市场, 终点市场),
            "TradeSystem.IssueRoute 接受两端完工市场");
        long 金初 = sim.Resource(0, GameSim.ResourceGold);
        bool 交换过 = false;
        for (int tick = 0; tick < 600; tick++)
        {
            TradeSystem.Step(sim.World, sim.Grid, sim.Terrain, sim);
            if (sim.World.GetValue(商队, SimComponents.Trade, SimComponents.TradeHome) == 终点市场)
            {
                交换过 = true;
            }
            MovementSystem.Step(sim.World, sim.Grid, sim.Occupancy, sim.FieldFor);
        }
        Expect(failures, sim.Resource(0, GameSim.ResourceGold) > 金初,
            "TradeSystem.Step 往返后产出黄金");
        Expect(failures, 交换过, "TradeSystem.Step 到站后交换航线端点");
    }

    private static long 完工市场(GameSim sim, int 格X, int 格Y, long 队)
    {
        sim.AddResource(队, GameSim.ResourceWood, BuildingTypes.Cost(BuildingTypes.Market).Wood);
        long id = sim.IssuePlaceBuilding(BuildingTypes.Market, 格X, 格Y, 队);
        BuildingSystem.Complete(sim.World, id);
        return id;
    }
}
