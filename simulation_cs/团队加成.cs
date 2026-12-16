namespace AoeSim;

/// <summary>
/// 团队加成结算：只在同队至少有 2 名玩家时生效，按同队各文明人数叠加，
/// 由「玩家→队伍」「玩家→文明」两类既有存档数据派生，不新增持久化状态。
/// 训练、视野、招降抗性、治疗速率与快照/界面共用这里的口径，保证确定性。
/// </summary>
public static class 团队加成
{
    /// <summary>+20% 训练速度的定点比例（Fixed.Scale = 65536）。</summary>
    public const long 训练速度每层百分比 = 13107;
    /// <summary>每层文明加成提供的额外视野格数。</summary>
    public const long 视野每层格数 = 2;
    /// <summary>每层文明加成提供的招降抗性点数。</summary>
    public const long 抗招降每层 = 2;
    /// <summary>每层拜占庭提供的治疗速度百分比。</summary>
    public const long 治疗每层百分比 = 50;

    /// <summary>该玩家所在队伍是否有队友（同队至少 2 人）；玩家无效或独狼时为 false。</summary>
    public static bool 有队友(SimWorld world, long 玩家)
    {
        TeamAlliance teams = world.Teams;
        if (玩家 < 0 || 玩家 >= teams.PlayerCount)
        {
            return false;
        }
        long 队伍 = teams.TeamOf(玩家);
        if (队伍 < 0)
        {
            return false;
        }
        int 人数 = 0;
        for (int 其他 = 0; 其他 < teams.PlayerCount; 其他++)
        {
            if (teams.TeamOf(其他) == 队伍)
            {
                人数++;
                if (人数 >= 2)
                {
                    return true;
                }
            }
        }
        return false;
    }

    /// <summary>读取某玩家本局文明；无进度实体或非法编号回落通用文明。</summary>
    public static long 读取玩家文明(SimWorld world, long 玩家)
    {
        if (!world.TryGetPlayerEntity(SimComponents.PlayerProgress, 玩家, out long entity))
        {
            return CivilizationCatalog.Generic;
        }
        long 文明 = world.GetValue(entity, SimComponents.PlayerProgress, SimComponents.Civ);
        return CivilizationCatalog.IsValid(文明) ? 文明 : CivilizationCatalog.Generic;
    }

    /// <summary>同队（含玩家本人）拥有指定文明的玩家数量；无队友时恒为 0。</summary>
    public static long 同队文明数量(SimWorld world, long 玩家, long 文明)
    {
        if (!有队友(world, 玩家))
        {
            return 0;
        }
        TeamAlliance teams = world.Teams;
        long 队伍 = teams.TeamOf(玩家);
        long 数量 = 0;
        for (int 其他 = 0; 其他 < teams.PlayerCount; 其他++)
        {
            if (teams.TeamOf(其他) == 队伍 && 读取玩家文明(world, 其他) == 文明)
            {
                数量++;
            }
        }
        return 数量;
    }

    /// <summary>
    /// 按承载建筑目标累计团队训练速度百分比（定点）：
    /// 不列颠给靶场 +20%/人，哥特给兵营 +20%/人，其余建筑目标不提供。
    /// </summary>
    public static long 训练速度百分比(SimWorld world, long 玩家, long 训练建筑目标)
    {
        if (训练建筑目标 == TechCatalog.目标靶场训练)
        {
            return 同队文明数量(world, 玩家, CivilizationCatalog.Longbow) * 训练速度每层百分比;
        }
        if (训练建筑目标 == TechCatalog.目标兵营训练)
        {
            return 同队文明数量(world, 玩家, CivilizationCatalog.Goths) * 训练速度每层百分比;
        }
        return 0;
    }

    /// <summary>
    /// 按兵种家族累计团队视野加成（定点格数）：法兰克给骑士家族 +2 格/人，
    /// 蒙古给侦察骑兵家族 +2 格/人，其余兵种不提供。
    /// </summary>
    public static long 视野加成(SimWorld world, long 玩家, long 兵种)
    {
        long 家族 = UnitFamilies.FamilyOf(兵种);
        long 层数 = 0;
        if (家族 == UnitFamilies.Cavalry)
        {
            层数 = 同队文明数量(world, 玩家, CivilizationCatalog.Franks);
        }
        else if (家族 == UnitFamilies.Scout)
        {
            层数 = 同队文明数量(world, 玩家, CivilizationCatalog.Mongols);
        }
        return 层数 * 视野每层格数 * Fixed.Scale;
    }

    /// <summary>目标所属玩家队伍提供的招降抗性点数：条顿每名同队成员 +2，建筑由调用方排除。</summary>
    public static long 抗招降加成(SimWorld world, long 目标玩家)
    {
        return 同队文明数量(world, 目标玩家, CivilizationCatalog.Teutons) * 抗招降每层;
    }

    /// <summary>僧侣实际治疗速率：拜占庭给同队每名僧侣 +50%/人，整数乘算后向下取整。</summary>
    public static long 有效治疗速率(SimWorld world, long 僧侣玩家, long 基础速率)
    {
        long 层数 = 同队文明数量(world, 僧侣玩家, CivilizationCatalog.Byzantines);
        if (层数 == 0)
        {
            return 基础速率;
        }
        return 基础速率 * (100 + 层数 * 治疗每层百分比) / 100;
    }
}
