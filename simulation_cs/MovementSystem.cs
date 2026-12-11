using System;

namespace AoeSim;

public static class MovementSystem
{
    public const long DiagonalScale = 46341;

    /// <summary>目标格被建筑占地挡住时，最多向外找多少环的可站立邻格作为实际落点。</summary>
    private const int ApproachSearchRadius = 16;

    private static readonly int[,] Neighbors =
    {
        { 1, 0 },
        { -1, 0 },
        { 0, 1 },
        { 0, -1 },
        { 1, 1 },
        { 1, -1 },
        { -1, 1 },
        { -1, -1 },
    };

    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct MovementLayout
    {
        public readonly 位置列 位置;
        public readonly 移动列 移动;
        public readonly 速度列 速度;
        public readonly 领域列 领域;
        public readonly 投石机列 投石机;
        public readonly 阵营列 阵营;

        public MovementLayout(SimWorld world)
        {
            位置 = new 位置列(world, 立即建列: true);
            移动 = new 移动列(world, 立即建列: true);
            速度 = new 速度列(world, 立即建列: true);
            领域 = new 领域列(world);
            投石机 = new 投石机列(world);
            阵营 = new 阵营列(world);
        }
    }

    /// <summary>
    /// 单 tick 内的通行性记忆：同一移动批次里相邻单位反复询问同一批格子，按「格标记」做一次判定后复用，
    /// 免去每单位每 tick 重复走 NavGrid/地形/资源层。标记随 tick 递增失效，跨批次不复用，保证建筑落位后立刻生效。
    /// </summary>
    private sealed class 通行性缓存
    {
        private bool[] _陆地可通行 = System.Array.Empty<bool>();
        private bool[] _水面可通行 = System.Array.Empty<bool>();
        private int[] _陆地标记 = System.Array.Empty<int>();
        private int[] _水面标记 = System.Array.Empty<int>();
        private long[] _陆地视图 = System.Array.Empty<long>();
        private long[] _水面视图 = System.Array.Empty<long>();
        private int _当前标记;

        public void 开始Tick()
        {
            _当前标记 += 1;
            if (_当前标记 != int.MaxValue)
            {
                return;
            }
            System.Array.Clear(_陆地标记);
            System.Array.Clear(_水面标记);
            _当前标记 = 1;
        }

        public bool 可通行(
            NavGrid grid, TerrainGrid? terrain, int x, int y, long domain, long viewer, TeamAlliance? teams)
        {
            if (!grid.InBounds(x, y))
            {
                return false;
            }
            int 格数 = grid.Width * grid.Height;
            int 索引 = (y * grid.Width) + x;
            if (domain == MovementDomain.Water)
            {
                确保容量(格数);
                if (_水面标记[索引] == _当前标记 && _水面视图[索引] == viewer)
                {
                    return _水面可通行[索引];
                }
                bool 值 = Traversal.CellPassable(grid, terrain, x, y, domain, viewer, teams);
                _水面标记[索引] = _当前标记;
                _水面视图[索引] = viewer;
                _水面可通行[索引] = 值;
                return 值;
            }
            确保容量(格数);
            if (_陆地标记[索引] == _当前标记 && _陆地视图[索引] == viewer)
            {
                return _陆地可通行[索引];
            }
            bool 陆地值 = Traversal.CellPassable(grid, terrain, x, y, domain, viewer, teams);
            _陆地标记[索引] = _当前标记;
            _陆地视图[索引] = viewer;
            _陆地可通行[索引] = 陆地值;
            return 陆地值;
        }

        private void 确保容量(int 格数)
        {
            if (_陆地标记.Length >= 格数)
            {
                return;
            }
            _陆地可通行 = new bool[格数];
            _水面可通行 = new bool[格数];
            _陆地标记 = new int[格数];
            _水面标记 = new int[格数];
            _陆地视图 = new long[格数];
            _水面视图 = new long[格数];
            // 新数组标记为 0，token 必须避开 0，否则首查会误命中「未计算」的默认假值。
            _当前标记 = 1;
        }
    }

