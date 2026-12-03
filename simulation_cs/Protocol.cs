using System.Collections.Generic;
using System.IO;

namespace AoeSim;

public static class EntityKind
{
    public const long Unit = 0;
    public const long Villager = 1;
    public const long ResourceNode = 2;
    public const long DropSite = 3;
    public const long Inventory = 4;
    public const long Monk = 5;
    public const long Relic = 6;
    public const long RelicSlot = 7;
    public const long Building = 8;
    public const long TradeCart = 9;
    public const long HuntingAnimal = 10;
    public const long TransportShip = 11;

    /// <summary>水面贸易船：与陆路贸易车共用 Trade 组件，按通行域区分。</summary>
    public const long TradeShip = 12;
}

/// <summary>网络协议版本：静态地图帧携带，握手时校验两端一致。</summary>
public static class NetProtocol
{
    public const int Version = 17;
}

/// <summary>聊天频道：全体广播所有连接，队伍只在同队玩家之间转发。</summary>
public static class 社交频道
{
    public const long 全体 = 0;
    public const long 队伍 = 1;
}

/// <summary>聊天帧：发送方由服务器按连接身份覆写，正文为纯表现层文本，不进入锁步模拟。</summary>
public sealed class 聊天帧
{
    public const int 正文上限 = 200;

    public long 频道 = 社交频道.全体;
    public long 发送者 = -1;
    public string 发送者名称 = "";
    public string 正文 = "";

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(频道);
            writer.Write(发送者);
            writer.Write(发送者名称);
            writer.Write(正文);
        }
        return stream.ToArray();
    }

    public static 聊天帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new 聊天帧
        {
            频道 = reader.ReadInt64(),
            发送者 = reader.ReadInt64(),
            发送者名称 = reader.ReadString(),
            正文 = reader.ReadString(),
        };
    }
}

/// <summary>地图信号帧：以格坐标标记位置，服务器只转发给同队连接；不改变模拟。</summary>
public sealed class 地图信号帧
{
    public long 发送者 = -1;
    public long 格子X;
    public long 格子Y;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(发送者);
            writer.Write(格子X);
            writer.Write(格子Y);
        }
        return stream.ToArray();
    }

    public static 地图信号帧 Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new 地图信号帧
        {
            发送者 = reader.ReadInt64(),
            格子X = reader.ReadInt64(),
            格子Y = reader.ReadInt64(),
        };
    }
}

/// <summary>
/// 对局内不变的静态地图数据，连接建立时下发一次；之后每帧快照不再重复携带地形。
/// </summary>
public sealed class StaticMapFrame
{
    public int Version = NetProtocol.Version;
    public long Width;
    public long Height;
    public byte[] TerrainTypes = System.Array.Empty<byte>();
    public byte[] TerrainVertexHeights = System.Array.Empty<byte>();

    public static StaticMapFrame FromTerrain(TerrainGrid terrain) => new()
    {
        Width = terrain.Width,
        Height = terrain.Height,
        TerrainTypes = (byte[])terrain.Types.Clone(),
        TerrainVertexHeights = (byte[])terrain.VertexHeights.Clone(),
    };

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Version);
            writer.Write(Width);
            writer.Write(Height);
            writer.Write(TerrainTypes.Length);
            writer.Write(TerrainTypes);
            writer.Write(TerrainVertexHeights.Length);
            writer.Write(TerrainVertexHeights);
        }
        return stream.ToArray();
    }

    public static StaticMapFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        int version = reader.ReadInt32();
        if (version != NetProtocol.Version)
        {
            throw new InvalidDataException($"protocol version mismatch: {version}");
        }
        return new StaticMapFrame
        {
            Version = version,
            Width = reader.ReadInt64(),
            Height = reader.ReadInt64(),
            TerrainTypes = reader.ReadBytes(reader.ReadInt32()),
            TerrainVertexHeights = reader.ReadBytes(reader.ReadInt32()),
        };
    }
}

/// <summary>
/// 握手帧：服务器按接入顺序给该连接分配观察方 team，并下发对局节奏，
/// 客户端据此渲染自己的视野并把 RTT 换算成输入提前量。
/// </summary>
public sealed class WelcomeFrame
{
    public long ViewerTeam;
    public int TicksPerTurn = 6;
    public int TicksPerSecond = 30;

    /// <summary>玩家到队伍的映射（下标=玩家 id，值=队伍 id），供表现层显示同盟与队伍颜色。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(ViewerTeam);
            writer.Write(TicksPerTurn);
            writer.Write(TicksPerSecond);
            writer.Write(PlayerTeams.Length);
            foreach (long team in PlayerTeams)
            {
                writer.Write(team);
            }
        }
        return stream.ToArray();
    }

    public static WelcomeFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new WelcomeFrame
        {
            ViewerTeam = reader.ReadInt64(),
            TicksPerTurn = reader.ReadInt32(),
            TicksPerSecond = reader.ReadInt32(),
        };
        int count = reader.ReadInt32();
        if (count < 0)
        {
            throw new InvalidDataException("握手帧队伍映射长度非法");
        }
        var teams = new long[count];
        for (int index = 0; index < count; index++)
        {
            teams[index] = reader.ReadInt64();
        }
        frame.PlayerTeams = teams;
        return frame;
    }
}

/// <summary>往返采样帧（Ping/Echo 共用载荷）：客户端填本地序号，服务器原样回显，客户端据回显时刻算 RTT。</summary>
public sealed class PingFrame
{
    public long Sequence;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Sequence);
        }
        return stream.ToArray();
    }

    public static PingFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        return new PingFrame { Sequence = reader.ReadInt64() };
    }
}

public readonly struct EntitySnapshot
{
    public readonly long Id;
    public readonly long X;
    public readonly long Y;
    public readonly long Team;
    public readonly long Kind;
    public readonly long Hp;
    public readonly long NodeType;
    public readonly long NodeSubtype;
    public readonly long NodeRemaining;
    public readonly long GatherState;
    public readonly long CarryType;
    public readonly long CarryAmount;
    public readonly long BuildingType;
    public readonly long Width;
    public readonly long Height;
    public readonly long BuildingState;
    public readonly long BuildingProgress;
    public readonly long BuildingMaxProgress;
    public readonly long GarrisonCount;
    public readonly long GarrisonCapacity;
    public readonly long RepairState;
    public readonly long RepairTarget;
    public readonly long GateState;
    public readonly long UnitType;
    public readonly long MaxHp;
    public readonly long ProdUnitType;
    public readonly long ProdTicksLeft;
    public readonly long ProdTicksTotal;
    public readonly long ProdQueueCount;
    public readonly long ProdRepeat;
    public readonly long TransportCount;
    public readonly long TransportCapacity;
    public readonly long TrebuchetState;
    public readonly long Damage;
    public readonly long ArmorMelee;
    public readonly long ArmorPierce;
    public readonly long ArmorSiege;
    public readonly long RangeMin;
    public readonly long RangeMax;
    public readonly long Cooldown;
    public readonly long Speed;
    public readonly long ResearchKind;
    public readonly long ResearchTarget;
    public readonly long ResearchProgress;
    public readonly long ResearchMaxProgress;
    public readonly long TowerLevel;
    public readonly long Moving;
    public readonly long Constructing;
    /// <summary>集结点格坐标；-1 表示该实体没有集结点。</summary>
    public readonly long RallyX;
    public readonly long RallyY;
    /// <summary>集结点目标实体编号；-1 表示只集结到地面坐标。</summary>
    public readonly long RallyTarget;

    public EntitySnapshot(
        long id,
        long x,
        long y,
        long team,
        long kind,
        long hp,
        long nodeType,
        long nodeSubtype,
        long nodeRemaining,
        long gatherState,
        long carryType,
        long carryAmount,
        long buildingType,
        long width,
        long height,
        long buildingState,
        long buildingProgress,
        long buildingMaxProgress,
        long garrisonCount,
        long garrisonCapacity,
        long repairState,
        long repairTarget,
        long gateState,
        long unitType,
        long maxHp,
        long prodUnitType,
        long prodTicksLeft,
        long prodTicksTotal,
        long prodQueueCount,
        long prodRepeat,
        long transportCount,
        long transportCapacity,
        long trebuchetState,
        long damage,
        long armorMelee,
        long armorPierce,
        long armorSiege,
        long rangeMin,
        long rangeMax,
        long cooldown,
        long speed,
        long researchKind,
        long researchTarget,
        long researchProgress,
        long researchMaxProgress,
        long towerLevel,
        long moving,
        long constructing,
        long rallyX,
        long rallyY,
        long rallyTarget)
    {
        Id = id;
        X = x;
        Y = y;
        Team = team;
        Kind = kind;
        Hp = hp;
        NodeType = nodeType;
        NodeSubtype = nodeSubtype;
        NodeRemaining = nodeRemaining;
        GatherState = gatherState;
        CarryType = carryType;
        CarryAmount = carryAmount;
        BuildingType = buildingType;
        Width = width;
        Height = height;
        BuildingState = buildingState;
        BuildingProgress = buildingProgress;
        BuildingMaxProgress = buildingMaxProgress;
        GarrisonCount = garrisonCount;
        GarrisonCapacity = garrisonCapacity;
        RepairState = repairState;
        RepairTarget = repairTarget;
        GateState = gateState;
        UnitType = unitType;
        MaxHp = maxHp;
        ProdUnitType = prodUnitType;
        ProdTicksLeft = prodTicksLeft;
        ProdTicksTotal = prodTicksTotal;
        ProdQueueCount = prodQueueCount;
        ProdRepeat = prodRepeat;
        TransportCount = transportCount;
        TransportCapacity = transportCapacity;
        TrebuchetState = trebuchetState;
        Damage = damage;
        ArmorMelee = armorMelee;
        ArmorPierce = armorPierce;
        ArmorSiege = armorSiege;
        RangeMin = rangeMin;
        RangeMax = rangeMax;
        Cooldown = cooldown;
        Speed = speed;
        ResearchKind = researchKind;
        ResearchTarget = researchTarget;
        ResearchProgress = researchProgress;
        ResearchMaxProgress = researchMaxProgress;
        TowerLevel = towerLevel;
        Moving = moving;
        Constructing = constructing;
        RallyX = rallyX;
        RallyY = rallyY;
        RallyTarget = rallyTarget;
    }

    /// <summary>逐字段比较：增量编码以它为「本实体是否需要下发」的判据。</summary>
    public bool SameAs(in EntitySnapshot other) =>
        Id == other.Id
        && X == other.X
        && Y == other.Y
        && Team == other.Team
        && Kind == other.Kind
        && Hp == other.Hp
        && NodeType == other.NodeType
        && NodeSubtype == other.NodeSubtype
        && NodeRemaining == other.NodeRemaining
        && GatherState == other.GatherState
        && CarryType == other.CarryType
        && CarryAmount == other.CarryAmount
        && BuildingType == other.BuildingType
        && Width == other.Width
        && Height == other.Height
        && BuildingState == other.BuildingState
        && BuildingProgress == other.BuildingProgress
        && BuildingMaxProgress == other.BuildingMaxProgress
        && GarrisonCount == other.GarrisonCount
        && GarrisonCapacity == other.GarrisonCapacity
        && RepairState == other.RepairState
        && RepairTarget == other.RepairTarget
        && GateState == other.GateState
        && UnitType == other.UnitType
        && MaxHp == other.MaxHp
        && ProdUnitType == other.ProdUnitType
        && ProdTicksLeft == other.ProdTicksLeft
        && ProdTicksTotal == other.ProdTicksTotal
        && ProdQueueCount == other.ProdQueueCount
        && ProdRepeat == other.ProdRepeat
        && TransportCount == other.TransportCount
        && TransportCapacity == other.TransportCapacity
        && TrebuchetState == other.TrebuchetState
        && Damage == other.Damage
        && ArmorMelee == other.ArmorMelee
        && ArmorPierce == other.ArmorPierce
        && ArmorSiege == other.ArmorSiege
        && RangeMin == other.RangeMin
        && RangeMax == other.RangeMax
        && Cooldown == other.Cooldown
        && Speed == other.Speed
        && ResearchKind == other.ResearchKind
        && ResearchTarget == other.ResearchTarget
        && ResearchProgress == other.ResearchProgress
        && ResearchMaxProgress == other.ResearchMaxProgress
        && TowerLevel == other.TowerLevel
        && Moving == other.Moving
        && Constructing == other.Constructing
        && RallyX == other.RallyX
        && RallyY == other.RallyY
        && RallyTarget == other.RallyTarget;
}

