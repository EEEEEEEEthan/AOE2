using Godot;

namespace AOE2Framework;

/// <summary>查询职责：对局状态、文明/科技、玩家面板、建造/训练选项与地形视野等只读数据。</summary>
public partial class GameBridge
{
    public long ClientTick() => ClientState?.Tick ?? -1;

    public long MatchPhase() => ClientState?.Latest?.Phase ?? -1;

    public long MatchWinnerTeam() => ClientState?.Latest?.WinnerTeam ?? -1;

    public long MatchReason() => ClientState?.Latest?.Reason ?? AoeSim.VictoryReason.None;

    public long MatchEndTick() => ClientState?.Latest?.EndTick ?? -1;

    public bool MatchEnded() => MatchPhase() == AoeSim.MatchState.PhaseEnded;

    public int CivilizationCount => (int)AoeSim.CivilizationCatalog.Count;

    /// <summary>玩家可选文明数量（不含内部通用基础文明），供界面与回归断言使用。</summary>
    public int 可选文明数量 => (int)AoeSim.CivilizationCatalog.可选文明数量;

    public int TechCount => (int)AoeSim.TechCatalog.TechCount;

    public string CivilizationName(long civ) => AoeSim.CivilizationCatalog.Name(civ);

    /// <summary>玩家可选文明列表（id 与名称），大厅、对局设置、科技树下拉统一读取。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 可选文明列表() =>
        GameQueries.可选文明列表();

    /// <summary>该科技是否全局禁用（保留编号占位但不展示、不可研究），供界面与自测过滤。</summary>
    public bool 科技是否全局禁用(long techId) => AoeSim.TechCatalog.是否全局禁用(techId);

    /// <summary>当前本地对局中某玩家实际生效的文明 id；无会话时返回 -1。</summary>
    public long PlayerCivilization(long team) => _session?.Server.Sim.Civ(team) ?? -1;

    /// <summary>本方自动重播开关；联机读自身快照，本地读权威模拟，供 HUD 按钮显示当前状态。</summary>
    public bool AutoReseedEnabled()
    {
        if (_联机会话.已连接)
        {
            AoeSim.PlayerSnapshot? player = MyPlayerSnapshot();
            return player != null && player.Value.AutoReseed != 0;
        }
        return _session != null && _session.Server.Sim.PlayerAutoReseed(MyTeam);
    }

    /// <summary>本方是否已研究救赎：决定僧侣能否把敌方建筑作为招降目标。</summary>
    public bool CanConvertBuildings() =>
        _session?.Server.Sim.IsResearched(MyTeam, AoeSim.TechCatalog.TechRedemption) ?? false;

    /// <summary>本方是否已研究赎罪：决定僧侣能否把敌方僧侣作为招降目标。</summary>
    public bool 可招降僧侣() =>
        _session?.Server.Sim.IsResearched(MyTeam, AoeSim.TechCatalog.TechAtonement) ?? false;

    /// <summary>本局是否开启全科技；本地读权威配置，联机读快照携带的开关。</summary>
    public bool 全科技 =>
        _session?.Server.Sim.Match?.Config.全科技 ?? ClientState?.Latest?.全科技 ?? false;

    /// <summary>本地席位文明：本地读权威模拟，联机读大厅席位资料。</summary>
    private long 当前玩家文明编号()
    {
        if (_session != null)
        {
            return _session.Server.Sim.Civ(MyTeam);
        }
        long[] 文明编号列表 = 展示用玩家文明();
        return MyTeam >= 0 && MyTeam < 文明编号列表.Length
            ? 文明编号列表[MyTeam]
            : AoeSim.CivilizationCatalog.Generic;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> TechTree(long civ) =>
        GameQueries.TechTree(civ, 全科技);

    /// <summary>文明百科只读数据：名称、独特单位、文明加成与禁用/独特科技，供场外历史页浏览。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> Civilizations() =>
        GameQueries.Civilizations();

    public Godot.Collections.Array<Godot.Collections.Dictionary> PlayerStates() =>
        GameQueries.PlayerStates(ClientState?.Latest, 展示用玩家名(), 展示用玩家文明());

    /// <summary>
    /// 玩家到联盟队伍的只读映射：下标为玩家 id，值为队伍 id，取自模拟层 TeamAlliance。
    /// 表现层据此区分己方/盟友/敌人；无快照时返回空数组。
    /// </summary>
    public Godot.Collections.Array<long> PlayerTeams()
    {
        var result = new Godot.Collections.Array<long>();
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return result;
        }
        foreach (long team in frame.PlayerTeams)
        {
            result.Add(team);
        }
        return result;
    }

