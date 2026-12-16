using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace AoeSim;

/// <summary>存档列表项：只解头部元信息，不解世界状态。</summary>
public sealed class MatchSaveInfo
{
    public string Path = "";
    public string Name = "";
    public string MapName = "";
    public string CivNames = "";
    public long Tick;
    public long CreatedUnix;
    public bool Ok = true;
    public string Error = "";
}

/// <summary>
/// 对局存档格式：与地图存档、录像都不同，扩展名 .aoe2match，独立目录。
/// 保存的是「可确定性继续推演」的完整模拟状态：<see cref="SimWorld"/> 的 tick、实体分配计数、
/// RNG 状态、所有存活实体与各组件列值，另含地形/导航（随 MapJson）、锁步回合、对局配置、视野位图。
/// 空间哈希、占用图、流场、玩家索引等派生结构不落盘，读档后重建，末尾用世界校验和对拍。
/// </summary>
public sealed class MatchSaveData
{
    public const string Magic = "AOE2MATCH";
    public const int FormatVersion = 10;
    /// <summary>最低可读的旧存档格式：v2 尚未携带队伍映射，读入时按各玩家自成队伍补齐。</summary>
    public const int MinReadableFormatVersion = 2;

    /// <summary>存档实际格式版本，用于按版本决定可选字段是否存在。</summary>
    public int Format = FormatVersion;

    public string Name = "对局存档";
    public long CreatedUnix;
    public string MapName = "";
    public string CivNames = "";
    public string MapJson = "";
    public long Seed;
    public int PlayerCount = 2;
    public int TicksPerTurn = 6;
    public MatchConfig Config = MatchConfig.Standard;
    public int AiDifficulty = 2;
    public long SavedTick;
    public long SavedChecksum;

    public long Tick;
    public long NextEntity;
    public long RngState;
    public long LockstepTurn;
    public bool HasMatch;
    /// <summary>玩家到队伍的映射，随存档保存以保证读档后同盟关系不变。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();
    /// <summary>玩家对玩家的外交关系矩阵，随存档保存以保证读档后关系不变。</summary>
    public long[] PlayerRelations = System.Array.Empty<long>();
    public byte[] NavBlocked = System.Array.Empty<byte>();
    public byte[] NavBuildingBlocked = System.Array.Empty<byte>();
    public byte[] NavStructurePassable = System.Array.Empty<byte>();
    public byte[] NavResourceBlocked = System.Array.Empty<byte>();
    public SimulationServerState? ServerState;
    public MatchRuntimeState? MatchRuntime;
    public List<byte[]> VisionStates = new();
    public List<long> AliveIds = new();
    public List<ComponentRecord> Components = new();

    /// <summary>读档重建出来的地图；由 <see cref="Restore"/> 填写，供桥层取起始位置与名称。</summary>
    public MapData? Map { get; private set; }

    public sealed class ComponentRecord
    {
        public string Name = "";
        public List<string> Columns = new();
        public List<long> EntityIds = new();
        public List<long[]> Values = new();
    }

    public void Save(string path)
    {
        string? directory = System.IO.Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        using FileStream file = File.Create(path);
        using var writer = new BinaryWriter(file, Encoding.UTF8);
        WriteHeader(writer);
        writer.Write(Tick);
        writer.Write(NextEntity);
        writer.Write(RngState);
        writer.Write(LockstepTurn);
        writer.Write(HasMatch);
        WriteLongs(writer, PlayerTeams);
        WriteLongs(writer, PlayerRelations);
        WriteBytes(writer, NavBlocked);
        WriteBytes(writer, NavBuildingBlocked);
        WriteBytes(writer, NavStructurePassable);
        WriteBytes(writer, NavResourceBlocked);
        WriteServerState(writer, ServerState);
        WriteMatchRuntime(writer, MatchRuntime);
        writer.Write(VisionStates.Count);
        foreach (byte[] states in VisionStates)
        {
            writer.Write(states.Length);
            writer.Write(states);
        }
        writer.Write(AliveIds.Count);
        foreach (long id in AliveIds)
        {
            writer.Write(id);
        }
        writer.Write(Components.Count);
        foreach (ComponentRecord component in Components)
        {
            writer.Write(component.Name);
            writer.Write(component.Columns.Count);
            foreach (string column in component.Columns)
            {
                writer.Write(column);
            }
            writer.Write(component.EntityIds.Count);
            for (int index = 0; index < component.EntityIds.Count; index++)
            {
                writer.Write(component.EntityIds[index]);
                long[] values = component.Values[index];
                for (int column = 0; column < component.Columns.Count; column++)
                {
                    writer.Write(column < values.Length ? values[column] : 0L);
                }
            }
        }
    }

