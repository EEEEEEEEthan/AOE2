using System;
using System.Runtime.CompilerServices;

namespace AoeSim;

/// <summary>
/// 系统入口共享的组件列句柄容器：每个组件一个只读结构，构造函数一次性解析本组件用到的全部列。
/// 各系统只组合自己需要的组件列组，内层循环仍通过 <see cref="ColumnSlot"/> 的整型 id 访问，
/// 不进入字典/字符串查找。
/// </summary>
internal static class 列槽
{
    /// <summary>立即建列：列缺失时此刻就建出空列，保持原有 <see cref="ComponentAccess.ColumnForWrite"/> 语义。</summary>
    internal static ColumnSlot 立即(ComponentAccess 组件, string 列名) =>
        new(组件.ColumnForWrite(列名), 列名);
}

/// <summary>
/// 定长列组：把原本 <c>new[]</c> 建出的 <see cref="ColumnSlot"/> 数组换成内联定长缓冲，
/// 随布局结构体一起在栈上构造，热路径不再逐 tick 触发堆分配。索引与 <see cref="Length"/> 语义同数组。
/// </summary>
[InlineArray(3)]
internal struct 列槽缓冲3
{
    private ColumnSlot _元素;
}

[InlineArray(4)]
internal struct 列槽缓冲4
{
    private ColumnSlot _元素;
}

[InlineArray(5)]
internal struct 列槽缓冲5
{
    private ColumnSlot _元素;
}

internal readonly struct 列组3
{
    private readonly 列槽缓冲3 _槽;

    public 列组3(ColumnSlot 甲, ColumnSlot 乙, ColumnSlot 丙)
    {
        var 缓冲 = new 列槽缓冲3();
        缓冲[0] = 甲;
        缓冲[1] = 乙;
        缓冲[2] = 丙;
        _槽 = 缓冲;
    }

    public int Length => 3;

    public ColumnSlot this[int 索引] => _槽[索引];

    public 枚举器 GetEnumerator() => new(_槽);

    public struct 枚举器
    {
        private readonly 列槽缓冲3 _槽;
        private int _索引;

        public 枚举器(列槽缓冲3 槽)
        {
            _槽 = 槽;
            _索引 = -1;
        }

        public ColumnSlot Current => _槽[_索引];

        public bool MoveNext() => ++_索引 < 3;
    }
}

internal readonly struct 列组4
{
    private readonly 列槽缓冲4 _槽;

    public 列组4(ColumnSlot 甲, ColumnSlot 乙, ColumnSlot 丙, ColumnSlot 丁)
    {
        var 缓冲 = new 列槽缓冲4();
        缓冲[0] = 甲;
        缓冲[1] = 乙;
        缓冲[2] = 丙;
        缓冲[3] = 丁;
        _槽 = 缓冲;
    }

    public int Length => 4;

    public ColumnSlot this[int 索引] => _槽[索引];

    public 枚举器 GetEnumerator() => new(_槽);

    public struct 枚举器
    {
        private readonly 列槽缓冲4 _槽;
        private int _索引;

        public 枚举器(列槽缓冲4 槽)
        {
            _槽 = 槽;
            _索引 = -1;
        }

        public ColumnSlot Current => _槽[_索引];

        public bool MoveNext() => ++_索引 < 4;
    }
}

internal readonly struct 列组5
{
    private readonly 列槽缓冲5 _槽;

    public 列组5(ColumnSlot 甲, ColumnSlot 乙, ColumnSlot 丙, ColumnSlot 丁, ColumnSlot 戊)
    {
        var 缓冲 = new 列槽缓冲5();
        缓冲[0] = 甲;
        缓冲[1] = 乙;
        缓冲[2] = 丙;
        缓冲[3] = 丁;
        缓冲[4] = 戊;
        _槽 = 缓冲;
    }

    public int Length => 5;

    public ColumnSlot this[int 索引] => _槽[索引];

    public 枚举器 GetEnumerator() => new(_槽);

    public struct 枚举器
    {
        private readonly 列槽缓冲5 _槽;
        private int _索引;

        public 枚举器(列槽缓冲5 槽)
        {
            _槽 = 槽;
            _索引 = -1;
        }

        public ColumnSlot Current => _槽[_索引];

        public bool MoveNext() => ++_索引 < 5;
    }
}

