namespace AoeSim;

/// <summary>
/// 村民修理：贴近受损友方建筑后按 tick 扣木材回血，满血或木材不足即停手。
/// 与施工共用邻接寻路与贴近判定，遍历按实体 id 升序，保证确定性。
/// </summary>
public static class RepairSystem
{
    /// <summary>系统入口一次性解析的组件与列句柄，内层循环只做整型访问。</summary>
    private readonly struct RepairLayout
    {
        public readonly ComponentAccess Building;
        public readonly ComponentAccess Health;
        public readonly ComponentAccess Position;
        public readonly ComponentAccess Repair;
        public readonly ComponentAccess Team;
        public readonly ColumnSlot Building_SizeHeight;
        public readonly ColumnSlot Building_SizeWidth;
        public readonly ColumnSlot Building_State;
        public readonly ColumnSlot Health_Hp;
        public readonly ColumnSlot Health_MaxHp;
        public readonly ColumnSlot Position_X;
        public readonly ColumnSlot Position_Y;
        public readonly ColumnSlot Repair_TargetBase;
        public readonly ColumnSlot Team_TeamId;

        public RepairLayout(SimWorld world)
        {
            Building = world.Access(SimComponents.Building);
            Health = world.Access(SimComponents.Health);
            Position = world.Access(SimComponents.Position);
            Repair = world.Access(SimComponents.Repair);
            Team = world.Access(SimComponents.Team);
            Building_SizeHeight = Building.Slot(SimComponents.SizeHeight);
            Building_SizeWidth = Building.Slot(SimComponents.SizeWidth);
            Building_State = Building.Slot(SimComponents.State);
            Health_Hp = Health.Slot(SimComponents.Hp);
            Health_MaxHp = Health.Slot(SimComponents.MaxHp);
            Position_X = Position.Slot(SimComponents.X);
            Position_Y = Position.Slot(SimComponents.Y);
            Repair_TargetBase = Repair.Slot(SimComponents.TargetBase);
            Team_TeamId = Team.Slot(SimComponents.TeamId);
        }
    }

    public const long StateActive = 0;
    public const long HpPerTick = 10;
    public const long WoodPerTick = 1;

    public static void Step(SimWorld world, NavGrid grid, TerrainGrid terrain, GameSim sim)
    {
        var l = new RepairLayout(world);
        ComponentStore repairStore = l.Repair.Store;
        if (repairStore.Count == 0)
        {
            return;
        }
        foreach (long id in repairStore.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            StepWorker(world, l, grid, terrain, sim, id);
        }
    }

    /// <summary>目标是活着的、已完工的、受损的友方建筑；废墟、地基与满血建筑都不可修。</summary>
    public static bool CanRepair(SimWorld world, long villager, long building)
    {
        var l = new RepairLayout(world);
        if (!world.IsAlive(building) || !l.Building.Has(building))
        {
            return false;
        }
        if (!l.Health.Has(building)
            || !l.Position.Has(building))
        {
            return false;
        }
        if (l.Building.Get(building, l.Building_State)
            != BuildingSystem.StateComplete)
        {
            return false;
        }
        if (l.Team.Get(building, l.Team_TeamId)
            != l.Team.Get(villager, l.Team_TeamId))
        {
            return false;
        }
        long hp = l.Health.Get(building, l.Health_Hp);
        long maxHp = l.Health.Get(building, l.Health_MaxHp);
        return hp < maxHp;
    }

    private static void StepWorker(
        SimWorld world, in RepairLayout l, NavGrid grid, TerrainGrid terrain, GameSim sim, long id)
    {
        long buildingId = l.Repair.Get(id, l.Repair_TargetBase);
        if (!CanRepair(world, id, buildingId))
        {
            l.Repair.Detach(id);
            return;
        }
        if (!l.Position.Has(id))
        {
            return;
        }
        int originX = (int)Fixed.ToInt(
            l.Position.Get(buildingId, l.Position_X));
        int originY = (int)Fixed.ToInt(
            l.Position.Get(buildingId, l.Position_Y));
        int sizeWidth = (int)l.Building.Get(buildingId, l.Building_SizeWidth);
        int sizeHeight = (int)l.Building.Get(buildingId, l.Building_SizeHeight);
        int workerX = (int)Fixed.ToInt(l.Position.Get(id, l.Position_X));
        int workerY = (int)Fixed.ToInt(l.Position.Get(id, l.Position_Y));
        if (BuildingSystem.IsAdjacent(workerX, workerY, originX, originY, sizeWidth, sizeHeight))
        {
            BuildingSystem.StopWorker(world, id);
            Advance(world, l, sim, id, buildingId);
            return;
        }
        BuildingSystem.Approach(world, grid, terrain, id, workerX, workerY, originX, originY, sizeWidth, sizeHeight);
    }

    private static void Advance(SimWorld world, in RepairLayout l, GameSim sim, long id, long buildingId)
    {
        long hp = l.Health.Get(buildingId, l.Health_Hp);
        long maxHp = l.Health.Get(buildingId, l.Health_MaxHp);
        long team = l.Team.Get(id, l.Team_TeamId);
        if (sim.Resource(team, GameSim.ResourceWood) < WoodPerTick)
        {
            return;
        }
        sim.AddResource(team, GameSim.ResourceWood, -WoodPerTick);
        long healed = System.Math.Min(HpPerTick, maxHp - hp);
        l.Health.Set(buildingId, l.Health_Hp, hp + healed);
        if (hp + healed >= maxHp)
        {
            l.Repair.Detach(id);
        }
    }
}