    public static MatchSaveData Load(string path)
    {
        using FileStream file = File.OpenRead(path);
        using var reader = new BinaryReader(file, Encoding.UTF8);
        MatchSaveData data = ReadHeader(reader);
        data.Tick = reader.ReadInt64();
        data.NextEntity = reader.ReadInt64();
        data.RngState = reader.ReadInt64();
        data.LockstepTurn = reader.ReadInt64();
        data.HasMatch = reader.ReadBoolean();
        if (data.Format >= 3)
        {
            data.PlayerTeams = ReadLongs(reader);
        }
        if (data.Format >= 5)
        {
            data.PlayerRelations = ReadLongs(reader);
        }
        data.NavBlocked = ReadBytes(reader);
        data.NavBuildingBlocked = ReadBytes(reader);
        data.NavStructurePassable = ReadBytes(reader);
        if (data.Format >= 6)
        {
            data.NavResourceBlocked = ReadBytes(reader);
        }
        data.ServerState = ReadServerState(reader);
        data.MatchRuntime = ReadMatchRuntime(reader, data.Format);
        int visionCount = reader.ReadInt32();
        if (visionCount < 0 || visionCount > 64)
        {
            throw new InvalidDataException("存档视野数量非法");
        }
        for (int index = 0; index < visionCount; index++)
        {
            int length = reader.ReadInt32();
            if (length < 0)
            {
                throw new InvalidDataException("存档视野数据非法");
            }
            data.VisionStates.Add(reader.ReadBytes(length));
        }
        int aliveCount = reader.ReadInt32();
        if (aliveCount < 0)
        {
            throw new InvalidDataException("存档实体数量非法");
        }
        for (int index = 0; index < aliveCount; index++)
        {
            data.AliveIds.Add(reader.ReadInt64());
        }
        int componentCount = reader.ReadInt32();
        if (componentCount < 0)
        {
            throw new InvalidDataException("存档组件数量非法");
        }
        for (int index = 0; index < componentCount; index++)
        {
            var component = new ComponentRecord { Name = reader.ReadString() };
            int columnCount = reader.ReadInt32();
            if (columnCount < 0)
            {
                throw new InvalidDataException("存档组件列数量非法");
            }
            for (int column = 0; column < columnCount; column++)
            {
                component.Columns.Add(reader.ReadString());
            }
            int entityCount = reader.ReadInt32();
            if (entityCount < 0)
            {
                throw new InvalidDataException("存档组件实体数量非法");
            }
            for (int entity = 0; entity < entityCount; entity++)
            {
                component.EntityIds.Add(reader.ReadInt64());
                var values = new long[columnCount];
                for (int column = 0; column < columnCount; column++)
                {
                    values[column] = reader.ReadInt64();
                }
                component.Values.Add(values);
            }
            data.Components.Add(component);
        }
        return data;
    }

    /// <summary>只解头部元信息，供读档列表快速展示与损坏检测。</summary>
    public static MatchSaveInfo LoadInfo(string path)
    {
        var info = new MatchSaveInfo { Path = path };
        try
        {
            using FileStream file = File.OpenRead(path);
            using var reader = new BinaryReader(file, Encoding.UTF8);
            MatchSaveData data = ReadHeader(reader);
            info.Name = data.Name;
            info.MapName = data.MapName;
            info.CivNames = data.CivNames;
            info.Tick = data.SavedTick;
            info.CreatedUnix = data.CreatedUnix;
        }
        catch (Exception error)
        {
            info.Ok = false;
            info.Error = error.Message;
            info.Name = System.IO.Path.GetFileName(path);
        }
        return info;
    }

