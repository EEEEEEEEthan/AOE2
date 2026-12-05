using System;
using System.Collections.Generic;

namespace AoeSim.KernelTests;

/// <summary>
/// 纯内核自测入口：仅依赖 .NET SDK，不加载 Godot 即可运行全部内核自测。
/// 返回空失败列表表示通过，退出码非零表示有失败。
/// </summary>
public static class Program
{
    public static int Main()
    {
        var suites = new (string Name, Func<List<string>> Run)[]
        {
            ("Kernel", AOE2Framework.KernelSelfTest.Run),
            ("Server", AOE2Framework.ServerSelfTest.Run),
            // Lobby 属回环网络/时序集成自测，由引擎档 tests/lobby.gd 负责；
            // 不放这里，避免无 Godot 的控制台入口因连接时序抖动而偶发失败。
            ("Match", AOE2Framework.MatchSelfTest.Run),
            ("Order", AOE2Framework.OrderSelfTest.Run),
            ("Economy", AOE2Framework.EconomySelfTest.Run),
            ("Market", AOE2Framework.MarketSelfTest.Run),
            ("Population", AOE2Framework.PopulationSelfTest.Run),
            ("Building", AOE2Framework.BuildingSelfTest.Run),
            ("Production", AOE2Framework.ProductionSelfTest.Run),
            ("ComputerPlayer", AOE2Framework.ComputerPlayerSelfTest.Run),
            ("Map", AOE2Framework.MapSelfTest.Run),
            ("Tutorial", AOE2Framework.TutorialSelfTest.Run),
            ("Water", AOE2Framework.WaterSelfTest.Run),
            ("Hunting", AOE2Framework.HuntingSelfTest.Run),
            ("Civilization", AOE2Framework.CivilizationSelfTest.Run),
            ("TechTree", AOE2Framework.TechTreeSelfTest.Run),
            ("CatalogData", AOE2Framework.CatalogDataSelfTest.Run),
            ("Replay", AOE2Framework.ReplaySelfTest.Run),
            ("MatchSave", AOE2Framework.MatchSaveSelfTest.Run),
            ("GameMode", AOE2Framework.GameModeSelfTest.Run),
            ("Transport", AOE2Framework.TransportSelfTest.Run),
        };

        int totalFailures = 0;
        foreach ((string name, Func<List<string>> run) in suites)
        {
            List<string> failures = run();
            if (failures.Count == 0)
            {
                Console.WriteLine($"[通过] {name}");
            }
            else
            {
                totalFailures += failures.Count;
                Console.WriteLine($"[失败] {name}: {failures.Count} 项");
                foreach (string failure in failures)
                {
                    Console.WriteLine($"    - {failure}");
                }
            }
        }

        Console.WriteLine(totalFailures == 0
            ? "内核自测全部通过。"
            : $"内核自测失败 {totalFailures} 项。");
        return totalFailures == 0 ? 0 : 1;
    }
}
