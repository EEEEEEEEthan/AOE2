using Godot;

namespace AOE2Framework;

/// <summary>开局职责：本地生成局、编辑器地图、教程/演示局，以及重开所需的开局参数快照。</summary>
public partial class GameBridge
{
    public void StartLocalMatch() =>
        StartGeneratedMatch(20261127, 2, AoeSim.MapType.Arabia, 1);

    /// <summary>不带文明选择的入口：保持旧调用端的默认文明路径（civIds 为 null，不写入文明列）。</summary>
    public void StartGeneratedMatch(long seed, int playerCount, AoeSim.MapType mapType, int aiDifficulty) =>
        StartGeneratedMatch(seed, playerCount, mapType, aiDifficulty, null);

    public void StartGeneratedMatch(
        long seed, int playerCount, AoeSim.MapType mapType, int aiDifficulty, int[]? civIds) =>
        StartGeneratedMatch(
            seed, playerCount, mapType, aiDifficulty, civIds,
            AoeSim.ArabiaMapGenerator.DefaultWidth, AoeSim.ArabiaMapGenerator.DefaultHeight,
            null, -1, AoeSim.MapSetup.StartingWood, AoeSim.MapSetup.StartingFood,
            AoeSim.MapSetup.StartingGold, AoeSim.MapSetup.StartingStone, (int)AoeSim.TechCatalog.AgeDark);

    /// <summary>启动单关新手教程：预置地图与脚本化目标，不启用标准胜利条件。</summary>
    public bool StartTutorial(string id)
    {
        StopPlayback();
        AoeSim.GameSim sim = AoeSim.TutorialScenario.Build(id);
        _map = null;
        _tutorialId = id;
        _战役任务编号 = "";
        _seed = 20261201;
        _playerCount = 2;
        _aiDifficulty = -1;
        _mapType = AoeSim.MapType.Arabia;
        _sourceMapPath = "";
        _grid = sim.Grid;
        _terrain = sim.Terrain;
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        _存档服务.重置自动存档();
        ResetBatchCache();
        _session.Step();
        return sim.Tutorial != null;
    }

    /// <summary>当前对局是否为教程局，供目标面板切换展示脚本目标。</summary>
    public bool HasTutorial => _session?.Server.Sim.Tutorial != null;

    public string TutorialTitle => _session?.Server.Sim.Tutorial?.Title ?? "";