internal readonly struct 位置列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot X;
    public readonly ColumnSlot Y;

    public 位置列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Position);
        X = 立即建列 ? 列槽.立即(组件, SimComponents.X) : 组件.Slot(SimComponents.X);
        Y = 立即建列 ? 列槽.立即(组件, SimComponents.Y) : 组件.Slot(SimComponents.Y);
    }
}

internal readonly struct 速度列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot X;
    public readonly ColumnSlot Y;

    public 速度列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Velocity);
        X = 立即建列 ? 列槽.立即(组件, SimComponents.X) : 组件.Slot(SimComponents.X);
        Y = 立即建列 ? 列槽.立即(组件, SimComponents.Y) : 组件.Slot(SimComponents.Y);
    }
}

internal readonly struct 移动列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Active;
    public readonly ColumnSlot TargetX;
    public readonly ColumnSlot TargetY;
    public readonly ColumnSlot Speed;
    // 阵型移动列按需惰性建列：只有真正下达编队移动的单位才写入，避免给普通移动也建列、
    // 进而改变既有场景的校验和列集合。
    public readonly ColumnSlot FormationActive;
    public readonly ColumnSlot FormationAnchorX;
    public readonly ColumnSlot FormationAnchorY;
    public readonly ColumnSlot FormationSlotX;
    public readonly ColumnSlot FormationSlotY;
    // 追击共享锚点列同样惰性建列：只有真正在追击移动目标的单位才写入，普通移动不建列。
    public readonly ColumnSlot ChaseActive;
    public readonly ColumnSlot ChaseAnchorX;
    public readonly ColumnSlot ChaseAnchorY;

    public 移动列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Move);
        Active = 立即建列 ? 列槽.立即(组件, SimComponents.Active) : 组件.Slot(SimComponents.Active);
        TargetX = 立即建列 ? 列槽.立即(组件, SimComponents.TargetX) : 组件.Slot(SimComponents.TargetX);
        TargetY = 立即建列 ? 列槽.立即(组件, SimComponents.TargetY) : 组件.Slot(SimComponents.TargetY);
        Speed = 组件.Slot(SimComponents.Speed);
        FormationActive = 组件.Slot(SimComponents.FormationActive);
        FormationAnchorX = 组件.Slot(SimComponents.FormationAnchorX);
        FormationAnchorY = 组件.Slot(SimComponents.FormationAnchorY);
        FormationSlotX = 组件.Slot(SimComponents.FormationSlotX);
        FormationSlotY = 组件.Slot(SimComponents.FormationSlotY);
        ChaseActive = 组件.Slot(SimComponents.ChaseActive);
        ChaseAnchorX = 组件.Slot(SimComponents.ChaseAnchorX);
        ChaseAnchorY = 组件.Slot(SimComponents.ChaseAnchorY);
    }
}

internal readonly struct 生命列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Hp;
    public readonly ColumnSlot MaxHp;

    public 生命列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Health);
        Hp = 立即建列 ? 列槽.立即(组件, SimComponents.Hp) : 组件.Slot(SimComponents.Hp);
        MaxHp = 组件.Slot(SimComponents.MaxHp);
    }
}

internal readonly struct 阵营列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot TeamId;

    public 阵营列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Team);
        TeamId = 组件.Slot(SimComponents.TeamId);
    }
}

internal readonly struct 战斗列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot ArmorClass;
    public readonly ColumnSlot ArmorMelee;
    public readonly ColumnSlot ArmorPierce;
    public readonly ColumnSlot ArmorSiege;
    public readonly ColumnSlot AttackClass;
    public readonly ColumnSlot Cooldown;
    public readonly ColumnSlot CooldownLeft;
    public readonly ColumnSlot Damage;
    public readonly ColumnSlot IsRanged;
    public readonly ColumnSlot RangeMax;
    public readonly ColumnSlot RangeMin;
    public readonly ColumnSlot Stance;
    public readonly ColumnSlot UnitType;

    public 战斗列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Combat);
        ArmorClass = 组件.Slot(SimComponents.ArmorClass);
        ArmorMelee = 组件.Slot(SimComponents.ArmorMelee);
        ArmorPierce = 组件.Slot(SimComponents.ArmorPierce);
        ArmorSiege = 组件.Slot(SimComponents.ArmorSiege);
        AttackClass = 组件.Slot(SimComponents.AttackClass);
        Cooldown = 组件.Slot(SimComponents.Cooldown);
        CooldownLeft = 立即建列 ? 列槽.立即(组件, SimComponents.CooldownLeft) : 组件.Slot(SimComponents.CooldownLeft);
        Damage = 组件.Slot(SimComponents.Damage);
        IsRanged = 组件.Slot(SimComponents.IsRanged);
        RangeMax = 组件.Slot(SimComponents.RangeMax);
        RangeMin = 组件.Slot(SimComponents.RangeMin);
        Stance = 组件.Slot(SimComponents.Stance);
        UnitType = 组件.Slot(SimComponents.UnitType);
    }
}

