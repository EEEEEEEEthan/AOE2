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
    public const int Version = 16;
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
        long researchMaxProgress)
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
        && ResearchMaxProgress == other.ResearchMaxProgress;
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

    /// <summary>快照构建入口一次性解析的组件与列句柄，实体循环内只做整型访问。</summary>
    internal readonly struct SnapshotLayout
    {
        public readonly ComponentAccess Resource;
        public readonly ComponentAccess Team;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Move;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess Combat;
        public readonly ComponentAccess ResourceNode;
        public readonly ComponentAccess HuntingAnimal;
        public readonly ComponentAccess Gather;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Garrison;
        public readonly ComponentAccess PlayerProgress;
        public readonly ComponentAccess Wonder;
        public readonly ComponentAccess King;
        public readonly ComponentAccess RelicSlot;
        public readonly ComponentAccess DropSite;
        public readonly ComponentAccess Monk;
        public readonly ComponentAccess Relic;
        public readonly ComponentAccess Trade;
        public readonly ComponentAccess Transport;
        public readonly ComponentAccess Production;
        public readonly ComponentAccess Trebuchet;
        public readonly ComponentAccess ResearchSlot;
        public readonly ComponentAccess Domain;
        public readonly int ResourceWood;
        public readonly int ResourceFood;
        public readonly int ResourceGold;
        public readonly int ResourceStone;
        public readonly int TeamId;
        public readonly int PositionX;
        public readonly int PositionY;
        public readonly int HealthHp;
        public readonly int HealthMaxHp;
        public readonly int CombatUnitType;
        public readonly int CombatDamage;
        public readonly int CombatArmorMelee;
        public readonly int CombatArmorPierce;
        public readonly int CombatArmorSiege;
        public readonly int CombatRangeMin;
        public readonly int CombatRangeMax;
        public readonly int CombatCooldown;
        public readonly int MoveSpeed;
        public readonly int NodeType;
        public readonly int NodeSubtype;
        public readonly int NodeRemaining;
        public readonly int Species;
        public readonly int GatherState;
        public readonly int CarryType;
        public readonly int CarryAmount;
        public readonly int RepairState;
        public readonly int RepairTarget;
        public readonly int BuildingType;
        public readonly int SizeWidth;
        public readonly int SizeHeight;
        public readonly int BuildingState;
        public readonly int BuildingProgress;
        public readonly int BuildingMaxProgress;
        public readonly int GateState;
        public readonly int GarrisonCount;
        public readonly int GarrisonCapacity;
        public readonly int ProdCurrent;
        public readonly int ProdTicksLeft;
        public readonly int ProdTicksTotal;
        public readonly int ProdQueueCount;
        public readonly int ProdRepeat;
        public readonly int TransportCount;
        public readonly int TransportCapacity;
        public readonly int TrebuchetState;
        public readonly int DomainId;
        public readonly int SlotResearchKind;
        public readonly int SlotResearchTarget;
        public readonly int SlotResearchProgress;
        public readonly int SlotResearchMaxProgress;
        public readonly int ProgressAge;
        public readonly int ProgressResearch;

        public SnapshotLayout(SimWorld world)
        {
            Resource = world.Access(SimComponents.Resource);
            Team = world.Access(SimComponents.Team);
            Position = world.Access(SimComponents.Position);
            Move = world.Access(SimComponents.Move);
            Health = world.Access(SimComponents.Health);
            Combat = world.Access(SimComponents.Combat);
            ResourceNode = world.Access(SimComponents.ResourceNode);
            HuntingAnimal = world.Access(SimComponents.HuntingAnimal);
            Gather = world.Access(SimComponents.Gather);
            Repair = world.Access(SimComponents.Repair);
            Building = world.Access(SimComponents.Building);
            Garrison = world.Access(SimComponents.Garrison);
            PlayerProgress = world.Access(SimComponents.PlayerProgress);
            Wonder = world.Access(SimComponents.Wonder);
            King = world.Access(SimComponents.King);
            RelicSlot = world.Access(SimComponents.RelicSlot);
            DropSite = world.Access(SimComponents.DropSite);
            Monk = world.Access(SimComponents.Monk);
            Relic = world.Access(SimComponents.Relic);
            Trade = world.Access(SimComponents.Trade);
            Transport = world.Access(SimComponents.Transport);
            Production = world.Access(SimComponents.Production);
            Trebuchet = world.Access(SimComponents.Trebuchet);
            ResearchSlot = world.Access(SimComponents.ResearchSlot);
            Domain = world.Access(SimComponents.Domain);
            ResourceWood = Resource.Column(SimComponents.Wood);
            ResourceFood = Resource.Column(SimComponents.Food);
            ResourceGold = Resource.Column(SimComponents.Gold);
            ResourceStone = Resource.Column(SimComponents.Stone);
            TeamId = Team.Column(SimComponents.TeamId);
            PositionX = Position.Column(SimComponents.X);
            PositionY = Position.Column(SimComponents.Y);
            HealthHp = Health.Column(SimComponents.Hp);
            HealthMaxHp = Health.Column(SimComponents.MaxHp);
            CombatUnitType = Combat.Column(SimComponents.UnitType);
            CombatDamage = Combat.Column(SimComponents.Damage);
            CombatArmorMelee = Combat.Column(SimComponents.ArmorMelee);
            CombatArmorPierce = Combat.Column(SimComponents.ArmorPierce);
            CombatArmorSiege = Combat.Column(SimComponents.ArmorSiege);
            CombatRangeMin = Combat.Column(SimComponents.RangeMin);
            CombatRangeMax = Combat.Column(SimComponents.RangeMax);
            CombatCooldown = Combat.Column(SimComponents.Cooldown);
            MoveSpeed = Move.Column(SimComponents.Speed);
            NodeType = ResourceNode.Column(SimComponents.NodeType);
            NodeSubtype = ResourceNode.Column(SimComponents.Subtype);
            NodeRemaining = ResourceNode.Column(SimComponents.Remaining);
            Species = HuntingAnimal.Column(SimComponents.Species);
            GatherState = Gather.Column(SimComponents.GatherState);
            CarryType = Gather.Column(SimComponents.CarryType);
            CarryAmount = Gather.Column(SimComponents.CarryAmount);
            RepairState = Repair.Column(SimComponents.State);
            RepairTarget = Repair.Column(SimComponents.TargetBase);
            BuildingType = Building.Column(SimComponents.BuildingType);
            SizeWidth = Building.Column(SimComponents.SizeWidth);
            SizeHeight = Building.Column(SimComponents.SizeHeight);
            BuildingState = Building.Column(SimComponents.State);
            BuildingProgress = Building.Column(SimComponents.Progress);
            BuildingMaxProgress = Building.Column(SimComponents.MaxProgress);
            GateState = Building.Column(SimComponents.GateState);
            GarrisonCount = Garrison.Column(SimComponents.Count);
            GarrisonCapacity = Garrison.Column(SimComponents.Capacity);
            ProdCurrent = Production.Column(SimComponents.ProdCurrent);
            ProdTicksLeft = Production.Column(SimComponents.ProdTicksLeft);
            ProdTicksTotal = Production.Column(SimComponents.ProdTicksTotal);
            ProdQueueCount = Production.Column(SimComponents.ProdQueueCount);
            ProdRepeat = Production.Column(SimComponents.ProdRepeat);
            TransportCount = Transport.Column(SimComponents.Count);
            TransportCapacity = Transport.Column(SimComponents.Capacity);
            TrebuchetState = Trebuchet.Column(SimComponents.State);
            DomainId = Domain.Column(SimComponents.DomainId);
            SlotResearchKind = ResearchSlot.Column(SimComponents.ResearchKind);
            SlotResearchTarget = ResearchSlot.Column(SimComponents.ResearchTarget);
            SlotResearchProgress = ResearchSlot.Column(SimComponents.ResearchProgress);
            SlotResearchMaxProgress = ResearchSlot.Column(SimComponents.ResearchMaxProgress);
            ProgressAge = PlayerProgress.Column(SimComponents.Age);
            ProgressResearch = PlayerProgress.Column(SimComponents.Research);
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
            if (layout.Resource.Has(id) && layout.Team.Has(id))
            {
                inventories[layout.Team.Get(id, layout.TeamId)] = id;
            }
            if (!layout.Position.Has(id))
            {
                continue;
            }
            if (kingsAlive.Length > 0 && layout.King.Has(id) && layout.Team.Has(id))
            {
                long kingOwner = layout.Team.Get(id, layout.TeamId);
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
            long team = layout.Team.Get(id, layout.TeamId);
            long hp = layout.Health.Get(id, layout.HealthHp);
            long maxHp = layout.Health.Has(id)
                ? layout.Health.Get(id, layout.HealthMaxHp)
                : hp;
            long unitType = layout.Combat.Has(id)
                ? layout.Combat.Get(id, layout.CombatUnitType)
                : -1;
            // 战斗与移动属性取实体上的生效值（已叠加文明/时代/科技加成），与模拟层结算一致。
            long damage = 0;
            long armorMelee = 0;
            long armorPierce = 0;
            long armorSiege = 0;
            long rangeMin = 0;
            long rangeMax = 0;
            long cooldown = 0;
            if (layout.Combat.Has(id))
            {
                damage = layout.Combat.Get(id, layout.CombatDamage);
                armorMelee = layout.Combat.Get(id, layout.CombatArmorMelee);
                armorPierce = layout.Combat.Get(id, layout.CombatArmorPierce);
                armorSiege = layout.Combat.Get(id, layout.CombatArmorSiege);
                rangeMin = layout.Combat.Get(id, layout.CombatRangeMin);
                rangeMax = layout.Combat.Get(id, layout.CombatRangeMax);
                cooldown = layout.Combat.Get(id, layout.CombatCooldown);
            }
            long speed = layout.Move.Has(id)
                ? layout.Move.Get(id, layout.MoveSpeed)
                : 0;
            long nodeType = 0;
            long nodeSubtype = 0;
            long nodeRemaining = 0;
            if (layout.ResourceNode.Has(id))
            {
                nodeType = layout.ResourceNode.Get(id, layout.NodeType);
                nodeSubtype = layout.ResourceNode.Get(id, layout.NodeSubtype);
                nodeRemaining = layout.ResourceNode.Get(id, layout.NodeRemaining);
            }
            else if (layout.HuntingAnimal.Has(id))
            {
                nodeSubtype = layout.HuntingAnimal.Get(id, layout.Species);
            }
            long gatherState = 0;
            long carryType = 0;
            long carryAmount = 0;
            if (kind == EntityKind.Villager)
            {
                gatherState = layout.Gather.Get(id, layout.GatherState);
                carryType = layout.Gather.Get(id, layout.CarryType);
                carryAmount = layout.Gather.Get(id, layout.CarryAmount);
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
            if (layout.Trebuchet.Has(id))
            {
                trebuchetState = layout.Trebuchet.Get(id, layout.TrebuchetState);
            }
            if (kind == EntityKind.Villager && layout.Repair.Has(id))
            {
                repairState = layout.Repair.Get(id, layout.RepairState);
                repairTarget = layout.Repair.Get(id, layout.RepairTarget);
            }
            if (kind == EntityKind.Building)
            {
                buildingType = layout.Building.Get(id, layout.BuildingType);
                width = layout.Building.Get(id, layout.SizeWidth);
                height = layout.Building.Get(id, layout.SizeHeight);
                buildingState = layout.Building.Get(id, layout.BuildingState);
                buildingProgress = layout.Building.Get(id, layout.BuildingProgress);
                buildingMaxProgress = layout.Building.Get(id, layout.BuildingMaxProgress);
                if (BuildingTypes.IsGate(buildingType))
                {
                    gateState = layout.Building.Get(id, layout.GateState);
                }
                if (layout.Garrison.Has(id))
                {
                    garrisonCount = layout.Garrison.Get(id, layout.GarrisonCount);
                    garrisonCapacity = layout.Garrison.Get(id, layout.GarrisonCapacity);
                }
                if (layout.Production.Has(id))
                {
                    prodUnitType = layout.Production.Get(id, layout.ProdCurrent);
                    prodTicksLeft = layout.Production.Get(id, layout.ProdTicksLeft);
                    prodTicksTotal = layout.Production.Get(id, layout.ProdTicksTotal);
                    prodQueueCount = layout.Production.Get(id, layout.ProdQueueCount);
                    prodRepeat = layout.Production.Get(id, layout.ProdRepeat);
                }
                // 每建筑研究进度随实体快照下发，客户端可据此并行展示各建筑研究。
                if (layout.ResearchSlot.Has(id))
                {
                    researchKind = layout.ResearchSlot.Get(id, layout.SlotResearchKind);
                    researchTarget = layout.ResearchSlot.Get(id, layout.SlotResearchTarget);
                    researchProgress = layout.ResearchSlot.Get(id, layout.SlotResearchProgress);
                    researchMaxProgress = layout.ResearchSlot.Get(id, layout.SlotResearchMaxProgress);
                }
            }
            if (layout.Transport.Has(id))
            {
                transportCount = layout.Transport.Get(id, layout.TransportCount);
                transportCapacity = layout.Transport.Get(id, layout.TransportCapacity);
            }
            entities.Add(new EntitySnapshot(
                id,
                layout.Position.Get(id, layout.PositionX),
                layout.Position.Get(id, layout.PositionY),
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
                researchMaxProgress));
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
                    ? layout.PlayerProgress.Get(progressEntity, layout.ProgressAge)
                    : TechCatalog.AgeDark;
                long research = progressEntity >= 0
                    ? layout.PlayerProgress.Get(progressEntity, layout.ProgressResearch)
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
                    wood = layout.Resource.Get(inventory, layout.ResourceWood);
                    food = layout.Resource.Get(inventory, layout.ResourceFood);
                    gold = layout.Resource.Get(inventory, layout.ResourceGold);
                    stone = layout.Resource.Get(inventory, layout.ResourceStone);
                }
                players[team] = new PlayerSnapshot(
                    team,
                    player.Defeated ? 1 : 0,
                    player.Winner ? 1 : 0,
                    player.Score,
                    player.Participants,
                    age,
                    research,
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

    private static long ClassifyEntity(long id, in SnapshotLayout layout)
    {
        // 农田同时持有 Building 与 ResourceNode：先判建筑，否则会被当成普通资源点丢掉建筑字段。
        if (layout.Building.Has(id))
        {
            return EntityKind.Building;
        }
        if (layout.ResourceNode.Has(id))
        {
            return EntityKind.ResourceNode;
        }
        if (layout.HuntingAnimal.Has(id))
        {
            return EntityKind.HuntingAnimal;
        }
        if (layout.DropSite.Has(id))
        {
            return EntityKind.DropSite;
        }
        if (layout.Gather.Has(id))
        {
            return EntityKind.Villager;
        }
        if (layout.Monk.Has(id))
        {
            return EntityKind.Monk;
        }
        if (layout.Relic.Has(id))
        {
            return EntityKind.Relic;
        }
        if (layout.RelicSlot.Has(id))
        {
            return EntityKind.RelicSlot;
        }
        if (layout.Trade.Has(id))
        {
            return layout.Domain.Has(id)
                && layout.Domain.Get(id, layout.DomainId) == MovementDomain.Water
                ? EntityKind.TradeShip
                : EntityKind.TradeCart;
        }
        if (layout.Transport.Has(id))
        {
            return EntityKind.TransportShip;
        }
        if (layout.Combat.Has(id))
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
        int tileX = (int)Fixed.ToInt(layout.Position.Get(id, layout.PositionX));
        int tileY = (int)Fixed.ToInt(layout.Position.Get(id, layout.PositionY));
        bool hasTeam = layout.Team.Has(id);
        if (hasTeam && layout.Team.Get(id, layout.TeamId) == viewerTeam)
        {
            return true;
        }
        if (!hasTeam)
        {
            return vision.IsExplored(tileX, tileY);
        }
        bool structure = layout.Building.Has(id)
            || layout.Wonder.Has(id)
            || layout.RelicSlot.Has(id);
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
        return new EntitySnapshot(
            id, x, y, team, kind, hp, nodeType, nodeSubtype, nodeRemaining,
            gatherState, carryType, carryAmount, buildingType, width, height,
            buildingState, buildingProgress, buildingMaxProgress, garrisonCount,
            garrisonCapacity, repairState, repairTarget, gateState, unitType, maxHp,
            prodUnitType, prodTicksLeft, prodTicksTotal, prodQueueCount, prodRepeat,
            transportCount, transportCapacity, trebuchetState, damage, armorMelee,
            armorPierce, armorSiege, rangeMin, rangeMax, cooldown, speed,
            researchKind, researchTarget, researchProgress, researchMaxProgress);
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
    /// <summary>实体全部 44 个可变字段的掩码（Id 恒写，不占位）。</summary>
    public const ulong AllFields = (1ul << 44) - 1ul;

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

    /// <summary>本局启用的胜利条件位掩码，房主可在大厅调整；至少保留一项。</summary>
    public VictoryCondition Rules = MatchConfig.Standard.Rules;

    /// <summary>地图类型的中文显示名。</summary>
    public static string MapNameOf(MapType type) => type switch
    {
        MapType.Islands => "岛屿",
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
