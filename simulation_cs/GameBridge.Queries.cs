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

    public int TechCount => (int)AoeSim.TechCatalog.TechCount;

    public string CivilizationName(long civ) => AoeSim.CivilizationCatalog.Name(civ);

    /// <summary>当前本地对局中某玩家实际生效的文明 id；无会话时返回 -1。</summary>
    public long PlayerCivilization(long team) => _session?.Server.Sim.Civ(team) ?? -1;

    public Godot.Collections.Array<Godot.Collections.Dictionary> TechTree(long civ) =>
        GameQueries.TechTree(civ);

    public Godot.Collections.Array<Godot.Collections.Dictionary> PlayerStates() =>
        GameQueries.PlayerStates(ClientState?.Latest);

    /// <summary>本局胜利规则与阈值，供目标面板展示胜利条件与实时进度。</summary>
    public Godot.Collections.Dictionary MatchRules() => GameQueries.MatchRules(ClientState?.Latest);

    /// <summary>分数曲线：由服务器按固定间隔采样，随快照下发；每项为 {tick, scores:[逐队总分]}。</summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> ScoreTimeline() =>
        GameQueries.ScoreTimeline(ClientState?.Latest);

    public Godot.Collections.Array<Godot.Collections.Dictionary> BuildingOptions() =>
        GameQueries.BuildingOptions();

    public Godot.Collections.Array<Godot.Collections.Dictionary> UnitOptions() =>
        GameQueries.UnitOptions();

    /// <summary>
    /// 选中某类建筑时可训练的单位列表：与模拟层 <see cref="AoeSim.UnitCatalog.UnitsForBuilding"/>
    /// 同源，附带名称与造价，供表现层动态生成训练按钮。联机时按本地席位的文明过滤独特单位。
    /// </summary>
    public Godot.Collections.Array<Godot.Collections.Dictionary> TrainableUnits(long buildingType) =>
        GameQueries.TrainableUnits(
            buildingType, _session?.Server.Sim.Civ(MyTeam) ?? AoeSim.CivilizationCatalog.Generic);

    public string UnitName(long unitType) => AoeSim.UnitDefs.DisplayName(unitType);

    public string BuildingName(long buildingType) => AoeSim.BuildingTypes.DisplayName(buildingType);

    public int BuildingWidth(long buildingType) => AoeSim.BuildingTypes.SizeWidth(buildingType);

    public int BuildingHeight(long buildingType) => AoeSim.BuildingTypes.SizeHeight(buildingType);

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
        if (_multiplayer != null || _session == null || _grid == null)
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