    private void WriteHeader(BinaryWriter writer)
    {
        writer.Write(Magic);
        writer.Write(FormatVersion);
        writer.Write(NetProtocol.Version);
        writer.Write(Name);
        writer.Write(CreatedUnix);
        writer.Write(MapName);
        writer.Write(CivNames);
        writer.Write(Seed);
        writer.Write(PlayerCount);
        writer.Write(TicksPerTurn);
        writer.Write((int)Config.Rules);
        writer.Write(Config.WonderHoldTicks);
        writer.Write(Config.RelicHoldTicks);
        writer.Write(Config.ScoreTickLimit);
        writer.Write((int)Config.Visibility);
        writer.Write(Config.PopulationCapMax);
        writer.Write((int)Config.Mode);
        writer.Write(Config.CampaignMissionId ?? "");
        writer.Write(AiDifficulty);
        writer.Write(SavedTick);
        writer.Write(SavedChecksum);
        writer.Write(MapJson);
    }

    private static void WriteServerState(BinaryWriter writer, SimulationServerState? state)
    {
        writer.Write(state != null);
        if (state == null)
        {
            return;
        }
        writer.Write(state.TurnTicks);
        writer.Write(state.AcceptedCommands);
        writer.Write(state.RejectedCommands);
        writer.Write(state.ComputerPlayers.Count);
        foreach (ComputerPlayerState player in state.ComputerPlayers)
        {
            writer.Write(player.Team);
            writer.Write(player.Difficulty);
            writer.Write(player.RngState);
            writer.Write(player.LastDecisionTurn);
            writer.Write(player.MilitaryTrained);
            writer.Write(player.Attacking);
            writer.Write(player.TargetX);
            writer.Write(player.TargetY);
        }
        writer.Write(state.Pending.Count);
        foreach (PendingTurnCommands pending in state.Pending)
        {
            writer.Write(pending.Turn);
            writer.Write(pending.Player);
            writer.Write(pending.Fields.Length);
            foreach (long field in pending.Fields)
            {
                writer.Write(field);
            }
        }
    }

    private static SimulationServerState? ReadServerState(BinaryReader reader)
    {
        if (!reader.ReadBoolean())
        {
            return null;
        }
        var state = new SimulationServerState
        {
            TurnTicks = reader.ReadInt32(),
            AcceptedCommands = reader.ReadInt64(),
            RejectedCommands = reader.ReadInt64(),
        };
        int playerCount = reader.ReadInt32();
        if (playerCount < 0)
        {
            throw new InvalidDataException("存档电脑玩家数量非法");
        }
        for (int index = 0; index < playerCount; index++)
        {
            state.ComputerPlayers.Add(new ComputerPlayerState
            {
                Team = reader.ReadInt64(),
                Difficulty = reader.ReadInt32(),
                RngState = reader.ReadInt64(),
                LastDecisionTurn = reader.ReadInt64(),
                MilitaryTrained = reader.ReadInt32(),
                Attacking = reader.ReadBoolean(),
                TargetX = reader.ReadInt32(),
                TargetY = reader.ReadInt32(),
            });
        }
        int pendingCount = reader.ReadInt32();
        if (pendingCount < 0)
        {
            throw new InvalidDataException("存档待应用指令数量非法");
        }
        for (int index = 0; index < pendingCount; index++)
        {
            long turn = reader.ReadInt64();
            int player = reader.ReadInt32();
            int fieldCount = reader.ReadInt32();
            if (fieldCount < 0)
            {
                throw new InvalidDataException("存档指令字段数量非法");
            }
            var fields = new long[fieldCount];
            for (int field = 0; field < fieldCount; field++)
            {
                fields[field] = reader.ReadInt64();
            }
            state.Pending.Add(new PendingTurnCommands
            {
                Turn = turn,
                Player = player,
                Fields = fields,
            });
        }
        return state;
    }