public readonly struct PlayerSnapshot
{
    public readonly long Team;
    public readonly long Defeated;
    public readonly long Winner;
    public readonly long Score;
    public readonly long Participants;
    public readonly long Age;
    public readonly long Research;
    /// <summary>科技编号 ≥64 的高位研究位图，与 <see cref="Research"/> 合并为完整研究位图。</summary>
    public readonly long ResearchHigh;
    public readonly long ResearchKind;
    public readonly long ResearchTarget;
    public readonly long ResearchProgress;
    public readonly long ResearchMaxProgress;
    public readonly long Wood;
    public readonly long Food;
    public readonly long Gold;
    public readonly long Stone;
    public readonly long MarketWood;
    public readonly long MarketFood;
    public readonly long MarketGold;
    public readonly long MarketStone;
    public readonly long PopulationUsed;
    public readonly long PopulationCap;
    public readonly long Kills;
    public readonly long Losses;
    public readonly long Gathered;
    public readonly long ScoreMilitary;
    public readonly long ScoreEconomy;
    public readonly long ScoreTech;
    public readonly long WonderHold;
    public readonly long RelicHold;
    public readonly long KingAlive;
    public readonly long HadKing;

    public PlayerSnapshot(
        long team,
        long defeated,
        long winner,
        long score,
        long participants,
        long age,
        long research,
        long researchHigh,
        long researchKind,
        long researchTarget,
        long researchProgress,
        long researchMaxProgress,
        long wood,
        long food,
        long gold,
        long stone,
        long marketWood,
        long marketFood,
        long marketGold,
        long marketStone,
        long populationUsed,
        long populationCap,
        long kills,
        long losses,
        long gathered,
        long scoreMilitary,
        long scoreEconomy,
        long scoreTech,
        long wonderHold,
        long relicHold,
        long kingAlive,
        long hadKing)
    {
        Team = team;
        Defeated = defeated;
        Winner = winner;
        Score = score;
        Participants = participants;
        Age = age;
        Research = research;
        ResearchHigh = researchHigh;
        ResearchKind = researchKind;
        ResearchTarget = researchTarget;
        ResearchProgress = researchProgress;
        ResearchMaxProgress = researchMaxProgress;
        Wood = wood;
        Food = food;
        Gold = gold;
        Stone = stone;
        MarketWood = marketWood;
        MarketFood = marketFood;
        MarketGold = marketGold;
        MarketStone = marketStone;
        PopulationUsed = populationUsed;
        PopulationCap = populationCap;
        Kills = kills;
        Losses = losses;
        Gathered = gathered;
        ScoreMilitary = scoreMilitary;
        ScoreEconomy = scoreEconomy;
        ScoreTech = scoreTech;
        WonderHold = wonderHold;
        RelicHold = relicHold;
        KingAlive = kingAlive;
        HadKing = hadKing;
    }
}

public sealed class SnapshotFrame
{
    public long Tick;
    public long Turn;
    public long Phase = -1;
    public long WinnerTeam = -1;
    public long Reason = AoeSim.VictoryReason.None;
    public long EndTick = -1;

    /// <summary>本局启用的胜利规则位掩码，供目标面板展示胜利条件。</summary>
    public long RuleMask;
    public long WonderHoldTicks;
    public long RelicHoldTicks;
    public long ScoreTickLimit;
    public long VisionWidth;
    public long VisionHeight;
    public bool HasVision;
    public byte[] VisionStates = System.Array.Empty<byte>();
    public PlayerSnapshot[] Players = System.Array.Empty<PlayerSnapshot>();

    /// <summary>玩家到队伍的映射（下标=玩家 id，值=队伍 id），供表现层显示同盟与队伍配色。</summary>
    public long[] PlayerTeams = System.Array.Empty<long>();

    public EntitySnapshot[] Entities = System.Array.Empty<EntitySnapshot>();

    /// <summary>为 true 时 Entities 只含新增/变化实体，RemovedEntities 含本帧消失的实体 id。</summary>
    public bool Delta;
    /// <summary>与 <see cref="Entities"/> 一一对应的字段掩码：仅这些字段被编码，其余沿用客户端上一帧的值。</summary>
    public ulong[] EntityMasks = System.Array.Empty<ulong>();
    public long[] RemovedEntities = System.Array.Empty<long>();

    /// <summary>分数曲线样本（与 Players 同队伍顺序），仅在变化或关键帧下发。</summary>
    public bool HasHistory;
    public long[] HistoryTicks = System.Array.Empty<long>();
    public long[][] HistoryScores = System.Array.Empty<long[]>();

    [System.ThreadStatic] private static List<EntitySnapshot>? _entityBuffer;
    [System.ThreadStatic] private static Dictionary<long, long>? _inventoryBuffer;
    [System.ThreadStatic] private static MemoryStream? _encodeStream;

    /// <summary>组合共享组件列组，只声明快照投影用到的子集。</summary>
    internal readonly struct SnapshotLayout
    {
        public readonly 资源列 资源;
        public readonly 阵营列 阵营;
        public readonly 位置列 位置;
        public readonly 移动列 移动;
        public readonly 生命列 生命;
        public readonly 战斗列 战斗;
        public readonly 资源节点列 资源节点;
        public readonly 猎物列 猎物;
        public readonly 采集列 采集;
        public readonly 修理列 修理;
        public readonly 施工列 施工;
        public readonly 建筑列 建筑;
        public readonly 驻军列 驻军;
        public readonly 玩家进度列 玩家进度;
        public readonly 奇观列 奇观;
        public readonly 国王列 国王;
        public readonly 圣物槽列 圣物槽;
        public readonly 投放点列 投放点;
        public readonly 僧侣列 僧侣;
        public readonly 圣物列 圣物;
        public readonly 贸易列 贸易;
        public readonly 运输列 运输;
        public readonly 生产列 生产;
        public readonly 投石机列 投石机;
        public readonly 研究槽列 研究槽;
        public readonly 领域列 领域;
        public readonly 集结点列 集结点;

        public SnapshotLayout(SimWorld world)
        {
            资源 = new 资源列(world);
            阵营 = new 阵营列(world);
            位置 = new 位置列(world);
            移动 = new 移动列(world);
            生命 = new 生命列(world);
            战斗 = new 战斗列(world);
            资源节点 = new 资源节点列(world);
            猎物 = new 猎物列(world);
            采集 = new 采集列(world);
            修理 = new 修理列(world);
            施工 = new 施工列(world);
            建筑 = new 建筑列(world);
            驻军 = new 驻军列(world);
            玩家进度 = new 玩家进度列(world);
            奇观 = new 奇观列(world);
            国王 = new 国王列(world);
            圣物槽 = new 圣物槽列(world);
            投放点 = new 投放点列(world);
            僧侣 = new 僧侣列(world);
            圣物 = new 圣物列(world);
            贸易 = new 贸易列(world);
            运输 = new 运输列(world);
            生产 = new 生产列(world);
            投石机 = new 投石机列(world);
            研究槽 = new 研究槽列(world);
            领域 = new 领域列(world);
            集结点 = new 集结点列(world);
        }
    }

