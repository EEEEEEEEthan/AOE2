using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>攻城塔：攻城武器工厂可训练、无主动攻击、容量 4、装载步兵、紧邻城墙卸载越墙、被毁乘员随车损失与快照同步。</summary>
public static partial class KernelSelfTest
{
    private static void 检查攻城塔(List<string> 失败项)
    {
        Expect(失败项, UnitDefs.DisplayName(UnitDefs.SiegeTower) == "攻城塔", "siege tower has display name");
        Expect(失败项,
            UnitDefs.Cost(UnitDefs.SiegeTower).Wood == 200
                && UnitDefs.Cost(UnitDefs.SiegeTower).Gold == 160,
            "siege tower cost matches 200 wood 160 gold");
        Expect(失败项,
            UnitDefs.IsSiegeTower(UnitDefs.SiegeTower)
                && !UnitDefs.IsRam(UnitDefs.SiegeTower)
                && UnitDefs.IsGarrisonCarrier(UnitDefs.SiegeTower)
                && UnitDefs.IsRepairableUnitType(UnitDefs.SiegeTower),
            "siege tower is a repairable garrison carrier, not a ram");
        Expect(失败项,
            UnitCatalog.是否可训练(建立生产模拟(623), 0, BuildingTypes.SiegeWorkshop, UnitDefs.SiegeTower),
            "siege workshop can train siege tower");
        Expect(失败项,
            System.Array.IndexOf(UnitCatalog.建筑可训练单位(BuildingTypes.SiegeWorkshop, CivilizationCatalog.Generic),
                UnitDefs.SiegeTower) >= 0,
            "siege workshop trainable list includes siege tower");
        Expect(失败项,
            UnitCatalog.Ticks(UnitDefs.SiegeTower) > 0
                && UnitCatalog.Population(UnitDefs.SiegeTower) == 1,
            "siege tower has positive training time and one population");

        检查攻城塔生产(失败项);
        检查攻城塔装载(失败项);
        检查攻城塔越墙(失败项);
        检查攻城塔被毁乘员结算(失败项);
    }

    private static GameSim 建立生产模拟(long 种子)
    {
        var 模拟 = new GameSim(new NavGrid(24, 24), 种子, 2, 6);
        for (long 资源种类 = 0; 资源种类 < 4; 资源种类++)
        {
            模拟.AddResource(0, 资源种类, 2000);
        }
        模拟.AddPopulationCap(0, 50);
        return 模拟;
    }

    private static void 检查攻城塔生产(List<string> 失败项)
    {
        var 模拟 = 建立生产模拟(621);
        long 攻城武器工厂 = 模拟.SpawnCompletedBuilding(8, 2, 0, BuildingTypes.SiegeWorkshop);
        long 木材初始 = 模拟.Resource(0, GameSim.ResourceWood);
        long 黄金初始 = 模拟.Resource(0, GameSim.ResourceGold);
        Expect(失败项, 模拟.Train(攻城武器工厂, UnitDefs.SiegeTower), "siege tower training accepted");
        Expect(失败项,
            模拟.Resource(0, GameSim.ResourceWood) == 木材初始 - 200
                && 模拟.Resource(0, GameSim.ResourceGold) == 黄金初始 - 160,
            "siege tower cost paid on enqueue");
        AdvanceTicks(模拟, (int)UnitCatalog.Ticks(UnitDefs.SiegeTower) + 1);
        long 攻城塔 = 查找单位类型(模拟, 0, UnitDefs.SiegeTower);
        Expect(失败项, 攻城塔 >= 0, "siege tower spawns after training");
        Expect(失败项,
            攻城塔 >= 0 && 模拟.World.GetValue(攻城塔, SimComponents.Combat, SimComponents.Damage) == 0,
            "siege tower has no attack damage");
        Expect(失败项,
            攻城塔 >= 0
                && 模拟.World.GetValue(攻城塔, SimComponents.Combat, SimComponents.Stance)
                    == CombatStance.NoAttack,
            "siege tower spawns in no-attack stance");
    }

