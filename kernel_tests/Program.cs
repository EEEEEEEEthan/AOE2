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
            ("Kernel", AoeSim.SelfTests.KernelSelfTest.Run),
            ("Server", AoeSim.SelfTests.ServerSelfTest.Run),
            // Lobby 属回环网络/时序集成自测，由引擎档 tests/lobby.gd 负责；
            // 不放这里，避免无 Godot 的控制台入口因连接时序抖动而偶发失败。
            ("Match", AoeSim.SelfTests.MatchSelfTest.Run),
            ("Order", AoeSim.SelfTests.OrderSelfTest.Run),
            ("Economy", AoeSim.SelfTests.EconomySelfTest.Run),
            ("Market", AoeSim.SelfTests.MarketSelfTest.Run),
            ("Population", AoeSim.SelfTests.PopulationSelfTest.Run),
            ("Building", AoeSim.SelfTests.BuildingSelfTest.Run),
            ("Production", AoeSim.SelfTests.ProductionSelfTest.Run),
            ("ComputerPlayer", AoeSim.SelfTests.ComputerPlayerSelfTest.Run),
            ("Map", AoeSim.SelfTests.MapSelfTest.Run),
            ("Tutorial", AoeSim.SelfTests.TutorialSelfTest.Run),
            ("战役", AoeSim.SelfTests.战役自测.运行),
            ("Water", AoeSim.SelfTests.WaterSelfTest.Run),
            ("Hunting", AoeSim.SelfTests.HuntingSelfTest.Run),
            ("Civilization", AoeSim.SelfTests.CivilizationSelfTest.Run),
            ("TeamBonus", AoeSim.SelfTests.TeamBonusSelfTest.Run),
            ("TechTree", AoeSim.SelfTests.TechTreeSelfTest.Run),
            ("CatalogData", AoeSim.SelfTests.CatalogDataSelfTest.Run),
            ("Replay", AoeSim.SelfTests.ReplaySelfTest.Run),
            ("MatchSave", AoeSim.SelfTests.MatchSaveSelfTest.Run),
            ("GameMode", AoeSim.SelfTests.GameModeSelfTest.Run),
            ("全科技", AoeSim.SelfTests.全科技自测.运行),
            ("Transport", AoeSim.SelfTests.TransportSelfTest.Run),
            ("系统", AoeSim.SelfTests.系统自测.Run),
            ("房间发现", AoeSim.SelfTests.房间发现自测.运行),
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
