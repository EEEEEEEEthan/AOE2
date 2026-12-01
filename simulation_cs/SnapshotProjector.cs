namespace AOE2Framework;

/// <summary>
/// 快照投影：把 <see cref="AoeSim.SnapshotFrame"/> 转成表现层消费的字典/列数组。
/// 持有批量列缓存的复用状态，同一 tick 不重复打包。
/// </summary>
internal sealed class SnapshotProjector
{
    private Godot.Collections.Dictionary? _batch;
    private long _batchTick = long.MinValue;

    public void Reset()
    {
        _batch = null;
        _batchTick = long.MinValue;
    }

    public Godot.Collections.Array<Godot.Collections.Dictionary> Project(AoeSim.SnapshotFrame? frame)
    {
        var result = new Godot.Collections.Array<Godot.Collections.Dictionary>();
        if (frame == null)
        {
            return result;
        }
        foreach (AoeSim.EntitySnapshot entity in frame.Entities)
        {
            result.Add(new Godot.Collections.Dictionary
            {
                { "id", entity.Id },
                { "x", AoeSim.Fixed.ToFloat(entity.X) },
                { "y", AoeSim.Fixed.ToFloat(entity.Y) },
                { "team", entity.Team },
                { "kind", entity.Kind },
                { "hp", entity.Hp },
                { "max_hp", entity.MaxHp },
                { "unit_type", entity.UnitType },
                { "node_type", entity.NodeType },
                { "node_subtype", entity.NodeSubtype },
                { "node_remaining", entity.NodeRemaining },
                { "gather_state", entity.GatherState },
                { "carry_type", entity.CarryType },
                { "carry_amount", entity.CarryAmount },
                { "building_type", entity.BuildingType },
                { "width", entity.Width },
                { "height", entity.Height },
                { "building_state", entity.BuildingState },
                { "building_progress", entity.BuildingProgress },
                { "building_max_progress", entity.BuildingMaxProgress },
                { "garrison_count", entity.GarrisonCount },
                { "garrison_capacity", entity.GarrisonCapacity },
                { "repair_state", entity.RepairState },
                { "repair_target", entity.RepairTarget },
                { "gate_state", entity.GateState },
                { "prod_unit", entity.ProdUnitType },
                { "prod_ticks_left", entity.ProdTicksLeft },
                { "prod_ticks_total", entity.ProdTicksTotal },
                { "prod_queue", entity.ProdQueueCount },
                { "prod_repeat", entity.ProdRepeat },
                { "transport_count", entity.TransportCount },
                { "transport_capacity", entity.TransportCapacity },
                { "trebuchet_state", entity.TrebuchetState },
                { "damage", entity.Damage },
                { "armor_melee", entity.ArmorMelee },
                { "armor_pierce", entity.ArmorPierce },
                { "armor_siege", entity.ArmorSiege },
                { "range_min", entity.RangeMin },
                { "range_max", entity.RangeMax },
                { "cooldown", entity.Cooldown },
                { "speed", AoeSim.Fixed.ToFloat(entity.Speed) },
            });
        }
        return result;
    }