    [System.ThreadStatic]
    private static 通行性缓存? _通行性缓存;

    /// <summary>
    /// 单 tick 内的流场记忆：整队共享同一目标格时，只解析一次 <paramref name="fieldProvider"/>，
    /// 后续单位复用同一实例，避免每单位每 tick 的字典查找与 LRU 链表搬移。
    /// </summary>
    private struct 流场记忆
    {
        public int 目标X;
        public int 目标Y;
        public long 通行域;
        public long 视图;
        public FlowField? 流场;
        public bool 有效;

        public FlowField? 取(
            Func<int, int, long, long, FlowField> fieldProvider,
            int targetX, int targetY, long domain, long viewer)
        {
            if (!有效 || 目标X != targetX || 目标Y != targetY || 通行域 != domain || 视图 != viewer)
            {
                流场 = fieldProvider(targetX, targetY, domain, viewer);
                目标X = targetX;
                目标Y = targetY;
                通行域 = domain;
                视图 = viewer;
                有效 = true;
            }
            return 流场;
        }
    }

    /// <summary>
    /// 单位通过 <paramref name="fieldProvider"/> 共享按目标格缓存的有界流场，各自按所在格取方向；
    /// 不为单个单位或分摊落点新建流场。
    /// </summary>
    public static void Step(
        SimWorld world,
        NavGrid grid,
        OccupancyMap occupancy,
        Func<int, int, long, long, FlowField> fieldProvider,
        TerrainGrid? terrain = null,
        TeamAlliance? teams = null)
    {
        var layout = new MovementLayout(world);
        if (layout.移动.组件.Store.Count == 0)
        {
            return;
        }
        occupancy.Sync(world);
        通行性缓存 缓存 = _通行性缓存 ??= new 通行性缓存();
        缓存.开始Tick();
        var 记忆 = new 流场记忆();
        foreach (long id in layout.移动.组件.Store.ActiveIds())
        {
            if (layout.移动.组件.Get(id, layout.移动.Active) == 0)
            {
                continue;
            }
            StepEntity(layout, id, grid, occupancy, ref 记忆, fieldProvider, terrain, teams, 缓存);
        }
    }

