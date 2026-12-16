using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private bool 规划时代(List<LockstepCommand> commands, 世界扫描 scan)
    {
        long currentAge = Sim.PlayerAge(Team);
        if (currentAge >= _档案.目标时代)
        {
            return false;
        }
        if (ResearchSystem.HasActiveKindFor(Sim.World, Team, ResearchSystem.KindAge))
        {
            return false;
        }
        long nextAge = currentAge + 1;
        if (已完工上一时代建筑数(scan, nextAge - 1) < TechCatalog.升时代所需建筑数(nextAge))
        {
            return false;
        }
        if (Sim.Resource(Team, GameSim.ResourceFood) < TechCatalog.AgeFoodCostOf(nextAge)
            || Sim.Resource(Team, GameSim.ResourceGold) < TechCatalog.AgeGoldCostOf(nextAge))
        {
            return false;
        }
        commands.Add(new LockstepCommand(Team, LockstepCommand.KindAgeUp, aux: nextAge));
        return true;
    }

    private static long 已完工上一时代建筑数(世界扫描 scan, long age)
    {
        long count = 0;
        for (long type = BuildingTypes.TownCenter; type <= BuildingTypes.MaxKnown; type++)
        {
            if (BuildingTypes.AgeOf(type) == age && BuildingTypes.是否计入升时代建筑(type))
            {
                count += scan.完工数量(type);
            }
        }
        return count;
    }

    private bool 规划研究(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (ResearchSystem.HasActiveKindFor(Sim.World, Team, ResearchSystem.KindTech))
        {
            return false;
        }
        long civ = Sim.Civ(Team);
        long age = Sim.PlayerAge(Team);
        long food = Sim.Resource(Team, GameSim.ResourceFood);
        long gold = Sim.Resource(Team, GameSim.ResourceGold);
        foreach (long techId in 研究计划)
        {
            if (Sim.IsResearched(Team, techId)
                || !TechCatalog.IsAvailable(civ, techId, Sim.AllTechs)
                || age < TechCatalog.RequiredAge(techId))
            {
                continue;
            }
            long prerequisite = TechCatalog.PrerequisiteTech(techId);
            if (prerequisite >= 0 && !Sim.IsResearched(Team, prerequisite))
            {
                continue;
            }
            if (scan.完工数量(TechCatalog.RequiredBuilding(techId)) == 0)
            {
                continue;
            }
            if (food < TechCatalog.TechFoodCostOf(techId)
                || gold < TechCatalog.TechGoldCostOf(techId))
            {
                continue;
            }
            commands.Add(new LockstepCommand(Team, LockstepCommand.KindResearch, aux: techId));
            return true;
        }
        return false;
    }

    private void 规划集结(List<LockstepCommand> commands, 世界扫描 scan)
    {
        if (尝试寻找敌方锚点(scan, out int anchorX, out int anchorY) == false)
        {
            return;
        }
        int rallyX = scan.城镇中心X + (anchorX - scan.城镇中心X) / 4;
        int rallyY = scan.城镇中心Y + (anchorY - scan.城镇中心Y) / 4;
        foreach (long buildingType in 生产建筑顺序)
        {
            List<long>? buildings = scan.完工建筑列表(buildingType);
            if (buildings == null)
            {
                continue;
            }
            foreach (long building in buildings)
            {
                commands.Add(new LockstepCommand(
                    Team, LockstepCommand.KindSetRally, entity: building,
                    cellX: rallyX, cellY: rallyY, targetEntity: -1));
            }
        }
    }
}
