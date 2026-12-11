namespace AoeSim;

/// <summary>
/// 陆地自然资源子类型。与 <see cref="SimComponents.NodeType"/>（0..3 的资源列索引）并存：
/// NodeType 决定产什么资源，Subtype 决定长什么样、怎么采。
/// 0 保留给未标注子类型的通用资源点，含农田与旧地图数据。
/// </summary>
public static class ResourceSubtype
{
    public const long None = 0;
    public const long Tree = 1;
    public const long BerryBush = 2;
    public const long GoldMine = 3;
    public const long StoneMine = 4;
    public const long Corpse = 5;
    public const long Fish = 6;

    public static bool IsValid(long subtype) => subtype >= None && subtype <= Fish;

    public static bool IsAnimalFood(long subtype) =>
        subtype == BerryBush || subtype == Corpse || subtype == Fish;

    /// <summary>采集进度倍率（以固定点为单位）：浆果与狩猎尸体比矿石、树木更省力。</summary>
    public static long GatherRate(long baseRate, long subtype)
    {
        if (subtype == Corpse)
        {
            return baseRate * 2;
        }
        if (subtype == BerryBush)
        {
            return baseRate + baseRate / 2;
        }
        return baseRate;
    }
}

/// <summary>可狩猎动物物种：血量、死亡后尸体剩余食物与腐烂倒计时。全程整数、确定性。</summary>
public static class AnimalSpecies
{
    public const long None = 0;
    public const long Sheep = 1;
    public const long Deer = 2;
    public const long Boar = 3;
    public const long Wolf = 4;

    public static bool IsValid(long species) => species >= Sheep && species <= Wolf;

    public static long MaxHp(long species) => species switch
    {
        Sheep => 20,
        Deer => 30,
        Boar => 60,
        Wolf => 45,
        _ => 0,
    };

    /// <summary>尸体可采集食物总量。</summary>
    public static long Meat(long species) => species switch
    {
        Sheep => 100,
        Deer => 140,
        Boar => 200,
        Wolf => 120,
        _ => 0,
    };

    /// <summary>尸体腐烂前的剩余 tick 数；归零后消失。</summary>
    public static long RotTicks(long species) => species switch
    {
        Sheep => 2400,
        Deer => 1800,
        Boar => 2400,
        Wolf => 2000,
        _ => 0,
    };

    /// <summary>被驱赶/追猎时的移动速度（格 / tick）；羊最慢、鹿最快，狼比野猪快。</summary>
    public static double SpeedTilesPerTick(long species) => species switch
    {
        Sheep => 0.28,
        Deer => 0.4,
        Boar => 0.24,
        Wolf => 0.36,
        _ => 0.0,
    };

    /// <summary>带战斗能力的野兽：野猪受击才反击，狼会主动索敌。</summary>
    public static bool IsAggressive(long species) => species == Boar || species == Wolf;

    /// <summary>受击会惊逃的非战斗猎物：鹿胆小逃跑，羊温顺原地待猎。</summary>
    public static bool FleesWhenHit(long species) => species == Deer;

    /// <summary>无需受击就主动袭击附近单位；区别于野猪的「受击才激怒」。</summary>
    public static bool ActivelyHostile(long species) => species == Wolf;

    /// <summary>触发主动/反击的索敌半径（格）。</summary>
    public static long SeekRadiusCells(long species) => species switch
    {
        Boar => 8,
        Wolf => 10,
        _ => 0,
    };

    /// <summary>野兽伤害；羊鹿不用。</summary>
    public static long AttackDamage(long species) => species switch
    {
        Boar => 5,
        Wolf => 8,
        _ => 0,
    };

    public static long AttackCooldown(long species) => species switch
    {
        Boar => 20,
        Wolf => 18,
        _ => 0,
    };
}