    public static SnapshotFrame Build(
        SimWorld world,
        long turn,
        MatchState? match = null,
        VisionGrid? vision = null,
        long viewerTeam = -1)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> entities = _entityBuffer ??= new List<EntitySnapshot>();
        entities.Clear();
        Dictionary<long, long> inventories = _inventoryBuffer ??= new Dictionary<long, long>();
        inventories.Clear();
        bool[] kingsAlive = match != null ? new bool[match.PlayerCount] : System.Array.Empty<bool>();
        foreach (long id in world.Entities())
        {
            if (layout.资源.组件.Has(id) && layout.阵营.组件.Has(id))
            {
                inventories[layout.阵营.组件.Get(id, layout.阵营.TeamId)] = id;
            }
            if (!layout.位置.组件.Has(id))
            {
                continue;
            }
            if (kingsAlive.Length > 0 && layout.国王.组件.Has(id) && layout.阵营.组件.Has(id))
            {
                long kingOwner = layout.阵营.组件.Get(id, layout.阵营.TeamId);
                if (kingOwner >= 0 && kingOwner < kingsAlive.Length)
                {
                    kingsAlive[kingOwner] = true;
                }
            }
            if (vision != null && viewerTeam >= 0 && !ShouldInclude(id, vision, viewerTeam, layout))
            {
                continue;
            }
            long kind = ClassifyEntity(id, layout);
            long team = layout.阵营.组件.Get(id, layout.阵营.TeamId);
            long hp = layout.生命.组件.Get(id, layout.生命.Hp);
            long maxHp = layout.生命.组件.Has(id)
                ? layout.生命.组件.Get(id, layout.生命.MaxHp)
                : hp;
            long unitType = ResolveUnitType(id, layout);
            // 战斗与移动属性取实体上的生效值（已叠加文明/时代/科技加成），与模拟层结算一致。
            long damage = 0;
            long armorMelee = 0;
            long armorPierce = 0;
            long armorSiege = 0;
            long rangeMin = 0;
            long rangeMax = 0;
            long cooldown = 0;
            if (layout.战斗.组件.Has(id))
            {
                damage = layout.战斗.组件.Get(id, layout.战斗.Damage);
                armorMelee = layout.战斗.组件.Get(id, layout.战斗.ArmorMelee);
                armorPierce = layout.战斗.组件.Get(id, layout.战斗.ArmorPierce);
                armorSiege = layout.战斗.组件.Get(id, layout.战斗.ArmorSiege);
                rangeMin = layout.战斗.组件.Get(id, layout.战斗.RangeMin);
                rangeMax = layout.战斗.组件.Get(id, layout.战斗.RangeMax);
                cooldown = layout.战斗.组件.Get(id, layout.战斗.Cooldown);
            }
            long speed = layout.移动.组件.Has(id)
                ? layout.移动.组件.Get(id, layout.移动.Speed)
                : 0;
            long nodeType = 0;
            long nodeSubtype = 0;
            long nodeRemaining = 0;
            if (layout.资源节点.组件.Has(id))
            {
                nodeType = layout.资源节点.组件.Get(id, layout.资源节点.NodeType);
                nodeSubtype = layout.资源节点.组件.Get(id, layout.资源节点.Subtype);
                nodeRemaining = layout.资源节点.组件.Get(id, layout.资源节点.Remaining);
            }
            else if (layout.猎物.组件.Has(id))
            {
                nodeSubtype = layout.猎物.组件.Get(id, layout.猎物.Species);
            }
            long gatherState = 0;
            long carryType = 0;
            long carryAmount = 0;
            if (kind == EntityKind.Villager)
            {
                gatherState = layout.采集.组件.Get(id, layout.采集.GatherState);
                carryType = layout.采集.组件.Get(id, layout.采集.CarryType);
                carryAmount = layout.采集.组件.Get(id, layout.采集.CarryAmount);
            }
            long buildingType = 0;
            long width = 0;
            long height = 0;
            long buildingState = 0;
            long buildingProgress = 0;
            long buildingMaxProgress = 0;
            long garrisonCount = 0;
            long garrisonCapacity = 0;
            long repairState = 0;
            long repairTarget = -1;
            long gateState = BuildingSystem.GateClosed;
            long prodUnitType = ProductionSystem.None;
            long prodTicksLeft = 0;
            long prodTicksTotal = 0;
            long prodQueueCount = 0;
            long prodRepeat = 0;
            long transportCount = 0;
            long transportCapacity = 0;
            long trebuchetState = 0;
            long researchKind = ResearchSystem.KindNone;
            long researchTarget = 0;
            long researchProgress = 0;
            long researchMaxProgress = 0;
            long towerLevel = 0;
            long rallyX = -1;
            long rallyY = -1;
            long rallyTarget = -1;
            long moving = layout.移动.组件.Has(id)
                ? layout.移动.组件.Get(id, layout.移动.Active)
                : 0;
            long constructing = layout.施工.组件.Has(id) ? 1 : 0;
            if (layout.投石机.组件.Has(id))
            {
                trebuchetState = layout.投石机.组件.Get(id, layout.投石机.State);
            }
            if (kind == EntityKind.Villager && layout.修理.组件.Has(id))
            {
                repairState = layout.修理.组件.Get(id, layout.修理.State);
                repairTarget = layout.修理.组件.Get(id, layout.修理.TargetBase);
            }
            if (kind == EntityKind.Building)
            {
                buildingType = layout.建筑.组件.Get(id, layout.建筑.BuildingType);
                width = layout.建筑.组件.Get(id, layout.建筑.SizeWidth);
                height = layout.建筑.组件.Get(id, layout.建筑.SizeHeight);
                buildingState = layout.建筑.组件.Get(id, layout.建筑.State);
                buildingProgress = layout.建筑.组件.Get(id, layout.建筑.Progress);
                buildingMaxProgress = layout.建筑.组件.Get(id, layout.建筑.MaxProgress);
                if (BuildingTypes.IsGate(buildingType))
                {
                    gateState = layout.建筑.组件.Get(id, layout.建筑.GateState);
                }
                if (buildingType == BuildingTypes.Tower)
                {
                    towerLevel = layout.建筑.组件.Get(id, layout.建筑.TowerLevel);
                }
                if (layout.驻军.组件.Has(id))
                {
                    garrisonCount = layout.驻军.组件.Get(id, layout.驻军.Count);
                    garrisonCapacity = layout.驻军.组件.Get(id, layout.驻军.Capacity);
                }
                if (layout.生产.组件.Has(id))
                {
                    prodUnitType = layout.生产.组件.Get(id, layout.生产.ProdCurrent);
                    prodTicksLeft = layout.生产.组件.Get(id, layout.生产.ProdTicksLeft);
                    prodTicksTotal = layout.生产.组件.Get(id, layout.生产.ProdTicksTotal);
                    prodQueueCount = layout.生产.组件.Get(id, layout.生产.ProdQueueCount);
                    prodRepeat = layout.生产.组件.Get(id, layout.生产.ProdRepeat);
                }
                // 每建筑研究进度随实体快照下发，客户端可据此并行展示各建筑研究。
                if (layout.研究槽.组件.Has(id))
                {
                    researchKind = layout.研究槽.组件.Get(id, layout.研究槽.ResearchKind);
                    researchTarget = layout.研究槽.组件.Get(id, layout.研究槽.ResearchTarget);
                    researchProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchProgress);
                    researchMaxProgress = layout.研究槽.组件.Get(id, layout.研究槽.ResearchMaxProgress);
                }
            }
            if (layout.集结点.组件.Has(id))
            {
                long storedTarget = layout.集结点.组件.Get(id, layout.集结点.RallyTarget);
                // 目标实体已消失时不再下发集结点：表现层据此清除失效旗帜。
                if (storedTarget < 0 || world.IsAlive(storedTarget))
                {
                    rallyX = layout.集结点.组件.Get(id, layout.集结点.RallyX);
                    rallyY = layout.集结点.组件.Get(id, layout.集结点.RallyY);
                    rallyTarget = storedTarget;
                }
            }
            if (layout.运输.组件.Has(id))
            {
                transportCount = layout.运输.组件.Get(id, layout.运输.Count);
                transportCapacity = layout.运输.组件.Get(id, layout.运输.Capacity);
            }
            entities.Add(new EntitySnapshot(
                id,
                layout.位置.组件.Get(id, layout.位置.X),
                layout.位置.组件.Get(id, layout.位置.Y),
                team,
                kind,
                hp,
                nodeType,
                nodeSubtype,
                nodeRemaining,
                gatherState,
                carryType,
                carryAmount,
                buildingType,
                width,
                height,
                buildingState,
                buildingProgress,
                buildingMaxProgress,
                garrisonCount,
                garrisonCapacity,
                repairState,
                repairTarget,
                gateState,
                unitType,
                maxHp,
                prodUnitType,
                prodTicksLeft,
                prodTicksTotal,
                prodQueueCount,
                prodRepeat,
                transportCount,
                transportCapacity,
                trebuchetState,
                damage,
                armorMelee,
                armorPierce,
                armorSiege,
                rangeMin,
                rangeMax,
                cooldown,
                speed,
                researchKind,
                researchTarget,
                researchProgress,
                researchMaxProgress,
                towerLevel,
                moving,
                constructing,
                rallyX,
                rallyY,
                rallyTarget));
        }
        var frame = new SnapshotFrame { Tick = world.Tick, Turn = turn, Entities = entities.ToArray() };
        frame.PlayerTeams = world.Teams.Snapshot();
        if (vision != null)
        {
            frame.VisionWidth = vision.Width;
            frame.VisionHeight = vision.Height;
            frame.VisionStates = vision.States();
            frame.HasVision = true;
        }
        if (match != null)
        {
            frame.Phase = match.Phase;
            frame.WinnerTeam = match.WinnerTeam;
            frame.Reason = match.Reason;
            frame.EndTick = match.EndTick;
            frame.RuleMask = (long)match.Config.Rules;
            frame.WonderHoldTicks = match.Config.WonderHoldTicks;
            frame.RelicHoldTicks = match.Config.RelicHoldTicks;
            frame.ScoreTickLimit = match.Config.ScoreTickLimit;
            var players = new PlayerSnapshot[match.PlayerCount];
            for (long team = 0; team < match.PlayerCount; team++)
            {
                PlayerState player = match.Player(team);
                long progressEntity = PlayerProgress.FindEntity(world, team);
                long age = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Age)
                    : TechCatalog.AgeDark;
                long research = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.Research)
                    : 0;
                long researchHigh = progressEntity >= 0
                    ? layout.玩家进度.组件.Get(progressEntity, layout.玩家进度.ResearchHigh)
                    : 0;
                // 玩家级研究态取该玩家第一项进行中的研究，供旧 HUD 单槽展示；每建筑细节见实体快照。
                ResearchSystem.TryGetActive(
                    world,
                    team,
                    out long researchKind,
                    out long researchTarget,
                    out long researchProgress,
                    out long researchMaxProgress);
                long wood = 0;
                long food = 0;
                long gold = 0;
                long stone = 0;
                if (inventories.TryGetValue(team, out long inventory))
                {
                    wood = layout.资源.组件.Get(inventory, layout.资源.Wood);
                    food = layout.资源.组件.Get(inventory, layout.资源.Food);
                    gold = layout.资源.组件.Get(inventory, layout.资源.Gold);
                    stone = layout.资源.组件.Get(inventory, layout.资源.Stone);
                }
                players[team] = new PlayerSnapshot(
                    team,
                    player.Defeated ? 1 : 0,
                    player.Winner ? 1 : 0,
                    player.Score,
                    player.Participants,
                    age,
                    research,
                    researchHigh,
                    researchKind,
                    researchTarget,
                    researchProgress,
                    researchMaxProgress,
                    wood,
                    food,
                    gold,
                    stone,
                    MarketSystem.Rate(world, team, GameSim.ResourceWood),
                    MarketSystem.Rate(world, team, GameSim.ResourceFood),
                    MarketSystem.Rate(world, team, GameSim.ResourceGold),
                    MarketSystem.Rate(world, team, GameSim.ResourceStone),
                    PopulationSystem.Used(world, team),
                    PopulationSystem.Cap(world, team),
                    match.Kills[team],
                    match.Losses[team],
                    match.Gathered[team],
                    match.MilitaryScore[team],
                    match.EconomyScore[team],
                    match.TechScore[team],
                    player.WonderHold,
                    player.RelicHold,
                    kingsAlive.Length > 0 && kingsAlive[team] ? 1 : 0,
                    player.HadKing ? 1 : 0);
            }
            frame.Players = players;
            frame.HasHistory = match.HistoryTicks.Count > 0;
            frame.HistoryTicks = match.HistoryTicks.ToArray();
            frame.HistoryScores = match.HistoryScores.ToArray();
        }
        return frame;
    }

    /// <summary>
    /// 从同 tick 的全量快照按观察方视野裁剪。全量快照的实体、玩家与市场价格只构建一次，
    /// 各连接只复用它并按队伍裁剪实体，避免每个观察者都重新遍历世界、重算玩家派生数据。
    /// </summary>
    public static SnapshotFrame Filter(SimWorld world, SnapshotFrame full, VisionGrid vision, long viewerTeam)
    {
        var layout = new SnapshotLayout(world);
        List<EntitySnapshot> kept = _entityBuffer ??= new List<EntitySnapshot>();
        kept.Clear();
        foreach (EntitySnapshot entity in full.Entities)
        {
            if (ShouldInclude(entity.Id, vision, viewerTeam, layout))
            {
                kept.Add(entity);
            }
        }
        return new SnapshotFrame
        {
            Tick = full.Tick,
            Turn = full.Turn,
            Phase = full.Phase,
            WinnerTeam = full.WinnerTeam,
            Reason = full.Reason,
            EndTick = full.EndTick,
            RuleMask = full.RuleMask,
            WonderHoldTicks = full.WonderHoldTicks,
            RelicHoldTicks = full.RelicHoldTicks,
            ScoreTickLimit = full.ScoreTickLimit,
            Players = full.Players,
            PlayerTeams = full.PlayerTeams,
            HasHistory = full.HasHistory,
            HistoryTicks = full.HistoryTicks,
            HistoryScores = full.HistoryScores,
            Entities = kept.ToArray(),
            VisionWidth = vision.Width,
            VisionHeight = vision.Height,
            HasVision = true,
            VisionStates = vision.States(),
        };
    }

    /// <summary>
    /// 快照里的兵种编号：战斗单位取战斗列；不带战斗的采集单位按通行域区分，
    /// 水面采集者标记为渔船，其余（村民）沿用村民编号。
    /// </summary>
    private static long ResolveUnitType(long id, in SnapshotLayout layout)
    {
        if (layout.战斗.组件.Has(id))
        {
            return layout.战斗.组件.Get(id, layout.战斗.UnitType);
        }
        if (!layout.采集.组件.Has(id))
        {
            return -1;
        }
        bool isWaterGatherer = layout.领域.组件.Has(id)
            && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water;
        return isWaterGatherer ? UnitDefs.FishingShip : UnitDefs.Villager;
    }

    private static long ClassifyEntity(long id, in SnapshotLayout layout)
    {
        // 农田同时持有 Building 与 ResourceNode：先判建筑，否则会被当成普通资源点丢掉建筑字段。
        if (layout.建筑.组件.Has(id))
        {
            return EntityKind.Building;
        }
        if (layout.资源节点.组件.Has(id))
        {
            return EntityKind.ResourceNode;
        }
        if (layout.猎物.组件.Has(id))
        {
            return EntityKind.HuntingAnimal;
        }
        if (layout.投放点.组件.Has(id))
        {
            return EntityKind.DropSite;
        }
        if (layout.采集.组件.Has(id))
        {
            return EntityKind.Villager;
        }
        if (layout.僧侣.组件.Has(id))
        {
            return EntityKind.Monk;
        }
        if (layout.圣物.组件.Has(id))
        {
            return EntityKind.Relic;
        }
        if (layout.圣物槽.组件.Has(id))
        {
            return EntityKind.RelicSlot;
        }
        if (layout.贸易.组件.Has(id))
        {
            return layout.领域.组件.Has(id)
                && layout.领域.组件.Get(id, layout.领域.DomainId) == MovementDomain.Water
                ? EntityKind.TradeShip
                : EntityKind.TradeCart;
        }
        if (layout.运输.组件.Has(id))
        {
            return EntityKind.TransportShip;
        }
        if (layout.战斗.组件.Has(id))
        {
            return EntityKind.Unit;
        }
        return EntityKind.Inventory;
    }

    /// <summary>按观察者玩家裁剪快照：己方恒可见，中立与静态建筑按已探索，敌方单位仅当前可见。</summary>
    public static bool ShouldInclude(SimWorld world, long id, VisionGrid vision, long viewerTeam) =>
        ShouldInclude(id, vision, viewerTeam, new SnapshotLayout(world));

    /// <summary>单次调用场景建一套 layout；批量循环请先 <see cref="CreateLayout"/> 再复用重载。</summary>
    internal static SnapshotLayout CreateLayout(SimWorld world) => new(world);

    internal static bool ShouldInclude(long id, VisionGrid vision, long viewerTeam, in SnapshotLayout layout)
    {
        int tileX = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.X));
        int tileY = (int)Fixed.ToInt(layout.位置.组件.Get(id, layout.位置.Y));
        bool hasTeam = layout.阵营.组件.Has(id);
        if (hasTeam && layout.阵营.组件.Get(id, layout.阵营.TeamId) == viewerTeam)
        {
            return true;
        }
        if (!hasTeam)
        {
            return vision.IsExplored(tileX, tileY);
        }
        bool structure = layout.建筑.组件.Has(id)
            || layout.奇观.组件.Has(id)
            || layout.圣物槽.组件.Has(id);
        if (structure)
        {
            return vision.IsExplored(tileX, tileY);
        }
        return vision.VisibleAt(tileX, tileY);
    }

    public byte[] Encode()
    {
        byte[] buffer = EncodeToBuffer(out int length);
        var result = new byte[length];
        System.Buffer.BlockCopy(buffer, 0, result, 0, length);
        return result;
    }

    /// <summary>写入可复用的内部缓冲，返回起始缓冲与有效长度；调用方须在下一次 EncodeToBuffer 前用完。</summary>
    public byte[] EncodeToBuffer(out int length)
    {
        MemoryStream stream = _encodeStream ??= new MemoryStream(64 * 1024);
        stream.SetLength(0);
        stream.Position = 0;
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Tick);
            writer.Write(Turn);
            writer.Write(Phase);
            writer.Write(WinnerTeam);
            writer.Write(Reason);
            writer.Write(EndTick);
            writer.Write(RuleMask);
            writer.Write(WonderHoldTicks);
            writer.Write(RelicHoldTicks);
            writer.Write(ScoreTickLimit);
            writer.Write(Delta);
            writer.Write(Players.Length);
            foreach (PlayerSnapshot player in Players)
            {
                writer.Write(player.Team);
                writer.Write(player.Defeated);
                writer.Write(player.Winner);
                writer.Write(player.Score);
                writer.Write(player.Participants);
                writer.Write(player.Age);
                writer.Write(player.Research);
                writer.Write(player.ResearchHigh);
                writer.Write(player.ResearchKind);
                writer.Write(player.ResearchTarget);
                writer.Write(player.ResearchProgress);
                writer.Write(player.ResearchMaxProgress);
                writer.Write(player.Wood);
                writer.Write(player.Food);
                writer.Write(player.Gold);
                writer.Write(player.Stone);
                writer.Write(player.MarketWood);
                writer.Write(player.MarketFood);
                writer.Write(player.MarketGold);
                writer.Write(player.MarketStone);
                writer.Write(player.PopulationUsed);
                writer.Write(player.PopulationCap);
                writer.Write(player.Kills);
                writer.Write(player.Losses);
                writer.Write(player.Gathered);
                writer.Write(player.ScoreMilitary);
                writer.Write(player.ScoreEconomy);
                writer.Write(player.ScoreTech);
                writer.Write(player.WonderHold);
                writer.Write(player.RelicHold);
                writer.Write(player.KingAlive);
                writer.Write(player.HadKing);
            }
            writer.Write(PlayerTeams.Length);
            foreach (long team in PlayerTeams)
            {
                writer.Write(team);
            }
            writer.Write(Entities.Length);
            for (int index = 0; index < Entities.Length; index++)
            {
                WriteEntity(writer, Entities[index], EntityMasks.Length == Entities.Length ? EntityMasks[index] : SnapshotDelta.AllFields);
            }
            writer.Write(RemovedEntities.Length);
            foreach (long removed in RemovedEntities)
            {
                writer.Write(removed);
            }
            writer.Write(VisionWidth);
            writer.Write(VisionHeight);
            writer.Write(HasVision);
            if (HasVision)
            {
                WriteVisionStates(writer, VisionStates);
            }
            writer.Write(HasHistory);
            if (HasHistory)
            {
                writer.Write(HistoryTicks.Length);
                for (int index = 0; index < HistoryTicks.Length; index++)
                {
                    writer.Write(HistoryTicks[index]);
                    long[] scores = HistoryScores.Length > index ? HistoryScores[index] : System.Array.Empty<long>();
                    writer.Write(scores.Length);
                    foreach (long score in scores)
                    {
                        writer.Write(score);
                    }
                }
            }
        }
        length = (int)stream.Length;
        return stream.GetBuffer();
    }

    /// <summary>按掩码写实体：Id 恒写，其余字段仅写掩码位为 1 的部分，掩码为全量时等价于完整字段。</summary>
    private static void WriteEntity(BinaryWriter writer, in EntitySnapshot entity, ulong mask)
    {
        writer.Write(entity.Id);
        writer.Write(mask);
        if ((mask & 1ul) != 0) writer.Write(entity.X);
        if ((mask & (1ul << 1)) != 0) writer.Write(entity.Y);
        if ((mask & (1ul << 2)) != 0) writer.Write(entity.Team);
        if ((mask & (1ul << 3)) != 0) writer.Write(entity.Kind);
        if ((mask & (1ul << 4)) != 0) writer.Write(entity.Hp);
        if ((mask & (1ul << 5)) != 0) writer.Write(entity.NodeType);
        if ((mask & (1ul << 6)) != 0) writer.Write(entity.NodeSubtype);
        if ((mask & (1ul << 7)) != 0) writer.Write(entity.NodeRemaining);
        if ((mask & (1ul << 8)) != 0) writer.Write(entity.GatherState);
        if ((mask & (1ul << 9)) != 0) writer.Write(entity.CarryType);
        if ((mask & (1ul << 10)) != 0) writer.Write(entity.CarryAmount);
        if ((mask & (1ul << 11)) != 0) writer.Write(entity.BuildingType);
        if ((mask & (1ul << 12)) != 0) writer.Write(entity.Width);
        if ((mask & (1ul << 13)) != 0) writer.Write(entity.Height);
        if ((mask & (1ul << 14)) != 0) writer.Write(entity.BuildingState);
        if ((mask & (1ul << 15)) != 0) writer.Write(entity.BuildingProgress);
        if ((mask & (1ul << 16)) != 0) writer.Write(entity.BuildingMaxProgress);
        if ((mask & (1ul << 17)) != 0) writer.Write(entity.GarrisonCount);
        if ((mask & (1ul << 18)) != 0) writer.Write(entity.GarrisonCapacity);
        if ((mask & (1ul << 19)) != 0) writer.Write(entity.RepairState);
        if ((mask & (1ul << 20)) != 0) writer.Write(entity.RepairTarget);
        if ((mask & (1ul << 21)) != 0) writer.Write(entity.GateState);
        if ((mask & (1ul << 22)) != 0) writer.Write(entity.UnitType);
        if ((mask & (1ul << 23)) != 0) writer.Write(entity.MaxHp);
        if ((mask & (1ul << 24)) != 0) writer.Write(entity.ProdUnitType);
        if ((mask & (1ul << 25)) != 0) writer.Write(entity.ProdTicksLeft);
        if ((mask & (1ul << 26)) != 0) writer.Write(entity.ProdTicksTotal);
        if ((mask & (1ul << 27)) != 0) writer.Write(entity.ProdQueueCount);
        if ((mask & (1ul << 28)) != 0) writer.Write(entity.ProdRepeat);
        if ((mask & (1ul << 29)) != 0) writer.Write(entity.TransportCount);
        if ((mask & (1ul << 30)) != 0) writer.Write(entity.TransportCapacity);
        if ((mask & (1ul << 31)) != 0) writer.Write(entity.TrebuchetState);
        if ((mask & (1ul << 32)) != 0) writer.Write(entity.Damage);
        if ((mask & (1ul << 33)) != 0) writer.Write(entity.ArmorMelee);
        if ((mask & (1ul << 34)) != 0) writer.Write(entity.ArmorPierce);
        if ((mask & (1ul << 35)) != 0) writer.Write(entity.ArmorSiege);
        if ((mask & (1ul << 36)) != 0) writer.Write(entity.RangeMin);
        if ((mask & (1ul << 37)) != 0) writer.Write(entity.RangeMax);
        if ((mask & (1ul << 38)) != 0) writer.Write(entity.Cooldown);
        if ((mask & (1ul << 39)) != 0) writer.Write(entity.Speed);
        if ((mask & (1ul << 40)) != 0) writer.Write(entity.ResearchKind);
        if ((mask & (1ul << 41)) != 0) writer.Write(entity.ResearchTarget);
        if ((mask & (1ul << 42)) != 0) writer.Write(entity.ResearchProgress);
        if ((mask & (1ul << 43)) != 0) writer.Write(entity.ResearchMaxProgress);
        if ((mask & (1ul << 44)) != 0) writer.Write(entity.TowerLevel);
        if ((mask & (1ul << 45)) != 0) writer.Write(entity.Moving);
        if ((mask & (1ul << 46)) != 0) writer.Write(entity.Constructing);
        if ((mask & (1ul << 47)) != 0) writer.Write(entity.RallyX);
        if ((mask & (1ul << 48)) != 0) writer.Write(entity.RallyY);
        if ((mask & (1ul << 49)) != 0) writer.Write(entity.RallyTarget);
    }

    private static EntitySnapshot ReadEntity(BinaryReader reader, long id, in EntitySnapshot baseline)
    {
        ulong mask = reader.ReadUInt64();
        long x = baseline.X;
        long y = baseline.Y;
        long team = baseline.Team;
        long kind = baseline.Kind;
        long hp = baseline.Hp;
        long nodeType = baseline.NodeType;
        long nodeSubtype = baseline.NodeSubtype;
        long nodeRemaining = baseline.NodeRemaining;
        long gatherState = baseline.GatherState;
        long carryType = baseline.CarryType;
        long carryAmount = baseline.CarryAmount;
        long buildingType = baseline.BuildingType;
        long width = baseline.Width;
        long height = baseline.Height;
        long buildingState = baseline.BuildingState;
        long buildingProgress = baseline.BuildingProgress;
        long buildingMaxProgress = baseline.BuildingMaxProgress;
        long garrisonCount = baseline.GarrisonCount;
        long garrisonCapacity = baseline.GarrisonCapacity;
        long repairState = baseline.RepairState;
        long repairTarget = baseline.RepairTarget;
        long gateState = baseline.GateState;
        long unitType = baseline.UnitType;
        long maxHp = baseline.MaxHp;
        long prodUnitType = baseline.ProdUnitType;
        long prodTicksLeft = baseline.ProdTicksLeft;
        long prodTicksTotal = baseline.ProdTicksTotal;
        long prodQueueCount = baseline.ProdQueueCount;
        long prodRepeat = baseline.ProdRepeat;
        long transportCount = baseline.TransportCount;
        long transportCapacity = baseline.TransportCapacity;
        long trebuchetState = baseline.TrebuchetState;
        long damage = baseline.Damage;
        long armorMelee = baseline.ArmorMelee;
        long armorPierce = baseline.ArmorPierce;
        long armorSiege = baseline.ArmorSiege;
        long rangeMin = baseline.RangeMin;
        long rangeMax = baseline.RangeMax;
        long cooldown = baseline.Cooldown;
        long speed = baseline.Speed;
        long researchKind = baseline.ResearchKind;
        long researchTarget = baseline.ResearchTarget;
        long researchProgress = baseline.ResearchProgress;
        long researchMaxProgress = baseline.ResearchMaxProgress;
        long towerLevel = baseline.TowerLevel;
        long moving = baseline.Moving;
        long constructing = baseline.Constructing;
        long rallyX = baseline.RallyX;
        long rallyY = baseline.RallyY;
        long rallyTarget = baseline.RallyTarget;
        if ((mask & 1ul) != 0) x = reader.ReadInt64();
        if ((mask & (1ul << 1)) != 0) y = reader.ReadInt64();
        if ((mask & (1ul << 2)) != 0) team = reader.ReadInt64();
        if ((mask & (1ul << 3)) != 0) kind = reader.ReadInt64();
        if ((mask & (1ul << 4)) != 0) hp = reader.ReadInt64();
        if ((mask & (1ul << 5)) != 0) nodeType = reader.ReadInt64();
        if ((mask & (1ul << 6)) != 0) nodeSubtype = reader.ReadInt64();
        if ((mask & (1ul << 7)) != 0) nodeRemaining = reader.ReadInt64();
        if ((mask & (1ul << 8)) != 0) gatherState = reader.ReadInt64();
        if ((mask & (1ul << 9)) != 0) carryType = reader.ReadInt64();
        if ((mask & (1ul << 10)) != 0) carryAmount = reader.ReadInt64();
        if ((mask & (1ul << 11)) != 0) buildingType = reader.ReadInt64();
        if ((mask & (1ul << 12)) != 0) width = reader.ReadInt64();
        if ((mask & (1ul << 13)) != 0) height = reader.ReadInt64();
        if ((mask & (1ul << 14)) != 0) buildingState = reader.ReadInt64();
        if ((mask & (1ul << 15)) != 0) buildingProgress = reader.ReadInt64();
        if ((mask & (1ul << 16)) != 0) buildingMaxProgress = reader.ReadInt64();
        if ((mask & (1ul << 17)) != 0) garrisonCount = reader.ReadInt64();
        if ((mask & (1ul << 18)) != 0) garrisonCapacity = reader.ReadInt64();
        if ((mask & (1ul << 19)) != 0) repairState = reader.ReadInt64();
        if ((mask & (1ul << 20)) != 0) repairTarget = reader.ReadInt64();
        if ((mask & (1ul << 21)) != 0) gateState = reader.ReadInt64();
        if ((mask & (1ul << 22)) != 0) unitType = reader.ReadInt64();
        if ((mask & (1ul << 23)) != 0) maxHp = reader.ReadInt64();
        if ((mask & (1ul << 24)) != 0) prodUnitType = reader.ReadInt64();
        if ((mask & (1ul << 25)) != 0) prodTicksLeft = reader.ReadInt64();
        if ((mask & (1ul << 26)) != 0) prodTicksTotal = reader.ReadInt64();
        if ((mask & (1ul << 27)) != 0) prodQueueCount = reader.ReadInt64();
        if ((mask & (1ul << 28)) != 0) prodRepeat = reader.ReadInt64();
        if ((mask & (1ul << 29)) != 0) transportCount = reader.ReadInt64();
        if ((mask & (1ul << 30)) != 0) transportCapacity = reader.ReadInt64();
        if ((mask & (1ul << 31)) != 0) trebuchetState = reader.ReadInt64();
        if ((mask & (1ul << 32)) != 0) damage = reader.ReadInt64();
        if ((mask & (1ul << 33)) != 0) armorMelee = reader.ReadInt64();
        if ((mask & (1ul << 34)) != 0) armorPierce = reader.ReadInt64();
        if ((mask & (1ul << 35)) != 0) armorSiege = reader.ReadInt64();
        if ((mask & (1ul << 36)) != 0) rangeMin = reader.ReadInt64();
        if ((mask & (1ul << 37)) != 0) rangeMax = reader.ReadInt64();
        if ((mask & (1ul << 38)) != 0) cooldown = reader.ReadInt64();
        if ((mask & (1ul << 39)) != 0) speed = reader.ReadInt64();
        if ((mask & (1ul << 40)) != 0) researchKind = reader.ReadInt64();
        if ((mask & (1ul << 41)) != 0) researchTarget = reader.ReadInt64();
        if ((mask & (1ul << 42)) != 0) researchProgress = reader.ReadInt64();
        if ((mask & (1ul << 43)) != 0) researchMaxProgress = reader.ReadInt64();
        if ((mask & (1ul << 44)) != 0) towerLevel = reader.ReadInt64();
        if ((mask & (1ul << 45)) != 0) moving = reader.ReadInt64();
        if ((mask & (1ul << 46)) != 0) constructing = reader.ReadInt64();
        if ((mask & (1ul << 47)) != 0) rallyX = reader.ReadInt64();
        if ((mask & (1ul << 48)) != 0) rallyY = reader.ReadInt64();
        if ((mask & (1ul << 49)) != 0) rallyTarget = reader.ReadInt64();
        return new EntitySnapshot(
            id, x, y, team, kind, hp, nodeType, nodeSubtype, nodeRemaining,
            gatherState, carryType, carryAmount, buildingType, width, height,
            buildingState, buildingProgress, buildingMaxProgress, garrisonCount,
            garrisonCapacity, repairState, repairTarget, gateState, unitType, maxHp,
            prodUnitType, prodTicksLeft, prodTicksTotal, prodQueueCount, prodRepeat,
            transportCount, transportCapacity, trebuchetState, damage, armorMelee,
            armorPierce, armorSiege, rangeMin, rangeMax, cooldown, speed,
            researchKind, researchTarget, researchProgress, researchMaxProgress, towerLevel,
            moving, constructing, rallyX, rallyY, rallyTarget);
    }

    private static void WriteVisionStates(BinaryWriter writer, byte[] states)
    {
        writer.Write(states.Length);
        if (states.Length == 0)
        {
            return;
        }
        int runCount = 0;
        for (int index = 0; index < states.Length;)
        {
            byte value = states[index];
            while (index < states.Length && states[index] == value)
            {
                index++;
            }
            runCount++;
        }
        bool useRle = runCount * 5 < states.Length;
        writer.Write(useRle);
        if (!useRle)
        {
            writer.Write(states);
            return;
        }
        writer.Write(runCount);
        for (int index = 0; index < states.Length;)
        {
            byte value = states[index];
            int runStart = index;
            while (index < states.Length && states[index] == value)
            {
                index++;
            }
            writer.Write(value);
            writer.Write(index - runStart);
        }
    }

    private static byte[] ReadVisionStates(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length == 0)
        {
            return System.Array.Empty<byte>();
        }
        if (!reader.ReadBoolean())
        {
            return reader.ReadBytes(length);
        }
        var states = new byte[length];
        int runCount = reader.ReadInt32();
        int offset = 0;
        for (int run = 0; run < runCount; run++)
        {
            byte value = reader.ReadByte();
            int count = reader.ReadInt32();
            System.Array.Fill(states, value, offset, count);
            offset += count;
        }
        return states;
    }

    /// <summary>
    /// 解码快照。增量帧的字段掩码需要基线恢复：<paramref name="previous"/> 必须是客户端上一帧合并后的
    /// 完整快照；关键帧（Delta=false）可传 null。
    /// </summary>
    public static SnapshotFrame Decode(byte[] data, SnapshotFrame? previous = null)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new SnapshotFrame
        {
            Tick = reader.ReadInt64(),
            Turn = reader.ReadInt64(),
            Phase = reader.ReadInt64(),
            WinnerTeam = reader.ReadInt64(),
            Reason = reader.ReadInt64(),
            EndTick = reader.ReadInt64(),
            RuleMask = reader.ReadInt64(),
            WonderHoldTicks = reader.ReadInt64(),
            RelicHoldTicks = reader.ReadInt64(),
            ScoreTickLimit = reader.ReadInt64(),
            Delta = reader.ReadBoolean(),
        };
        Dictionary<long, EntitySnapshot>? baselines = null;
        if (frame.Delta && previous != null)
        {
            baselines = new Dictionary<long, EntitySnapshot>(previous.Entities.Length);
            foreach (EntitySnapshot entity in previous.Entities)
            {
                baselines[entity.Id] = entity;
            }
        }
        int playerCount = reader.ReadInt32();
        var players = new PlayerSnapshot[playerCount];
        for (int index = 0; index < playerCount; index++)
        {
            players[index] = new PlayerSnapshot(
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64());
        }
        frame.Players = players;
        int teamCount = reader.ReadInt32();
        if (teamCount < 0)
        {
            throw new InvalidDataException("快照队伍映射长度非法");
        }
        var playerTeams = new long[teamCount];
        for (int index = 0; index < teamCount; index++)
        {
            playerTeams[index] = reader.ReadInt64();
        }
        frame.PlayerTeams = playerTeams;
        int count = reader.ReadInt32();
        var entities = new EntitySnapshot[count];
        for (int index = 0; index < count; index++)
        {
            long id = reader.ReadInt64();
            EntitySnapshot baseline = default;
            if (baselines != null)
            {
                baselines.TryGetValue(id, out baseline);
            }
            entities[index] = ReadEntity(reader, id, baseline);
        }
        frame.Entities = entities;
        int removedCount = reader.ReadInt32();
        var removed = new long[removedCount];
        for (int index = 0; index < removedCount; index++)
        {
            removed[index] = reader.ReadInt64();
        }
        frame.RemovedEntities = removed;
        frame.VisionWidth = reader.ReadInt64();
        frame.VisionHeight = reader.ReadInt64();
        frame.HasVision = reader.ReadBoolean();
        frame.VisionStates = frame.HasVision ? ReadVisionStates(reader) : System.Array.Empty<byte>();
        frame.HasHistory = reader.ReadBoolean();
        if (frame.HasHistory)
        {
            int samples = reader.ReadInt32();
            frame.HistoryTicks = new long[samples];
            frame.HistoryScores = new long[samples][];
            for (int index = 0; index < samples; index++)
            {
                frame.HistoryTicks[index] = reader.ReadInt64();
                int scores = reader.ReadInt32();
                var values = new long[scores];
                for (int scoreIndex = 0; scoreIndex < scores; scoreIndex++)
                {
                    values[scoreIndex] = reader.ReadInt64();
                }
                frame.HistoryScores[index] = values;
            }
        }
        return frame;
    }

    /// <summary>把增量帧合并到上一帧完整快照：替换变化实体、删除消失实体；视野未下发时沿用上一帧。</summary>
    public SnapshotFrame Merge(SnapshotFrame previous)
    {
        if (!Delta)
        {
            return this;
        }
        var removed = new HashSet<long>(RemovedEntities);
        var changed = new Dictionary<long, EntitySnapshot>(Entities.Length);
        foreach (EntitySnapshot entity in Entities)
        {
            changed[entity.Id] = entity;
        }
        var merged = new EntitySnapshot[previous.Entities.Length + Entities.Length];
        int count = 0;
        foreach (EntitySnapshot entity in previous.Entities)
        {
            if (removed.Contains(entity.Id))
            {
                continue;
            }
            merged[count++] = changed.TryGetValue(entity.Id, out EntitySnapshot updated) ? updated : entity;
            changed.Remove(entity.Id);
        }
        foreach (EntitySnapshot entity in changed.Values)
        {
            merged[count++] = entity;
        }
        System.Array.Resize(ref merged, count);
        return new SnapshotFrame
        {
            Tick = Tick,
            Turn = Turn,
            Phase = Phase,
            WinnerTeam = WinnerTeam,
            Reason = Reason,
            EndTick = EndTick,
            RuleMask = RuleMask,
            WonderHoldTicks = WonderHoldTicks,
            RelicHoldTicks = RelicHoldTicks,
            ScoreTickLimit = ScoreTickLimit,
            Players = Players,
            PlayerTeams = PlayerTeams.Length > 0 ? PlayerTeams : previous.PlayerTeams,
            HasHistory = HasHistory || previous.HasHistory,
            HistoryTicks = HasHistory ? HistoryTicks : previous.HistoryTicks,
            HistoryScores = HasHistory ? HistoryScores : previous.HistoryScores,
            Entities = merged,
            VisionWidth = HasVision ? VisionWidth : previous.VisionWidth,
            VisionHeight = HasVision ? VisionHeight : previous.VisionHeight,
            HasVision = HasVision || previous.HasVision,
            VisionStates = HasVision ? VisionStates : previous.VisionStates,
        };
    }
}

