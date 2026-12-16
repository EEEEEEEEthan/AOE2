using System.Collections.Generic;

namespace AoeSim;

/// <summary>对局循环：逐 tick 编排各 System、结算死亡、产出校验和与流场查询。</summary>
public sealed partial class GameSim
{
    private readonly List<KillEvent> _killEvents = new();
    private readonly List<long> _deaths = new();
    private readonly HashSet<long> _deathSet = new();
    private readonly List<long> _spentProjectiles = new();
    private readonly HashSet<long> _countedKills = new();

    public void SimulateTick()
    {
        _fieldCache.ResetTick();
        _通行性缓存.开始Tick();
        if (Match != null && Match.Ended)
        {
            return;
        }
        if (!_spatialReady)
        {
            Spatial.Sync(World);
            _spatialReady = true;
        }
        GatherSystem.Step(World, InventoryForTeam, Grid, Terrain, Match, InvalidateFields);
        MonkSystem.Step(this);
        OrderSystem.Step(World, Spatial);
        BeastSystem.Step(World, Spatial, Grid, Terrain);
        TrebuchetSystem.Step(World);
        建筑系统.Step(World, Grid, Terrain);
        建筑系统.自动开关城门(this);
        建筑系统.StepAutoReseed(this);
        GarrisonSystem.Step(World);
        RepairSystem.Step(World, Grid, Terrain, this);
        TradeSystem.Step(World, Grid, Terrain, this);
        MovementSystem.Step(World, Grid, Occupancy, FieldProvider, Terrain, World.Teams, _通行性缓存);
        Spatial.Sync(World);
        _killEvents.Clear();
        _deaths.Clear();
        _deathSet.Clear();
        _spentProjectiles.Clear();
        ProjectileSystem.Step(World, Spatial, _deaths, _deathSet, _spentProjectiles, _killEvents);
        CombatSystem.Step(World, Terrain, Spatial, _deaths, _deathSet, _killEvents);
        ResolveDeaths(_deaths);
        RecordKills(_killEvents);
        ProductionSystem.Step(World, this);
        HuntingSystem.Step(World);
        ResearchSystem.Step(this);
        RelicSystem.Step(World, InventoryForTeam);
        if (Match != null)
        {
            MatchSystem.Step(World, Match);
            Tutorial?.Step(this);
            Campaign?.推进(this);
        }
        _visionSystem.Step(World, Vision, Match?.Config.Visibility ?? VisionMode.Normal);
        World.Tick += 1;
    }

    private void ResolveDeaths(List<long> dead)
    {
        foreach (long id in dead)
        {
            if (!World.IsAlive(id))
            {
                continue;
            }
            if (World.HasComponent(id, SimComponents.HuntingAnimal))
            {
                HuntingSystem.TurnIntoCorpse(World, id);
                continue;
            }
            if (World.HasComponent(id, SimComponents.Building))
            {
                // 建筑倒塌时驻军随建筑一同阵亡：按驻军账本清空，不放出到废墟外（对齐运输船/冲车乘员损失口径）。
                GarrisonSystem.击杀驻军(World, id);
                建筑系统.Ruin(World, Grid, id);
                失效建筑解除阻挡流场(id);
                continue;
            }
            if (World.HasComponent(id, SimComponents.Transport))
            {
                TransportSystem.SinkPassengers(World, id);
            }
            if (RamGarrisonSystem.IsRamCarrier(World, id))
            {
                RamGarrisonSystem.KillPassengers(World, id);
            }
            PopulationSystem.Release(World, id);
            World.Despawn(id);
        }
    }

    /// <summary>建筑倒塌后按占地矩形局部失效流场，避免整张共享缓存归零引发多张全图 BFS。</summary>
    private void 失效建筑解除阻挡流场(long id)
    {
        if (!World.HasComponent(id, SimComponents.Building)
            || !World.HasComponent(id, SimComponents.Position))
        {
            return;
        }
        int 起点X = (int)Fixed.ToInt(World.GetValue(id, SimComponents.Position, SimComponents.X));
        int 起点Y = (int)Fixed.ToInt(World.GetValue(id, SimComponents.Position, SimComponents.Y));
        int 宽 = (int)World.GetValue(id, SimComponents.Building, SimComponents.SizeWidth);
        int 高 = (int)World.GetValue(id, SimComponents.Building, SimComponents.SizeHeight);
        _fieldCache.解除阻挡矩形失效(起点X, 起点Y, 宽, 高);
    }

    /// <summary>把本 tick 的击杀归属并入对局统计；同一目标被多次致死结算只记一次。</summary>
    private void RecordKills(List<KillEvent> kills)
    {
        if (Match == null || kills.Count == 0)
        {
            return;
        }
        _countedKills.Clear();
        foreach (KillEvent kill in kills)
        {
            if (!_countedKills.Add(kill.Victim))
            {
                continue;
            }
            if (kill.KillerTeam < 0 || kill.VictimTeam < 0)
            {
                continue;
            }
            Match.RecordKill(kill.KillerTeam, kill.VictimTeam);
        }
    }

    public VisionGrid? VisionFor(long team) =>
        team >= 0 && team < Vision.Count ? Vision[(int)team] : null;

    /// <summary>世界状态 + 各玩家可视性位图的混合校验和，用于视野确定性对拍。</summary>
    public long Checksum()
    {
        long hash = World.Checksum();
        hash = (hash ^ Terrain.Checksum()) & SimWorld.Mask32;
        hash = (hash * SimWorld.FnvPrime) & SimWorld.Mask32;
        foreach (VisionGrid grid in Vision)
        {
            hash = (hash ^ grid.Checksum()) & SimWorld.Mask32;
            hash = (hash * SimWorld.FnvPrime) & SimWorld.Mask32;
        }
        return hash;
    }

    public FlowField FieldFor(int targetX, int targetY) =>
        FieldProvider(targetX, targetY, MovementDomain.Land, -1);

    public FlowField FieldFor(int targetX, int targetY, long domain) =>
        FieldProvider(targetX, targetY, domain, -1);

    public FlowField FieldFor(int targetX, int targetY, long domain, long 观察者) =>
        FieldProvider(targetX, targetY, domain, 观察者);

    public void InvalidateFields()
    {
        _fieldCache.Invalidate();
        _通行性缓存.失效();
    }

    internal void InvalidateFieldsForBlockedRect(int originX, int originY, int width, int height)
    {
        _fieldCache.InvalidateForBlockedRect(originX, originY, width, height);
        _通行性缓存.失效();
    }

    internal void 失效解除阻挡矩形(int 起点X, int 起点Y, int 宽, int 高)
    {
        _fieldCache.解除阻挡矩形失效(起点X, 起点Y, 宽, 高);
        _通行性缓存.失效();
    }

    private FlowField FieldProvider(int targetX, int targetY, long domain, long 观察者) =>
        _fieldCache.Get(targetX, targetY, domain, 观察者, World.Teams);
}