    /// <summary>
    /// 批量快照：按列打包实体，前端按下标读取，避免每实体一个 Dictionary。
    /// 同一 tick 复用上次结果，模拟未推进时不重复封装。
    /// </summary>
    public Godot.Collections.Dictionary ProjectBatch(AoeSim.SnapshotFrame? frame)
    {
        if (frame == null)
        {
            return new Godot.Collections.Dictionary();
        }
        if (_batch != null && _batchTick == frame.Tick)
        {
            return _batch;
        }
        AoeSim.EntitySnapshot[] entities = frame.Entities;
        int count = entities.Length;
        var ids = new long[count];
        var positionsX = new float[count];
        var positionsY = new float[count];
        var teams = new int[count];
        var kinds = new int[count];
        var hitPoints = new int[count];
        var maxHitPoints = new int[count];
        var unitTypes = new int[count];
        var nodeTypes = new int[count];
        var nodeSubtypes = new int[count];
        var nodeRemainings = new int[count];
        var buildingTypes = new int[count];
        var widths = new int[count];
        var heights = new int[count];
        var buildingStates = new int[count];
        var buildingProgresses = new float[count];
        var buildingMaxProgresses = new float[count];
        var garrisonCounts = new int[count];
        var garrisonCapacities = new int[count];
        var repairStates = new int[count];
        var repairTargets = new int[count];
        var gateStates = new int[count];
        var prodUnits = new long[count];
        var prodTicksLefts = new long[count];
        var prodTicksTotals = new long[count];
        var prodQueues = new long[count];
        var prodRepeats = new long[count];
        var transportCounts = new int[count];
        var transportCapacities = new int[count];
        var trebuchetStates = new int[count];
        var damages = new int[count];
        var armorMelees = new int[count];
        var armorPierces = new int[count];
        var armorSieges = new int[count];
        var rangeMins = new int[count];
        var rangeMaxes = new int[count];
        var cooldowns = new int[count];
        var speeds = new float[count];
        for (int index = 0; index < count; index++)
        {
            AoeSim.EntitySnapshot entity = entities[index];
            ids[index] = entity.Id;
            positionsX[index] = (float)AoeSim.Fixed.ToFloat(entity.X);
            positionsY[index] = (float)AoeSim.Fixed.ToFloat(entity.Y);
            teams[index] = (int)entity.Team;
            kinds[index] = (int)entity.Kind;
            hitPoints[index] = (int)entity.Hp;
            maxHitPoints[index] = (int)entity.MaxHp;
            unitTypes[index] = (int)entity.UnitType;
            nodeTypes[index] = (int)entity.NodeType;
            nodeSubtypes[index] = (int)entity.NodeSubtype;
            nodeRemainings[index] = (int)entity.NodeRemaining;
            buildingTypes[index] = (int)entity.BuildingType;
            widths[index] = (int)entity.Width;
            heights[index] = (int)entity.Height;
            buildingStates[index] = (int)entity.BuildingState;
            buildingProgresses[index] = (float)AoeSim.Fixed.ToFloat(entity.BuildingProgress);
            buildingMaxProgresses[index] = (float)AoeSim.Fixed.ToFloat(entity.BuildingMaxProgress);
            garrisonCounts[index] = (int)entity.GarrisonCount;
            garrisonCapacities[index] = (int)entity.GarrisonCapacity;
            repairStates[index] = (int)entity.RepairState;
            repairTargets[index] = (int)entity.RepairTarget;
            gateStates[index] = (int)entity.GateState;
            prodUnits[index] = entity.ProdUnitType;
            prodTicksLefts[index] = entity.ProdTicksLeft;
            prodTicksTotals[index] = entity.ProdTicksTotal;
            prodQueues[index] = entity.ProdQueueCount;
            prodRepeats[index] = entity.ProdRepeat;
            transportCounts[index] = (int)entity.TransportCount;
            transportCapacities[index] = (int)entity.TransportCapacity;
            trebuchetStates[index] = (int)entity.TrebuchetState;
            damages[index] = (int)entity.Damage;
            armorMelees[index] = (int)entity.ArmorMelee;
            armorPierces[index] = (int)entity.ArmorPierce;
            armorSieges[index] = (int)entity.ArmorSiege;
            rangeMins[index] = (int)entity.RangeMin;
            rangeMaxes[index] = (int)entity.RangeMax;
            cooldowns[index] = (int)entity.Cooldown;
            speeds[index] = (float)AoeSim.Fixed.ToFloat(entity.Speed);
        }
        _batch = new Godot.Collections.Dictionary
        {
            { "tick", frame.Tick },
            { "count", count },
            { "ids", ids },
            { "x", positionsX },
            { "y", positionsY },
            { "team", teams },
            { "kind", kinds },
            { "hp", hitPoints },
            { "max_hp", maxHitPoints },
            { "unit_type", unitTypes },
            { "node_type", nodeTypes },
            { "node_subtype", nodeSubtypes },
            { "node_remaining", nodeRemainings },
            { "building_type", buildingTypes },
            { "width", widths },
            { "height", heights },
            { "building_state", buildingStates },
            { "building_progress", buildingProgresses },
            { "building_max_progress", buildingMaxProgresses },
            { "garrison_count", garrisonCounts },
            { "garrison_capacity", garrisonCapacities },
            { "repair_state", repairStates },
            { "repair_target", repairTargets },
            { "gate_state", gateStates },
            { "prod_unit", prodUnits },
            { "prod_ticks_left", prodTicksLefts },
            { "prod_ticks_total", prodTicksTotals },
            { "prod_queue", prodQueues },
            { "prod_repeat", prodRepeats },
            { "transport_count", transportCounts },
            { "transport_capacity", transportCapacities },
            { "trebuchet_state", trebuchetStates },
            { "damage", damages },
            { "armor_melee", armorMelees },
            { "armor_pierce", armorPierces },
            { "armor_siege", armorSieges },
            { "range_min", rangeMins },
            { "range_max", rangeMaxes },
            { "cooldown", cooldowns },
            { "speed", speeds },
        };
        _batchTick = frame.Tick;
        return _batch;
    }
}