/// <summary>
/// 每条连接一份的增量编码器：首次下发关键帧，其后只下发新增/变化实体（按字段掩码）、消失实体 id，
/// 视野位图仅在内容变化时附带。变化检测只做整数比较，不改变模拟状态。
/// </summary>
public sealed class SnapshotDelta
{
    /// <summary>实体全部 50 个可变字段的掩码（Id 恒写，不占位）。</summary>
    public const ulong AllFields = (1ul << 50) - 1ul;

    private readonly Dictionary<long, EntitySnapshot> _previous = new();
    private readonly HashSet<long> _currentIds = new();
    private readonly List<EntitySnapshot> _changed = new();
    private readonly List<ulong> _masks = new();
    private readonly List<long> _removed = new();
    private byte[]? _vision;
    private int _historyCount = -1;
    private long _historyLastTick = -1;

    /// <summary>丢弃已发送状态：下一次 <see cref="Build"/> 强制关键帧（慢客户端丢帧或重连时调用）。</summary>
    public void Reset()
    {
        _previous.Clear();
        _vision = null;
        _historyCount = -1;
        _historyLastTick = -1;
    }

    public SnapshotFrame Build(SnapshotFrame current)
    {
        bool keyframe = _previous.Count == 0;
        _currentIds.Clear();
        _changed.Clear();
        _masks.Clear();
        _removed.Clear();
        foreach (EntitySnapshot entity in current.Entities)
        {
            _currentIds.Add(entity.Id);
            if (keyframe)
            {
                _changed.Add(entity);
                _masks.Add(AllFields);
                continue;
            }
            if (!_previous.TryGetValue(entity.Id, out EntitySnapshot previous))
            {
                _changed.Add(entity);
                _masks.Add(AllFields);
            }
            else if (!previous.SameAs(entity))
            {
                _changed.Add(entity);
                _masks.Add(DiffMask(previous, entity));
            }
        }
        if (!keyframe)
        {
            foreach (long id in _previous.Keys)
            {
                if (!_currentIds.Contains(id))
                {
                    _removed.Add(id);
                }
            }
        }
        foreach (EntitySnapshot entity in _changed)
        {
            _previous[entity.Id] = entity;
        }
        foreach (long id in _removed)
        {
            _previous.Remove(id);
        }
        bool visionChanged = current.HasVision
            && (keyframe || _vision == null || !SameBytes(_vision, current.VisionStates));
        if (visionChanged)
        {
            _vision = current.VisionStates;
        }
        long historyLastTick = current.HistoryTicks.Length > 0
            ? current.HistoryTicks[current.HistoryTicks.Length - 1]
            : -1;
        bool historyChanged = keyframe
            || current.HistoryTicks.Length != _historyCount
            || historyLastTick != _historyLastTick;
        if (historyChanged)
        {
            _historyCount = current.HistoryTicks.Length;
            _historyLastTick = historyLastTick;
        }
        return new SnapshotFrame
        {
            Tick = current.Tick,
            Turn = current.Turn,
            Phase = current.Phase,
            WinnerTeam = current.WinnerTeam,
            Reason = current.Reason,
            EndTick = current.EndTick,
            RuleMask = current.RuleMask,
            WonderHoldTicks = current.WonderHoldTicks,
            RelicHoldTicks = current.RelicHoldTicks,
            ScoreTickLimit = current.ScoreTickLimit,
            Players = current.Players,
            PlayerTeams = current.PlayerTeams,
            HasHistory = historyChanged,
            HistoryTicks = historyChanged ? current.HistoryTicks : System.Array.Empty<long>(),
            HistoryScores = historyChanged ? current.HistoryScores : System.Array.Empty<long[]>(),
            Delta = !keyframe,
            Entities = _changed.ToArray(),
            EntityMasks = _masks.ToArray(),
            RemovedEntities = _removed.ToArray(),
            VisionWidth = current.VisionWidth,
            VisionHeight = current.VisionHeight,
            HasVision = visionChanged,
            VisionStates = visionChanged ? _vision! : System.Array.Empty<byte>(),
        };
    }

