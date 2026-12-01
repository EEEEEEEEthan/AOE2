using System.Collections.Generic;

namespace AoeSim;

/// <summary>教程目标的判定方式：建成指定建筑、攒够村民、累计击败敌军。</summary>
public enum TutorialObjectiveKind
{
    BuildBuilding,
    TrainVillager,
    DefeatUnits,
}

/// <summary>一条教程目标：文案、判定方式、关联类型与目标数量。</summary>
public sealed class TutorialObjective
{
    public TutorialObjective(
        string id, string text, TutorialObjectiveKind kind, long typeId, int target)
    {
        Id = id;
        Text = text;
        Kind = kind;
        TypeId = typeId;
        Target = target;
    }

    public string Id { get; }
    public string Text { get; }
    public TutorialObjectiveKind Kind { get; }
    public long TypeId { get; }
    public int Target { get; }
}

/// <summary>某条目标的实时进度；达成即进度达到目标数量。</summary>
public sealed class TutorialObjectiveProgress
{
    public TutorialObjectiveProgress(TutorialObjective definition, long progress)
    {
        Definition = definition;
        Progress = progress;
    }

    public TutorialObjective Definition { get; }
    public long Progress { get; }
    public bool Done => Progress >= Definition.Target;
}

/// <summary>
/// 单关新手教程：预置地图、起始建筑与单位，按目标序列逐 tick 判定；
/// 全部达成判胜，城镇中心被摧毁判负。只作用于本地教程局，不复用标准胜利条件。
/// </summary>
public sealed class TutorialScenario
{
    public const long PlayerTeam = 0;
    public const long EnemyTeam = 1;
    public const string ValleyId = "tutorial_valley";

    private readonly List<TutorialObjective> _objectives;

    public TutorialScenario(string title, IEnumerable<TutorialObjective> objectives)
    {
        Title = title;
        _objectives = new List<TutorialObjective>(objectives);
    }

    public string Title { get; }

    public static TutorialScenario Create(string id) => id == ValleyId
        ? new TutorialScenario("新手教程：聚落初建", new[]
        {
            new TutorialObjective("build_house", "建造一座房屋", TutorialObjectiveKind.BuildBuilding, BuildingTypes.House, 1),
            new TutorialObjective("train_villagers", "训练村民，使村民达到 3 名", TutorialObjectiveKind.TrainVillager, UnitDefs.Villager, 3),
            new TutorialObjective("defeat_scout", "消灭敌方侦察骑兵", TutorialObjectiveKind.DefeatUnits, UnitDefs.Scout, 1),
        })
        : new TutorialScenario("新手教程", new[]
        {
            new TutorialObjective("defeat_scout", "消灭敌方侦察骑兵", TutorialObjectiveKind.DefeatUnits, UnitDefs.Scout, 1),
        });

    /// <summary>按当前权威世界状态计算每条目标的进度，供面板展示与胜负判定共用。</summary>
    public List<TutorialObjectiveProgress> Evaluate(GameSim sim)
    {
        var result = new List<TutorialObjectiveProgress>();
        foreach (TutorialObjective objective in _objectives)
        {
            result.Add(new TutorialObjectiveProgress(objective, ProgressFor(sim, objective)));
        }
        return result;
    }

    private static long ProgressFor(GameSim sim, TutorialObjective objective)
    {
        switch (objective.Kind)
        {
            case TutorialObjectiveKind.DefeatUnits:
                MatchState? match = sim.Match;
                return match != null && PlayerTeam < match.Kills.Length ? match.Kills[PlayerTeam] : 0;
            case TutorialObjectiveKind.BuildBuilding:
                return CountBuildings(sim, objective.TypeId);
            case TutorialObjectiveKind.TrainVillager:
                return CountVillagers(sim);
            default:
                return 0;
        }
    }

    private static long CountBuildings(GameSim sim, long type)
    {
        long count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Building))
            {
                continue;
            }
            if (TeamOf(sim, id) != PlayerTeam)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.BuildingType) != type)
            {
                continue;
            }
            if (sim.World.GetValue(id, SimComponents.Building, SimComponents.State)
                == BuildingSystem.StateComplete)
            {
                count += 1;
            }
        }
        return count;
    }

    private static long CountVillagers(GameSim sim)
    {
        long count = 0;
        foreach (long id in sim.World.Entities())
        {
            if (!sim.World.IsAlive(id) || !sim.World.HasComponent(id, SimComponents.Gather))
            {
                continue;
            }
            if (TeamOf(sim, id) == PlayerTeam)
            {
                count += 1;
            }
        }
        return count;
    }

    private static long TeamOf(GameSim sim, long id) =>
        sim.World.HasComponent(id, SimComponents.Team)
            ? sim.World.GetValue(id, SimComponents.Team, SimComponents.TeamId)
            : -1;

    /// <summary>每 tick 末推进一次：全部达成则判玩家胜，城镇中心丢失则判敌方胜。</summary>
    public void Step(GameSim sim)
    {
        MatchState? match = sim.Match;
        if (match == null || match.Ended)
        {
            return;
        }
        if (TownCenterLost(sim))
        {
            match.End(EnemyTeam, VictoryReason.Tutorial);
            return;
        }
        foreach (TutorialObjectiveProgress progress in Evaluate(sim))
        {
            if (!progress.Done)
            {
                return;
            }
        }
        match.End(PlayerTeam, VictoryReason.Tutorial);
    }

    private static bool TownCenterLost(GameSim sim) => CountBuildings(sim, BuildingTypes.TownCenter) == 0;

    /// <summary>搭建教程关：平地、城镇中心、1 村民 1 剑士、木材与食物，以及远处 1 名敌方侦察骑兵。</summary>
    public static GameSim Build(string id)
    {
        const int width = 28;
        const int height = 24;
        var grid = new NavGrid(width, height);
        var terrain = TerrainGrid.Flat(width, height);
        var config = new MatchConfig { Rules = VictoryCondition.None };
        var sim = new GameSim(grid, 20261201, 2, 6, config, terrain);
        sim.Tutorial = Create(id);
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(PlayerTeam, kind, 800);
        }
        sim.SpawnCompletedBuilding(8, 8, PlayerTeam, BuildingTypes.TownCenter);
        sim.SpawnVillager(12, 11, PlayerTeam, MapSetup.VillagerSpeed,
            MapSetup.VillagerCarryCapacity, MapSetup.VillagerGatherRate, 1);
        sim.SpawnUnit(14, 11, PlayerTeam, UnitDefs.Swordsman);
        sim.SpawnResourceNode(5, 13, GameSim.ResourceWood, 600);
        sim.SpawnResourceNode(17, 13, GameSim.ResourceFood, 600);
        sim.SpawnUnit(23, 11, EnemyTeam, UnitDefs.Scout);
        return sim;
    }
}