    private static void StepEntity(
        in MovementLayout layout,
        long id,
        NavGrid grid,
        OccupancyMap occupancy,
        ref 流场记忆 记忆,
        Func<int, int, long, long, FlowField> fieldProvider,
        TerrainGrid? terrain,
        TeamAlliance? teams,
        通行性缓存 缓存)
    {
        // 未收起的投石机先完成收起，期间原地不动；收起完成后移动指令自然继续生效。
        if (layout.投石机.组件.Get(id, layout.投石机.State) != TrebuchetSystem.StatePacked)
        {
            layout.速度.组件.Set(id, layout.速度.X, 0);
            layout.速度.组件.Set(id, layout.速度.Y, 0);
            return;
        }
        long x = layout.位置.组件.Get(id, layout.位置.X);
        long y = layout.位置.组件.Get(id, layout.位置.Y);
        int targetX = (int)layout.移动.组件.Get(id, layout.移动.TargetX);
        int targetY = (int)layout.移动.组件.Get(id, layout.移动.TargetY);
        long speed = layout.移动.组件.Get(id, layout.移动.Speed);
        int cellX = (int)Fixed.ToInt(x);
        int cellY = (int)Fixed.ToInt(y);
        if (cellX == targetX && cellY == targetY)
        {
            SnapToCenter(layout, id, targetX, targetY);
            Stop(layout, id);
            return;
        }
        long domain = layout.领域.组件.Has(id) ? layout.领域.组件.Get(id, layout.领域.DomainId) : MovementDomain.Land;
        // 观察玩家：城门通行性对友军与敌军不同，同一目标格需按此玩家的外交视角取流场。
        long viewer = layout.阵营.组件.Has(id) ? layout.阵营.组件.Get(id, layout.阵营.TeamId) : -1;
        // 共享锚点移动（编队或追击）：停靠点仍是各自的槽位/真实目标格，长距离走同一张共享锚点流场，
        // 只有在接近锚点时切到局部微调，避免每个单位或目标每次位移都新建整图流场。
        bool anchored = false;
        int anchorX = targetX;
        int anchorY = targetY;
        // 列未创建说明本局从未下达编队移动，直接跳过，避免热路径按名查找。
        if (layout.移动.FormationActive.Id >= 0
            && layout.移动.组件.Get(id, layout.移动.FormationActive) != 0)
        {
            int slotX = (int)layout.移动.组件.Get(id, layout.移动.FormationSlotX);
            int slotY = (int)layout.移动.组件.Get(id, layout.移动.FormationSlotY);
            if (slotX == targetX && slotY == targetY)
            {
                int candidateX = (int)layout.移动.组件.Get(id, layout.移动.FormationAnchorX);
                int candidateY = (int)layout.移动.组件.Get(id, layout.移动.FormationAnchorY);
                if (缓存.可通行(grid, terrain, candidateX, candidateY, domain, viewer, teams))
                {
                    anchored = true;
                    anchorX = candidateX;
                    anchorY = candidateY;
                }
            }
            else
            {
                layout.移动.组件.Set(id, layout.移动.FormationActive, 0);
            }
        }
        // 追击移动目标：目标格每 tick 都在变，但按块量化的锚点只在跨块时变，多个攻击者共享同一张锚点流场。
        if (!anchored
            && layout.移动.ChaseActive.Id >= 0
            && layout.移动.组件.Get(id, layout.移动.ChaseActive) != 0)
        {
            int candidateX = (int)layout.移动.组件.Get(id, layout.移动.ChaseAnchorX);
            int candidateY = (int)layout.移动.组件.Get(id, layout.移动.ChaseAnchorY);
            if (缓存.可通行(grid, terrain, candidateX, candidateY, domain, viewer, teams))
            {
                anchored = true;
                anchorX = candidateX;
                anchorY = candidateY;
            }
        }
        // 目标格不可站立（例如点在被战斗锁定的建筑占地上）时改走向最近的可站立邻格，
        // 否则流场从占地内起算必然不可达，单位会停在建筑几格外永远打不到它。
        int goalX = anchored ? anchorX : targetX;
        int goalY = anchored ? anchorY : targetY;
        if (!缓存.可通行(grid, terrain, goalX, goalY, domain, viewer, teams)
            && !TryFindApproachCell(grid, terrain, goalX, goalY, domain, viewer, teams, 缓存, out goalX, out goalY))
        {
            Stop(layout, id);
            return;
        }
        FlowField? field = 记忆.取(fieldProvider, goalX, goalY, domain, viewer);
        if (field == null || !field.Reachable(cellX, cellY))
        {
            Stop(layout, id);
            return;
        }
        // 编队到达停靠点计数；普通移动到达实际落点（可能被建筑占地改写为邻格）即停。
        int arrivalX = anchored ? targetX : goalX;
        int arrivalY = anchored ? targetY : goalY;
        bool picked;
        int nextX;
        int nextY;
        if (anchored && Chebyshev(cellX, cellY, anchorX, anchorY)
            <= Chebyshev(targetX, targetY, anchorX, anchorY) + 1)
        {
            // 已接近阵型外圈，脱离共享流场，按槽位做局部让位微调。
            picked = ChooseSlotCell(
                id, grid, occupancy, terrain, domain, viewer, teams, cellX, cellY, targetX, targetY, 缓存,
                out nextX, out nextY);
        }
        else
        {
            picked = ChooseNextCell(
                id, grid, occupancy, field, cellX, cellY, terrain, domain, viewer, teams, 缓存,
                out nextX, out nextY);
        }
        if (!picked)
        {
            layout.速度.组件.Set(id, layout.速度.X, 0);
            layout.速度.组件.Set(id, layout.速度.Y, 0);
            return;
        }
        occupancy.Stamp(id, nextX, nextY);
        long centerX = Fixed.Add(Fixed.FromInt(nextX), Fixed.Half);
        long centerY = Fixed.Add(Fixed.FromInt(nextY), Fixed.Half);
        long deltaX = Fixed.Sub(centerX, x);
        long deltaY = Fixed.Sub(centerY, y);
        long stepX;
        long stepY;
        if (deltaX != 0 && deltaY != 0)
        {
            long diagonalSpeed = Fixed.Mul(speed, DiagonalScale);
            stepX = StepAxis(deltaX, diagonalSpeed);
            stepY = StepAxis(deltaY, diagonalSpeed);
        }
        else
        {
            stepX = StepAxis(deltaX, speed);
            stepY = StepAxis(deltaY, speed);
        }
        long newX = Fixed.Add(x, stepX);
        long newY = Fixed.Add(y, stepY);
        layout.速度.组件.Set(id, layout.速度.X, stepX);
        layout.速度.组件.Set(id, layout.速度.Y, stepY);
        layout.位置.组件.Set(id, layout.位置.X, newX);
        layout.位置.组件.Set(id, layout.位置.Y, newY);
        if (nextX == arrivalX && nextY == arrivalY && newX == centerX && newY == centerY)
        {
            Stop(layout, id);
        }
    }