    private static void 检查攻城塔装载(List<string> 失败项)
    {
        var 模拟 = new GameSim(new NavGrid(24, 24), 622, 2, 6);
        long 攻城塔 = 模拟.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        Expect(失败项, 攻城塔 >= 0, "siege tower spawns");
        Expect(失败项,
            RamGarrisonSystem.是否运载载体(模拟.World, 攻城塔)
                && 模拟.World.GetValue(攻城塔, SimComponents.Garrison, SimComponents.Capacity) == 4,
            "siege tower carries a capacity-4 garrison ledger");
        long 基础移速 = 模拟.World.GetValue(攻城塔, SimComponents.Move, SimComponents.Speed);
        long 弓兵 = 模拟.SpawnUnit(6, 5, 0, UnitDefs.Archer);
        Expect(失败项, !模拟.IssueGarrison(弓兵, 攻城塔), "archer cannot board siege tower");
        long 敌方步兵 = 模拟.SpawnUnit(4, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        Expect(失败项, !模拟.IssueGarrison(敌方步兵, 攻城塔), "enemy infantry cannot board siege tower");
        var 站位格 = new (int X, int Y)[] { (5, 6), (6, 5), (4, 5), (5, 4), (6, 6) };
        int 上车人数 = 0;
        foreach ((int 横坐标, int 纵坐标) in 站位格)
        {
            long 步兵 = 模拟.SpawnUnit(横坐标, 纵坐标, 0, UnitDefs.Swordsman);
            if (模拟.IssueGarrison(步兵, 攻城塔))
            {
                上车人数 += 1;
            }
        }
        Expect(失败项, 上车人数 == 4, "siege tower boards exactly four infantry");
        Expect(失败项,
            模拟.World.GetValue(攻城塔, SimComponents.Move, SimComponents.Speed) == 基础移速,
            "siege tower speed is unaffected by passengers");
        SnapshotFrame 快照 = SnapshotFrame.Build(模拟.World, 0);
        bool 快照一致 = false;
        foreach (EntitySnapshot 实体 in 快照.Entities)
        {
            if (实体.Id == 攻城塔)
            {
                快照一致 = 实体.GarrisonCapacity == 4 && 实体.GarrisonCount == 4;
            }
        }
        Expect(失败项, 快照一致, "snapshot carries siege tower garrison count and capacity");
    }

    private static void 检查攻城塔越墙(List<string> 失败项)
    {
        var 模拟 = new GameSim(new NavGrid(24, 24), 623, 2, 6);
        long 石墙 = 模拟.SpawnCompletedBuilding(8, 5, 0, BuildingTypes.Wall);
        Expect(失败项, 石墙 >= 0, "wall placed");
        long 攻城塔 = 模拟.SpawnUnit(7, 5, 0, UnitDefs.SiegeTower);
        Expect(失败项, 攻城塔 >= 0, "siege tower spawned beside wall");
        var 站位格 = new (int X, int Y)[] { (6, 5), (7, 6), (7, 4), (6, 4) };
        var 乘员列表 = new long[站位格.Length];
        for (int 序号 = 0; 序号 < 站位格.Length; 序号++)
        {
            乘员列表[序号] = 模拟.SpawnUnit(站位格[序号].X, 站位格[序号].Y, 0, UnitDefs.Swordsman);
            Expect(失败项, 模拟.IssueGarrison(乘员列表[序号], 攻城塔), "infantry boards siege tower");
        }
        Expect(失败项, 模拟.IssueUngarrisonBuilding(攻城塔) == 4, "siege tower unloads all passengers");
        bool 全部越墙 = true;
        foreach (long 步兵 in 乘员列表)
        {
            if (!模拟.World.HasComponent(步兵, SimComponents.Position))
            {
                全部越墙 = false;
                continue;
            }
            long 横坐标 = Fixed.ToInt(模拟.World.GetValue(步兵, SimComponents.Position, SimComponents.X));
            long 纵坐标 = Fixed.ToInt(模拟.World.GetValue(步兵, SimComponents.Position, SimComponents.Y));
            if (横坐标 <= 8 || 纵坐标 < 3 || 纵坐标 > 7)
            {
                全部越墙 = false;
            }
        }
        Expect(失败项, 全部越墙, "passengers land on the far side of the wall");

        var 平原模拟 = new GameSim(new NavGrid(24, 24), 624, 2, 6);
        long 平原攻城塔 = 平原模拟.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        long 单独步兵 = 平原模拟.SpawnUnit(6, 5, 0, UnitDefs.Swordsman);
        Expect(失败项, 平原模拟.IssueGarrison(单独步兵, 平原攻城塔), "infantry boards tower away from walls");
        Expect(失败项, 平原模拟.IssueUngarrisonBuilding(平原攻城塔) == 1, "tower unloads away from walls");
        long 步兵横坐标 = Fixed.ToInt(平原模拟.World.GetValue(单独步兵, SimComponents.Position, SimComponents.X));
        long 步兵纵坐标 = Fixed.ToInt(平原模拟.World.GetValue(单独步兵, SimComponents.Position, SimComponents.Y));
        Expect(失败项,
            System.Math.Abs(步兵横坐标 - 5) <= 2 && System.Math.Abs(步兵纵坐标 - 5) <= 2,
            "without wall passengers land around the tower as usual");
    }

    private static void 检查攻城塔被毁乘员结算(List<string> 失败项)
    {
        var 模拟 = new GameSim(new NavGrid(24, 24), 625, 2, 6);
        long 攻城塔 = 模拟.SpawnUnit(5, 5, 0, UnitDefs.SiegeTower);
        long 乘员 = 模拟.SpawnUnit(5, 6, 0, UnitDefs.Swordsman);
        Expect(失败项, 模拟.IssueGarrison(乘员, 攻城塔), "infantry boards doomed siege tower");
        long 攻击者 = 模拟.SpawnUnit(6, 5, 1, UnitDefs.Swordsman);
        模拟.World.SetValue(攻城塔, SimComponents.Health, SimComponents.Hp, 1);
        模拟.IssueAttack(攻击者, 攻城塔);
        for (int 刻 = 0; 刻 < 400 && 模拟.World.IsAlive(攻城塔); 刻++)
        {
            模拟.SimulateTick();
        }
        Expect(失败项, !模拟.World.IsAlive(攻城塔), "siege tower is destroyed by attack");
        Expect(失败项, !模拟.World.IsAlive(乘员), "passengers die with the destroyed siege tower");
    }
}