    private static ulong DiffMask(in EntitySnapshot previous, in EntitySnapshot current)
    {
        ulong mask = 0;
        if (current.X != previous.X) mask |= 1ul;
        if (current.Y != previous.Y) mask |= 1ul << 1;
        if (current.Team != previous.Team) mask |= 1ul << 2;
        if (current.Kind != previous.Kind) mask |= 1ul << 3;
        if (current.Hp != previous.Hp) mask |= 1ul << 4;
        if (current.NodeType != previous.NodeType) mask |= 1ul << 5;
        if (current.NodeSubtype != previous.NodeSubtype) mask |= 1ul << 6;
        if (current.NodeRemaining != previous.NodeRemaining) mask |= 1ul << 7;
        if (current.GatherState != previous.GatherState) mask |= 1ul << 8;
        if (current.CarryType != previous.CarryType) mask |= 1ul << 9;
        if (current.CarryAmount != previous.CarryAmount) mask |= 1ul << 10;
        if (current.BuildingType != previous.BuildingType) mask |= 1ul << 11;
        if (current.Width != previous.Width) mask |= 1ul << 12;
        if (current.Height != previous.Height) mask |= 1ul << 13;
        if (current.BuildingState != previous.BuildingState) mask |= 1ul << 14;
        if (current.BuildingProgress != previous.BuildingProgress) mask |= 1ul << 15;
        if (current.BuildingMaxProgress != previous.BuildingMaxProgress) mask |= 1ul << 16;
        if (current.GarrisonCount != previous.GarrisonCount) mask |= 1ul << 17;
        if (current.GarrisonCapacity != previous.GarrisonCapacity) mask |= 1ul << 18;
        if (current.RepairState != previous.RepairState) mask |= 1ul << 19;
        if (current.RepairTarget != previous.RepairTarget) mask |= 1ul << 20;
        if (current.GateState != previous.GateState) mask |= 1ul << 21;
        if (current.UnitType != previous.UnitType) mask |= 1ul << 22;
        if (current.MaxHp != previous.MaxHp) mask |= 1ul << 23;
        if (current.ProdUnitType != previous.ProdUnitType) mask |= 1ul << 24;
        if (current.ProdTicksLeft != previous.ProdTicksLeft) mask |= 1ul << 25;
        if (current.ProdTicksTotal != previous.ProdTicksTotal) mask |= 1ul << 26;
        if (current.ProdQueueCount != previous.ProdQueueCount) mask |= 1ul << 27;
        if (current.ProdRepeat != previous.ProdRepeat) mask |= 1ul << 28;
        if (current.TransportCount != previous.TransportCount) mask |= 1ul << 29;
        if (current.TransportCapacity != previous.TransportCapacity) mask |= 1ul << 30;
        if (current.TrebuchetState != previous.TrebuchetState) mask |= 1ul << 31;
        if (current.Damage != previous.Damage) mask |= 1ul << 32;
        if (current.ArmorMelee != previous.ArmorMelee) mask |= 1ul << 33;
        if (current.ArmorPierce != previous.ArmorPierce) mask |= 1ul << 34;
        if (current.ArmorSiege != previous.ArmorSiege) mask |= 1ul << 35;
        if (current.RangeMin != previous.RangeMin) mask |= 1ul << 36;
        if (current.RangeMax != previous.RangeMax) mask |= 1ul << 37;
        if (current.Cooldown != previous.Cooldown) mask |= 1ul << 38;
        if (current.Speed != previous.Speed) mask |= 1ul << 39;
        if (current.ResearchKind != previous.ResearchKind) mask |= 1ul << 40;
        if (current.ResearchTarget != previous.ResearchTarget) mask |= 1ul << 41;
        if (current.ResearchProgress != previous.ResearchProgress) mask |= 1ul << 42;
        if (current.ResearchMaxProgress != previous.ResearchMaxProgress) mask |= 1ul << 43;
        if (current.TowerLevel != previous.TowerLevel) mask |= 1ul << 44;
        if (current.Moving != previous.Moving) mask |= 1ul << 45;
        if (current.Constructing != previous.Constructing) mask |= 1ul << 46;
        if (current.RallyX != previous.RallyX) mask |= 1ul << 47;
        if (current.RallyY != previous.RallyY) mask |= 1ul << 48;
        if (current.RallyTarget != previous.RallyTarget) mask |= 1ul << 49;
        return mask;
    }

