using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    /// <summary>
    /// 把各生产建筑的可造兵种汇成候选表，按已训练数轮转取样，保证同资源下各建筑/兵种近乎均摊，
    /// 不再让兵营长期挤占所有产能、马厩/靶场/攻城厂饿死。
    /// </summary>
    private void 规划军事生产(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (scan.军事.Count >= _档案.最大军事数 || !Sim.CanSpawnPopulation(Team, 1))
        {
            return;
        }
        long civ = Sim.Civ(Team);
        var candidates = new List<(long Building, long Unit)>();
        foreach (long buildingType in 生产建筑顺序)
        {
            List<long>? buildings = scan.完工建筑列表(buildingType);
            if (buildings == null)
            {
                continue;
            }
            foreach (long building in buildings)
            {
                if (队列总数(Sim.World, building) >= _档案.军事队列空位)
                {
                    continue;
                }
                long[] unitTypes = 军事单位表(buildingType, civ);
                foreach (long unitType in unitTypes)
                {
                    if (Sim.CanTrain(building, Team, unitType) && 资源足够(unitType))
                    {
                        candidates.Add((building, unitType));
                    }
                }
            }
        }
        if (candidates.Count == 0)
        {
            return;
        }
        (long chosenBuilding, long chosenUnit) = candidates[_已训练军事数 % candidates.Count];
        commands.Add(训练指令(chosenBuilding, chosenUnit));
        _已训练军事数 += 1;
    }

    private static long[] 军事单位表(long buildingType, long civ) => buildingType switch
    {
        BuildingTypes.Barracks => new[] { UnitDefs.Swordsman, UnitDefs.Spearman },
        BuildingTypes.ArcheryRange => new[]
        {
            UnitDefs.Archer, UnitDefs.Skirmisher, UnitDefs.CavalryArcher,
        },
        BuildingTypes.Stable => new[] { UnitDefs.Knight, UnitDefs.Scout, UnitDefs.Camel },
        BuildingTypes.SiegeWorkshop => new[]
        {
            UnitDefs.BatteringRam, UnitDefs.Mangonel, UnitDefs.Scorpion,
        },
        BuildingTypes.Castle => 城堡单位表(civ),
        BuildingTypes.Dock => new[] { UnitDefs.Warship, UnitDefs.FireShip },
        _ => System.Array.Empty<long>(),
    };

    /// <summary>城堡优先独特单位（若本文明有），再补投石机攻城。</summary>
    private static long[] 城堡单位表(long civ)
    {
        long uniqueUnit = CivilizationCatalog.UniqueUnit(civ);
        return uniqueUnit >= 0
            ? new[] { uniqueUnit, UnitDefs.Trebuchet }
            : new[] { UnitDefs.Trebuchet };
    }

    /// <summary>
    /// 民用与水上产能：市场出贸易车、修道院出僧侣、码头出渔船/运输船（够两座码头再补贸易船）。
    /// 与军事轮询分开，避免非战斗单位被军事上限卡死、也不挤占军事产能。
    /// </summary>
    private void 规划民用生产(List<LockstepCommand> 指令, 世界扫描 扫描)
    {
        if (!Sim.CanSpawnPopulation(Team, 1))
        {
            return;
        }
        int 贸易车目标 = Difficulty >= AiDifficulty.普通 ? 1 : 0;
        if (扫描.贸易单位.Count < 贸易车目标)
        {
            long 市场 = 首个有空位的完工建筑(扫描, BuildingTypes.Market);
            if (市场 >= 0 && 资源足够(UnitDefs.TradeCart)
                && 尝试训练(指令, 市场, UnitDefs.TradeCart))
            {
                return;
            }
        }
        int 僧侣目标 = Difficulty >= AiDifficulty.普通 ? 1 : 0;
        if (扫描.僧侣.Count < 僧侣目标)
        {
            long 修道院 = 首个有空位的完工建筑(扫描, BuildingTypes.Monastery);
            if (修道院 >= 0 && 资源足够(UnitDefs.Monk)
                && 尝试训练(指令, 修道院, UnitDefs.Monk))
            {
                return;
            }
        }
        if (扫描.水域食物节点数 > 0)
        {
            long 码头 = 首个有空位的完工建筑(扫描, BuildingTypes.Dock);
            if (码头 >= 0 && 扫描.渔船.Count < 2
                && 资源足够(UnitDefs.FishingShip)
                && 尝试训练(指令, 码头, UnitDefs.FishingShip))
            {
                return;
            }
        }
        long 最佳码头 = 首个有空位的完工建筑(扫描, BuildingTypes.Dock);
        if (最佳码头 >= 0 && 扫描.运输船.Count < 1 && 资源足够(UnitDefs.TransportShip)
            && 尝试训练(指令, 最佳码头, UnitDefs.TransportShip))
        {
            return;
        }
        if (扫描.完工数量(BuildingTypes.Dock) >= 2 && 扫描.贸易单位.Count < 1
            && 资源足够(UnitDefs.TradeShip)
            && 尝试训练(指令, 最佳码头, UnitDefs.TradeShip))
        {
            return;
        }
    }

    private long 首个有空位的完工建筑(世界扫描 扫描, long 建筑类型)
    {
        List<long>? 建筑列表 = 扫描.完工建筑列表(建筑类型);
        if (建筑列表 == null)
        {
            return -1;
        }
        foreach (long 建筑 in 建筑列表)
        {
            if (队列总数(Sim.World, 建筑) < 1)
            {
                return 建筑;
            }
        }
        return -1;
    }

    private bool 尝试训练(List<LockstepCommand> 指令, long 建筑, long 单位类型)
    {
        if (!Sim.CanTrain(建筑, Team, 单位类型))
        {
            return false;
        }
        指令.Add(训练指令(建筑, 单位类型));
        return true;
    }
}
