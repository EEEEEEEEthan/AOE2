using Godot;

namespace AOE2Framework;

[GlobalClass]
public partial class SimulationBridge : Node
{
#if DEBUG
    public Godot.Collections.Array<string> KernelSelfTest() => ToGodotArray(AoeSim.SelfTests.KernelSelfTest.Run());

    public Godot.Collections.Array<string> ProjectionSelfTest() => ToGodotArray(AOE2Framework.ProjectionSelfTest.Run());

    public Godot.Collections.Array<string> ServerTeamsSelfTest() => ToGodotArray(AoeSim.SelfTests.ServerSelfTest.Run());

    public Godot.Collections.Array<string> LobbySelfTest() => ToGodotArray(AoeSim.SelfTests.LobbySelfTest.Run());

    public Godot.Collections.Array<string> MatchSelfTest() => ToGodotArray(AoeSim.SelfTests.MatchSelfTest.Run());

    public Godot.Collections.Array<string> OrderSelfTest() => ToGodotArray(AoeSim.SelfTests.OrderSelfTest.Run());

    public Godot.Collections.Array<string> EconomySelfTest() =>
        ToGodotArray(AoeSim.SelfTests.EconomySelfTest.Run());

    public Godot.Collections.Array<string> MarketSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.MarketSelfTest.Run());

    public Godot.Collections.Array<string> PopulationSelfTest() => ToGodotArray(AoeSim.SelfTests.PopulationSelfTest.Run());

    public Godot.Collections.Array<string> BuildingSelfTest() => ToGodotArray(AoeSim.SelfTests.BuildingSelfTest.Run());

    public Godot.Collections.Array<string> ProductionSelfTest() => ToGodotArray(AoeSim.SelfTests.ProductionSelfTest.Run());

    public Godot.Collections.Array<string> ComputerPlayerSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.ComputerPlayerSelfTest.Run());

    public Godot.Collections.Array<string> MapSelfTest() => ToGodotArray(AoeSim.SelfTests.MapSelfTest.Run());

    public Godot.Collections.Array<string> TutorialSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.TutorialSelfTest.Run());

    public Godot.Collections.Array<string> WaterSelfTest() => ToGodotArray(AoeSim.SelfTests.WaterSelfTest.Run());

    public Godot.Collections.Array<string> HuntingSelfTest() => ToGodotArray(AoeSim.SelfTests.HuntingSelfTest.Run());

    public Godot.Collections.Array<string> CivilizationSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.CivilizationSelfTest.Run());

    public Godot.Collections.Array<string> TechTreeSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.TechTreeSelfTest.Run());

    public Godot.Collections.Array<string> ReplaySelfTest() =>
        ToGodotArray(AoeSim.SelfTests.ReplaySelfTest.Run());

    public Godot.Collections.Array<string> SaveSelfTest() =>
        ToGodotArray(AoeSim.SelfTests.MatchSaveSelfTest.Run());

    public long RngDigest(long seed, long count) => AoeSim.DeterminismScenarios.RngDigest(seed, count);

    public long DemoChecksum(long ticks) => AoeSim.DeterminismScenarios.DemoChecksum(ticks);

    public long ChecksumScenario(long scenarioId) => AoeSim.DeterminismScenarios.ChecksumScenario(scenarioId);

    private static Godot.Collections.Array<string> ToGodotArray(System.Collections.Generic.List<string> failures)
    {
        var result = new Godot.Collections.Array<string>();
        foreach (string failure in failures)
        {
            result.Add(failure);
        }
        return result;
    }

    public bool ProtocolSelfCheck()
    {
        var command = new AoeSim.LockstepCommand(1, AoeSim.LockstepCommand.KindGather, 12, 3, 4, 30, 31);
        var attack = new AoeSim.LockstepCommand(0, AoeSim.LockstepCommand.KindAttack, 7, 0, 0, 21, -1, AoeSim.CombatStance.Defensive);
        var frame = new AoeSim.CommandFrame
        {
            Player = 1,
            Turn = 7,
            Commands = new[] { command, attack },
        };
        AoeSim.CommandFrame decodedCommand = AoeSim.CommandFrame.Decode(frame.Encode());
        if (decodedCommand.Player != 1 || decodedCommand.Turn != 7 || decodedCommand.Commands.Length != 2)
        {
            return false;
        }
        AoeSim.LockstepCommand restored = decodedCommand.Commands[0];
        if (restored.Entity != 12 || restored.TargetEntity != 30 || restored.DropEntity != 31 || restored.Kind != AoeSim.LockstepCommand.KindGather)
        {
            return false;
        }
        AoeSim.LockstepCommand restoredAttack = decodedCommand.Commands[1];
        if (restoredAttack.Entity != 7 || restoredAttack.TargetEntity != 21 || restoredAttack.Kind != AoeSim.LockstepCommand.KindAttack
            || restoredAttack.Stance != AoeSim.CombatStance.Defensive)
        {
            return false;
        }
        AoeSim.GameSim sim = AoeSim.DemoScenario.Build();
        AoeSim.SnapshotFrame snapshot = AoeSim.SnapshotFrame.Build(sim.World, sim.Lockstep.Turn, sim.Match);
        AoeSim.SnapshotFrame decodedSnapshot = AoeSim.SnapshotFrame.Decode(snapshot.Encode());
        if (decodedSnapshot.Tick != snapshot.Tick
            || decodedSnapshot.Phase != snapshot.Phase
            || decodedSnapshot.RuleMask != snapshot.RuleMask
            || decodedSnapshot.WonderHoldTicks != snapshot.WonderHoldTicks
            || decodedSnapshot.RelicHoldTicks != snapshot.RelicHoldTicks
            || decodedSnapshot.ScoreTickLimit != snapshot.ScoreTickLimit
            || decodedSnapshot.Players.Length != snapshot.Players.Length
            || decodedSnapshot.Entities.Length != snapshot.Entities.Length
            || decodedSnapshot.Entities.Length == 0)
        {
            return false;
        }
        if (!StaticMapRoundTrips())
        {
            return false;
        }
        if (!SnapshotExcludesTerrain())
        {
            return false;
        }
        return VisionRoundTrips(sim);
    }

    private static bool SnapshotExcludesTerrain()
    {
        var grid = new AoeSim.NavGrid(64, 64);
        var sim = new AoeSim.GameSim(grid, 7, 1, 6, null, AoeSim.TerrainGrid.Flat(64, 64));
        sim.SimulateTick();
        AoeSim.SnapshotFrame snapshot = AoeSim.SnapshotFrame.Build(
            sim.World, sim.Lockstep.Turn, sim.Match, sim.VisionFor(0), 0);
        AoeSim.StaticMapFrame map = AoeSim.StaticMapFrame.FromTerrain(sim.Terrain);
        return map.TerrainTypes.Length == 64 * 64
            && map.TerrainVertexHeights.Length == 65 * 65
            && snapshot.Encode().Length < 64 * 64 * 2;
    }

    private static bool StaticMapRoundTrips()
    {
        AoeSim.TerrainGrid terrain = AoeSim.TerrainGrid.Flat(9, 7);
        terrain.Set(2, 3, AoeSim.TerrainGrid.TypeWater, 4);
        AoeSim.StaticMapFrame decoded = AoeSim.StaticMapFrame.Decode(
            AoeSim.StaticMapFrame.FromTerrain(terrain).Encode());
        if (decoded.Width != 9 || decoded.Height != 7
            || decoded.TerrainTypes.Length != terrain.Types.Length
            || decoded.TerrainVertexHeights.Length != terrain.VertexHeights.Length)
        {
            return false;
        }
        for (int index = 0; index < terrain.Types.Length; index++)
        {
            if (decoded.TerrainTypes[index] != terrain.Types[index])
            {
                return false;
            }
        }
        for (int index = 0; index < terrain.VertexHeights.Length; index++)
        {
            if (decoded.TerrainVertexHeights[index] != terrain.VertexHeights[index])
            {
                return false;
            }
        }
        return true;
    }

    private static bool VisionRoundTrips(AoeSim.GameSim sim)
    {
        sim.SimulateTick();
        AoeSim.SnapshotFrame snapshot = AoeSim.SnapshotFrame.Build(
            sim.World, sim.Lockstep.Turn, sim.Match, sim.VisionFor(0), 0);
        AoeSim.SnapshotFrame decoded = AoeSim.SnapshotFrame.Decode(snapshot.Encode());
        if (decoded.VisionStates.Length != snapshot.VisionStates.Length
            || decoded.VisionStates.Length == 0)
        {
            return false;
        }
        for (int index = 0; index < snapshot.VisionStates.Length; index++)
        {
            if (decoded.VisionStates[index] != snapshot.VisionStates[index])
            {
                return false;
            }
        }
        return true;
    }

    public bool ServerClientSelfCheck()
    {
        var session = new AoeSim.LocalSession(AoeSim.DemoScenario.Build());
        for (int tick = 0; tick < 30; tick++)
        {
            session.Step();
        }
        long firstChecksum = session.Checksum();
        long clientTick = session.Client.Tick;
        int clientEntities = session.Client.EntityCount;
        AoeSim.VisionGrid? vision = session.Server.Sim.VisionFor(session.Server.ViewTeam);
        AoeSim.SnapshotFrame.SnapshotLayout layout = AoeSim.SnapshotFrame.CreateLayout(session.Server.Sim.World);
        int expectedEntities = 0;
        foreach (long id in session.Server.Sim.World.Entities())
        {
            if (!session.Server.Sim.World.HasComponent(id, AoeSim.SimComponents.Position))
            {
                continue;
            }
            if (vision == null || AoeSim.SnapshotFrame.ShouldInclude(id, vision, session.Server.ViewTeam, layout))
            {
                expectedEntities += 1;
            }
        }
        bool hasVision = session.Client.Latest != null && session.Client.Latest.VisionStates.Length > 0;
        bool hasMap = session.Client.Map != null && session.Client.Map.TerrainTypes.Length > 0;
        return clientTick == 30
            && clientEntities == expectedEntities
            && expectedEntities > 0
            && hasVision
            && hasMap
            && firstChecksum != 0;
    }