    private static bool SameBytes(byte[] left, byte[] right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        for (int index = 0; index < left.Length; index++)
        {
            if (left[index] != right[index])
            {
                return false;
            }
        }
        return true;
    }
}

public sealed class CommandFrame
{
    public long Player;
    public long Turn;
    public LockstepCommand[] Commands = System.Array.Empty<LockstepCommand>();

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Player);
            writer.Write(Turn);
            writer.Write(Commands.Length);
            foreach (LockstepCommand command in Commands)
            {
                writer.Write(command.Player);
                writer.Write(command.Kind);
                writer.Write(command.Entity);
                writer.Write(command.CellX);
                writer.Write(command.CellY);
                writer.Write(command.TargetEntity);
                writer.Write(command.DropEntity);
                writer.Write(command.Stance);
                writer.Write(command.Cell2X);
                writer.Write(command.Cell2Y);
                writer.Write(command.Aux);
                writer.Write(command.Queue);
            }
        }
        return stream.ToArray();
    }

    public static CommandFrame Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var frame = new CommandFrame { Player = reader.ReadInt64(), Turn = reader.ReadInt64() };
        int count = reader.ReadInt32();
        var commands = new LockstepCommand[count];
        for (int index = 0; index < count; index++)
        {
            commands[index] = new LockstepCommand(
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64(),
                reader.ReadInt64());
        }
        frame.Commands = commands;
        return frame;
    }
}