internal readonly struct 建筑列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot BuildingType;
    public readonly ColumnSlot BuildWorkRemainder;
    public readonly ColumnSlot GateState;
    public readonly ColumnSlot MaxProgress;
    public readonly ColumnSlot Progress;
    public readonly ColumnSlot SizeHeight;
    public readonly ColumnSlot SizeWidth;
    public readonly ColumnSlot State;
    public readonly ColumnSlot TowerLevel;

    public 建筑列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Building);
        BuildingType = 组件.Slot(SimComponents.BuildingType);
        BuildWorkRemainder = 组件.Slot(SimComponents.BuildWorkRemainder);
        GateState = 组件.Slot(SimComponents.GateState);
        MaxProgress = 组件.Slot(SimComponents.MaxProgress);
        Progress = 组件.Slot(SimComponents.Progress);
        SizeHeight = 组件.Slot(SimComponents.SizeHeight);
        SizeWidth = 组件.Slot(SimComponents.SizeWidth);
        State = 组件.Slot(SimComponents.State);
        TowerLevel = 组件.Slot(SimComponents.TowerLevel);
    }
}

internal readonly struct 施工列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot State;
    public readonly ColumnSlot TargetBase;

    public 施工列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Construct);
        State = 组件.Slot(SimComponents.State);
        TargetBase = 组件.Slot(SimComponents.TargetBase);
    }
}

internal readonly struct 投放点列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot AcceptMask;

    public 投放点列(SimWorld world)
    {
        组件 = world.Access(SimComponents.DropSite);
        AcceptMask = 组件.Slot(SimComponents.AcceptMask);
    }
}

internal readonly struct 占地列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot FootprintHeight;
    public readonly ColumnSlot FootprintWidth;

    public 占地列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Footprint);
        FootprintHeight = 组件.Slot(SimComponents.FootprintHeight);
        FootprintWidth = 组件.Slot(SimComponents.FootprintWidth);
    }
}

internal readonly struct 驻军列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot BaseCooldown;
    public readonly ColumnSlot BaseDamage;
    public readonly ColumnSlot BonusDamage;
    public readonly ColumnSlot Capacity;
    public readonly ColumnSlot Count;

    public 驻军列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Garrison);
        BaseCooldown = 组件.Slot(SimComponents.BaseCooldown);
        BaseDamage = 组件.Slot(SimComponents.BaseDamage);
        BonusDamage = 组件.Slot(SimComponents.BonusDamage);
        Capacity = 组件.Slot(SimComponents.Capacity);
        Count = 组件.Slot(SimComponents.Count);
    }
}

internal readonly struct 采集列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot CarryAmount;
    public readonly ColumnSlot CarryCapacity;
    public readonly ColumnSlot CarryType;
    public readonly ColumnSlot DropEntity;
    public readonly ColumnSlot GatherState;
    public readonly ColumnSlot NodeEntity;
    public readonly ColumnSlot Progress;
    public readonly ColumnSlot Rate;
    public readonly 列组4 采集速率加成列;

    public 采集列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Gather);
        CarryAmount = 组件.Slot(SimComponents.CarryAmount);
        CarryCapacity = 组件.Slot(SimComponents.CarryCapacity);
        CarryType = 组件.Slot(SimComponents.CarryType);
        DropEntity = 组件.Slot(SimComponents.DropEntity);
        GatherState = 组件.Slot(SimComponents.GatherState);
        NodeEntity = 组件.Slot(SimComponents.NodeEntity);
        Progress = 组件.Slot(SimComponents.Progress);
        Rate = 组件.Slot(SimComponents.Rate);
        采集速率加成列 = new 列组4(
            组件.Slot(SimComponents.采集速率加成列名[0]),
            组件.Slot(SimComponents.采集速率加成列名[1]),
            组件.Slot(SimComponents.采集速率加成列名[2]),
            组件.Slot(SimComponents.采集速率加成列名[3]));
    }
}