    private static void WriteMatchRuntime(BinaryWriter writer, MatchRuntimeState? state)
    {
        writer.Write(state != null);
        if (state == null)
        {
            return;
        }
        WriteLongs(writer, state.Kills);
        WriteLongs(writer, state.Losses);
        WriteLongs(writer, state.Gathered);
        WriteLongs(writer, state.SocietyScore);
        WriteLongs(writer, state.EconomyScore);
        WriteLongs(writer, state.MilitaryScore);
        WriteLongs(writer, state.TechScore);
        writer.Write(state.HistoryInterval);
        writer.Write(state.HistoryTicks.Count);
        foreach (long tick in state.HistoryTicks)
        {
            writer.Write(tick);
        }
        writer.Write(state.HistoryScores.Count);
        foreach (long[] sample in state.HistoryScores)
        {
            WriteLongs(writer, sample);
        }
        写分类历史(writer, state.军事分数历史);
        写分类历史(writer, state.经济分数历史);
        写分类历史(writer, state.科技分数历史);
    }

    private static void 写分类历史(BinaryWriter writer, System.Collections.Generic.List<long[]> 样本集)
    {
        writer.Write(样本集.Count);
        foreach (long[] 样本 in 样本集)
        {
            WriteLongs(writer, 样本);
        }
    }

    private static void 读分类历史(
        BinaryReader reader,
        System.Collections.Generic.List<long[]> 目标)
    {
        int 数量 = reader.ReadInt32();
        if (数量 < 0)
        {
            throw new InvalidDataException("存档分类分数样本数量非法");
        }
        for (int 下标 = 0; 下标 < 数量; 下标++)
        {
            目标.Add(ReadLongs(reader));
        }
    }

    private static MatchRuntimeState? ReadMatchRuntime(BinaryReader reader, int format)
    {
        if (!reader.ReadBoolean())
        {
            return null;
        }
        var state = new MatchRuntimeState
        {
            Kills = ReadLongs(reader),
            Losses = ReadLongs(reader),
            Gathered = ReadLongs(reader),
            SocietyScore = ReadLongs(reader),
            EconomyScore = ReadLongs(reader),
            MilitaryScore = ReadLongs(reader),
            TechScore = ReadLongs(reader),
            HistoryInterval = reader.ReadInt64(),
        };
        int tickCount = reader.ReadInt32();
        if (tickCount < 0)
        {
            throw new InvalidDataException("存档分数历史数量非法");
        }
        for (int index = 0; index < tickCount; index++)
        {
            state.HistoryTicks.Add(reader.ReadInt64());
        }
        int sampleCount = reader.ReadInt32();
        if (sampleCount < 0)
        {
            throw new InvalidDataException("存档分数样本数量非法");
        }
        for (int index = 0; index < sampleCount; index++)
        {
            state.HistoryScores.Add(ReadLongs(reader));
        }
        if (format >= 9)
        {
            读分类历史(reader, state.军事分数历史);
            读分类历史(reader, state.经济分数历史);
            读分类历史(reader, state.科技分数历史);
        }
        return state;
    }

    private static void WriteLongs(BinaryWriter writer, long[] values)
    {
        writer.Write(values.Length);
        foreach (long value in values)
        {
            writer.Write(value);
        }
    }

