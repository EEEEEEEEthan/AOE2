using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 狩猎：动物死亡后转为可采集尸体，尸体随时间腐烂或采空后消失。
/// 死亡判定在 <see cref="GameSim.ResolveDeaths"/> 里切进来，这里只负责腐烂计时。
/// </summary>
public static class HuntingSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct HuntingLayout
    {
        public readonly 战斗列 战斗;
        public readonly 尸体列 尸体;
        public readonly 生命列 生命;
        public readonly 猎物列 猎物;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 移动列 移动;
        public readonly 速度列 速度;

        public HuntingLayout(SimWorld world)
        {
            战斗 = new 战斗列(world);
            尸体 = new 尸体列(world);
            生命 = new 生命列(world);
            猎物 = new 猎物列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            移动 = new 移动列(world);
            速度 = new 速度列(world);
        }
    }

    /// <summary>把刚被击杀的动物实体原地转成食物尸体资源点，供普通采集系统复用。</summary>
    public static void TurnIntoCorpse(SimWorld world, long id) =>
        TurnIntoCorpse(world, id, -1);

    /// <summary>内部带肉量覆盖：击杀时按现有肉量；被活体采集干净时强制 0 肉量直接销毁。</summary>
    private static void TurnIntoCorpse(SimWorld world, long id, long forcedMeat)
    {
        var l = new HuntingLayout(world);
        if (!world.IsAlive(id) || !l.猎物.组件.Has(id))
        {
            return;
        }
        long species = l.猎物.组件.Get(id, l.猎物.Species);
        long meat = forcedMeat >= 0 ? forcedMeat : l.猎物.组件.Get(id, l.猎物.Meat);
        if (meat <= 0 && forcedMeat < 0)
        {
            meat = AnimalSpecies.Meat(species);
        }
        l.猎物.组件.Detach(id);
        // 动物在驱赶/追击途中被击杀时，必须停住并摘掉移动能力，否则尸体会继续滑行。
        if (l.移动.组件.Has(id))
        {
            l.移动.组件.Set(id, l.移动.Active, 0);
            l.移动.组件.Detach(id);
        }
        if (l.速度.组件.Has(id))
        {
            l.速度.组件.Set(id, l.速度.X, 0);
            l.速度.组件.Set(id, l.速度.Y, 0);
            l.速度.组件.Detach(id);
        }
        if (l.战斗.组件.Has(id))
        {
            l.战斗.组件.Detach(id);
        }
        if (l.生命.组件.Has(id))
        {
            l.生命.组件.Detach(id);
        }
        if (l.阵营.组件.Has(id))
        {
            l.阵营.组件.Detach(id);
        }
        l.资源节点.组件.Attach(id);
        l.资源节点.组件.Set(id, l.资源节点.NodeType, GameSim.ResourceFood);
        l.资源节点.组件.Set(id, l.资源节点.Subtype, ResourceSubtype.Corpse);
        l.资源节点.组件.Set(id, l.资源节点.Remaining, meat);
        l.尸体.组件.Attach(id);
        l.尸体.组件.Set(id, l.尸体.RotTicks, AnimalSpecies.RotTicks(species));
    }

    /// <summary>每 tick 推进尸体腐烂；采空或腐烂归零就移除。</summary>
    public static void Step(SimWorld world)
    {
        var l = new HuntingLayout(world);
        ComponentStore corpses = l.尸体.组件.Store;
        if (corpses.Count == 0)
        {
            return;
        }
        var expired = new System.Collections.Generic.List<long>();
        foreach (long id in corpses.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long remaining = l.资源节点.组件.Has(id)
                ? l.资源节点.组件.Get(id, l.资源节点.Remaining)
                : 0;
            long rot = l.尸体.组件.Get(id, l.尸体.RotTicks) - 1;
            if (rot <= 0 || remaining <= 0)
            {
                expired.Add(id);
                continue;
            }
            l.尸体.组件.Set(id, l.尸体.RotTicks, rot);
        }
        foreach (long id in expired)
        {
            world.Despawn(id);
        }
    }

    /// <summary>把已被采集空的活体动物按 0 肉量转成尸体，随后由尸体腐烂步骤移除。</summary>
    public static void Slaughter(SimWorld world, long id) => TurnIntoCorpse(world, id, 0);
}

