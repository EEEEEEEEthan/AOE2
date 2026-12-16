using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 单 tick 内的通行性记忆：拆成观察者无关层与城门观察者层。
/// 地形/资源/普通建筑阻挡对所有观察者一致，每格只走一次 <see cref="Traversal.CellPassable"/> 并共享；
/// 仅「已开启且归属某玩家的城门格」按观察者与外交关系版本单独缓存，避免多队伍交替查询时整图互相覆盖重算。
/// 标记随 tick 递增失效；建筑落位、城门开合、资源耗尽等 mutation 点显式 <see cref="失效"/> 后立刻生效。
/// 由 <see cref="GameSim"/> 持有一份，供 <see cref="MovementSystem"/> 与 <see cref="FlowField"/> 共用。
/// </summary>
public sealed class 通行性缓存
{
    private bool[] _陆地可通行 = System.Array.Empty<bool>();
    private bool[] _水面可通行 = System.Array.Empty<bool>();
    private int[] _陆地标记 = System.Array.Empty<int>();
    private int[] _水面标记 = System.Array.Empty<int>();
    private int _当前标记;

    // 城门格结果依赖观察者与外交关系版本；仅少量格进入此表，按 (索引, 观察者, 关系版本, 是否水面) 缓存。
    private readonly Dictionary<(int 索引, long 观察者, long 关系版本, bool 水面), bool> _城门可通行 = new();

    /// <summary>累计实际走 <see cref="Traversal.CellPassable"/> 的判定次数，供性能回归断言缓存命中效果。</summary>
    public long 判定次数 { get; private set; }

    /// <summary>推进到新一 tick：旧标记与城门观察者结果全部作废，跨 tick 不复用。</summary>
    public void 开始Tick()
    {
        _城门可通行.Clear();
        _当前标记 += 1;
        if (_当前标记 != int.MaxValue)
        {
            return;
        }
        System.Array.Clear(_陆地标记);
        System.Array.Clear(_水面标记);
        _当前标记 = 1;
    }

    /// <summary>通行性发生 mutation 时立刻失效，保证建筑落位/城门开合后本 tick 剩余计算按新状态。</summary>
    public void 失效() => 开始Tick();

    public bool 可通行(
        NavGrid grid, TerrainGrid? terrain, int x, int y, long domain, long 观察者, TeamAlliance? 外交)
    {
        if (!grid.InBounds(x, y))
        {
            return false;
        }
        int 格数 = grid.Width * grid.Height;
        int 索引 = (y * grid.Width) + x;
        确保容量(格数);
        bool 水面 = domain == MovementDomain.Water;
        int[] 标记 = 水面 ? _水面标记 : _陆地标记;
        bool[] 可通行 = 水面 ? _水面可通行 : _陆地可通行;

        // 只有已开启且归属玩家的城门在带外交上下文时才随观察者变化；其余格共用观察者无关结果。
        if (外交 != null && grid.是否为开启城门格(x, y))
        {
            var 键 = (索引, 观察者, 外交.Version, 水面);
            if (_城门可通行.TryGetValue(键, out bool 城门值))
            {
                return 城门值;
            }
            城门值 = Traversal.CellPassable(grid, terrain, x, y, domain, 观察者, 外交);
            判定次数 += 1;
            _城门可通行[键] = 城门值;
            return 城门值;
        }

        if (标记[索引] == _当前标记)
        {
            return 可通行[索引];
        }
        // 观察者无关判定：外交传 null 走队伍无关结构层，对非开启归属城门格与带观察者结果完全等价。
        bool 值 = Traversal.CellPassable(grid, terrain, x, y, domain, -1, null);
        判定次数 += 1;
        标记[索引] = _当前标记;
        可通行[索引] = 值;
        return 值;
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
        // 新数组标记为 0，token 必须避开 0，否则首查会误命中「未计算」的默认假值。
        _当前标记 = 1;
        _城门可通行.Clear();
    }
}