    /// <summary>教程目标与实时进度；非教程局返回空数组，表现层据此只渲染标准胜利条件。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> TutorialObjectives()
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        AoeSim.TutorialScenario? tutorial = _session?.Server.Sim.Tutorial;
        if (tutorial == null || _session == null)
        {
            return result;
        }
        foreach (AoeSim.TutorialObjectiveProgress progress in tutorial.Evaluate(_session.Server.Sim))
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", progress.Definition.Id },
                { "text", progress.Definition.Text },
                { "done", progress.Done },
                { "progress", progress.Progress },
                { "target", progress.Definition.Target },
            });
        }
        return result;
    }

    /// <summary>当前对局是否为战役关卡；战役状态随快照下发，回放与联机同样可读。</summary>
    public bool 是否战役 => !string.IsNullOrEmpty(ClientState?.Latest?.战役任务编号);

    /// <summary>当前战役任务编号；本地对局从模拟配置读取，读档与回放回落到快照字段。</summary>
    public string 战役任务编号
    {
        get
        {
            string 实时编号 = _session?.Server.Sim.Match?.Config.战役任务编号 ?? "";
            return 实时编号.Length > 0 ? 实时编号 : ClientState?.Latest?.战役任务编号 ?? "";
        }
    }

    public string 战役名称 => ClientState?.Latest?.战役名称 ?? "";

    /// <summary>最近一次触发事件给出的关卡提示，未触发时为空。</summary>
    public string 战役提示 => ClientState?.Latest?.战役提示 ?? "";

    /// <summary>战役目标与实时进度，取自快照；非战役局返回空数组，表现层据此渲染目标面板。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 战役目标列表()
    {
        var 结果 = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        AoeSim.SnapshotFrame? 帧 = ClientState?.Latest;
        if (帧 == null || 帧.战役目标列表.Length == 0)
        {
            return 结果;
        }
        foreach (AoeSim.战役目标快照 目标 in 帧.战役目标列表)
        {
            结果.Add(new Godot.Collections.Dictionary
            {
                { "id", 目标.编号 },
                { "text", 目标.文案 },
                { "kind", 目标.种类 },
                { "progress", 目标.进度 },
                { "target", 目标.目标值 },
                { "done", 目标.已完成 != 0 },
            });
        }
        return 结果;
    }

    public void StartLocalDemo()
    {
        StopPlayback();
        _tutorialId = "";
        _战役任务编号 = "";
        AoeSim.GameSim sim = AoeSim.DemoScenario.Build();
        _map = null;
        _grid = sim.Grid;
        _terrain = sim.Terrain;
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        _存档服务.重置自动存档();
        ResetBatchCache();
        // 先推一帧快照，保证渲染首帧就有数据。
        _session.Step();
    }

    /// <summary>
    /// 生成并开始一场对局。玩家 0 始终为本地人类；aiDifficulty 为负时关闭电脑对手，
    /// 否则玩家 1 及之后由电脑控制器接管。
    /// </summary>
    public void StartGeneratedMatch(
        long seed, int playerCount, AoeSim.MapType mapType, int aiDifficulty, int[]? civIds,
        int mapWidth, int mapHeight, int[]? playerTeams, int victoryRules,
        long startingWood, long startingFood, long startingGold, long startingStone,
        int startingAge) =>
        StartGeneratedMatchWithVision(
            seed, playerCount, mapType, aiDifficulty, civIds, mapWidth, mapHeight,
            playerTeams, victoryRules, startingWood, startingFood, startingGold,
            startingStone, startingAge, 0);

    /// <summary>带「显示地图」档位的开局入口，visibilityMode 取 AoeSim.VisionMode 的整数值。</summary>
    public void StartGeneratedMatchWithVision(
        long seed, int playerCount, AoeSim.MapType mapType, int aiDifficulty, int[]? civIds,
        int mapWidth, int mapHeight, int[]? playerTeams, int victoryRules,
        long startingWood, long startingFood, long startingGold, long startingStone,
        int startingAge, int visibilityMode, int populationCapMax = (int)AoeSim.PopulationSystem.DefaultCapMax,
        int gameMode = (int)AoeSim.GameMode.Standard,
        bool 全科技 = false, string 战役任务 = "")
    {
        StopPlayback();
        AoeSim.MapData map =
            AoeSim.MapGenerator.For(mapType, mapWidth, mapHeight).Generate(seed, playerCount);
        _map = map;
        _tutorialId = "";
        _战役任务编号 = 战役任务 ?? "";
        _seed = seed;
        _playerCount = playerCount;
        _aiDifficulty = aiDifficulty;
        _mapType = mapType;
        _sourceMapPath = "";
        _存档服务.重置自动存档();
        long[]? matchCivs = ToLongs(civIds);
        if (matchCivs is { Length: > 0 })
        {
            matchCivs = AoeSim.CivilizationCatalog.解析随机文明(matchCivs, playerCount, seed);
        }
        long[]? 队伍 = ToLongs(playerTeams);
        _startingResources = new[] { startingWood, startingFood, startingGold, startingStone };
        _startingAge = startingAge;
        long[] startingResources = _startingResources;
        AoeSim.MatchConfig matchConfig = BuildMatchConfig(
            victoryRules, visibilityMode, populationCapMax, gameMode, 全科技, _战役任务编号);
        AoeSim.GameSim sim = AoeSim.MapSetup.BuildGeneratedMatch(
            map, seed, playerCount, DefaultTicksPerTurn, matchConfig, matchCivs, 队伍,
            startingResources, startingAge);
        _grid = sim.Grid;
        _terrain = sim.Terrain;
        var session = new AoeSim.LocalSession(sim);
        _session = session;
        _accumulator = 0.0;
        ResetBatchCache();
        int[]? 录像文明 = matchCivs is { Length: > 0 } ? System.Array.ConvertAll(matchCivs, civ => (int)civ) : null;
        _录像服务.开始录制(this, map, seed, playerCount, sim, 录像文明, startingResources, startingAge);
        if (aiDifficulty >= 0)
        {
            var difficulty = (AoeSim.AiDifficulty)aiDifficulty;
            for (long team = 1; team < playerCount; team++)
            {
                session.Server.AddComputerPlayer(new AoeSim.ComputerPlayer(
                    sim, team, difficulty, map.Starts, seed));
            }
        }
        _session.Step();
        _录像服务.记录Tick(sim);
    }

    /// <summary>
    /// 从编辑器保存的地图文件开局：地图自带起始位置、资源点、建筑与单位放置，
    /// 玩家数由起始位置数量决定，玩家 0 为本地人类，其余交给电脑控制器。
    /// 成功返回 true；文件损坏或没有会话时把原因写进 <see cref="LastMapError"/>。
    /// </summary>
    public bool StartFromMap(string path, int aiDifficulty = 2, int[]? civIds = null) =>
        StartFromMap(
            path, aiDifficulty, civIds, null, -1,
            AoeSim.MapSetup.StartingWood, AoeSim.MapSetup.StartingFood,
            AoeSim.MapSetup.StartingGold, AoeSim.MapSetup.StartingStone, (int)AoeSim.TechCatalog.AgeDark);

    public bool StartFromMap(
        string path, int aiDifficulty, int[]? civIds, int[]? playerTeams, int victoryRules,
        long startingWood, long startingFood, long startingGold, long startingStone,
        int startingAge) =>
        StartFromMapWithVision(
            path, aiDifficulty, civIds, playerTeams, victoryRules,
            startingWood, startingFood, startingGold, startingStone, startingAge, 0);

    /// <summary>带「显示地图」档位的自定义地图开局入口。</summary>
    public bool StartFromMapWithVision(
        string path, int aiDifficulty, int[]? civIds, int[]? playerTeams, int victoryRules,
        long startingWood, long startingFood, long startingGold, long startingStone,
        int startingAge, int visibilityMode, int populationCapMax = (int)AoeSim.PopulationSystem.DefaultCapMax,
        int gameMode = (int)AoeSim.GameMode.Standard, bool 全科技 = false)
    {
        StopPlayback();
        AoeSim.MapData map;
        try
        {
            map = AoeSim.MapData.Load(ResolveMapPath(path));
        }
        catch (System.Exception error)
        {
            LastMapError = error.Message;
            return false;
        }
        int playerCount = System.Math.Max(1, map.Starts.Count);
        _map = map;
        _tutorialId = "";
        _战役任务编号 = "";
        _seed = map.Seed;
        _playerCount = playerCount;
        _aiDifficulty = aiDifficulty;
        _sourceMapPath = path;
        _存档服务.重置自动存档();
        long[]? matchCivs = map.HasPlayerSettings
            ? map.CivIdsForMatch(playerCount)
            : ToLongs(civIds);
        if (matchCivs is { Length: > 0 })
        {
            // 自定义地图也可能带「随机文明」选择，统一在开局前按地图种子解析。
            matchCivs = AoeSim.CivilizationCatalog.解析随机文明(matchCivs, playerCount, map.Seed);
        }
        long[]? 队伍 = ToLongs(playerTeams);
        if ((队伍 == null || 队伍.Length == 0) && map.HasPlayerSettings)
        {
            队伍 = map.开局队伍(playerCount);
        }
        _startingResources = new[] { startingWood, startingFood, startingGold, startingStone };
        _startingAge = startingAge;
        long[] startingResources = _startingResources;
        AoeSim.MatchConfig matchConfig = BuildMatchConfig(
            victoryRules, visibilityMode, populationCapMax, gameMode, 全科技);
        AoeSim.GameSim sim = AoeSim.MapSetup.BuildGeneratedMatch(
            map, map.Seed, playerCount, DefaultTicksPerTurn, matchConfig, matchCivs, 队伍,
            startingResources, startingAge);
        _grid = sim.Grid;
        _terrain = sim.Terrain;
        var session = new AoeSim.LocalSession(sim);
        _session = session;
        _accumulator = 0.0;
        ResetBatchCache();
        int[]? replayCivs = matchCivs == null ? null : System.Array.ConvertAll(
            matchCivs, civ => (int)civ);
        _录像服务.开始录制(this, map, map.Seed, playerCount, sim, replayCivs, startingResources, startingAge);
        if (aiDifficulty >= 0)
        {
            var difficulty = (AoeSim.AiDifficulty)aiDifficulty;
            for (long team = 1; team < playerCount; team++)
            {
                session.Server.AddComputerPlayer(new AoeSim.ComputerPlayer(
                    sim, team, difficulty, map.Starts, map.Seed));
            }
        }
        LastMapError = "";
        _session.Step();
        _录像服务.记录Tick(sim);
        return true;
    }

    /// <summary>预览/截图专用：把所有建筑类型按双方阵营摆成两排，验收建筑外观。</summary>
    public void StartBuildingShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(90, 18);
        var terrain = AoeSim.TerrainGrid.Flat(90, 18);
        var sim = new AoeSim.GameSim(grid, 7, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        long[] types =
        {
            AoeSim.BuildingTypes.TownCenter,
            AoeSim.BuildingTypes.House,
            AoeSim.BuildingTypes.Barracks,
            AoeSim.BuildingTypes.ArcheryRange,
            AoeSim.BuildingTypes.Stable,
            AoeSim.BuildingTypes.Blacksmith,
            AoeSim.BuildingTypes.Monastery,
            AoeSim.BuildingTypes.University,
            AoeSim.BuildingTypes.Castle,
            AoeSim.BuildingTypes.SiegeWorkshop,
            AoeSim.BuildingTypes.Market,
            AoeSim.BuildingTypes.Farm,
            AoeSim.BuildingTypes.LumberCamp,
            AoeSim.BuildingTypes.Mill,
            AoeSim.BuildingTypes.MiningCamp,
            AoeSim.BuildingTypes.Wall,
            AoeSim.BuildingTypes.Tower,
            AoeSim.BuildingTypes.火炮塔,
            AoeSim.BuildingTypes.FortifiedWall,
            AoeSim.BuildingTypes.Gate,
            AoeSim.BuildingTypes.PalisadeWall,
            AoeSim.BuildingTypes.PalisadeGate,
            AoeSim.BuildingTypes.Wonder,
        };
        int[] originsX = new int[types.Length];
        int cursorX = 0;
        for (int index = 0; index < types.Length; index++)
        {
            originsX[index] = cursorX;
            cursorX += AoeSim.BuildingTypes.SizeWidth(types[index]) + 1;
        }
        for (int team = 0; team < 2; team++)
        {
            int originY = team == 0 ? 2 : 10;
            sim.AddResource(team, AoeSim.GameSim.ResourceWood, 5000);
            sim.AddResource(team, AoeSim.GameSim.ResourceStone, 3000);
            sim.Progress(team).Age = AoeSim.TechCatalog.AgeImperial;
            sim.Progress(team).Research |=
                AoeSim.TechCatalog.ResearchBit(AoeSim.TechCatalog.TechBombardTower);
            for (int index = 0; index < types.Length; index++)
            {
                long id = sim.IssuePlaceBuilding(types[index], originsX[index], originY, team);
                if (id >= 0)
                {
                    CompleteBuilding(sim, id);
                    if (team == 1 && types[index] == AoeSim.BuildingTypes.Gate)
                    {
                        AoeSim.建筑系统.SetGateState(
                            sim.World, grid, id, AoeSim.建筑系统.GateOpen);
                    }
                }
            }
        }
        // 码头需临水，单独在一侧水面边缘摆放，避免整排平整地形上无法放置。
        for (int y = 0; y < 18; y++)
        {
            for (int x = 87; x < 90; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
            }
        }
        sim.SpawnDock(84, 2, 0);
        sim.SpawnDock(84, 10, 1);
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>预览/截图专用：本方僧侣已研究救赎，同时招降敌方修道院与兵营，展示建筑易主。</summary>
    public void StartRedemptionShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(24, 18);
        var terrain = AoeSim.TerrainGrid.Flat(24, 18);
        var sim = new AoeSim.GameSim(grid, 217, 2, 6, null, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.Progress(0).Research |= AoeSim.TechCatalog.ResearchBit(AoeSim.TechCatalog.TechRedemption);
        long barracks = sim.SpawnCompletedBuilding(9, 6, 1, AoeSim.BuildingTypes.Barracks);
        long archeryRange = sim.SpawnCompletedBuilding(15, 6, 1, AoeSim.BuildingTypes.ArcheryRange);
        long firstMonk = sim.SpawnMonk(8, 5, 0, 60, 0.09, 0, 10, 20, 2.0, 0);
        long secondMonk = sim.SpawnMonk(14, 5, 0, 60, 0.09, 0, 10, 20, 2.0, 0);
        sim.IssueConvert(firstMonk, barracks);
        sim.IssueConvert(secondMonk, archeryRange);
        for (int tick = 0; tick < 8; tick++)
        {
            sim.SimulateTick();
        }
        _accumulator = 0.0;
        ResetBatchCache();
        _session = new AoeSim.LocalSession(sim);
        _session.Step();
    }

    /// <summary>预览/截图专用：陈列全部兵种（含特殊单位与舰船）各一件，验收单位外观。</summary>
    public void StartUnitShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(32, 20);
        var terrain = new AoeSim.TerrainGrid(32, 20);
        for (int y = 0; y < 20; y++)
        {
            for (int x = 18; x < 32; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
                grid.SetBlocked(x, y, true);
            }
        }
        var sim = new AoeSim.GameSim(
            grid, 20261205, 2, 6, AoeSim.MatchConfig.Standard, terrain,
            civIds: new long[] { AoeSim.CivilizationCatalog.Longbow, AoeSim.CivilizationCatalog.Longbow });
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 80);
        sim.AddPopulationCap(1, 80);
        // 正编号兵种按每行 6 个排布，覆盖步兵、弓弩、骑兵、攻城与火药。
        for (long type = 0; type < AoeSim.UnitDefs.Count; type++)
        {
            int column = (int)(type % 6);
            int row = (int)(type / 6);
            sim.SpawnUnit(2 + column * 2, 2 + row * 3, 0, type, AoeSim.CombatStance.NoAttack);
        }
        // 特殊单位：村民、僧侣、贸易车、渔船、贸易船、战舰、喷火船、爆破船、运输船。
        sim.生成村民(2, 17, 0, 0.09, 20, 0.4);
        sim.SpawnMonk(5, 17, 0, 60, 0.08, 10, 10, 3, 4.0, 0);
        sim.SpawnTradeCart(8, 17, 0);
        sim.SpawnTransportShip(20, 2, 0);
        sim.SpawnTradeShip(20, 6, 0);
        sim.SpawnFishingShip(20, 10, 0);
        sim.SpawnWarship(20, 14, 0);
        sim.SpawnFireShip(24, 4, 0);
        sim.SpawnDemolitionShip(24, 10, 0);
        // 红方留一个单位，避免陈列页因「红方无单位」立刻判负弹出结算面板。
        sim.生成村民(16, 17, 1, 0.09, 20, 0.4);
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>贸易演示局：一条海峡两岸各一座完工码头与两艘贸易船，供截图验收海上贸易。</summary>
    public void StartTradeShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(44, 20);
        var terrain = new AoeSim.TerrainGrid(44, 20);
        for (int y = 0; y < 20; y++)
        {
            for (int x = 14; x < 28; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
                grid.SetBlocked(x, y, true);
            }
        }
        var sim = new AoeSim.GameSim(
            grid, 20261201, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        sim.AddPopulationCap(0, 20);
        long homeDock = sim.SpawnDock(11, 6, 0);
        long targetDock = sim.SpawnDock(28, 6, 1);
        sim.SpawnCompletedBuilding(4, 6, 0, AoeSim.BuildingTypes.Market);
        sim.SpawnCompletedBuilding(36, 6, 1, AoeSim.BuildingTypes.Market);
        long firstShip = sim.SpawnTradeShip(18, 8, 0);
        long secondShip = sim.SpawnTradeShip(22, 12, 0);
        if (firstShip >= 0)
        {
            sim.IssueTradeRoute(firstShip, homeDock, targetDock);
        }
        if (secondShip >= 0)
        {
            sim.IssueTradeRoute(secondShip, homeDock, targetDock);
        }
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>攻城演示局：投石车对敌军队列下达攻击地面，命中后展示范围溅射与友军误伤。</summary>
    public void StartSiegeShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = AoeSim.TerrainGrid.Flat(40, 24);
        var sim = new AoeSim.GameSim(
            grid, 20261202, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        long mangonel = sim.SpawnUnit(
            10, 12, 0, AoeSim.UnitDefs.Mangonel, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(15, 11, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(16, 11, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(15, 12, 1, AoeSim.UnitDefs.Archer, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(15, 13, 1, AoeSim.UnitDefs.Spearman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(16, 12, 0, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        if (mangonel >= 0)
        {
            sim.IssueAttackGround(mangonel, 15, 11);
        }
        for (int tick = 0; tick < 10; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>
    /// 动物驱使演示局：村民把羊赶回城镇中心并自动采集，另一侧村民诱捕野猪、野猪追击而来。
    /// 供截图验收驱赶羊群与诱捕野猪。
    /// </summary>
    public void StartAnimalControlShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(30, 20);
        var terrain = AoeSim.TerrainGrid.Flat(30, 20);
        var sim = new AoeSim.GameSim(
            grid, 20261204, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 20);
        sim.SpawnCompletedBuilding(8, 9, 0, AoeSim.BuildingTypes.TownCenter);
        sim.SpawnCompletedBuilding(13, 13, 0, AoeSim.BuildingTypes.Tower);
        long sheepVillager = sim.生成村民(17, 10, 0, 0.3, 10, 1.0);
        long sheep = sim.SpawnHuntingAnimal(21, 10, AoeSim.AnimalSpecies.Sheep);
        long deerVillager = sim.生成村民(20, 13, 0, 0.3, 10, 1.0);
        long deer = sim.SpawnHuntingAnimal(23, 13, AoeSim.AnimalSpecies.Deer);
        long boarVillager = sim.生成村民(17, 16, 0, 0.3, 10, 1.0);
        long boar = sim.SpawnHuntingAnimal(21, 16, AoeSim.AnimalSpecies.Boar);
        sim.IssueDrive(sheepVillager, sheep, -1, -1);
        sim.IssueDrive(deerVillager, deer, -1, -1);
        sim.IssueDrive(boarVillager, boar, -1, -1);
        for (int tick = 0; tick < 14; tick++)
        {
            sim.SimulateTick();
        }
        // 截图取景：把已驱赶的羊与已诱来的野猪摆到城镇中心与箭塔旁，突出到位后的状态。
        sim.World.SetValue(sheep, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(13), AoeSim.Fixed.Half));
        sim.World.SetValue(sheep, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(10), AoeSim.Fixed.Half));
        sim.World.SetValue(sheepVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(14), AoeSim.Fixed.Half));
        sim.World.SetValue(sheepVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(10), AoeSim.Fixed.Half));
        sim.World.SetValue(deer, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(17), AoeSim.Fixed.Half));
        sim.World.SetValue(deer, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(13), AoeSim.Fixed.Half));
        sim.World.SetValue(deerVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(16), AoeSim.Fixed.Half));
        sim.World.SetValue(deerVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(13), AoeSim.Fixed.Half));
        sim.World.SetValue(boar, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(14), AoeSim.Fixed.Half));
        sim.World.SetValue(boar, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(16), AoeSim.Fixed.Half));
        sim.World.SetValue(boarVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.X, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(15), AoeSim.Fixed.Half));
        sim.World.SetValue(boarVillager, AoeSim.SimComponents.Position, AoeSim.SimComponents.Y, AoeSim.Fixed.Add(AoeSim.Fixed.FromInt(16), AoeSim.Fixed.Half));
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>
    /// 狼群演示局：一小片城镇中心旁，狼群主动扑向采集中的村民，供截图验收敌对野兽的主动袭击。
    /// 演示村民补上生命值，让狼群能真正造成伤害并显示血条。
    /// </summary>
    public void StartWolfPackShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(30, 20);
        var terrain = AoeSim.TerrainGrid.Flat(30, 20);
        var sim = new AoeSim.GameSim(
            grid, 20261205, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 20);
        sim.SpawnCompletedBuilding(6, 8, 0, AoeSim.BuildingTypes.TownCenter);
        long villager = sim.生成村民(16, 10, 0, 0.3, 10, 1.0);
        sim.World.Attach(villager, AoeSim.SimComponents.Health);
        sim.World.SetValue(villager, AoeSim.SimComponents.Health, AoeSim.SimComponents.Hp, 25);
        sim.World.SetValue(villager, AoeSim.SimComponents.Health, AoeSim.SimComponents.MaxHp, 25);
        sim.SpawnHuntingAnimal(21, 10, AoeSim.AnimalSpecies.Wolf);
        sim.SpawnHuntingAnimal(22, 12, AoeSim.AnimalSpecies.Wolf);
        sim.SpawnHuntingAnimal(20, 14, AoeSim.AnimalSpecies.Wolf);
        for (int tick = 0; tick < 34; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>
    /// 海战演示局：一侧完工码头，水面摆开战舰 / 喷火船 / 爆破船三系舰种与敌方舰队，
    /// 供截图验收多舰种与海战克制。
    /// </summary>
    public void StartFleetShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = new AoeSim.TerrainGrid(40, 24);
        for (int y = 0; y < 24; y++)
        {
            for (int x = 8; x < 40; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
                grid.SetBlocked(x, y, true);
            }
        }
        var sim = new AoeSim.GameSim(
            grid, 20261203, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        sim.SpawnDock(5, 11, 0);
        sim.SpawnWarship(11, 12, 0);
        sim.SpawnFireShip(12, 10, 0);
        sim.SpawnDemolitionShip(14, 14, 0);
        // 海军升级线：分别展示基础、中间与顶级舰船同屏。
        AoeSim.PlayerProgress progress = sim.Progress(0);
        progress.Research |= AoeSim.TechCatalog.ResearchBit(AoeSim.TechCatalog.TechNavalHullUpgrade1);
        sim.SpawnWarship(17, 13, 0);
        sim.SpawnFireShip(18, 11, 0);
        sim.SpawnDemolitionShip(19, 15, 0);
        progress.Research |= AoeSim.TechCatalog.ResearchBit(AoeSim.TechCatalog.TechNavalHullUpgrade2);
        sim.SpawnWarship(21, 9, 0);
        sim.SpawnDemolitionShip(22, 14, 0);
        sim.SpawnWarship(26, 10, 1);
        sim.SpawnWarship(27, 14, 1);
        sim.SpawnFireShip(29, 12, 1);
        for (int tick = 0; tick < 12; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>捕鱼陷阱演示局：岸边码头、水面上两张已完工渔网与正在采集的渔船，供截图验收。</summary>
    public void StartFishTrapShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = new AoeSim.TerrainGrid(40, 24);
        for (int y = 0; y < 24; y++)
        {
            for (int x = 8; x < 40; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
                grid.SetBlocked(x, y, true);
            }
        }
        var sim = new AoeSim.GameSim(
            grid, 20261204, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        sim.AddPopulationCap(0, 20);
        long dock = sim.SpawnDock(5, 11, 0);
        long firstTrap = sim.SpawnCompletedBuilding(12, 10, 0, AoeSim.BuildingTypes.FishTrap);
        long secondTrap = sim.SpawnCompletedBuilding(15, 13, 0, AoeSim.BuildingTypes.FishTrap);
        long firstShip = sim.SpawnFishingShip(11, 12, 0);
        long secondShip = sim.SpawnFishingShip(14, 11, 0);
        if (firstTrap >= 0 && firstShip >= 0)
        {
            sim.IssueGather(firstShip, firstTrap, dock);
        }
        if (secondTrap >= 0 && secondShip >= 0)
        {
            sim.IssueGather(secondShip, secondTrap, dock);
        }
        // 红方留一艘船，避免演示局因红方无单位立刻判负。
        sim.SpawnWarship(30, 4, 1);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>哨站与破坏者演示局：黑暗时代哨站联网预警，城堡前摆出待命破坏者与敌方目标建筑。</summary>
    public void StartOutpostPetardShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = new AoeSim.TerrainGrid(40, 24);
        var sim = new AoeSim.GameSim(
            grid, 20261206, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        sim.Progress(0).Age = AoeSim.TechCatalog.AgeCastle;
        sim.SpawnCompletedBuilding(4, 3, 0, AoeSim.BuildingTypes.Outpost);
        sim.SpawnCompletedBuilding(8, 3, 0, AoeSim.BuildingTypes.Outpost);
        sim.SpawnCompletedBuilding(12, 3, 0, AoeSim.BuildingTypes.Outpost);
        sim.SpawnCompletedBuilding(5, 8, 0, AoeSim.BuildingTypes.Castle);
        sim.SpawnCompletedBuilding(24, 4, 1, AoeSim.BuildingTypes.Barracks);
        sim.SpawnCompletedBuilding(26, 12, 1, AoeSim.BuildingTypes.House);
        sim.SpawnUnit(13, 12, 0, AoeSim.UnitDefs.Petard, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(15, 12, 0, AoeSim.UnitDefs.Petard, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(17, 12, 0, AoeSim.UnitDefs.Petard, AoeSim.CombatStance.NoAttack);
        sim.生成村民(20, 4, 0, 0.09, 20, 0.4);
        sim.生成村民(34, 20, 1, 0.09, 20, 0.4);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>火药演示局：已研发化学，陆地摆放火枪手与火炮、水面摆放炮船，供截图验收。</summary>
    public void StartGunpowderShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 20);
        var terrain = new AoeSim.TerrainGrid(40, 20);
        for (int y = 0; y < 20; y++)
        {
            for (int x = 28; x < 40; x++)
            {
                terrain.Set(x, y, AoeSim.TerrainGrid.TypeWater, 0);
                grid.SetBlocked(x, y, true);
            }
        }
        var sim = new AoeSim.GameSim(
            grid, 20261203, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 5000);
        }
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        AoeSim.PlayerProgress progress = sim.Progress(0);
        progress.Age = AoeSim.TechCatalog.AgeImperial;
        progress.Research |= AoeSim.TechCatalog.ResearchBit(AoeSim.TechCatalog.TechChemistry);
        sim.SpawnCompletedBuilding(4, 4, 0, AoeSim.BuildingTypes.ArcheryRange);
        sim.SpawnCompletedBuilding(9, 4, 0, AoeSim.BuildingTypes.SiegeWorkshop);
        sim.SpawnCompletedBuilding(14, 4, 0, AoeSim.BuildingTypes.University);
        sim.SpawnDock(25, 6, 0);
        sim.SpawnUnit(19, 9, 0, AoeSim.UnitDefs.HandCannoneer, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(22, 9, 0, AoeSim.UnitDefs.BombardCannon, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(32, 9, 0, AoeSim.UnitDefs.CannonGalleon, AoeSim.CombatStance.NoAttack);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>弩炮演示局：攻城武器工厂旁陈列弩炮与重型弩炮，对阵密集步兵，供截图验收。</summary>
    public void StartScorpionShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = AoeSim.TerrainGrid.Flat(40, 24);
        var sim = new AoeSim.GameSim(
            grid, 20261204, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        sim.SpawnCompletedBuilding(6, 4, 0, AoeSim.BuildingTypes.SiegeWorkshop);
        sim.SpawnUnit(10, 12, 0, AoeSim.UnitDefs.Scorpion, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(12, 14, 0, AoeSim.UnitDefs.Scorpion, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(14, 12, 0, AoeSim.UnitDefs.HeavyScorpion, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(16, 14, 0, AoeSim.UnitDefs.HeavyScorpion, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(18, 11, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(18, 13, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(19, 12, 1, AoeSim.UnitDefs.Spearman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(19, 14, 1, AoeSim.UnitDefs.Spearman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(20, 11, 1, AoeSim.UnitDefs.Archer, AoeSim.CombatStance.NoAttack);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>骑射手演示局：靶场旁陈列骑射手与重装骑射手，对阵步兵与散兵，供截图验收。</summary>
    public void StartCavalryArcherShowcase()
    {
        StopPlayback();
        _map = null;
        var grid = new AoeSim.NavGrid(40, 24);
        var terrain = AoeSim.TerrainGrid.Flat(40, 24);
        var sim = new AoeSim.GameSim(
            grid, 20261205, 2, 6, AoeSim.MatchConfig.Standard, terrain);
        _grid = grid;
        _terrain = terrain;
        sim.AddPopulationCap(0, 40);
        sim.AddPopulationCap(1, 40);
        sim.SpawnCompletedBuilding(6, 4, 0, AoeSim.BuildingTypes.ArcheryRange);
        sim.SpawnUnit(10, 12, 0, AoeSim.UnitDefs.CavalryArcher, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(12, 14, 0, AoeSim.UnitDefs.CavalryArcher, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(14, 12, 0, AoeSim.UnitDefs.HeavyCavalryArcher, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(16, 14, 0, AoeSim.UnitDefs.HeavyCavalryArcher, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(18, 11, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(18, 13, 1, AoeSim.UnitDefs.Spearman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(19, 12, 1, AoeSim.UnitDefs.Swordsman, AoeSim.CombatStance.NoAttack);
        sim.SpawnUnit(19, 14, 1, AoeSim.UnitDefs.Skirmisher, AoeSim.CombatStance.NoAttack);
        for (int tick = 0; tick < 6; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>生产队列演示局：一座完工兵营带排队单位，供截图与目视验证。</summary>
    public void StartProductionDemo()
    {
        StopPlayback();
        _map = null;
        AoeSim.GameSim sim = new AoeSim.GameSim(
            AoeSim.DemoScenario.BuildGrid(),
            20261127,
            2,
            6,
            null,
            AoeSim.DemoScenario.BuildTerrain());
        _grid = sim.Grid;
        _terrain = sim.Terrain;
        for (long kind = 0; kind < 4; kind++)
        {
            sim.AddResource(0, kind, 2000);
        }
        sim.AddPopulationCap(0, 40);
        long barracks = sim.SpawnCompletedBuilding(
            12, 12, 0, AoeSim.BuildingTypes.Barracks);
        long archeryRange = sim.SpawnCompletedBuilding(
            16, 12, 0, AoeSim.BuildingTypes.ArcheryRange);
        long stable = sim.SpawnCompletedBuilding(
            20, 12, 0, AoeSim.BuildingTypes.Stable);
        sim.IssueSetRally(barracks, 18, 16, -1);
        sim.Train(barracks, AoeSim.UnitDefs.Spearman);
        sim.Train(barracks, AoeSim.UnitDefs.Swordsman);
        sim.Train(archeryRange, AoeSim.UnitDefs.Archer);
        sim.Train(stable, AoeSim.UnitDefs.Knight);
        sim.SetRepeatProduction(barracks, true);
        for (int tick = 0; tick < 8; tick++)
        {
            sim.SimulateTick();
        }
        _session = new AoeSim.LocalSession(sim);
        _accumulator = 0.0;
        ResetBatchCache();
        _session.Step();
    }

    /// <summary>记录每位玩家所选配色下标，供重开时按原设置恢复；仅供表现层使用。</summary>
    public void 设置玩家颜色(int[] 颜色)
    {
        _玩家颜色 = 颜色 ?? System.Array.Empty<int>();
    }

    /// <summary>
    /// 当前本地对局的开局参数快照，供暂停菜单「重新开始」以相同设置重开新对局。
    /// 只读，不改变任何模拟状态；联机/录像对局返回空字典，表现层据此禁用重开。
    /// </summary>
    public Godot.Collections.Dictionary RestartConfig
    {
        get
        {
            if (_联机会话.已连接 || _录像服务.是否回放 || _session == null)
            {
                return new Godot.Collections.Dictionary();
            }
            var civIds = new int[_playerCount];
            for (long team = 0; team < _playerCount; team++)
            {
                civIds[team] = (int)_session.Server.Sim.Civ(team);
            }
            return new Godot.Collections.Dictionary
            {
                { "seed", _seed },
                { "player_count", _playerCount },
                { "map_type", (int)_mapType },
                { "map_path", _sourceMapPath },
                { "tutorial_id", _tutorialId },
                { "campaign_mission", 战役任务编号 },
                { "ai_difficulty", _aiDifficulty },
                { "civ_ids", civIds },
                { "玩家颜色", _玩家颜色 },
                { "map_width", _terrain?.Width ?? AoeSim.ArabiaMapGenerator.DefaultWidth },
                { "map_height", _terrain?.Height ?? AoeSim.ArabiaMapGenerator.DefaultHeight },
                { "player_teams", _session.Server.Sim.Teams.Snapshot() },
                {
                    "victory_rules",
                    (int)(_session.Server.Sim.Match?.Config.Rules ?? AoeSim.MatchConfig.Standard.Rules)
                },
                { "starting_wood", _startingResources[0] },
                { "starting_food", _startingResources[1] },
                { "starting_gold", _startingResources[2] },
                { "starting_stone", _startingResources[3] },
                { "starting_age", _startingAge },
                {
                    "visibility",
                    (int)(_session.Server.Sim.Match?.Config.Visibility ?? AoeSim.VisionMode.Normal)
                },
                {
                    "population_cap",
                    _session.Server.Sim.Match?.Config.PopulationCapMax
                        ?? AoeSim.PopulationSystem.DefaultCapMax
                },
                {
                    "game_mode",
                    (int)(_session.Server.Sim.Match?.Config.Mode ?? AoeSim.GameMode.Standard)
                },
                { "all_techs", _session.Server.Sim.Match?.Config.全科技 ?? false },
            };
        }
    }
}