internal readonly struct 资源节点列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot NodeType;
    public readonly ColumnSlot Remaining;
    public readonly ColumnSlot Subtype;

    public 资源节点列(SimWorld world)
    {
        组件 = world.Access(SimComponents.ResourceNode);
        NodeType = 组件.Slot(SimComponents.NodeType);
        Remaining = 组件.Slot(SimComponents.Remaining);
        Subtype = 组件.Slot(SimComponents.Subtype);
    }
}

internal readonly struct 资源列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Wood;
    public readonly ColumnSlot Food;
    public readonly ColumnSlot Gold;
    public readonly ColumnSlot Stone;
    public readonly 列组4 ResourceColumns;

    public 资源列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Resource);
        Wood = 组件.Slot(SimComponents.Wood);
        Food = 组件.Slot(SimComponents.Food);
        Gold = 组件.Slot(SimComponents.Gold);
        Stone = 组件.Slot(SimComponents.Stone);
        ResourceColumns = new 列组4(Wood, Food, Gold, Stone);
    }
}

internal readonly struct 修理列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot State;
    public readonly ColumnSlot TargetBase;

    public 修理列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Repair);
        State = 组件.Slot(SimComponents.State);
        TargetBase = 组件.Slot(SimComponents.TargetBase);
    }
}

internal readonly struct 奇观列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Complete;

    public 奇观列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Wonder);
        Complete = 组件.Slot(SimComponents.Complete);
    }
}

internal readonly struct 研究槽列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot ResearchKind;
    public readonly ColumnSlot ResearchMaxProgress;
    public readonly ColumnSlot ResearchPaidFood;
    public readonly ColumnSlot ResearchPaidGold;
    public readonly ColumnSlot ResearchProgress;
    public readonly ColumnSlot ResearchTarget;

    public 研究槽列(SimWorld world)
    {
        组件 = world.Access(SimComponents.ResearchSlot);
        ResearchKind = 组件.Slot(SimComponents.ResearchKind);
        ResearchMaxProgress = 组件.Slot(SimComponents.ResearchMaxProgress);
        ResearchPaidFood = 组件.Slot(SimComponents.ResearchPaidFood);
        ResearchPaidGold = 组件.Slot(SimComponents.ResearchPaidGold);
        ResearchProgress = 组件.Slot(SimComponents.ResearchProgress);
        ResearchTarget = 组件.Slot(SimComponents.ResearchTarget);
    }
}

internal readonly struct 玩家进度列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Age;
    public readonly ColumnSlot AutoReseed;
    public readonly ColumnSlot Research;
    public readonly ColumnSlot ResearchHigh;

    public 玩家进度列(SimWorld world)
    {
        组件 = world.Access(SimComponents.PlayerProgress);
        Age = 组件.Slot(SimComponents.Age);
        AutoReseed = 组件.Slot(SimComponents.AutoReseed);
        Research = 组件.Slot(SimComponents.Research);
        ResearchHigh = 组件.Slot(SimComponents.ResearchHigh);
    }
}

internal readonly struct 乘载列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot HadGather;
    public readonly ColumnSlot TargetEntity;

    public 乘载列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Aboard);
        HadGather = 组件.Slot(SimComponents.HadGather);
        TargetEntity = 组件.Slot(SimComponents.TargetEntity);
    }
}

internal readonly struct 驻守列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Contribution;
    public readonly ColumnSlot HadGather;
    public readonly ColumnSlot TargetEntity;
    public readonly ColumnSlot TownBell;

    public 驻守列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Garrisoned);
        Contribution = 组件.Slot(SimComponents.Contribution);
        HadGather = 组件.Slot(SimComponents.HadGather);
        TargetEntity = 组件.Slot(SimComponents.TargetEntity);
        TownBell = 组件.Slot(SimComponents.TownBell);
    }
}

