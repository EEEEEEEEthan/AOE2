namespace AoeSim;

public sealed class LockstepCommand
{
    public const long KindMove = 0;
    public const long KindAttack = 1;
    public const long KindStop = 2;
    public const long KindGather = 3;
    public const long KindSurrender = 4;
    public const long KindHeal = 5;
    public const long KindConvert = 6;
    public const long KindPickupRelic = 7;
    public const long KindDepositRelic = 8;
    public const long KindStance = 9;
    public const long KindAttackMove = 10;
    public const long KindPatrol = 11;
    public const long KindGuard = 12;
    public const long KindFollow = 13;
    public const long KindHold = 14;
    public const long KindSetRally = 15;
    public const long KindAgeUp = 16;
    public const long KindResearch = 17;
    public const long KindPlaceBuilding = 18;
    public const long KindConstruct = 19;
    public const long KindCancelResearch = 20;
    public const long KindReseedFarm = 21;
    public const long KindRepair = 22;
    public const long KindGarrison = 23;
    public const long KindUngarrison = 24;
    public const long KindTownBell = 25;
    public const long KindMarketBuy = 26;
    public const long KindMarketSell = 27;
    public const long KindTribute = 28;
    public const long KindTradeRoute = 29;
    public const long KindToggleGate = 30;
    public const long KindTransportLoad = 31;
    public const long KindTransportUnload = 32;
    public const long KindPlaceWallSegment = 33;
    public const long KindTrain = 34;
    public const long KindCancelTrain = 35;
    public const long KindDelete = 36;
    public const long KindUngarrisonBuilding = 37;
    public const long KindAttackGround = 38;
    public const long KindFormationMove = 39;
    /// <summary>驱赶中立动物：Entity = 村民，TargetEntity = 动物，CellX/CellY = 目的地（越界则回最近城镇中心）。</summary>
    public const long KindDrive = 40;
    /// <summary>设置玩家级自动重播开关：Aux = 1 开启 / 0 关闭。</summary>
    public const long KindSetAutoReseed = 41;
    /// <summary>设置外交关系：TargetEntity = 目标玩家，Aux = 关系值（结盟/中立/敌对）。</summary>
    public const long KindSetDiplomacy = 42;

    public const int FieldCount = 12;

    public long Player { get; set; }
    public long Kind { get; set; }
    public long Entity { get; set; }
    public long CellX { get; set; }
    public long CellY { get; set; }
    public long TargetEntity { get; set; }
    public long DropEntity { get; set; }
    /// <summary>
    /// 战斗姿态指令承载姿态值；编队移动指令复用该字段承载单位在阵型内的序号，
    /// 与 <see cref="Queue"/> 的排队标记分离（-1 表示旧版编队指令，序号仍留在 Queue）。
    /// </summary>
    public long Stance { get; set; }
    public long Cell2X { get; set; }
    public long Cell2Y { get; set; }
    public long Aux { get; set; }
    /// <summary>所有可排队指令统一的排队标记：非 0 表示追加到当前任务之后。</summary>
    public long Queue { get; set; }

    public LockstepCommand(
        long player = 0,
        long kind = KindMove,
        long entity = -1,
        long cellX = 0,
        long cellY = 0,
        long targetEntity = -1,
        long dropEntity = -1,
        long stance = -1,
        long cell2X = 0,
        long cell2Y = 0,
        long aux = 0,
        long queue = 0)
    {
        Player = player;
        Kind = kind;
        Entity = entity;
        CellX = cellX;
        CellY = cellY;
        TargetEntity = targetEntity;
        DropEntity = dropEntity;
        Stance = stance;
        Cell2X = cell2X;
        Cell2Y = cell2Y;
        Aux = aux;
        Queue = queue;
    }

    public long[] ToArray() =>
        new[]
        {
            Player, Kind, Entity, CellX, CellY, TargetEntity, DropEntity, Stance,
            Cell2X, Cell2Y, Aux, Queue,
        };

    public static LockstepCommand FromArray(long[] values)
    {
        var command = new LockstepCommand();
        if (values.Length >= 1)
        {
            command.Player = values[0];
        }
        if (values.Length >= 2)
        {
            command.Kind = values[1];
        }
        if (values.Length >= 3)
        {
            command.Entity = values[2];
        }
        if (values.Length >= 4)
        {
            command.CellX = values[3];
        }
        if (values.Length >= 5)
        {
            command.CellY = values[4];
        }
        if (values.Length >= 6)
        {
            command.TargetEntity = values[5];
        }
        if (values.Length >= 7)
        {
            command.DropEntity = values[6];
        }
        if (values.Length >= 8)
        {
            command.Stance = values[7];
        }
        if (values.Length >= 9)
        {
            command.Cell2X = values[8];
        }
        if (values.Length >= 10)
        {
            command.Cell2Y = values[9];
        }
        if (values.Length >= 11)
        {
            command.Aux = values[10];
        }
        if (values.Length >= 12)
        {
            command.Queue = values[11];
        }
        return command;
    }
}