/// <summary>
/// 房间规则：容量决定最多可坐几个玩家位；地图、种子与胜利条件由房主在大厅里设置，
/// 开局时据此生成对局，不再写死阿拉伯地图与固定规则。
/// </summary>
public sealed class LobbyRules
{
    public int MaxPlayers = 4;
    public MapType Map = MapType.Arabia;
    public string MapName = "阿拉伯";
    public long Seed = 20261127;

    /// <summary>地图宽高，按格计；房主可在大厅按小/中/大档位调整。</summary>
    public int MapWidth = ArabiaMapGenerator.DefaultWidth;
    public int MapHeight = ArabiaMapGenerator.DefaultHeight;

    /// <summary>每名玩家的起始资源，缺省沿用单人的标准档位。</summary>
    public long StartingWood = MapSetup.StartingWood;
    public long StartingFood = MapSetup.StartingFood;
    public long StartingGold = MapSetup.StartingGold;
    public long StartingStone = MapSetup.StartingStone;

    /// <summary>开局起始时代，取 TechCatalog.Age* 常量。</summary>
    public int StartingAge = (int)TechCatalog.AgeDark;

    /// <summary>本局启用的胜利条件位掩码，房主可在大厅调整；至少保留一项。</summary>
    public VictoryCondition Rules = MatchConfig.Standard.Rules;