#endif

    public int BuildingWidth(long buildingType) => AoeSim.BuildingTypes.SizeWidth(buildingType);

    public int BuildingHeight(long buildingType) => AoeSim.BuildingTypes.SizeHeight(buildingType);

    public string BuildingModelPath(long buildingType) => PresentationCatalog.BuildingModelPath(buildingType);

    public bool HasBuildingModel(long buildingType) => PresentationCatalog.HasBuildingModel(buildingType);

    public long BuildingTypeMaxKnown => AoeSim.BuildingTypes.MaxKnown;

    public string BuildingName(long buildingType) => AoeSim.BuildingTypes.DisplayName(buildingType);

    public long BuildingTowerType => AoeSim.BuildingTypes.Tower;

    public string TowerName(long towerLevel) => AoeSim.BuildingTypes.TowerDisplayName(towerLevel);

    public long UnitTypeCount => AoeSim.UnitDefs.Count;

    public string UnitName(long unitType) => AoeSim.UnitDefs.DisplayName(unitType);

    public string UnitModelPath(long unitType) => PresentationCatalog.UnitModelPath(unitType);

    public bool HasUnitModel(long unitType) => PresentationCatalog.HasUnitModel(unitType);

    public string AnimalModelPath(long species) => PresentationCatalog.AnimalModelPath(species);

    public bool HasAnimalModel(long species) => PresentationCatalog.HasAnimalModel(species);

    public long AnimalSpeciesMaxKnown => PresentationCatalog.AnimalSpeciesMaxKnown;
}
