using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private bool PlanAge(List<LockstepCommand> commands, WorldScan scan)
    {
        long currentAge = Sim.PlayerAge(Team);
        if (currentAge >= _profile.TargetAge)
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

    private static long 已完工上一时代建筑数(WorldScan scan, long age)
    {
        long count = 0;
        for (long type = BuildingTypes.TownCenter; type <= BuildingTypes.MaxKnown; type++)
        {
            if (BuildingTypes.AgeOf(type) == age && BuildingTypes.是否计入升时代建筑(type))
            {
                count += scan.CompleteCount(type);
            }
        }
        return count;
    }

    private bool PlanResearch(List<LockstepCommand> commands, WorldScan scan)
    {
        if (ResearchSystem.HasActiveKindFor(Sim.World, Team, ResearchSystem.KindTech))
        {
            return false;
        }
        long civ = Sim.Civ(Team);
        long age = Sim.PlayerAge(Team);
        long food = Sim.Resource(Team, GameSim.ResourceFood);
        long gold = Sim.Resource(Team, GameSim.ResourceGold);
        foreach (long techId in ResearchPlan)
        {
            if (Sim.IsResearched(Team, techId)
                || !TechCatalog.IsAvailable(civ, techId)
                || age < TechCatalog.RequiredAge(techId))
            {
                continue;
            }
            long prerequisite = TechCatalog.PrerequisiteTech(techId);
            if (prerequisite >= 0 && !Sim.IsResearched(Team, prerequisite))
            {
                continue;
            }
            if (scan.CompleteCount(TechCatalog.RequiredBuilding(techId)) == 0)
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

    private void PlanRally(List<LockstepCommand> commands, WorldScan scan)
    {
        if (TryFindEnemyAnchor(scan, out int anchorX, out int anchorY) == false)
        {
            return;
        }
        int rallyX = scan.TownCenterX + (anchorX - scan.TownCenterX) / 4;
        int rallyY = scan.TownCenterY + (anchorY - scan.TownCenterY) / 4;
        foreach (long buildingType in ProductionBuildingOrder)
        {
            List<long>? buildings = scan.CompleteBuildingsOfType(buildingType);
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