    /// <summary>本局「显示地图」档位，房主可在大厅调整，开局时同步给全房间。</summary>
    public VisionMode Visibility = VisionMode.Normal;

    /// <summary>地图类型的中文显示名。</summary>
    public static string MapNameOf(MapType type) => type switch
    {
        MapType.Islands => "岛屿",
        MapType.黑森林 => "黑森林",
        MapType.竞技场 => "竞技场",
        _ => "阿拉伯",
    };

    /// <summary>把地图类型写入并同步显示名。</summary>
    public void SetMap(MapType type)
    {
        Map = type;
        MapName = MapNameOf(type);
    }
}

public readonly struct LobbySlot
{
    public readonly long Seat;
    public readonly string Name;
    public readonly long Color;
    public readonly bool Ready;

    /// <summary>所属队伍（同盟分组）；默认等于座位，同值玩家互为同盟。</summary>
    public readonly long Team;

    /// <summary>所选文明 id。</summary>
    public readonly long Civ;

    public LobbySlot(long seat, string name, long color, bool ready, long team, long civ)
    {
        Seat = seat;
        Name = name;
        Color = color;
        Ready = ready;
        Team = team;
        Civ = civ;
    }
}

/// <summary>
/// 大厅帧：客户端上行加入/资料/准备/开始，服务器下行房间快照/开始通知/错误。
/// 对局开始后不再使用，改走 Welcome + StaticMap + Snapshot。
/// </summary>
public sealed class LobbyMessage
{
    public const byte KindJoin = 0;
    public const byte KindProfile = 1;
    public const byte KindStart = 2;
    public const byte KindRoom = 3;
    public const byte KindStartMatch = 4;
    public const byte KindError = 5;
    public const byte KindReady = 6;
    /// <summary>改某座位的队伍/文明：本人只能改自己，房主可改任意座位。</summary>
    public const byte KindSeat = 7;
    /// <summary>房主改地图与胜利条件。</summary>
    public const byte KindRules = 8;

    public byte Kind;
    public string Name = "";
    public long Color;
    public bool Ready;
    public string MapName = "";
    public string Error = "";
    public long HostSeat = -1;
    public bool Started;
    public LobbySlot[] Slots = System.Array.Empty<LobbySlot>();

    /// <summary>KindSeat 要修改的目标座位。</summary>
    public long Seat = -1;
    /// <summary>KindSeat 的目标队伍；KindRoom 回显房主规则时不用。</summary>
    public long Team;
    /// <summary>KindSeat 的目标文明。</summary>
    public long Civ;
    /// <summary>KindRules 的地图类型与胜利条件位掩码。</summary>
    public long MapType;
    public long RuleMask;

    /// <summary>KindRules 的其余房主设置：地图宽高、种子、起始资源与起始时代，KindRoom 一并回显。</summary>
    public long MapWidth;
    public long MapHeight;
    public long Seed;
    public long StartingWood;
    public long StartingFood;
    public long StartingGold;
    public long StartingStone;
    public long StartingAge;

    /// <summary>KindRules 的显示地图档位（AoeSim.VisionMode 整数值），KindRoom 一并回显。</summary>
    public long Visibility;

    public byte[] Encode()
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(Kind);
            writer.Write(Name);
            writer.Write(Color);
            writer.Write(Ready);
            writer.Write(MapName);
            writer.Write(Error);
            writer.Write(HostSeat);
            writer.Write(Started);
            writer.Write(Seat);
            writer.Write(Team);
            writer.Write(Civ);
            writer.Write(MapType);
            writer.Write(RuleMask);
            writer.Write(MapWidth);
            writer.Write(MapHeight);
            writer.Write(Seed);
            writer.Write(StartingWood);
            writer.Write(StartingFood);
            writer.Write(StartingGold);
            writer.Write(StartingStone);
            writer.Write(StartingAge);
            writer.Write(Visibility);
            writer.Write(Slots.Length);
            foreach (LobbySlot slot in Slots)
            {
                writer.Write(slot.Seat);
                writer.Write(slot.Name);
                writer.Write(slot.Color);
                writer.Write(slot.Ready);
                writer.Write(slot.Team);
                writer.Write(slot.Civ);
            }
        }
        return stream.ToArray();
    }

    public static LobbyMessage Decode(byte[] data)
    {
        using var stream = new MemoryStream(data);
        using var reader = new BinaryReader(stream, System.Text.Encoding.UTF8, leaveOpen: true);
        var message = new LobbyMessage
        {
            Kind = reader.ReadByte(),
            Name = reader.ReadString(),
            Color = reader.ReadInt64(),
            Ready = reader.ReadBoolean(),
            MapName = reader.ReadString(),
            Error = reader.ReadString(),
            HostSeat = reader.ReadInt64(),
            Started = reader.ReadBoolean(),
            Seat = reader.ReadInt64(),
            Team = reader.ReadInt64(),
            Civ = reader.ReadInt64(),
            MapType = reader.ReadInt64(),
            RuleMask = reader.ReadInt64(),
            MapWidth = reader.ReadInt64(),
            MapHeight = reader.ReadInt64(),
            Seed = reader.ReadInt64(),
            StartingWood = reader.ReadInt64(),
            StartingFood = reader.ReadInt64(),
            StartingGold = reader.ReadInt64(),
            StartingStone = reader.ReadInt64(),
            StartingAge = reader.ReadInt64(),
            Visibility = reader.ReadInt64(),
        };
        int count = reader.ReadInt32();
        var slots = new LobbySlot[count];
        for (int index = 0; index < count; index++)
        {
            slots[index] = new LobbySlot(
                reader.ReadInt64(), reader.ReadString(), reader.ReadInt64(), reader.ReadBoolean(),
                reader.ReadInt64(), reader.ReadInt64());
        }
        message.Slots = slots;
        return message;
    }
}