    /// <summary>棋盘距离：编队判断离开共享流场、转入槽位局部微调的阈值。</summary>
    private static int Chebyshev(int x1, int y1, int x2, int y2)
    {
        int dx = x1 > x2 ? x1 - x2 : x2 - x1;
        int dy = y1 > y2 ? y1 - y2 : y2 - y1;
        return dx > dy ? dx : dy;
    }

    /// <summary>
    /// 槽位局部微调：在八邻域里挑一个更靠近槽位、可站立且未被占用的下一格。
    /// 只做短距离让位，不新建流场，保证整队共享锚点流场后仍能各自落到不同槽位。
    /// </summary>
    private static bool ChooseSlotCell(
        long id,
        NavGrid grid,
        OccupancyMap occupancy,
        TerrainGrid? terrain,
        long domain,
        long viewer,
        TeamAlliance? teams,
        int cellX,
        int cellY,
        int slotX,
        int slotY,
        通行性缓存 缓存,
        out int nextX,
        out int nextY)
    {
        nextX = cellX;
        nextY = cellY;
        int bestDistance = Chebyshev(cellX, cellY, slotX, slotY);
        int bestSquared = int.MaxValue;
        bool found = false;
        for (int index = 0; index < Neighbors.GetLength(0); index++)
        {
            int offsetX = Neighbors[index, 0];
            int offsetY = Neighbors[index, 1];
            int candidateX = cellX + offsetX;
            int candidateY = cellY + offsetY;
            if (!缓存.可通行(grid, terrain, candidateX, candidateY, domain, viewer, teams))
            {
                continue;
            }
            if (offsetX != 0 && offsetY != 0
                && (!缓存.可通行(grid, terrain, cellX + offsetX, cellY, domain, viewer, teams)
                    || !缓存.可通行(grid, terrain, cellX, cellY + offsetY, domain, viewer, teams)))
            {
                continue;
            }
            if (terrain != null && !terrain.CanTraverse(cellX, cellY, candidateX, candidateY, domain))
            {
                continue;
            }
            long owner = occupancy.OwnerAt(candidateX, candidateY);
            if (owner != -1 && owner != id)
            {
                continue;
            }
            int distance = Chebyshev(candidateX, candidateY, slotX, slotY);
            int deltaX = candidateX - slotX;
            int deltaY = candidateY - slotY;
            int squared = deltaX * deltaX + deltaY * deltaY;
            if (distance < bestDistance || (distance == bestDistance && squared < bestSquared))
            {
                bestDistance = distance;
                bestSquared = squared;
                nextX = candidateX;
                nextY = candidateY;
                found = true;
            }
        }
        return found;
    }