internal readonly struct 猎物列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Meat;
    public readonly ColumnSlot Species;

    public 猎物列(SimWorld world)
    {
        组件 = world.Access(SimComponents.HuntingAnimal);
        Meat = 组件.Slot(SimComponents.Meat);
        Species = 组件.Slot(SimComponents.Species);
    }
}

internal readonly struct 野兽列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot BeastHomeX;
    public readonly ColumnSlot BeastHomeY;
    public readonly ColumnSlot BeastLure;
    public readonly ColumnSlot BeastRoused;
    public readonly ColumnSlot HerdOwner;
    public readonly ColumnSlot BeastFleeTicks;
    public readonly ColumnSlot BeastLastHp;
    public readonly ColumnSlot BeastThreatX;
    public readonly ColumnSlot BeastThreatY;

    public 野兽列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Beast);
        BeastHomeX = 组件.Slot(SimComponents.BeastHomeX);
        BeastHomeY = 组件.Slot(SimComponents.BeastHomeY);
        BeastLure = 组件.Slot(SimComponents.BeastLure);
        BeastRoused = 组件.Slot(SimComponents.BeastRoused);
        HerdOwner = 组件.Slot(SimComponents.HerdOwner);
        BeastFleeTicks = 组件.Slot(SimComponents.BeastFleeTicks);
        BeastLastHp = 组件.Slot(SimComponents.BeastLastHp);
        BeastThreatX = 组件.Slot(SimComponents.BeastThreatX);
        BeastThreatY = 组件.Slot(SimComponents.BeastThreatY);
    }
}

internal readonly struct 尸体列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot RotTicks;

    public 尸体列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Corpse);
        RotTicks = 组件.Slot(SimComponents.RotTicks);
    }
}

internal readonly struct 僧侣列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot ConversionResistance;
    public readonly ColumnSlot ConvertProgress;
    public readonly ColumnSlot 招降射程;
    public readonly ColumnSlot ConvertRate;
    public readonly ColumnSlot ConvertRequired;
    public readonly ColumnSlot HealRate;
    public readonly ColumnSlot LastHp;
    public readonly ColumnSlot RangeSq;
    public readonly ColumnSlot State;
    public readonly ColumnSlot TargetEntity;

    public 僧侣列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Monk);
        ConversionResistance = 组件.Slot(SimComponents.ConversionResistance);
        ConvertProgress = 组件.Slot(SimComponents.ConvertProgress);
        招降射程 = 组件.Slot(SimComponents.招降射程);
        ConvertRate = 组件.Slot(SimComponents.ConvertRate);
        ConvertRequired = 组件.Slot(SimComponents.ConvertRequired);
        HealRate = 组件.Slot(SimComponents.HealRate);
        LastHp = 组件.Slot(SimComponents.LastHp);
        RangeSq = 组件.Slot(SimComponents.RangeSq);
        State = 组件.Slot(SimComponents.State);
        TargetEntity = 组件.Slot(SimComponents.TargetEntity);
    }
}

internal readonly struct 指令列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Aux;
    public readonly ColumnSlot AuxX;
    public readonly ColumnSlot AuxY;
    public readonly ColumnSlot OrderState;
    public readonly ColumnSlot OrderType;
    public readonly ColumnSlot QueueCount;
    public readonly ColumnSlot TargetEntity;
    public readonly ColumnSlot TargetX;
    public readonly ColumnSlot TargetY;
    public readonly 列组3 QueueAuxColumns;
    public readonly 列组3 QueueAuxXColumns;
    public readonly 列组3 QueueAuxYColumns;
    public readonly 列组3 QueueTargetColumns;
    public readonly 列组3 QueueTypeColumns;
    public readonly 列组3 QueueXColumns;
    public readonly 列组3 QueueYColumns;

    public 指令列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Order);
        Aux = 组件.Slot(SimComponents.Aux);
        AuxX = 组件.Slot(SimComponents.AuxX);
        AuxY = 组件.Slot(SimComponents.AuxY);
        OrderState = 组件.Slot(SimComponents.OrderState);
        OrderType = 组件.Slot(SimComponents.OrderType);
        QueueCount = 组件.Slot(SimComponents.QueueCount);
        TargetEntity = 组件.Slot(SimComponents.TargetEntity);
        TargetX = 组件.Slot(SimComponents.TargetX);
        TargetY = 组件.Slot(SimComponents.TargetY);
        QueueAuxColumns = new 列组3(组件.Slot("q0_aux"), 组件.Slot("q1_aux"), 组件.Slot("q2_aux"));
        QueueAuxXColumns = new 列组3(组件.Slot("q0_aux_x"), 组件.Slot("q1_aux_x"), 组件.Slot("q2_aux_x"));
        QueueAuxYColumns = new 列组3(组件.Slot("q0_aux_y"), 组件.Slot("q1_aux_y"), 组件.Slot("q2_aux_y"));
        QueueTargetColumns = new 列组3(组件.Slot("q0_target"), 组件.Slot("q1_target"), 组件.Slot("q2_target"));
        QueueTypeColumns = new 列组3(组件.Slot("q0_type"), 组件.Slot("q1_type"), 组件.Slot("q2_type"));
        QueueXColumns = new 列组3(组件.Slot("q0_x"), 组件.Slot("q1_x"), 组件.Slot("q2_x"));
        QueueYColumns = new 列组3(组件.Slot("q0_y"), 组件.Slot("q1_y"), 组件.Slot("q2_y"));
    }
}