    private static long[] ReadLongs(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length < 0)
        {
            throw new InvalidDataException("存档数组长度非法");
        }
        var values = new long[length];
        for (int index = 0; index < length; index++)
        {
            values[index] = reader.ReadInt64();
        }
        return values;
    }

    private static void WriteBytes(BinaryWriter writer, byte[] values)
    {
        writer.Write(values.Length);
        writer.Write(values);
    }

    private static byte[] ReadBytes(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length < 0)
        {
            throw new InvalidDataException("存档数组长度非法");
        }
        return reader.ReadBytes(length);
    }

    private static MatchSaveData ReadHeader(BinaryReader reader)
    {
        string magic = reader.ReadString();
        if (magic != Magic)
        {
            throw new InvalidDataException("不是有效的对局存档文件");
        }
        int format = reader.ReadInt32();
        if (format < MinReadableFormatVersion || format > FormatVersion)
        {
            throw new InvalidDataException($"对局存档格式版本不兼容：文件 {format}，当前 {FormatVersion}");
        }
        int protocol = reader.ReadInt32();
        if (protocol < 1 || protocol > NetProtocol.Version)
        {
            throw new InvalidDataException($"对局存档协议版本不兼容：文件 {protocol}，当前 {NetProtocol.Version}");
        }
        var data = new MatchSaveData
        {
            Format = format,
            Name = reader.ReadString(),
            CreatedUnix = reader.ReadInt64(),
            MapName = reader.ReadString(),
            CivNames = reader.ReadString(),
            Seed = reader.ReadInt64(),
            PlayerCount = reader.ReadInt32(),
            TicksPerTurn = reader.ReadInt32(),
        };
        if (data.PlayerCount <= 0 || data.TicksPerTurn <= 0)
        {
            throw new InvalidDataException("对局存档玩家数或回合长度非法");
        }
        var rules = (VictoryCondition)reader.ReadInt32();
        long wonder = reader.ReadInt64();
        long relic = reader.ReadInt64();
        long score = reader.ReadInt64();
        var visibility = format >= 4 ? (VisionMode)reader.ReadInt32() : VisionMode.Normal;
        long populationCapMax = format >= 7 ? reader.ReadInt64() : PopulationSystem.DefaultCapMax;
        var mode = format >= 8 ? (GameMode)reader.ReadInt32() : GameMode.Standard;
        string campaignMissionId = format >= 10 ? reader.ReadString() : "";
        data.Config = new MatchConfig
        {
            Rules = rules,
            WonderHoldTicks = wonder,
            RelicHoldTicks = relic,
            ScoreTickLimit = score,
            Visibility = System.Enum.IsDefined(typeof(VisionMode), visibility) ? visibility : VisionMode.Normal,
            PopulationCapMax = PopulationSystem.NormalizeCapMax(populationCapMax),
            Mode = System.Enum.IsDefined(typeof(GameMode), mode) ? mode : GameMode.Standard,
            CampaignMissionId = campaignMissionId,
        };
        data.AiDifficulty = reader.ReadInt32();
        data.SavedTick = reader.ReadInt64();
        data.SavedChecksum = reader.ReadInt64();
        data.MapJson = reader.ReadString();
        if (string.IsNullOrEmpty(data.MapJson))
        {
            throw new InvalidDataException("对局存档缺少地图数据");
        }
        return data;
    }

    /// <summary>把当前模拟打包成存档结构（不落盘）。</summary>
    public static MatchSaveData Build(
        GameSim sim, MapData map, string name, int aiDifficulty,
        SimulationServerState? serverState = null)
    {
        SimWorld world = sim.World;
        var data = new MatchSaveData
        {
            Name = name,
            CreatedUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
            MapName = map.Name,
            CivNames = CivNamesOf(sim),
            MapJson = map.ToJson(),
            Seed = map.Seed,
            PlayerCount = sim.Lockstep.PlayerCount,
            TicksPerTurn = sim.Lockstep.TicksPerTurn,
            Config = sim.Match?.Config ?? MatchConfig.Standard,
            AiDifficulty = aiDifficulty,
            SavedTick = world.Tick,
            SavedChecksum = world.Checksum(),
            ServerState = serverState,
            MatchRuntime = sim.Match?.CaptureRuntime(),
            Tick = world.Tick,
            NextEntity = world.NextEntity,
            RngState = world.Rng.State,
            LockstepTurn = sim.Lockstep.Turn,
            HasMatch = sim.Match != null,
            PlayerTeams = sim.Teams.Snapshot(),
            PlayerRelations = sim.Teams.SnapshotRelations(),
        };
        NavGrid nav = sim.Grid;
        data.NavBlocked = (byte[])nav.Blocked.Clone();
        data.NavBuildingBlocked = (byte[])nav.BuildingBlocked.Clone();
        data.NavStructurePassable = (byte[])nav.StructurePassable.Clone();
        data.NavResourceBlocked = (byte[])nav.ResourceBlocked.Clone();
        for (int player = 0; player < sim.Vision.Count; player++)
        {
            data.VisionStates.Add(sim.Vision[player].States());
        }
        foreach (long id in world.Entities())
        {
            data.AliveIds.Add(id);
        }
        foreach (string componentName in world.ComponentNamesSorted())
        {
            int componentId = world.ComponentId(componentName);
            if (componentId < 0)
            {
                continue;
            }
            ComponentStore store = world.Store(componentId);
            if (store.Count == 0)
            {
                continue;
            }
            var record = new ComponentRecord { Name = componentName };
            List<string> columns = store.ColumnsSorted();
            record.Columns.AddRange(columns);
            foreach (long id in store.ActiveIds())
            {
                if (!world.IsAlive(id))
                {
                    continue;
                }
                var values = new long[columns.Count];
                for (int index = 0; index < columns.Count; index++)
                {
                    values[index] = store.GetValue(id, columns[index]);
                }
                record.EntityIds.Add(id);
                record.Values.Add(values);
            }
            if (record.EntityIds.Count > 0)
            {
                data.Components.Add(record);
            }
        }
        return data;
    }

    private static string CivNamesOf(GameSim sim)
    {
        var names = new List<string>(sim.Lockstep.PlayerCount);
        for (long team = 0; team < sim.Lockstep.PlayerCount; team++)
        {
            names.Add(CivilizationCatalog.Name(sim.Civ(team)));
        }
        return string.Join("、", names);
    }

    /// <summary>按存档重建一份可继续推进的 GameSim，并还原派生索引。</summary>
    public GameSim Restore()
    {
        MapData map = MapData.FromJson(MapJson);
        map.Nav.LoadLayers(NavBlocked, NavBuildingBlocked, NavStructurePassable, NavResourceBlocked);
        Map = map;
        var sim = new GameSim(
            map.Nav, Seed, PlayerCount, TicksPerTurn, null, map.Terrain,
            GameSim.DefaultFieldCacheCapacity, null,
            PlayerTeams.Length > 0 ? PlayerTeams : null);
        if (PlayerRelations.Length > 0)
        {
            sim.Teams.RestoreRelations(PlayerRelations);
        }
        SimWorld world = sim.World;
        world.PopulationCapMax = Config.PopulationCapMax;
        world.Tick = Tick;
        world.NextEntity = NextEntity;
        world.Rng.State = RngState;
        sim.Lockstep.RestoreTurn(LockstepTurn);
        foreach (long id in AliveIds)
        {
            world.RestoreAlive(id);
        }
        foreach (ComponentRecord record in Components)
        {
            int componentId = world.ComponentId(record.Name, create: true);
            ComponentStore store = world.Store(componentId);
            var columnIds = new int[record.Columns.Count];
            for (int column = 0; column < record.Columns.Count; column++)
            {
                columnIds[column] = store.CreateColumn(record.Columns[column]);
            }
            for (int entity = 0; entity < record.EntityIds.Count; entity++)
            {
                long id = record.EntityIds[entity];
                world.Attach(id, componentId);
                long[] values = record.Values[entity];
                for (int column = 0; column < columnIds.Length; column++)
                {
                    long value = column < values.Length ? values[column] : 0L;
                    world.SetValue(id, componentId, columnIds[column], value);
                }
            }
        }
        if (HasMatch)
        {
            sim.Match = MatchState.Rebind(world, PlayerCount, Config);
            if (sim.Match != null && MatchRuntime != null)
            {
                sim.Match.RestoreRuntime(MatchRuntime);
            }
            if (sim.Match != null && !string.IsNullOrEmpty(Config.CampaignMissionId))
            {
                sim.Campaign = 战役剧本.恢复(sim, Config.CampaignMissionId);
            }
        }
        for (int player = 0; player < sim.Vision.Count && player < VisionStates.Count; player++)
        {
            sim.Vision[player].LoadStates(VisionStates[player]);
        }
        sim.RestoreDerivedIndexes();
        long restoredChecksum = world.Checksum();
        if (restoredChecksum != SavedChecksum)
        {
            throw new InvalidDataException(
                $"对局存档校验和不一致：文件记录 {SavedChecksum}，恢复后 {restoredChecksum}");
        }
        return sim;
    }
}