    /// <summary>
    /// 从不可站立的目标格向外按环找最近的可站立格：用于把「点/锁在建筑占地内」的移动
    /// 变成「走到建筑旁边」。环上偏移按固定顺序扫描，保证确定性。
    /// </summary>
    private static bool TryFindApproachCell(
        NavGrid grid,
        TerrainGrid? terrain,
        int targetX,
        int targetY,
        long domain,
        long viewer,
        TeamAlliance? teams,
        通行性缓存 缓存,
        out int cellX,
        out int cellY)
    {
        for (int radius = 1; radius <= ApproachSearchRadius; radius++)
        {
            for (int offsetY = -radius; offsetY <= radius; offsetY++)
            {
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    if (Math.Max(Math.Abs(offsetX), Math.Abs(offsetY)) != radius)
                    {
                        continue;
                    }
                    int candidateX = targetX + offsetX;
                    int candidateY = targetY + offsetY;
                    if (缓存.可通行(grid, terrain, candidateX, candidateY, domain, viewer, teams))
                    {
                        cellX = candidateX;
                        cellY = candidateY;
                        return true;
                    }
                }
            }
        }
        cellX = targetX;
        cellY = targetY;
        return false;
    }

    /// <summary>按流场方向优先、次优代价排序，挑一个未被静态障碍或其它单位占用的下一格。</summary>
    private static bool ChooseNextCell(
        long id,
        NavGrid grid,
        OccupancyMap occupancy,
        FlowField field,
        int cellX,
        int cellY,
        TerrainGrid? terrain,
        long domain,
        long viewer,
        TeamAlliance? teams,
        通行性缓存 缓存,
        out int nextX,
        out int nextY)
    {
        nextX = cellX;
        nextY = cellY;
        int currentCost = field.CostAt(cellX, cellY);
        if (currentCost <= 0)
        {
            return false;
        }
        GridDirection primary = field.DirectionAt(cellX, cellY);
        int bestCost = int.MaxValue;
        int bestRank = int.MaxValue;
        for (int index = 0; index < Neighbors.GetLength(0); index++)
        {
            int offsetX = Neighbors[index, 0];
            int offsetY = Neighbors[index, 1];
            int candidateX = cellX + offsetX;
            int candidateY = cellY + offsetY;
            if (!缓存.可通行(grid, terrain, candidateX, candidateY, domain, viewer, teams))
            {
                continue;
            }
            if (offsetX != 0 && offsetY != 0
                && (!缓存.可通行(grid, terrain, cellX + offsetX, cellY, domain, viewer, teams)
                    || !缓存.可通行(grid, terrain, cellX, cellY + offsetY, domain, viewer, teams)))
            {
                continue;
            }
            if (terrain != null && !terrain.CanTraverse(cellX, cellY, candidateX, candidateY, domain))
            {
                continue;
            }
            int candidateCost = field.CostAt(candidateX, candidateY);
            if (candidateCost < 0 || candidateCost >= currentCost)
            {
                continue;
            }
            long owner = occupancy.OwnerAt(candidateX, candidateY);
            if (owner != -1 && owner != id)
            {
                continue;
            }
            int rank = offsetX == primary.X && offsetY == primary.Y ? -1 : index;
            if (candidateCost < bestCost || (candidateCost == bestCost && rank < bestRank))
            {
                bestCost = candidateCost;
                bestRank = rank;
                nextX = candidateX;
                nextY = candidateY;
            }
        }
        return bestCost != int.MaxValue;
    }

    private static long StepAxis(long delta, long axisSpeed)
    {
        if (delta == 0)
        {
            return 0;
        }
        if (Fixed.Abs(delta) <= axisSpeed)
        {
            return delta;
        }
        return delta > 0 ? axisSpeed : -axisSpeed;
    }

    private static void SnapToCenter(in MovementLayout layout, long id, int targetX, int targetY)
    {
        layout.位置.组件.Set(id, layout.位置.X, Fixed.Add(Fixed.FromInt(targetX), Fixed.Half));
        layout.位置.组件.Set(id, layout.位置.Y, Fixed.Add(Fixed.FromInt(targetY), Fixed.Half));
    }

    private static void Stop(in MovementLayout layout, long id)
    {
        layout.移动.组件.Set(id, layout.移动.Active, 0);
        layout.速度.组件.Set(id, layout.速度.X, 0);
        layout.速度.组件.Set(id, layout.速度.Y, 0);
    }
}