internal readonly struct 生产列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot ProdCurrent;
    public readonly ColumnSlot ProdQueueCount;
    public readonly ColumnSlot ProdRepeat;
    public readonly ColumnSlot ProdRepeatType;
    public readonly ColumnSlot ProdTicksLeft;
    public readonly ColumnSlot ProdTicksTotal;
    public readonly 列组5 ProdQueueColumns;

    public 生产列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Production);
        ProdCurrent = 组件.Slot(SimComponents.ProdCurrent);
        ProdQueueCount = 组件.Slot(SimComponents.ProdQueueCount);
        ProdRepeat = 组件.Slot(SimComponents.ProdRepeat);
        ProdRepeatType = 组件.Slot(SimComponents.ProdRepeatType);
        ProdTicksLeft = 组件.Slot(SimComponents.ProdTicksLeft);
        ProdTicksTotal = 组件.Slot(SimComponents.ProdTicksTotal);
        ProdQueueColumns = new 列组5(组件.Slot("prod_q0"), 组件.Slot("prod_q1"), 组件.Slot("prod_q2"), 组件.Slot("prod_q3"), 组件.Slot("prod_q4"));
    }
}

internal readonly struct 弹道列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot ProjectileAttackClass;
    public readonly ColumnSlot ProjectileDamage;
    public readonly ColumnSlot ProjectileImpactX;
    public readonly ColumnSlot ProjectileImpactY;
    public readonly ColumnSlot ProjectileOriginX;
    public readonly ColumnSlot ProjectileOriginY;
    public readonly ColumnSlot ProjectilePierce;
    public readonly ColumnSlot ProjectileRadius;
    public readonly ColumnSlot ProjectileRawDamage;
    public readonly ColumnSlot ProjectileSource;
    public readonly ColumnSlot ProjectileTarget;
    public readonly ColumnSlot ProjectileTicksLeft;
    public readonly ColumnSlot ProjectileUnitType;

    public 弹道列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Projectile);
        ProjectileAttackClass = 组件.Slot(SimComponents.ProjectileAttackClass);
        ProjectileDamage = 组件.Slot(SimComponents.ProjectileDamage);
        ProjectileImpactX = 组件.Slot(SimComponents.ProjectileImpactX);
        ProjectileImpactY = 组件.Slot(SimComponents.ProjectileImpactY);
        ProjectileOriginX = 组件.Slot(SimComponents.ProjectileOriginX);
        ProjectileOriginY = 组件.Slot(SimComponents.ProjectileOriginY);
        ProjectilePierce = 组件.Slot(SimComponents.ProjectilePierce);
        ProjectileRadius = 组件.Slot(SimComponents.ProjectileRadius);
        ProjectileRawDamage = 组件.Slot(SimComponents.ProjectileRawDamage);
        ProjectileSource = 组件.Slot(SimComponents.ProjectileSource);
        ProjectileTarget = 组件.Slot(SimComponents.ProjectileTarget);
        ProjectileTicksLeft = 组件.Slot(SimComponents.ProjectileTicksLeft);
        ProjectileUnitType = 组件.Slot(SimComponents.ProjectileUnitType);
    }
}