/// <summary>
/// 野兽行为：驱赶羊群 / 诱捕野猪。村民下达驱赶指令后动物朝城镇中心（或指定点）移动，
/// 羊鹿到点由村民自动采集；野猪被激怒后锁定最近敌对单位并追击，脱战则归巢冷静。
/// 全部使用整数定点与实体 id 升序，状态落在组件列里，随校验和与存档同步。
/// </summary>
public static class BeastSystem
{
    /// <summary>归属列存「玩家 id + 1」；0 表示尚未被认领。</summary>
    public const long OwnerNone = 0;

    private readonly struct BeastLayout
    {
        public readonly 野兽列 野兽;
        public readonly 战斗列 战斗;
        public readonly 攻击目标列 攻击目标;
        public readonly 位置列 位置;
        public readonly 阵营列 阵营;
        public readonly 移动列 移动;
        public readonly 生命列 生命;
        public readonly 猎物列 猎物;

        public BeastLayout(SimWorld world)
        {
            野兽 = new 野兽列(world);
            战斗 = new 战斗列(world);
            攻击目标 = new 攻击目标列(world);
            位置 = new 位置列(world);
            阵营 = new 阵营列(world);
            移动 = new 移动列(world);
            生命 = new 生命列(world);
            猎物 = new 猎物列(world);
        }
    }

    /// <summary>
    /// 驱赶指令：村民把动物赶往指定点（未指定则最近己方食物投放点）。
    /// 羊鹿整体移动并由驱赶村民自动转入采集；野猪被激怒后反过来追击村民，用于把它引到城镇中心集火。
    /// 首个对其下达指令的玩家取得归属，后续其他玩家指令被忽略。
    /// </summary>
    public static void IssueDrive(GameSim sim, long villager, long animal, long cellX, long cellY)
    {
        SimWorld world = sim.World;
        if (!world.IsAlive(villager) || !world.IsAlive(animal))
        {
            return;
        }
        var l = new BeastLayout(world);
        if (!l.猎物.组件.Has(animal) || !l.野兽.组件.Has(animal) || !队列可采集(world, villager))
        {
            return;
        }
        long player = l.阵营.组件.Get(villager, l.阵营.TeamId);
        long owner = l.野兽.组件.Get(animal, l.野兽.HerdOwner);
        if (owner != OwnerNone && owner != player + 1)
        {
            return;
        }
        l.野兽.组件.Set(animal, l.野兽.HerdOwner, player + 1);

        long animalCellX = Fixed.ToInt(l.位置.组件.Get(animal, l.位置.X));
        long animalCellY = Fixed.ToInt(l.位置.组件.Get(animal, l.位置.Y));
        long drop = GatherSystem.NearestDropSite(
            world, player, GameSim.ResourceFood, animalCellX, animalCellY);
        long destX = cellX;
        long destY = cellY;
        if (!CellInside(sim, destX, destY))
        {
            if (drop >= 0)
            {
                destX = Fixed.ToInt(l.位置.组件.Get(drop, l.位置.X));
                destY = Fixed.ToInt(l.位置.组件.Get(drop, l.位置.Y));
            }
            else
            {
                destX = animalCellX;
                destY = animalCellY;
            }
        }

        long species = l.猎物.组件.Get(animal, l.猎物.Species);
        if (AnimalSpecies.IsAggressive(species))
        {
            // 野猪改为追击诱捕村民，村民同时跑向城镇中心，把它一路引过去。
            Provoke(world, l, animal, -1, villager);
            OrderSystem.IssueMove(world, villager, destX, destY);
            return;
        }
        if (l.移动.组件.Has(animal))
        {
            l.移动.组件.Set(animal, l.移动.TargetX, destX);
            l.移动.组件.Set(animal, l.移动.TargetY, destY);
            l.移动.组件.Set(animal, l.移动.Active, 1);
        }
        GatherSystem.IssueGather(world, villager, animal, drop);
    }

    /// <summary>
    /// 每 tick 维护野猪的激怒状态：受击后锁定最近敌对单位反击；目标失效则冷静并返回出生巢穴。
    /// 放在 OrderSystem 之后、MovementSystem 之前，攻击目标由 CombatSystem 在后续步骤追击结算。
    /// </summary>
    public static void Step(SimWorld world, SpatialHash spatial, NavGrid grid, TerrainGrid? terrain)
    {
        var l = new BeastLayout(world);
        if (l.野兽.组件.Store.Count == 0)
        {
            return;
        }
        foreach (long id in l.野兽.组件.Store.ActiveIds())
        {
            if (!world.IsAlive(id) || !l.猎物.组件.Has(id))
            {
                continue;
            }
            long species = l.猎物.组件.Get(id, l.猎物.Species);
            if (!AnimalSpecies.IsAggressive(species))
            {
                // 非战斗猎物（鹿）受击惊逃，羊保持温顺原地待猎。
                if (AnimalSpecies.FleesWhenHit(species))
                {
                    StepFlee(world, l, spatial, grid, terrain, id);
                }
                continue;
            }
            if (!l.战斗.组件.Has(id))
            {
                continue;
            }
            StepAggressive(world, l, spatial, id);
        }
    }

