namespace AoeSim;

public sealed partial class ComputerPlayer
{
    private void 用首个地基作锚点(世界扫描 scan)
    {
        foreach (long foundation in scan.地基列表)
        {
            long type = Sim.World.GetValue(
                foundation, SimComponents.Building, SimComponents.BuildingType);
            if (type != BuildingTypes.TownCenter)
            {
                continue;
            }
            scan.城镇中心 = foundation;
            取格坐标(foundation, out scan.城镇中心X, out scan.城镇中心Y);
            return;
        }
    }
}