internal readonly struct 集结点列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot RallyTarget;
    public readonly ColumnSlot RallyX;
    public readonly ColumnSlot RallyY;

    public 集结点列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Rally);
        RallyTarget = 组件.Slot(SimComponents.RallyTarget);
        RallyX = 组件.Slot(SimComponents.RallyX);
        RallyY = 组件.Slot(SimComponents.RallyY);
    }
}

internal readonly struct 圣物列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Carrier;
    public readonly ColumnSlot HolderTeam;
    public readonly ColumnSlot StoredIn;

    public 圣物列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Relic);
        Carrier = 组件.Slot(SimComponents.Carrier);
        HolderTeam = 组件.Slot(SimComponents.HolderTeam);
        StoredIn = 组件.Slot(SimComponents.StoredIn);
    }
}

internal readonly struct 圣物槽列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot GoldPeriod;
    public readonly ColumnSlot GoldProgress;
    public readonly ColumnSlot GoldRate;
    public readonly ColumnSlot TeamId;

    public 圣物槽列(SimWorld world)
    {
        组件 = world.Access(SimComponents.RelicSlot);
        GoldPeriod = 组件.Slot(SimComponents.GoldPeriod);
        GoldProgress = 组件.Slot(SimComponents.GoldProgress);
        GoldRate = 组件.Slot(SimComponents.GoldRate);
        TeamId = 组件.Slot(SimComponents.TeamId);
    }
}

internal readonly struct 市场状态列
{
    public readonly ComponentAccess 组件;
    public readonly 列组4 RateColumns;

    public 市场状态列(SimWorld world)
    {
        组件 = world.Access(SimComponents.MarketState);
        RateColumns = new 列组4(组件.Slot("rate_wood"), 组件.Slot("rate_food"), 组件.Slot("rate_gold"), 组件.Slot("rate_stone"));
    }
}

internal readonly struct 贸易列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot TradeHome;
    public readonly ColumnSlot TradeTarget;

    public 贸易列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Trade);
        TradeHome = 组件.Slot(SimComponents.TradeHome);
        TradeTarget = 组件.Slot(SimComponents.TradeTarget);
    }
}

internal readonly struct 运输列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot Capacity;
    public readonly ColumnSlot Count;

    public 运输列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Transport);
        Capacity = 组件.Slot(SimComponents.Capacity);
        Count = 组件.Slot(SimComponents.Count);
    }
}

internal readonly struct 攻地列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot X;
    public readonly ColumnSlot Y;

    public 攻地列(SimWorld world)
    {
        组件 = world.Access(SimComponents.AttackGround);
        X = 组件.Slot(SimComponents.X);
        Y = 组件.Slot(SimComponents.Y);
    }
}

internal readonly struct 攻击目标列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot TargetEntity;

    public 攻击目标列(SimWorld world)
    {
        组件 = world.Access(SimComponents.AttackTarget);
        TargetEntity = 组件.Slot(SimComponents.TargetEntity);
    }
}

internal readonly struct 交战列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot AutoTarget;
    public readonly ColumnSlot OriginX;
    public readonly ColumnSlot OriginY;

    public 交战列(SimWorld world, bool 立即建列 = false)
    {
        组件 = world.Access(SimComponents.Engage);
        AutoTarget = 立即建列 ? 列槽.立即(组件, SimComponents.AutoTarget) : 组件.Slot(SimComponents.AutoTarget);
        OriginX = 立即建列 ? 列槽.立即(组件, SimComponents.OriginX) : 组件.Slot(SimComponents.OriginX);
        OriginY = 立即建列 ? 列槽.立即(组件, SimComponents.OriginY) : 组件.Slot(SimComponents.OriginY);
    }
}

internal readonly struct 国王列
{
    public readonly ComponentAccess 组件;

    public 国王列(SimWorld world)
    {
        组件 = world.Access(SimComponents.King);
    }
}

internal readonly struct 投石机列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot State;

    public 投石机列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Trebuchet);
        State = 组件.Slot(SimComponents.State);
    }
}

internal readonly struct 领域列
{
    public readonly ComponentAccess 组件;
    public readonly ColumnSlot DomainId;

    public 领域列(SimWorld world)
    {
        组件 = world.Access(SimComponents.Domain);
        DomainId = 组件.Slot(SimComponents.DomainId);
    }
}