    /// <summary>野猪受击激怒、狼主动索敌的既有行为；保持整数、实体 id 升序。</summary>
    private static void StepAggressive(SimWorld world, in BeastLayout l, SpatialHash spatial, long id)
    {
        long species = l.猎物.组件.Get(id, l.猎物.Species);
        long hp = l.生命.组件.Get(id, l.生命.Hp);
        long maxHp = l.生命.组件.Get(id, l.生命.MaxHp);
        long roused = l.野兽.组件.Get(id, l.野兽.BeastRoused);
        // 狼无需受击就主动索敌；野猪仅在被激怒（掉血）后反击。
        bool activelyHostile = AnimalSpecies.ActivelyHostile(species);
        long seekRadius = AnimalSpecies.SeekRadiusCells(species);
        if (roused == 0)
        {
            if (hp < maxHp || activelyHostile)
            {
                long target = NearestHostile(world, l, spatial, id, seekRadius, activelyHostile);
                if (target >= 0)
                {
                    long team = l.阵营.组件.Get(target, l.阵营.TeamId);
                    if (l.野兽.组件.Get(id, l.野兽.HerdOwner) == OwnerNone)
                    {
                        l.野兽.组件.Set(id, l.野兽.HerdOwner, team + 1);
                    }
                    Provoke(world, l, id, target, -1);
                }
                else if (activelyHostile)
                {
                    // 主动野兽在半径内无目标时归巢待命，不在地图上游荡。
                    Calm(world, l, id);
                }
            }
            return;
        }
        // 已有有效攻击目标时交给 CombatSystem 追击结算。
        if (l.攻击目标.组件.Has(id))
        {
            return;
        }
        long lure = l.野兽.组件.Get(id, l.野兽.BeastLure);
        if (lure >= 0 && world.IsAlive(lure) && l.位置.组件.Has(lure))
        {
            ChaseEntity(world, l, id, lure);
            return;
        }
        long next = (hp < maxHp || activelyHostile)
            ? NearestHostile(world, l, spatial, id, seekRadius, activelyHostile)
            : -1;
        if (next >= 0)
        {
            Provoke(world, l, id, next, -1);
        }
        else
        {
            Calm(world, l, id);
        }
    }

    /// <summary>鹿受击后惊逃：识别到新掉血就锁定最近攻击者，持续朝背离方向奔逃若干 tick。</summary>
    private static void StepFlee(
        SimWorld world, in BeastLayout l, SpatialHash spatial, NavGrid grid, TerrainGrid? terrain, long id)
    {
        if (!l.生命.组件.Has(id) || !l.移动.组件.Has(id))
        {
            return;
        }
        long hp = l.生命.组件.Get(id, l.生命.Hp);
        long lastHp = l.野兽.组件.Get(id, l.野兽.BeastLastHp);
        long flee = l.野兽.组件.Get(id, l.野兽.BeastFleeTicks);
        if (hp < lastHp)
        {
            // 本 tick 刚挨了打，刷新威胁点并重新开始逃跑倒计时。
            l.野兽.组件.Set(id, l.野兽.BeastLastHp, hp);
            long attacker = NearestHostile(world, l, spatial, id, FleeSeekRadiusCells, unitsOnly: true);
            if (attacker >= 0)
            {
                l.野兽.组件.Set(id, l.野兽.BeastThreatX, Fixed.ToInt(l.位置.组件.Get(attacker, l.位置.X)));
                l.野兽.组件.Set(id, l.野兽.BeastThreatY, Fixed.ToInt(l.位置.组件.Get(attacker, l.位置.Y)));
            }
            flee = FleeTicks;
        }
        if (flee <= 0)
        {
            return;
        }
        // 逃跑期间贴着最近攻击者持续背离；被驱赶时也优先逃命，倒计时结束才可重新驱赶。
        long threat = NearestHostile(world, l, spatial, id, FleeSeekRadiusCells, unitsOnly: true);
        if (threat >= 0)
        {
            l.野兽.组件.Set(id, l.野兽.BeastThreatX, Fixed.ToInt(l.位置.组件.Get(threat, l.位置.X)));
            l.野兽.组件.Set(id, l.野兽.BeastThreatY, Fixed.ToInt(l.位置.组件.Get(threat, l.位置.Y)));
        }
        bool stuck = l.移动.组件.Get(id, l.移动.Active) == 0;
        // 被障碍卡住时按 tick 轮换方向，避免一头撞死在同一条不可达直线上。
        int rotation = stuck ? (int)(world.Tick % FleeDirectionCount) : 0;
        SetFleeDestination(l, id, grid, terrain, rotation);
        flee -= 1;
        l.野兽.组件.Set(id, l.野兽.BeastFleeTicks, flee);
        if (flee == 0)
        {
            l.移动.组件.Set(id, l.移动.Active, 0);
        }
    }

