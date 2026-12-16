using System.IO;

namespace AoeSim;

/// <summary>
/// 房间规则：容量决定最多可坐几个玩家位；地图、种子与胜利条件由房主在大厅里设置，
/// 开局时据此生成对局，不再写死阿拉伯地图与固定规则。
/// </summary>
public sealed class LobbyRules
{
    public int MaxPlayers = 8;

    /// <summary>房间允许的观战者上限；观战者不占玩家位，满员后仍可加入观战。</summary>
    public int 观战者人数上限 = 4;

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

    /// <summary>本局人口上限档位，房主可在大厅调整，开局时写入各玩家人口账本。</summary>
    public long PopulationCapMax = MatchConfig.Standard.PopulationCapMax;

    /// <summary>本局游戏模式；具体预设由大厅选中时套用到各规则字段，这里只记录模式身份。</summary>
    public GameMode Mode = GameMode.Standard;

    /// <summary>全科技开关：开启后本局所有玩家忽略本文明禁用科技位图。</summary>
    public bool 全科技;

    /// <summary>游戏速度可选倍率档位，与大厅下拉项一一对应。</summary>
    public static readonly double[] 游戏速度倍率档位 = { 0.5, 1.0, 1.5, 2.0 };

    /// <summary>默认游戏速度档位，取 1×。</summary>
    public const int 默认游戏速度档位 = 1;

    /// <summary>本局游戏速度档位，开局时按倍率换算权威模拟频率。</summary>
    public int 游戏速度档位 = 默认游戏速度档位;

    /// <summary>锁定队伍后，非房主只能改自己的文明，不能改队伍。</summary>
    public bool 锁定队伍;

    /// <summary>可选房间密码；非空时加入者必须在 KindJoin 里带对同一密码。</summary>
    public string 房间密码 = "";

    /// <summary>档位对应的模拟速度倍率；越界时回退 1×。</summary>
    public static double 游戏速度倍率(int 档位) =>
        档位 >= 0 && 档位 < 游戏速度倍率档位.Length ? 游戏速度倍率档位[档位] : 1.0;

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

/// <summary>座位类型：开放给真人、由电脑接管，或关闭不参战。</summary>
public enum 大厅座位类型
{
    开放 = 0,
    电脑 = 1,
    关闭 = 2,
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

    /// <summary>座位类型取值见 <see cref="大厅座位类型"/>。</summary>
    public readonly long 类型;

    /// <summary>电脑座位使用的 AI 难度（<see cref="AiDifficulty"/> 整数值）。</summary>
    public readonly long 难度;

    public LobbySlot(
        long seat, string name, long color, bool ready, long team, long civ,
        long 类型 = (long)大厅座位类型.开放, long 难度 = (long)AiDifficulty.普通)
    {
        Seat = seat;
        Name = name;
        Color = color;
        Ready = ready;
        Team = team;
        Civ = civ;
        this.类型 = 类型;
        this.难度 = 难度;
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
    /// <summary>房主改空座位的类型（开放 / 电脑 / 关闭）与电脑难度。</summary>
    public const byte KindSeatType = 9;
    /// <summary>房主踢出目标座位上的玩家。</summary>
    public const byte KindKick = 10;
    /// <summary>以只读观战者身份加入房间；不占玩家位，满员后仍可加入。</summary>
    public const byte 以观战者加入 = 11;
    /// <summary>房主踢出观战者列表中的指定观战者（Seat 为观战者序号）。</summary>
    public const byte 踢出观战者 = 12;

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

    /// <summary>KindRules 的游戏速度档位；-1 表示未携带，沿用当前值。KindRoom/KindStartMatch 回显。</summary>
    public long 游戏速度档位 = -1;

    /// <summary>KindRules 的锁定队伍开关；-1 表示未携带，沿用当前值。KindRoom/KindStartMatch 回显。</summary>
    public long 锁定队伍 = -1;

    /// <summary>KindRules 的人口上限档位；-1 表示未携带，沿用当前值。KindRoom/KindStartMatch 回显。</summary>
    public long PopulationCapMax = -1;

    /// <summary>KindRules 的游戏模式（AoeSim.GameMode 整数值）；-1 表示未携带，沿用当前值。KindRoom/KindStartMatch 回显。</summary>
    public long GameMode = -1;

    /// <summary>KindRules 的全科技开关；-1 表示未携带，沿用当前值。KindRoom/KindStartMatch 回显。</summary>
    public long 全科技 = -1;

    /// <summary>KindSeatType 的目标座位类型（AoeSim.大厅座位类型 整数值）。</summary>
    public long 座位类型;
    /// <summary>KindSeatType 的目标电脑难度（AoeSim.AiDifficulty 整数值）。</summary>
    public long 电脑难度;

    /// <summary>KindRoom 的参战人数：真人与电脑之和，关闭与空置座位不计入。</summary>
    public long 参与玩家数;

    /// <summary>KindJoin 携带的房间密码；服务器不往房间快照回写明文。</summary>
    public string 密码 = "";

    /// <summary>KindRoom 回显房间是否设置了密码，供客户端提示输入，不泄露明文。</summary>
    public bool 有密码;

    /// <summary>KindRoom 的观战者名单（按加入顺序），供大厅展示与房主管理。</summary>
    public string[] 观战者列表 = System.Array.Empty<string>();
    /// <summary>KindRoom 的当前观战者人数。</summary>
    public long 观战者人数;
    /// <summary>KindRoom 的观战者人数上限。</summary>
    public long 观战者上限;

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
                writer.Write(slot.类型);
                writer.Write(slot.难度);
            }
            writer.Write(游戏速度档位);
            writer.Write(锁定队伍);
            writer.Write(PopulationCapMax);
            writer.Write(GameMode);
            writer.Write(参与玩家数);
            writer.Write(座位类型);
            writer.Write(电脑难度);
            writer.Write(密码);
            writer.Write(有密码);
            writer.Write(全科技);
            writer.Write(观战者列表.Length);
            foreach (string 观战者名 in 观战者列表)
            {
                writer.Write(观战者名);
            }
            writer.Write(观战者人数);
            writer.Write(观战者上限);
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
                reader.ReadInt64(), reader.ReadInt64(), reader.ReadInt64(), reader.ReadInt64());
        }
        message.Slots = slots;
        if (stream.Position < stream.Length)
        {
            message.游戏速度档位 = reader.ReadInt64();
            message.锁定队伍 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.PopulationCapMax = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.GameMode = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.参与玩家数 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.座位类型 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.电脑难度 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.密码 = reader.ReadString();
        }
        if (stream.Position < stream.Length)
        {
            message.有密码 = reader.ReadBoolean();
        }
        if (stream.Position < stream.Length)
        {
            message.全科技 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            int 观战者数量 = reader.ReadInt32();
            if (观战者数量 < 0)
            {
                throw new InvalidDataException("观战者列表长度非法");
            }
            var 观战者列表 = new string[观战者数量];
            for (int index = 0; index < 观战者数量; index++)
            {
                观战者列表[index] = reader.ReadString();
            }
            message.观战者列表 = 观战者列表;
        }
        if (stream.Position < stream.Length)
        {
            message.观战者人数 = reader.ReadInt64();
        }
        if (stream.Position < stream.Length)
        {
            message.观战者上限 = reader.ReadInt64();
        }
        return message;
    }
}