    /// <summary>玩家对玩家的外交关系矩阵（行优先），取自快照；无快照时返回空数组。</summary>
    public Godot.Collections.Array<long> PlayerRelations()
    {
        var result = new Godot.Collections.Array<long>();
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return result;
        }
        foreach (long relation in frame.PlayerRelations)
        {
            result.Add(relation);
        }
        return result;
    }

    /// <summary>取两名玩家的外交关系值；快照缺失或越界返回 -1。</summary>
    public long PlayerRelation(long first, long second)
    {
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null || first < 0 || second < 0)
        {
            return -1;
        }
        long count = frame.PlayerTeams.Length;
        long index = first * count + second;
        if (index < 0 || index >= frame.PlayerRelations.Length)
        {
            return -1;
        }
        return frame.PlayerRelations[index];
    }

    /// <summary>本局胜利规则与阈值，供目标面板展示胜利条件与实时进度。</summary>
    public Godot.Collections.Dictionary MatchRules() => GameQueries.MatchRules(ClientState?.Latest);

    /// <summary>分数曲线：由服务器按固定间隔采样，随快照下发；每项为 {tick, scores:[逐队总分]}。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> ScoreTimeline() =>
        GameQueries.ScoreTimeline(ClientState?.Latest);

    public Godot.Collections.Array<Godot.Collections.Dictionary> BuildingOptions() =>
        GameQueries.BuildingOptions();

    public Godot.Collections.Array<Godot.Collections.Dictionary> UnitOptions() =>
        GameQueries.UnitOptions();

    /// <summary>建筑生产队列上限，与内核 <see cref="AoeSim.UnitCatalog.QueueDepth"/> 保持同源，供批量训练裁剪。</summary>
    public long ProductionQueueCapacity => AoeSim.UnitCatalog.QueueDepth;

    /// <summary>
    /// 选中某类建筑时可训练的单位列表：与模拟层 <see cref="AoeSim.UnitCatalog.建筑可训练单位"/>
    /// 同源，附带名称与造价，供表现层动态生成训练按钮。联机时按本地席位的文明过滤独特单位。
    /// </summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> TrainableUnits(long buildingType) =>
        GameQueries.TrainableUnits(
            buildingType,
            当前玩家文明编号(),
            _session?.Server.Sim.PlayerResearch(MyTeam) ?? AoeSim.研究位图.空);

    /// <summary>
    /// 选中某类建筑时可研究的科技列表：与模拟层 RequiredBuilding 同源，附带名称、描述、时代与造价，
    /// 供表现层动态生成研究按钮。联机时按本地席位的文明过滤。
    /// </summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> ResearchableTechs(long buildingType) =>
        GameQueries.ResearchableTechs(buildingType, 当前玩家文明编号(), 全科技);

    public string UnitName(long unitType) => AoeSim.UnitDefs.DisplayName(unitType);

    public string BuildingName(long buildingType) => AoeSim.BuildingTypes.DisplayName(buildingType);

    /// <summary>按科技编号取显示名，供 HUD 显示进行中研究而不必先枚举可研究列表。</summary>
    public string TechName(long techId) => AoeSim.TechCatalog.TechName(techId);

    /// <summary>塔的固定建筑类型编号，表现层据此为选中塔显示等级名。</summary>
    public long BuildingTowerType => AoeSim.BuildingTypes.Tower;

    /// <summary>按塔等级取显示名：箭塔 / 警戒塔 / 大型箭塔 / 要塞。</summary>
    public string TowerName(long towerLevel) => AoeSim.BuildingTypes.TowerDisplayName(towerLevel);

    /// <summary>单位对各护甲类的非零克制附加伤害，供选择面板与悬停提示按「对 X +N」展示。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> 单位克制附加伤害(long unitType) =>
        GameQueries.单位克制附加伤害(unitType);

    public int BuildingWidth(long buildingType) => AoeSim.BuildingTypes.SizeWidth(buildingType);

    public int BuildingHeight(long buildingType) => AoeSim.BuildingTypes.SizeHeight(buildingType);

    // ── 表现层只读目录 ───────────────────────────────────────────────
    // GDScript 不再手抄实体种类、建筑状态、城门状态与建筑/单位编号；全部经此读取。
    // 模型路径也收在这里：建筑类型与 .vox 约定只有 C# 这一份来源。

    public long KindUnit => AoeSim.EntityKind.Unit;
    public long KindVillager => AoeSim.EntityKind.Villager;
    public long KindResourceNode => AoeSim.EntityKind.ResourceNode;
    public long KindDropSite => AoeSim.EntityKind.DropSite;
    public long KindMonk => AoeSim.EntityKind.Monk;
    public long KindRelic => AoeSim.EntityKind.Relic;
    public long KindRelicSlot => AoeSim.EntityKind.RelicSlot;
    public long KindBuilding => AoeSim.EntityKind.Building;
    public long KindTradeCart => AoeSim.EntityKind.TradeCart;
    public long KindHuntingAnimal => AoeSim.EntityKind.HuntingAnimal;
    public long KindTransportShip => AoeSim.EntityKind.TransportShip;
    public long KindTradeShip => AoeSim.EntityKind.TradeShip;

    public long BuildingStateFoundation => AoeSim.建筑系统.StateFoundation;
    public long BuildingStateComplete => AoeSim.建筑系统.StateComplete;
    public long BuildingStateRuins => AoeSim.建筑系统.StateRuins;

    public long GateStateClosed => AoeSim.建筑系统.GateClosed;
    public long GateStateOpen => AoeSim.建筑系统.GateOpen;
    public long GateStateLocked => AoeSim.建筑系统.GateLocked;

    public long BuildingTypeTownCenter => AoeSim.BuildingTypes.TownCenter;
    public long BuildingTypeMarket => AoeSim.BuildingTypes.Market;
    public long BuildingTypeDock => AoeSim.BuildingTypes.Dock;
    public long BuildingTypeGate => AoeSim.BuildingTypes.Gate;
    public long BuildingTypePalisadeGate => AoeSim.BuildingTypes.PalisadeGate;

    /// <summary>表现层城门判定：石制城门与木栅栏城门共用开关/锁定交互。</summary>
    public bool BuildingTypeIsGate(long buildingType) =>
        AoeSim.BuildingTypes.IsGate(buildingType);
    public long BuildingTypeMonastery => AoeSim.BuildingTypes.Monastery;
    public long BuildingTypeFishTrap => AoeSim.BuildingTypes.FishTrap;
    public long BuildingTypeOutpost => AoeSim.BuildingTypes.Outpost;
    public long BuildingTypeCastle => AoeSim.BuildingTypes.Castle;
    public long BuildingTypeFarm => AoeSim.BuildingTypes.Farm;

    /// <summary>空田重播的木材花费，与模拟层同源，供命令卡显示消耗与置灰判断。</summary>
    public long FarmReseedCost => AoeSim.BuildingTypes.FarmReseedCost;

    public long UnitTypeMangonel => AoeSim.UnitDefs.Mangonel;
    public long UnitTypeTrebuchet => AoeSim.UnitDefs.Trebuchet;
    public long UnitTypeFishingShip => AoeSim.UnitDefs.FishingShip;
    public long UnitTypePetard => AoeSim.UnitDefs.Petard;

    /// <summary>表现层修理目标判定：攻城器械与船只可修，普通步弓骑交由僧侣治疗。</summary>
    public bool UnitRepairable(long unitType) => AoeSim.UnitDefs.IsRepairableUnitType(unitType);

    /// <summary>实体种类默认模型；具体定义见 PresentationCatalog。</summary>
    public string KindModelPath(long kind) => PresentationCatalog.KindModelPath(kind);

    /// <summary>城门打开时的专属模型；按城门类型区分，木栅栏门不套用石制外观。</summary>
    public string GateOpenModelPath(long buildingType) =>
        PresentationCatalog.GateOpenModelPath(buildingType);

    /// <summary>建筑类型对应的完工模型路径；未建模返回空串，由表现层走带建筑名的统一占位。</summary>
    public string BuildingModelPath(long buildingType) =>
        PresentationCatalog.BuildingModelPath(buildingType);

    /// <summary>建筑是否有专属模型；无模型时表现层用带类型名的占位块，而不是灰方块。</summary>
    public bool HasBuildingModel(long buildingType) =>
        PresentationCatalog.HasBuildingModel(buildingType);

    /// <summary>已知建筑类型上界，供表现层遍历校验占位覆盖。</summary>
    public long BuildingTypeMaxKnown => AoeSim.BuildingTypes.MaxKnown;

    /// <summary>军事建筑分类：小地图定位按钮只读此判定，不手抄类型编号。</summary>
    public bool BuildingIsMilitary(long buildingType) =>
        AoeSim.BuildingTypes.IsMilitary(buildingType);

    /// <summary>经济建筑分类：小地图经济视图高亮时只读此判定。</summary>
    public bool BuildingIsEconomic(long buildingType) =>
        AoeSim.BuildingTypes.IsEconomic(buildingType);

    /// <summary>
    /// 选中僧侣当前是否携带圣物，供「存放圣物」按钮置灰。
    /// 本地对局读权威世界；联机瘦客户端没有该查询能力，返回 true 交由模拟层裁决。
    /// </summary>
    public bool MonkCarriesRelic(long monk)
    {
        if (_联机会话.已连接)
        {
            return true;
        }
        if (_session == null)
        {
            return false;
        }
        return AoeSim.MonkSystem.CarriedRelic(_session.Server.Sim.World, monk) >= 0;
    }

    /// <summary>单位类型总数，供表现层遍历名字。</summary>
    public long UnitTypeCount => AoeSim.UnitDefs.Count;

    /// <summary>兵种对应的专属模型路径；具体定义见 PresentationCatalog。</summary>
    public string UnitModelPath(long unitType) => PresentationCatalog.UnitModelPath(unitType);

    /// <summary>兵种是否有专属模型，供表现层回退判断与测试遍历。</summary>
    public bool HasUnitModel(long unitType) => PresentationCatalog.HasUnitModel(unitType);

    /// <summary>野生动物物种对应的专属模型路径；具体定义见 PresentationCatalog。</summary>
    public string AnimalModelPath(long species) => PresentationCatalog.AnimalModelPath(species);

    /// <summary>物种是否有专属模型，供表现层回退判断与测试遍历。</summary>
    public bool HasAnimalModel(long species) => PresentationCatalog.HasAnimalModel(species);

    /// <summary>已知野生物种编号上界，供表现层遍历校验模型覆盖。</summary>
    public long AnimalSpeciesMaxKnown => PresentationCatalog.AnimalSpeciesMaxKnown;

    /// <summary>该兵种在当前本地席位是否已解锁（火药兵种需研发化学）。</summary>
    public bool UnitUnlocked(long unitType) =>
        _session is not null
        && AoeSim.UnitCatalog.IsUnlocked(_session.Server.Sim, MyTeam, unitType);

    public long ServerChecksum() => _session?.Server.Checksum() ?? -1;

    public long AcceptedCommands => _session?.Server.AcceptedCommands ?? 0;

    public long RejectedCommands => _session?.Server.RejectedCommands ?? 0;

    public int GridWidth => _grid?.Width ?? 0;

    public int GridHeight => _grid?.Height ?? 0;

    public int VisionWidth => (int)(ClientState?.Latest?.VisionWidth ?? 0);

    public int VisionHeight => (int)(ClientState?.Latest?.VisionHeight ?? 0);

    public byte[] VisionStates()
    {
        AoeSim.SnapshotFrame? frame = ClientState?.Latest;
        if (frame == null)
        {
            return System.Array.Empty<byte>();
        }
        return frame.VisionStates;
    }

    /// <summary>当前视野版本标识：视野未变化时保持不变，表现层据此跳过位图拷贝与全图扫描。</summary>
    public long VisionVersion
    {
        get
        {
            AoeSim.SnapshotFrame? frame = ClientState?.Latest;
            return frame != null && frame.HasVision ? frame.VisionVersion : -1;
        }
    }

    public int[] GridBlocked()
    {
        if (_grid == null)
        {
            return System.Array.Empty<int>();
        }
        var blocked = new int[_grid.Blocked.Length];
        for (int index = 0; index < _grid.Blocked.Length; index++)
        {
            blocked[index] = _grid.Blocked[index];
        }
        return blocked;
    }

    public int TerrainWidth => _terrain?.Width ?? 0;

    public int TerrainHeight => _terrain?.Height ?? 0;

    public int[] TerrainTypes()
    {
        if (_terrain == null)
        {
            return System.Array.Empty<int>();
        }
        var types = new int[_terrain.Types.Length];
        for (int index = 0; index < types.Length; index++)
        {
            types[index] = _terrain.Types[index];
        }
        return types;
    }

    public int[] TerrainHeights()
    {
        if (_terrain == null)
        {
            return System.Array.Empty<int>();
        }
        var heights = new int[_terrain.Types.Length];
        for (int index = 0; index < heights.Length; index++)
        {
            heights[index] = _terrain.HeightAt(index % _terrain.Width, index / _terrain.Width);
        }
        return heights;
    }

    public int[] TerrainVertexHeights()
    {
        if (_terrain == null)
        {
            return System.Array.Empty<int>();
        }
        var heights = new int[_terrain.VertexHeights.Length];
        for (int index = 0; index < heights.Length; index++)
        {
            heights[index] = _terrain.VertexHeights[index];
        }
        return heights;
    }

    public int TerrainLayerAt(int tileX, int tileY)
    {
        if (_terrain == null)
        {
            return 0;
        }
        return _terrain.HeightAt(tileX, tileY);
    }

    public string DemoMapJson() => AoeSim.DemoScenario.BuildMap().ToJson();

    public string GeneratedMapJson(
        long seed = 20261127, int playerCount = 2, AoeSim.MapType mapType = AoeSim.MapType.Arabia) =>
        AoeSim.MapGenerator.Generate(mapType, seed, playerCount).ToJson();

    /// <summary>预览/截图专用：把观察方视野整张揭示后推一帧快照，便于一次看到完整地图。</summary>
    public void RevealAllVision()
    {
        if (_联机会话.已连接 || _session == null || _grid == null)
        {
            return;
        }
        AoeSim.VisionGrid? vision = _session.Server.Sim.VisionFor(_session.Server.ViewTeam);
        if (vision == null)
        {
            return;
        }
        vision.RevealCircle(
            AoeSim.Fixed.FromInt(_grid.Width / 2),
            AoeSim.Fixed.FromInt(_grid.Height / 2),
            AoeSim.Fixed.FromInt(System.Math.Max(_grid.Width, _grid.Height) * 2));
        _session.Step();
    }
}