    /// <summary>逃跑倒计时 tick 数：约可拉开 8 格，足够脱离近战，但不至于横穿半张地图。</summary>
    private const long FleeTicks = 20;

    /// <summary>惊逃时搜索攻击者的半径（格），覆盖多数远程射程。</summary>
    private const long FleeSeekRadiusCells = 10;

    /// <summary>逃跑落点距当前格的最大/最小跨度（格）。</summary>
    private const int FleeDistanceFar = 5;
    private const int FleeDistanceNear = 2;

    /// <summary>八向单位向量，按枚举顺序顺时针；逃跑时以当前朝向为基准轮换。</summary>
    private static readonly int[,] FleeDirections =
    {
        { 1, 0 }, { 1, 1 }, { 0, 1 }, { -1, 1 },
        { -1, 0 }, { -1, -1 }, { 0, -1 }, { 1, -1 },
    };

    private const int FleeDirectionCount = 8;

    /// <summary>选择背离威胁点、可站立且尽量远的逃跑落点并下发移动；找不到就原地不动。</summary>
    private static void SetFleeDestination(
        in BeastLayout l, long id, NavGrid grid, TerrainGrid? terrain, int rotation)
    {
        if (!l.移动.组件.Has(id) || !l.位置.组件.Has(id))
        {
            return;
        }
        int animalX = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.X));
        int animalY = (int)Fixed.ToInt(l.位置.组件.Get(id, l.位置.Y));
        int threatX = (int)l.野兽.组件.Get(id, l.野兽.BeastThreatX);
        int threatY = (int)l.野兽.组件.Get(id, l.野兽.BeastThreatY);
        int awayX = animalX - threatX;
        int awayY = animalY - threatY;
        if (awayX == 0 && awayY == 0)
        {
            awayX = 1;
        }
        int bestDirection = 0;
        int bestScore = int.MinValue;
        for (int index = 0; index < FleeDirectionCount; index++)
        {
            int score = (awayX * FleeDirections[index, 0]) + (awayY * FleeDirections[index, 1]);
            if (score > bestScore)
            {
                bestScore = score;
                bestDirection = index;
            }
        }
        for (int distance = FleeDistanceFar; distance >= FleeDistanceNear; distance--)
        {
            for (int step = 0; step < FleeDirectionCount; step++)
            {
                int direction = ((bestDirection + rotation + step) % FleeDirectionCount + FleeDirectionCount)
                    % FleeDirectionCount;
                int targetX = animalX + (FleeDirections[direction, 0] * distance);
                int targetY = animalY + (FleeDirections[direction, 1] * distance);
                if (!Traversal.CellPassable(grid, terrain, targetX, targetY, MovementDomain.Land))
                {
                    continue;
                }
                l.移动.组件.Set(id, l.移动.TargetX, targetX);
                l.移动.组件.Set(id, l.移动.TargetY, targetY);
                l.移动.组件.Set(id, l.移动.Active, 1);
                return;
            }
        }
    }

    private static void Provoke(SimWorld world, in BeastLayout l, long animal, long target, long lure)
    {
        l.野兽.组件.Set(animal, l.野兽.BeastRoused, 1);
        l.野兽.组件.Set(animal, l.野兽.BeastLure, lure);
        l.战斗.组件.Set(animal, l.战斗.Stance, CombatStance.Aggressive);
        if (target >= 0)
        {
            l.攻击目标.组件.Attach(animal);
            l.攻击目标.组件.Set(animal, l.攻击目标.TargetEntity, target);
        }
    }

    private static void ChaseEntity(SimWorld world, in BeastLayout l, long animal, long target)
    {
        if (!l.移动.组件.Has(animal))
        {
            return;
        }
        l.移动.组件.Set(animal, l.移动.TargetX, Fixed.ToInt(l.位置.组件.Get(target, l.位置.X)));
        l.移动.组件.Set(animal, l.移动.TargetY, Fixed.ToInt(l.位置.组件.Get(target, l.位置.Y)));
        l.移动.组件.Set(animal, l.移动.Active, 1);
    }

    private static void Calm(SimWorld world, in BeastLayout l, long animal)
    {
        l.野兽.组件.Set(animal, l.野兽.BeastRoused, 0);
        l.野兽.组件.Set(animal, l.野兽.BeastLure, -1);
        if (l.战斗.组件.Has(animal))
        {
            l.战斗.组件.Set(animal, l.战斗.Stance, CombatStance.NoAttack);
        }
        long homeX = l.野兽.组件.Get(animal, l.野兽.BeastHomeX);
        long homeY = l.野兽.组件.Get(animal, l.野兽.BeastHomeY);
        long cellX = Fixed.ToInt(l.位置.组件.Get(animal, l.位置.X));
        long cellY = Fixed.ToInt(l.位置.组件.Get(animal, l.位置.Y));
        if (System.Math.Abs(cellX - homeX) > 2 || System.Math.Abs(cellY - homeY) > 2)
        {
            if (l.移动.组件.Has(animal))
            {
                l.移动.组件.Set(animal, l.移动.TargetX, homeX);
                l.移动.组件.Set(animal, l.移动.TargetY, homeY);
                l.移动.组件.Set(animal, l.移动.Active, 1);
            }
        }
    }

    private static long NearestHostile(
        SimWorld world, in BeastLayout l, SpatialHash spatial, long animal, long radius,
        bool unitsOnly)
    {
        long x = l.位置.组件.Get(animal, l.位置.X);
        long y = l.位置.组件.Get(animal, l.位置.Y);
        var candidates = new List<long>();
        spatial.QueryRadius(x, y, Fixed.FromInt(radius), candidates);
        candidates.Sort();
        long best = -1;
        long bestDistanceSq = 0;
        long team = l.阵营.组件.Get(animal, l.阵营.TeamId);
        int animalX = (int)Fixed.ToInt(x);
        int animalY = (int)Fixed.ToInt(y);
        foreach (long candidate in candidates)
        {
            if (candidate == animal || !world.IsAlive(candidate))
            {
                continue;
            }
            if (!l.生命.组件.Has(candidate) || !l.位置.组件.Has(candidate) || !l.阵营.组件.Has(candidate))
            {
                continue;
            }
            // 主动野兽只袭击单位（村民/军队），不拆建筑、不冲基地。
            if (unitsOnly && world.HasComponent(candidate, SimComponents.Building))
            {
                continue;
            }
            long candidateTeam = l.阵营.组件.Get(candidate, l.阵营.TeamId);
            if (candidateTeam == GameSim.GaiaTeam || world.Teams.IsFriendly(team, candidateTeam))
            {
                continue;
            }
            int candidateX = (int)Fixed.ToInt(l.位置.组件.Get(candidate, l.位置.X));
            int candidateY = (int)Fixed.ToInt(l.位置.组件.Get(candidate, l.位置.Y));
            if (System.Math.Max(System.Math.Abs(candidateX - animalX), System.Math.Abs(candidateY - animalY))
                > radius)
            {
                continue;
            }
            long deltaX = Fixed.Sub(l.位置.组件.Get(candidate, l.位置.X), x);
            long deltaY = Fixed.Sub(l.位置.组件.Get(candidate, l.位置.Y), y);
            long distanceSq = Fixed.Add(Fixed.Mul(deltaX, deltaX), Fixed.Mul(deltaY, deltaY));
            if (best < 0 || distanceSq < bestDistanceSq)
            {
                best = candidate;
                bestDistanceSq = distanceSq;
            }
        }
        return best;
    }

    private static bool 队列可采集(SimWorld world, long id) =>
        world.HasComponent(id, SimComponents.Gather);

    private static bool CellInside(GameSim sim, long cellX, long cellY) =>
        sim.Grid.Width > 0 && sim.Grid.Height > 0
        && cellX >= 0 && cellY >= 0 && cellX < sim.Grid.Width && cellY < sim.Grid.Height;
}
