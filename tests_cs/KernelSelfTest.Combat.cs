using System.Collections.Generic;
using AoeSim;
using static AoeSim.SelfTests.SelfTestBase;

namespace AoeSim.SelfTests;

/// <summary>战斗语义：伤害、兵种克制、弹道、攻击指令与姿态。</summary>
public static partial class KernelSelfTest
{
    private static void CheckCombat(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(12, 12), 21);
        long attacker = sim.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0);
        long victim = sim.SpawnUnit(6, 5, 1, 30, 10, 1.0, 1.0, 0.0);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.World.IsAlive(attacker) && !sim.World.IsAlive(victim), "combat enemy dies");

        var friendly = new GameSim(new NavGrid(12, 12), 22);
        friendly.SpawnUnit(5, 5, 0, 40, 10, 1.0, 1.0, 0.0);
        friendly.SpawnUnit(6, 5, 0, 40, 10, 1.0, 1.0, 0.0);
        for (int tick = 0; tick < 40; tick++)
        {
            friendly.SimulateTick();
        }
        int aliveCount = 0;
        foreach (long id in friendly.World.Entities())
        {
            if (friendly.World.IsAlive(id))
            {
                aliveCount += 1;
            }
        }
        Expect(failures, aliveCount == 2, "combat friendly fire disabled");
    }

    /// <summary>
    /// 空闲作战单位按 id 与 tick 错峰索敌：大批驻守单位附近无敌方时，半径查询次数应远低于
    /// 每 tick 全量重扫；同时新出现的敌人仍能在有限 tick 内被发现，交战结果与校验和保持确定。
    /// </summary>
    private static void CheckAcquireThrottle(List<string> failures)
    {
        var idle = new GameSim(new NavGrid(64, 64), 501);
        for (int index = 0; index < 32; index++)
        {
            idle.SpawnUnit(4 + index, 4 + index, 0, UnitDefs.Swordsman, CombatStance.Aggressive);
        }
        idle.Spatial.ResetRadiusQueryCount();
        for (int tick = 0; tick < 40; tick++)
        {
            idle.SimulateTick();
        }
        long queries = idle.Spatial.RadiusQueryCount;
        Expect(failures, queries > 0, "idle units still rescan periodically");
        Expect(failures, queries <= 32 * 12, $"idle acquire throttled near one scan per interval (queries={queries})");
        Expect(failures, queries * 2 < 32 * 40, "idle acquire scans well below the every-tick baseline");

        var contact = new GameSim(new NavGrid(24, 24), 502);
        contact.SpawnUnit(2, 2, 0, UnitDefs.Swordsman, CombatStance.Aggressive);
        for (int tick = 0; tick < 3; tick++)
        {
            contact.SimulateTick();
        }
        long intruder = contact.SpawnUnit(3, 2, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        for (int tick = 0; tick < 8; tick++)
        {
            contact.SimulateTick();
        }
        Expect(failures,
            contact.World.GetValue(intruder, SimComponents.Health, SimComponents.Hp) <
                contact.World.GetValue(intruder, SimComponents.Health, SimComponents.MaxHp),
            "throttled idle unit still spots and engages a newly adjacent enemy");

        Expect(failures, AcquireThrottleChecksum() == AcquireThrottleChecksum(),
            "throttled acquire lockstep deterministic");
    }

    /// <summary>错峰索敌场景的两次相同运行必须产出相同校验和，防止相位依赖不稳定输入。</summary>
    private static long AcquireThrottleChecksum()
    {
        var sim = new GameSim(new NavGrid(32, 32), 503, 2, 6);
        for (int index = 0; index < 12; index++)
        {
            sim.SpawnUnit(3 + (index % 6) * 3, 3 + (index / 6) * 8, 0, UnitDefs.Swordsman, CombatStance.Aggressive);
        }
        sim.SpawnUnit(16, 16, 1, UnitDefs.Knight, CombatStance.Aggressive);
        for (int tick = 0; tick < 60; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    /// <summary>
    /// 攻击移动同样按 id/tick 相位错峰索敌：大批单位攻击移动、周围无敌时，半径查询次数应约为
    /// 「单位数 × tick / 间隔」，而不是每 tick 每单位各查一次；且单位仍须真正向目标推进。
    /// </summary>
    private static void 检查攻击移动节流(List<string> failures)
    {
        const int 单位数 = 32;
        var sim = new GameSim(new NavGrid(64, 64), 601);
        var 编号列表 = new List<long>();
        for (int 序号 = 0; 序号 < 单位数; 序号++)
        {
            long 编号 = sim.SpawnUnit(2 + 序号 % 8, 2 + 序号 / 8, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
            编号列表.Add(编号);
            sim.IssueAttackMove(编号, 58, 58);
        }
        sim.Spatial.ResetRadiusQueryCount();
        for (int 帧 = 0; 帧 < 40; 帧++)
        {
            sim.SimulateTick();
        }
        long 查询次数 = sim.Spatial.RadiusQueryCount;
        Expect(failures, 查询次数 > 0, "attack-move still scans for enemies periodically");
        Expect(failures, 查询次数 <= 单位数 * 12,
            $"attack-move acquire throttled near one scan per interval (queries={查询次数})");
        Expect(failures, 查询次数 * 2 < 单位数 * 40,
            "attack-move acquire scans well below the every-tick baseline");

        long 首个 = 编号列表[0];
        long 首个X = Fixed.ToInt(sim.World.GetValue(首个, SimComponents.Position, SimComponents.X));
        Expect(failures, 首个X > 2, "attack-move unit advances toward its target");

        Expect(failures, 攻击移动节流校验和() == 攻击移动节流校验和(),
            "throttled attack-move acquire lockstep deterministic");
    }

    private static long 攻击移动节流校验和()
    {
        var sim = new GameSim(new NavGrid(48, 48), 602, 2, 6);
        for (int 序号 = 0; 序号 < 24; 序号++)
        {
            long 编号 = sim.SpawnUnit(2 + 序号 % 8, 2 + 序号 / 8, 0, UnitDefs.Swordsman);
            sim.IssueAttackMove(编号, 44, 44);
        }
        sim.SpawnUnit(30, 30, 1, UnitDefs.Knight, CombatStance.NoAttack);
        for (int 帧 = 0; 帧 < 60; 帧++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckUnitTypes(List<string> failures)
    {
        var armored = new GameSim(new NavGrid(12, 12), 401);
        long armoredAttacker = armored.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long armoredTarget = armored.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        SetStat(armored, armoredAttacker, SimComponents.Damage, 10);
        SetStat(armored, armoredAttacker, SimComponents.AttackClass, UnitAttackClass.Melee);
        SetStat(armored, armoredTarget, SimComponents.ArmorMelee, 3);
        long armoredFull = armored.World.GetValue(armoredTarget, SimComponents.Health, SimComponents.MaxHp);
        armored.IssueAttack(armoredAttacker, armoredTarget);
        armored.SimulateTick();
        Expect(failures,
            armored.World.GetValue(armoredTarget, SimComponents.Health, SimComponents.Hp) == armoredFull - 7,
            "armor reduces matching attack class");

        var piercing = new GameSim(new NavGrid(12, 12), 402);
        long piercer = piercing.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long drilled = piercing.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        SetStat(piercing, piercer, SimComponents.Damage, 10);
        SetStat(piercing, piercer, SimComponents.AttackClass, UnitAttackClass.Pierce);
        SetStat(piercing, drilled, SimComponents.ArmorPierce, 4);
        SetStat(piercing, drilled, SimComponents.ArmorMelee, 0);
        long drilledFull = piercing.World.GetValue(drilled, SimComponents.Health, SimComponents.MaxHp);
        piercing.IssueAttack(piercer, drilled);
        piercing.SimulateTick();
        Expect(failures,
            piercing.World.GetValue(drilled, SimComponents.Health, SimComponents.Hp) == drilledFull - 6,
            "only the matching armor column applies");

        var minimum = new GameSim(new NavGrid(12, 12), 403);
        long weak = minimum.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long wall = minimum.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        SetStat(minimum, weak, SimComponents.Damage, 2);
        SetStat(minimum, weak, SimComponents.AttackClass, UnitAttackClass.Melee);
        SetStat(minimum, wall, SimComponents.ArmorMelee, 50);
        long wallFull = minimum.World.GetValue(wall, SimComponents.Health, SimComponents.MaxHp);
        minimum.IssueAttack(weak, wall);
        minimum.SimulateTick();
        Expect(failures,
            minimum.World.GetValue(wall, SimComponents.Health, SimComponents.Hp) == wallFull - 1,
            "damage never drops below one");

        var counter = new GameSim(new NavGrid(12, 12), 404);
        long spearman = counter.SpawnUnit(5, 5, 0, UnitDefs.Spearman, CombatStance.NoAttack);
        long knight = counter.SpawnUnit(6, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        counter.IssueAttack(spearman, knight);
        counter.SimulateTick();
        long spearDamage = 100 - counter.World.GetValue(knight, SimComponents.Health, SimComponents.Hp);
        Expect(failures, spearDamage == 19, "spearman bonus vs cavalry");

        var plain = new GameSim(new NavGrid(12, 12), 405);
        long swordsman = plain.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long plainKnight = plain.SpawnUnit(6, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        plain.IssueAttack(swordsman, plainKnight);
        plain.SimulateTick();
        long swordDamage = 100 - plain.World.GetValue(plainKnight, SimComponents.Health, SimComponents.Hp);
        Expect(failures, spearDamage > swordDamage, "counter unit outdamages plain unit");

        var archerSim = new GameSim(new NavGrid(16, 16), 406);
        long archer = archerSim.SpawnUnit(5, 5, 0, UnitDefs.Archer, CombatStance.NoAttack);
        long prey = archerSim.SpawnUnit(6, 5, 1, UnitDefs.Knight, CombatStance.NoAttack);
        Expect(failures, archerSim.World.GetValue(archer, SimComponents.Combat, SimComponents.IsRanged) == 1, "archer marked ranged");
        archerSim.IssueAttack(archer, prey);
        archerSim.SimulateTick();
        Expect(failures,
            archerSim.World.GetValue(prey, SimComponents.Health, SimComponents.Hp) == 100,
            "ranged damage travels as projectile");
        archerSim.SimulateTick();
        Expect(failures,
            archerSim.World.GetValue(prey, SimComponents.Health, SimComponents.Hp) < 100,
            "projectile lands on later tick");

        Expect(failures, UnitTypeChecksum() == UnitTypeChecksum(), "unit types deterministic");
        Expect(failures, UnitTypeChecksum() != 0, "unit type checksum populated");
    }

    private static void CheckSiege(List<string> failures)
    {
        var vsBuilding = new GameSim(new NavGrid(16, 16), 408);
        long ram = vsBuilding.SpawnUnit(5, 5, 0, UnitDefs.BatteringRam, CombatStance.NoAttack);
        Expect(failures, ram >= 0, "battering ram is available to every civilization");
        long hall = vsBuilding.SpawnBuilding(6, 5, 1, 1000);
        vsBuilding.IssueAttack(ram, hall);
        vsBuilding.SimulateTick();
        long buildingDamage = 1000 - vsBuilding.World.GetValue(hall, SimComponents.Health, SimComponents.Hp);
        Expect(failures, buildingDamage == 95, "battering ram applies siege bonus to buildings");

        var vsUnit = new GameSim(new NavGrid(16, 16), 409);
        long ramUnit = vsUnit.SpawnUnit(5, 5, 0, UnitDefs.BatteringRam, CombatStance.NoAttack);
        long soldier = vsUnit.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long soldierFull = vsUnit.World.GetValue(soldier, SimComponents.Health, SimComponents.Hp);
        vsUnit.IssueAttack(ramUnit, soldier);
        vsUnit.SimulateTick();
        long unitDamage = soldierFull - vsUnit.World.GetValue(soldier, SimComponents.Health, SimComponents.Hp);
        Expect(failures, unitDamage == 5, "battering ram keeps low damage against units");
        Expect(failures, unitDamage < buildingDamage, "siege bonus only applies to buildings");

        var footprintTarget = new GameSim(new NavGrid(16, 16), 410);
        long swordsman = footprintTarget.SpawnUnit(9, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long footprintHall = footprintTarget.SpawnBuilding(5, 5, 1, 1000);
        footprintTarget.World.SetValue(footprintHall, SimComponents.Footprint, SimComponents.FootprintWidth, 4);
        footprintTarget.World.SetValue(footprintHall, SimComponents.Footprint, SimComponents.FootprintHeight, 4);
        footprintTarget.IssueAttack(swordsman, footprintHall);
        footprintTarget.SimulateTick();
        Expect(failures,
            footprintTarget.World.GetValue(footprintHall, SimComponents.Health, SimComponents.Hp) < 1000,
            "melee attacks a building from its footprint edge, not its center");
    }

    private static void CheckBuildingArmor(List<string> failures)
    {
        long meleeArmor = BuildingTypes.Armor(BuildingTypes.TownCenter, UnitAttackClass.Melee);
        long pierceArmor = BuildingTypes.Armor(BuildingTypes.TownCenter, UnitAttackClass.Pierce);
        long siegeArmor = BuildingTypes.Armor(BuildingTypes.TownCenter, UnitAttackClass.Siege);
        Expect(failures, meleeArmor > 0 && pierceArmor > 0,
            "town center exposes configured melee/pierce armor");

        // 近战：剑士基础攻击先扣建筑近战护甲，不能被建筑吃满额。
        var melee = new GameSim(new NavGrid(16, 16), 730);
        long swordsman = melee.SpawnUnit(5, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        long meleeHall = melee.SpawnBuilding(6, 5, 1, 1000);
        melee.World.SetValue(meleeHall, SimComponents.Building, SimComponents.BuildingType, BuildingTypes.TownCenter);
        long meleeBase = melee.World.GetValue(swordsman, SimComponents.Combat, SimComponents.Damage);
        melee.IssueAttack(swordsman, meleeHall);
        melee.SimulateTick();
        long meleeDamage = 1000 - Hp(melee, meleeHall);
        Expect(failures, meleeDamage == System.Math.Max(meleeBase - meleeArmor, 1),
            "melee attack subtracts building melee armor before bonus");

        // 攻城：冲车基础攻击扣攻城护甲后叠加对建筑的高额附加，拆建远快于剑士。
        var siege = new GameSim(new NavGrid(16, 16), 731);
        long ram = siege.SpawnUnit(5, 5, 0, UnitDefs.BatteringRam, CombatStance.NoAttack);
        long siegeHall = siege.SpawnBuilding(6, 5, 1, 2000);
        siege.World.SetValue(siegeHall, SimComponents.Building, SimComponents.BuildingType, BuildingTypes.TownCenter);
        long siegeBase = siege.World.GetValue(ram, SimComponents.Combat, SimComponents.Damage);
        siege.IssueAttack(ram, siegeHall);
        siege.SimulateTick();
        long siegeDamage = 2000 - Hp(siege, siegeHall);
        Expect(failures, siegeDamage == System.Math.Max(siegeBase - siegeArmor, 1) + 90,
            "siege bonus stacks on building siege armor on the melee path");
        Expect(failures, siegeDamage > meleeDamage,
            "siege unit out-damages normal infantry against a building");

        // 远程：弓兵同样先扣建筑远程护甲，两处伤害路径口径一致。
        long unarmored = 1000 - HpAfterArcher(BuildingTypes.None);
        long armored = 1000 - HpAfterArcher(BuildingTypes.TownCenter);
        Expect(failures, armored >= 1 && armored < unarmored,
            $"projectiles subtract building pierce armor (armored={armored}, bare={unarmored})");
    }

    private static long HpAfterArcher(long buildingType)
    {
        var sim = new GameSim(new NavGrid(24, 24), 732);
        long archer = sim.SpawnUnit(2, 5, 0, UnitDefs.Archer, CombatStance.NoAttack);
        long hall = sim.SpawnBuilding(6, 5, 1, 1000);
        sim.World.SetValue(hall, SimComponents.Building, SimComponents.BuildingType, buildingType);
        sim.IssueAttack(archer, hall);
        for (int tick = 0; tick < 8; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.GetValue(hall, SimComponents.Health, SimComponents.Hp);
    }

    private static void CheckSiegeSplash(List<string> failures)
    {
        var splash = new GameSim(new NavGrid(24, 24), 420);
        long mangonel = splash.SpawnUnit(2, 5, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long center = splash.SpawnUnit(8, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long beside = splash.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long below = splash.SpawnUnit(8, 7, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long far = splash.SpawnUnit(8, 12, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        splash.IssueAttack(mangonel, center);
        for (int tick = 0; tick < 8; tick++)
        {
            splash.SimulateTick();
        }
        Expect(failures, Hp(splash, center) < 60, "mangonel splash hits its direct target");
        Expect(failures, Hp(splash, beside) < 60, "mangonel splash hits a nearby unit");
        Expect(failures, Hp(splash, below) < 60, "mangonel splash hits another nearby unit");
        Expect(failures, Hp(splash, far) == 60, "mangonel splash leaves distant units untouched");

        var ground = new GameSim(new NavGrid(24, 24), 421);
        long gun = ground.SpawnUnit(2, 5, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long victimA = ground.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long victimB = ground.SpawnUnit(7, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long ally = ground.SpawnUnit(6, 6, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        ground.ApplyCommand(new LockstepCommand(
            0, LockstepCommand.KindAttackGround, gun, 6, 5));
        Expect(failures, ground.World.HasComponent(gun, SimComponents.AttackGround),
            "attack ground command locks a ground order");
        for (int tick = 0; tick < 8; tick++)
        {
            ground.SimulateTick();
        }
        Expect(failures, Hp(ground, victimA) < 60 && Hp(ground, victimB) < 60,
            "attack ground damages multiple enemies at the target cell");
        Expect(failures, Hp(ground, ally) < 60, "attack ground causes friendly fire");

        var repack = new GameSim(new NavGrid(32, 32), 422);
        long trebuchet = repack.SpawnUnit(2, 5, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        long wallA = repack.SpawnUnit(12, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long wallB = repack.SpawnUnit(13, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        repack.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechCivBritonsWarwolf);
        repack.IssueAttackGround(trebuchet, 12, 5);
        for (int tick = 0; tick < TrebuchetSystem.SetupTicks + 12; tick++)
        {
            repack.SimulateTick();
        }
        Expect(failures, Hp(repack, wallA) < 60 && Hp(repack, wallB) < 60,
            "trebuchet unpacks then splashes the ground target");

        // 两台投石车同一 tick 命中同一落点：两条溅射都要结算。
        var volley = new GameSim(new NavGrid(32, 32), 424);
        long gunA = volley.SpawnUnit(2, 5, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long gunB = volley.SpawnUnit(2, 8, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long volleyVictimA = volley.SpawnUnit(6, 6, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        long volleyVictimB = volley.SpawnUnit(7, 6, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        volley.IssueAttackGround(gunA, 6, 6);
        volley.IssueAttackGround(gunB, 6, 6);
        for (int tick = 0; tick < 12; tick++)
        {
            volley.SimulateTick();
        }
        Expect(failures, Hp(volley, volleyVictimA) < 60 && Hp(volley, volleyVictimB) < 60,
            "multiple siege landing on the same tick all resolve their splash");

        // 5×5 建筑 origin 距落点 6 格，但占地右缘仍落在溅射半径内，必须被命中。
        var bigEdge = new GameSim(new NavGrid(32, 32), 425);
        long edgeGun = bigEdge.SpawnUnit(10, 4, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long bigHall = bigEdge.SpawnBuilding(10, 10, 1, 1000);
        bigEdge.World.SetValue(bigHall, SimComponents.Footprint, SimComponents.FootprintWidth, 5);
        bigEdge.World.SetValue(bigHall, SimComponents.Footprint, SimComponents.FootprintHeight, 5);
        bigEdge.IssueAttackGround(edgeGun, 16, 10);
        for (int tick = 0; tick < 12; tick++)
        {
            bigEdge.SimulateTick();
        }
        Expect(failures, Hp(bigEdge, bigHall) < 1000,
            "splash reaches a large building whose origin lies beyond the radius");

        // 大量远处无关实体时，溅射只查空间哈希邻域，不再全量扫描。
        var sparse = new GameSim(new NavGrid(64, 64), 426);
        long farGun = sparse.SpawnUnit(20, 20, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        long nearVictim = sparse.SpawnUnit(24, 20, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        for (int index = 0; index < 400; index++)
        {
            sparse.SpawnUnit(36 + index % 24, 36 + index / 24, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        }
        sparse.IssueAttackGround(farGun, 24, 20);
        for (int tick = 0; tick < 12; tick++)
        {
            sparse.SimulateTick();
        }
        Expect(failures, Hp(sparse, nearVictim) < 60, "splash still damages a nearby unit");
        Expect(failures,
            ProjectileSystem.LastSplashCandidates < sparse.World.Entities().Length / 4,
            "splash query only scans the spatial-hash neighbourhood");

        Expect(failures, SiegeSplashChecksum() == SiegeSplashChecksum(),
            "splash result reproducible across identical runs");
        Expect(failures, SiegeSplashChecksum() != 0, "splash checksum populated");
    }

    private static long Hp(GameSim sim, long id) =>
        sim.World.GetValue(id, SimComponents.Health, SimComponents.Hp);

    /// <summary>同一初始状态 + 同一落点指令，两次运行的校验和必须一致，确保范围结算确定性。</summary>
    private static long SiegeSplashChecksum()
    {
        var sim = new GameSim(new NavGrid(24, 24), 423, 2, 6);
        long mangonel = sim.SpawnUnit(2, 5, 0, UnitDefs.Mangonel, CombatStance.NoAttack);
        sim.SpawnUnit(8, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.SpawnUnit(8, 7, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.SpawnUnit(7, 6, 0, UnitDefs.Swordsman, CombatStance.NoAttack);
        sim.IssueAttackGround(mangonel, 8, 6);
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckTrebuchet(List<string> failures)
    {
        var pack = new GameSim(new NavGrid(32, 32), 411);
        long trebuchet = pack.SpawnUnit(2, 2, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        Expect(failures, trebuchet >= 0, "trebuchet is available to every civilization");
        Expect(failures,
            TrebuchetSystem.StateOf(pack.World, trebuchet) == TrebuchetSystem.StatePacked,
            "trebuchet spawns packed");
        long hall = pack.SpawnBuilding(12, 2, 1, 2000);
        long startTick = pack.World.Tick;
        pack.IssueAttack(trebuchet, hall);
        pack.SimulateTick();
        Expect(failures,
            TrebuchetSystem.StateOf(pack.World, trebuchet) == TrebuchetSystem.StateUnpacking,
            "trebuchet starts unpacking when in range");
        long unpackedTick = -1;
        for (int tick = 0; tick < TrebuchetSystem.SetupTicks + 5; tick++)
        {
            pack.SimulateTick();
            if (TrebuchetSystem.StateOf(pack.World, trebuchet) == TrebuchetSystem.StateUnpacked)
            {
                unpackedTick = pack.World.Tick;
                break;
            }
        }
        Expect(failures, unpackedTick >= 0, "trebuchet finishes unpacking");
        Expect(failures,
            unpackedTick - startTick >= TrebuchetSystem.SetupTicks,
            "unpacking takes time");
        Expect(failures,
            pack.World.GetValue(hall, SimComponents.Health, SimComponents.Hp) == 2000,
            "trebuchet does not fire while unpacking");
          for (int tick = 0; tick < 10; tick++)
          {
              pack.SimulateTick();
          }
          Expect(failures,
              pack.World.GetValue(hall, SimComponents.Health, SimComponents.Hp) == 2000,
              "trebuchet scatters off target before warwolf");
          pack.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechCivBritonsWarwolf);
          for (int tick = 0;
              tick < 60 && pack.World.GetValue(hall, SimComponents.Health, SimComponents.Hp) == 2000;
              tick++)
          {
              pack.SimulateTick();
          }
          Expect(failures,
              pack.World.GetValue(hall, SimComponents.Health, SimComponents.Hp) == 2000 - 215,
              "trebuchet deals high siege bonus to buildings after warwolf");
        SnapshotFrame decoded = SnapshotFrame.Decode(
            SnapshotFrame.Build(pack.World, pack.Lockstep.Turn).Encode());
        long decodedState = -1;
        foreach (EntitySnapshot entity in decoded.Entities)
        {
            if (entity.Id == trebuchet)
            {
                decodedState = entity.TrebuchetState;
            }
        }
        Expect(failures,
            decodedState == TrebuchetSystem.StateUnpacked,
            "trebuchet state survives snapshot roundtrip");

        var repack = new GameSim(new NavGrid(32, 32), 412);
        long movingTrebuchet = repack.SpawnUnit(2, 2, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        long otherHall = repack.SpawnBuilding(12, 2, 1, 2000);
        repack.IssueAttack(movingTrebuchet, otherHall);
        for (int tick = 0; tick < TrebuchetSystem.SetupTicks + 2; tick++)
        {
            repack.SimulateTick();
        }
        Expect(failures,
            TrebuchetSystem.StateOf(repack.World, movingTrebuchet) == TrebuchetSystem.StateUnpacked,
            "trebuchet reaches unpacked state");
        repack.IssueMove(movingTrebuchet, 2, 20);
        repack.SimulateTick();
        Expect(failures,
            TrebuchetSystem.StateOf(repack.World, movingTrebuchet) == TrebuchetSystem.StatePacking,
            "move order repacks trebuchet");
        long yBefore = repack.World.GetValue(movingTrebuchet, SimComponents.Position, SimComponents.Y);
        for (int tick = 0; tick < TrebuchetSystem.PackTicks - 1; tick++)
        {
            repack.SimulateTick();
        }
        Expect(failures,
            repack.World.GetValue(movingTrebuchet, SimComponents.Position, SimComponents.Y) == yBefore,
            "trebuchet stays still while packing");
        Expect(failures,
            TrebuchetSystem.StateOf(repack.World, movingTrebuchet) != TrebuchetSystem.StatePacked,
            "packing still in progress before its duration");
        for (int tick = 0; tick < 2; tick++)
        {
            repack.SimulateTick();
        }
        Expect(failures,
            TrebuchetSystem.StateOf(repack.World, movingTrebuchet) == TrebuchetSystem.StatePacked,
            "trebuchet repacks before moving");

        Expect(failures, TrebuchetChecksum() == TrebuchetChecksum(), "trebuchet lockstep deterministic");
        Expect(failures, TrebuchetChecksum() != 0, "trebuchet checksum populated");
    }

    private static long TrebuchetChecksum()
    {
        var sim = new GameSim(new NavGrid(32, 32), 413, 2, 6);
        long trebuchet = sim.SpawnUnit(2, 2, 0, UnitDefs.Trebuchet, CombatStance.NoAttack);
        long hall = sim.SpawnBuilding(14, 2, 1, 3000);
        sim.IssueAttack(trebuchet, hall);
        for (int tick = 0; tick < 100; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void SetStat(GameSim sim, long id, string column, long value) =>
        sim.World.SetValue(id, SimComponents.Combat, column, value);

    private static long UnitTypeChecksum()
    {
        var sim = new GameSim(new NavGrid(20, 20), 407, 2, 6);
        for (long type = 0; type < 4; type++)
        {
            sim.SpawnUnit(3 + (int)type, 4, 0, type);
            sim.SpawnUnit(3 + (int)type, 16, 1, type);
        }
        for (int tick = 0; tick < 40; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckProjectile(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(32, 32), 65);
        sim.SpawnUnit(2, 5, 0, 100, 10, 1.0, 6.0, 0.0);
        long victim = sim.SpawnUnit(6, 5, 1, 10, 0, 0.0, 0.0, 0.0);
        sim.SimulateTick();
        sim.SimulateTick();
        bool aliveBeforeImpact = sim.World.IsAlive(victim);
        sim.SimulateTick();
        bool deadAfterImpact = !sim.World.IsAlive(victim);
        Expect(failures, aliveBeforeImpact, "projectile damage delayed by travel ticks");
        Expect(failures, deadAfterImpact, "projectile applies damage on arrival");
    }

    /// <summary>
    /// 弹道落点与弹道学：无弹道学时箭矢按发射瞬间落点结算，移动目标走开即落空；
    /// 研究弹道学后按目标速度做提前量预判，移动目标被命中；两次运行校验和一致。
    /// </summary>
    private static void CheckProjectileBallistics(List<string> failures)
    {
        long 无弹道命中后血量 = 横移靶血量(false);
        long 弹道学命中后血量 = 横移靶血量(true);
        Expect(failures, 无弹道命中后血量 == 100, $"无弹道学时移动目标可躲开箭矢（hp={无弹道命中后血量}）");
        Expect(failures, 弹道学命中后血量 < 100, $"研究弹道学后移动目标更易被命中（hp={弹道学命中后血量}）");
        Expect(failures, 弹道场景校验和(true) == 弹道场景校验和(true), "弹道学预判确定");
        Expect(failures, 弹道场景校验和(false) != 弹道场景校验和(true), "弹道学改变命中结果并进入校验和");
    }

    private static long 横移靶血量(bool 有弹道学)
    {
        GameSim sim = 弹道场景(有弹道学, out long 靶);
        return sim.World.GetValue(靶, SimComponents.Health, SimComponents.Hp);
    }

    private static long 弹道场景校验和(bool 有弹道学) => 弹道场景(有弹道学, out _).World.Checksum();

    /// <summary>静止弓手对横移目标打一轮：目标 0.5 格/ tick 南移，20 tick 内始终在射程。</summary>
    private static GameSim 弹道场景(bool 有弹道学, out long 靶)
    {
        var sim = new GameSim(new NavGrid(64, 64), 344);
        if (有弹道学)
        {
            sim.Progress(0).Research = TechCatalog.ResearchBit(TechCatalog.TechBallistics);
        }
        sim.SpawnUnit(2, 5, 0, 60, 5, 1.0, 12.0, 0.0);
        靶 = sim.SpawnUnit(8, 5, 1, 100, 0, 0.0, 0.0, 0.5);
        sim.IssueMove(靶, 8, 40);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim;
    }

    /// <summary>
    /// 弩炮直箭穿透：一发弩箭沿发射方向取一条格线，依次命中锁定目标身后的多个单位；
    /// 同一直线上的友军也吃友军误伤，线外单位不受影响，建筑同样会被命中；两次运行校验和一致。
    /// </summary>
    private static void CheckScorpionPierce(List<string> failures)
    {
        var line = new GameSim(new NavGrid(24, 24), 902);
        long scorpion = line.SpawnUnit(2, 5, 0, UnitDefs.Scorpion, CombatStance.NoAttack);
        long ally = 强化单位(line, line.SpawnUnit(4, 5, 0, UnitDefs.Swordsman, CombatStance.NoAttack));
        long first = 强化单位(line, line.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        long second = 强化单位(line, line.SpawnUnit(7, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        long third = 强化单位(line, line.SpawnUnit(8, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        long offLine = 强化单位(line, line.SpawnUnit(8, 7, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        line.IssueAttack(scorpion, first);
        for (int tick = 0; tick < 20; tick++)
        {
            line.SimulateTick();
        }
        Expect(failures, Hp(line, first) < 1000, "scorpion bolt hits the locked target");
        Expect(failures, Hp(line, second) < 1000, "scorpion bolt pierces to a second unit on the line");
        Expect(failures, Hp(line, third) < 1000, "scorpion bolt pierces to a third unit on the line");
        Expect(failures, Hp(line, ally) < 1000, "scorpion bolt also strikes an ally on the line (friendly fire)");
        Expect(failures, Hp(line, offLine) == 1000, "scorpion bolt leaves an off-line unit untouched");

        var vsBuilding = new GameSim(new NavGrid(24, 24), 903);
        long siege = vsBuilding.SpawnUnit(2, 5, 0, UnitDefs.Scorpion, CombatStance.NoAttack);
        long hall = vsBuilding.SpawnBuilding(8, 5, 1, 1000);
        vsBuilding.IssueAttack(siege, hall);
        for (int tick = 0; tick < 20; tick++)
        {
            vsBuilding.SimulateTick();
        }
        Expect(failures, Hp(vsBuilding, hall) < 1000, "scorpion bolt pierces into a building on the line");

        Expect(failures, 弩炮穿透校验和() == 弩炮穿透校验和(), "scorpion pierce deterministic");
        Expect(failures, 弩炮穿透校验和() != 0, "scorpion pierce checksum populated");

        // 大量远处无关实体时，穿透只查穿透格线包围盒附近的哈希候选，不再全量扫描。
        var sparse = new GameSim(new NavGrid(64, 64), 904);
        long farScorpion = sparse.SpawnUnit(20, 20, 0, UnitDefs.Scorpion, CombatStance.NoAttack);
        long nearTarget = 强化单位(sparse, sparse.SpawnUnit(24, 20, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        for (int index = 0; index < 400; index++)
        {
            sparse.SpawnUnit(36 + index % 24, 36 + index / 24, 1, UnitDefs.Swordsman, CombatStance.NoAttack);
        }
        sparse.IssueAttack(farScorpion, nearTarget);
        for (int tick = 0; tick < 20; tick++)
        {
            sparse.SimulateTick();
        }
        Expect(failures, Hp(sparse, nearTarget) < 1000, "pierce still damages its target with many far entities");
        Expect(failures,
            ProjectileSystem.LastPierceCandidates < sparse.World.Entities().Length / 4,
            "pierce query only scans the spatial-hash neighbourhood");
    }

    /// <summary>把单位血量抬高到 1000，保证多次射击后仍存活，便于断言受伤而非死亡。</summary>
    private static long 强化单位(GameSim sim, long id)
    {
        sim.World.SetValue(id, SimComponents.Health, SimComponents.Hp, 1000);
        return id;
    }

    private static long 弩炮穿透校验和()
    {
        var sim = new GameSim(new NavGrid(24, 24), 902);
        long scorpion = sim.SpawnUnit(2, 5, 0, UnitDefs.Scorpion, CombatStance.NoAttack);
        强化单位(sim, sim.SpawnUnit(6, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        强化单位(sim, sim.SpawnUnit(7, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        long first = 强化单位(sim, sim.SpawnUnit(8, 5, 1, UnitDefs.Swordsman, CombatStance.NoAttack));
        sim.IssueAttack(scorpion, first);
        for (int tick = 0; tick < 20; tick++)
        {
            sim.SimulateTick();
        }
        return sim.World.Checksum();
    }

    private static void CheckAttack(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(24, 24), 51);
        long attacker = sim.SpawnUnit(2, 2, 0, 100, 10, 1.0, 1.0, 0.5);
        long victim = sim.SpawnUnit(12, 2, 1, 30, 0, 1.0, 1.0, 0.0);
        sim.IssueAttack(attacker, victim);
        Expect(failures, sim.World.HasComponent(attacker, SimComponents.AttackTarget), "attack locks explicit target");
        for (int tick = 0; tick < 200; tick++)
        {
            sim.SimulateTick();
        }
        Expect(failures, sim.World.IsAlive(attacker) && !sim.World.IsAlive(victim), "attack chases and kills explicit target");

        var friendly = new GameSim(new NavGrid(12, 12), 52);
        long ally = friendly.SpawnUnit(4, 4, 0, 60, 5, 1.0, 1.0, 0.0);
        long friend = friendly.SpawnUnit(5, 4, 0, 60, 5, 1.0, 1.0, 0.0);
        friendly.IssueAttack(ally, friend);
        Expect(failures, !friendly.World.HasComponent(ally, SimComponents.AttackTarget), "attack ignores friendly target");

        var priority = new GameSim(new NavGrid(12, 12), 53);
        long hunter = priority.SpawnUnit(5, 5, 0, 100, 10, 1.0, 2.0, 0.0);
        long near = priority.SpawnUnit(5, 6, 1, 100, 0, 1.0, 1.0, 0.0);
        long far = priority.SpawnUnit(6, 6, 1, 100, 0, 1.0, 1.0, 0.0);
        priority.IssueAttack(hunter, far);
        priority.SimulateTick();
        priority.SimulateTick();
        long farHp = priority.World.GetValue(far, SimComponents.Health, SimComponents.Hp);
        long nearHp = priority.World.GetValue(near, SimComponents.Health, SimComponents.Hp);
        Expect(failures, farHp < 100 && nearHp == 100, "explicit attack beats nearest auto target");

        var release = new GameSim(new NavGrid(20, 20), 54);
        long chaser = release.SpawnUnit(2, 2, 0, 100, 10, 1.0, 1.0, 0.5);
        long doomed = release.SpawnUnit(10, 2, 1, 30, 0, 1.0, 1.0, 0.0);
        release.IssueAttack(chaser, doomed);
        release.World.Despawn(doomed);
        release.SimulateTick();
        Expect(failures, !release.World.HasComponent(chaser, SimComponents.AttackTarget), "attack clears lock when target gone");

        Expect(failures, AttackDeterminismChecksum() == AttackDeterminismChecksum(), "attack lockstep deterministic");
        Expect(failures, AttackDeterminismChecksum() != 0, "attack checksum populated");
    }

    private static long AttackDeterminismChecksum()
    {
        var sim = new GameSim(new NavGrid(20, 20), 61, 2, 6);
        long attacker = sim.SpawnUnit(3, 3, 0, 60, 8, 1.0, 1.0, 0.15);
        long victim = sim.SpawnUnit(12, 3, 1, 60, 8, 1.0, 1.0, 0.0);
        sim.IssueAttack(attacker, victim);
        long checksum = 0;
        for (int tick = 0; tick < 90; tick++)
        {
            sim.SimulateTick();
            checksum = sim.World.Checksum();
        }
        return checksum;
    }

    private static void CheckStance(List<string> failures)
    {
        var silent = new GameSim(new NavGrid(12, 12), 71);
        silent.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        long bystander = silent.SpawnUnit(6, 5, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        for (int tick = 0; tick < 40; tick++)
        {
            silent.SimulateTick();
        }
        Expect(failures,
            silent.World.GetValue(bystander, SimComponents.Health, SimComponents.Hp) == 100,
            "no attack stance does not auto fire");

        var standGround = new GameSim(new NavGrid(16, 16), 72);
        long guard = standGround.SpawnUnit(2, 2, 0, 100, 10, 1.0, 1.0, 0.5, CombatStance.StandGround);
        standGround.SpawnUnit(9, 2, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        for (int tick = 0; tick < 40; tick++)
        {
            standGround.SimulateTick();
        }
        Expect(failures,
            Fixed.ToInt(standGround.World.GetValue(guard, SimComponents.Position, SimComponents.X)) == 2
            && Fixed.ToInt(standGround.World.GetValue(guard, SimComponents.Position, SimComponents.Y)) == 2,
            "stand ground never chases");

        var standFire = new GameSim(new NavGrid(16, 16), 73);
        long sentry = standFire.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, CombatStance.StandGround);
        long intruder = standFire.SpawnUnit(6, 5, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        for (int tick = 0; tick < 10; tick++)
        {
            standFire.SimulateTick();
        }
        Expect(failures,
            standFire.World.GetValue(intruder, SimComponents.Health, SimComponents.Hp) < 100,
            "stand ground fires at in-range target");
        Expect(failures,
            standFire.World.GetValue(sentry, SimComponents.Move, SimComponents.Active) == 0,
            "stand ground does not move to engage");

        var aggressive = new GameSim(new NavGrid(24, 24), 74);
        long hunter = aggressive.SpawnUnit(2, 2, 0, 100, 10, 1.0, 1.0, 0.5, CombatStance.Aggressive);
        aggressive.SpawnUnit(8, 2, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        for (int tick = 0; tick < 40; tick++)
        {
            aggressive.SimulateTick();
        }
        Expect(failures,
            Fixed.ToInt(aggressive.World.GetValue(hunter, SimComponents.Position, SimComponents.X)) > 2,
            "aggressive stance chases into larger aggro radius");

        var defensive = new GameSim(new NavGrid(24, 24), 75);
        long defender = defensive.SpawnUnit(2, 2, 0, 100, 10, 1.0, 1.0, 0.5, CombatStance.Defensive);
        defensive.SpawnUnit(8, 2, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        for (int tick = 0; tick < 40; tick++)
        {
            defensive.SimulateTick();
        }
        Expect(failures,
            Fixed.ToInt(defensive.World.GetValue(defender, SimComponents.Position, SimComponents.X)) == 2,
            "defensive stance does not chase beyond its short aggro radius");

        var marching = new GameSim(new NavGrid(20, 20), 76);
        long marcher = marching.SpawnUnit(2, 5, 0, 100, 10, 1.0, 1.0, 0.5, CombatStance.Aggressive);
        long roadblock = marching.SpawnUnit(6, 5, 1, 100, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        marching.IssueMove(marcher, 15, 5);
        for (int tick = 0; tick < 40; tick++)
        {
            marching.SimulateTick();
        }
        Expect(failures,
            marching.World.GetValue(roadblock, SimComponents.Health, SimComponents.Hp) == 100,
            "moving unit does not auto engage");

        var ordered = new GameSim(new NavGrid(12, 12), 77);
        long commanded = ordered.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        long victim = ordered.SpawnUnit(6, 5, 1, 30, 0, 1.0, 1.0, 0.0, CombatStance.NoAttack);
        ordered.IssueAttack(commanded, victim);
        ordered.SimulateTick();
        Expect(failures,
            ordered.World.GetValue(victim, SimComponents.Health, SimComponents.Hp) == 20,
            "explicit attack overrides no attack stance");

        var setter = new GameSim(new NavGrid(12, 12), 78);
        long trooper = setter.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0);
        Expect(failures,
            setter.World.GetValue(trooper, SimComponents.Combat, SimComponents.Stance) == CombatStance.Aggressive,
            "unit spawns with default stance");
        setter.ApplyCommand(new LockstepCommand(0, LockstepCommand.KindStance, trooper, 0, 0, -1, -1, CombatStance.StandGround));
        Expect(failures,
            setter.World.GetValue(trooper, SimComponents.Combat, SimComponents.Stance) == CombatStance.StandGround,
            "stance command updates stance");

        Expect(failures,
            StanceChecksum(CombatStance.Aggressive) != StanceChecksum(CombatStance.NoAttack),
            "stance participates in checksum");
        Expect(failures,
            StanceChecksum(CombatStance.Defensive) == StanceChecksum(CombatStance.Defensive),
            "stance checksum deterministic");
    }

    private static long StanceChecksum(long stance)
    {
        var sim = new GameSim(new NavGrid(12, 12), 79);
        sim.SpawnUnit(5, 5, 0, 100, 10, 1.0, 1.0, 0.0, stance);
        sim.SpawnUnit(6, 5, 1, 100, 10, 1.0, 1.0, 0.0, stance);
        return sim.World.Checksum();
    }

    /// <summary>选中面板依赖的快照战斗/移动列必须与实体上的生效值一致，且经增量编码往返不丢。</summary>
    private static void CheckSnapshotCombatStats(List<string> failures)
    {
        var sim = new GameSim(new NavGrid(12, 12), 403);
        long archer = sim.SpawnUnit(5, 5, 0, UnitDefs.Archer, CombatStance.NoAttack);
        long knight = sim.SpawnUnit(6, 5, 0, UnitDefs.Knight, CombatStance.NoAttack);
        SnapshotFrame frame = SnapshotFrame.Build(sim.World, sim.Lockstep.Turn);
        SnapshotFrame decoded = SnapshotFrame.Decode(frame.Encode());
        Expect(failures, ContainsStat(decoded, sim, archer), "archer combat stats survive snapshot round-trip");
        Expect(failures, ContainsStat(decoded, sim, knight), "knight combat stats survive snapshot round-trip");

        var delta = new SnapshotDelta();
        SnapshotFrame key = delta.Build(frame);
        SetStat(sim, archer, SimComponents.Damage, 99);
        SnapshotFrame outgoing = delta.Build(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn));
        SnapshotFrame merged = SnapshotFrame.Decode(outgoing.Encode(), key).Merge(key);
        Expect(failures, ContainsStat(merged, sim, archer), "damage change survives delta snapshot round-trip");

        SetStat(sim, archer, SimComponents.Stance, CombatStance.StandGround);
        SnapshotFrame stanceOutgoing = delta.Build(SnapshotFrame.Build(sim.World, sim.Lockstep.Turn));
        SnapshotFrame stanceMerged = SnapshotFrame.Decode(stanceOutgoing.Encode(), merged).Merge(merged);
        Expect(failures, ContainsStat(stanceMerged, sim, archer), "stance change survives delta snapshot round-trip");
    }

    private static bool ContainsStat(SnapshotFrame frame, GameSim sim, long id)
    {
        if (!sim.World.HasComponent(id, SimComponents.Combat) || !sim.World.HasComponent(id, SimComponents.Move))
        {
            return false;
        }
        foreach (EntitySnapshot entity in frame.Entities)
        {
            if (entity.Id != id)
            {
                continue;
            }
            return entity.Damage == sim.World.GetValue(id, SimComponents.Combat, SimComponents.Damage)
                && entity.ArmorMelee == sim.World.GetValue(id, SimComponents.Combat, SimComponents.ArmorMelee)
                && entity.ArmorPierce == sim.World.GetValue(id, SimComponents.Combat, SimComponents.ArmorPierce)
                && entity.ArmorSiege == sim.World.GetValue(id, SimComponents.Combat, SimComponents.ArmorSiege)
                && entity.RangeMax == sim.World.GetValue(id, SimComponents.Combat, SimComponents.RangeMax)
                && entity.Cooldown == sim.World.GetValue(id, SimComponents.Combat, SimComponents.Cooldown)
                && entity.Stance == sim.World.GetValue(id, SimComponents.Combat, SimComponents.Stance)
                && entity.Speed == sim.World.GetValue(id, SimComponents.Move, SimComponents.Speed);
        }
        return false;
    }
}
