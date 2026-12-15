using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed class SimWorld
{
    public const long FnvOffset = 0x811C_9DC5L;
    public const long FnvPrime = 0x0100_0193L;
    public const long Mask32 = 0xFFFF_FFFFL;

    public long Tick { get; set; }
    public long NextEntity { get; set; }
    public SimRng Rng { get; }

    /// <summary>
    /// 玩家到队伍的映射，由 <see cref="GameSim"/> 构造时注入。系统通过它把实体上的玩家 id
    /// 换算成队伍，实现同队不敌对、共享视野与按队伍判负；默认身份映射，不改变旧行为。
    /// </summary>
    public TeamAlliance Teams { get; set; } = new(1);

    /// <summary>
    /// 本局选定的人口上限档位，新建人口账本时写入其 CapMax；之后房屋与城镇中心仍在其上累加，
    /// 但不会突破该值。缺省为标准档位，未配置对局时行为与旧版一致。
    /// </summary>
    public long PopulationCapMax { get; set; } = PopulationSystem.DefaultCapMax;

    private readonly List<bool> _alive = new();
    private readonly List<ComponentStore> _stores = new();
    private readonly Dictionary<string, int> _storeIds = new(StringComparer.Ordinal);
    private readonly NameIdCache _storeCache = new(256);
    private List<string>? _sortedComponentNames;
    private int[] _sortedComponentIds = Array.Empty<int>();
    private long[] _aliveCache = Array.Empty<long>();
    private int _aliveCacheCount;
    private bool _cacheDirty = true;
    internal long 实体全量遍历次数 { get; private set; }
    private readonly Dictionary<string, Dictionary<long, long>> _playerEntities = new(StringComparer.Ordinal);
    private readonly Dictionary<long, (string Component, long Team)> _playerEntityOwner = new();
    private ComponentStore? _positionStore;
    private ComponentStore? _footprintStore;
    private ComponentStore? 队伍组件存储;
    private ComponentStore? 战斗组件存储;
    private ComponentStore? 建筑组件存储;
    private ComponentStore? 僧侣组件存储;
    private int _reservedEntityCapacity;

    /// <summary>
    /// 位置或 footprint 变化的实体会同时记入占位层与空间哈希各自的脏集合：两者在不同的时点同步
    /// （占位层在移动结算前、空间哈希在移动结算后），各自处理完再清空，避免一方的清除让另一方漏掉变更。
    /// 静止实体不会进入集合，因此不产生每 tick 的全量重建开销。
    /// </summary>
    private readonly 脏集合 _occupancyDirty = new();
    private readonly 脏集合 _spatialDirty = new();

    /// <summary>
    /// 视野待重算实体：位置、footprint、队伍、兵种、建筑类型、僧侣中任一变化即记入。
    /// 与占位/空间哈希脏集不同，它只在视野系统执行时消费，因此不受移动同步的清除影响；
    /// 静止实体不入集，静止 tick 视野处理量为 0。
    /// </summary>
    private readonly 脏集合 视野脏集 = new();

    /// <summary>
    /// 实体 id 脏集合：用按 id 下标标记的位数组取代哈希集合，产出升序快照时顺序扫描即可，
    /// 省掉每 tick 两次「CopyTo + Array.Sort」；实体 id 密集，扫描代价与存活实体数同阶。
    /// </summary>
    private sealed class 脏集合
    {
        private bool[] _标记 = Array.Empty<bool>();
        private long[] _快照 = Array.Empty<long>();
        private int _计数;

        public int Count => _计数;

        public void Add(long id)
        {
            int 索引 = (int)id;
            if (索引 < 0)
            {
                return;
            }
            确保容量(索引 + 1);
            if (_标记[索引])
            {
                return;
            }
            _标记[索引] = true;
            _计数 += 1;
        }

        /// <summary>按 id 升序填出快照并清空标记；返回常驻缓冲前缀，仅在下次快照前有效。</summary>
        public ReadOnlySpan<long> 排序快照()
        {
            int 数量 = _计数;
            if (数量 == 0)
            {
                return ReadOnlySpan<long>.Empty;
            }
            if (_快照.Length < 数量)
            {
                _快照 = new long[数量 < 64 ? 64 : 数量];
            }
            int 写出 = 0;
            for (int 索引 = 0; 索引 < _标记.Length; 索引++)
            {
                if (!_标记[索引])
                {
                    continue;
                }
                _标记[索引] = false;
                _快照[写出] = 索引;
                写出 += 1;
            }
            _计数 = 0;
            return _快照.AsSpan(0, 写出);
        }

        private void 确保容量(int 需求)
        {
            if (_标记.Length >= 需求)
            {
                return;
            }
            int 容量 = _标记.Length == 0 ? 64 : _标记.Length;
            while (容量 < 需求)
            {
                容量 *= 2;
            }
            // 扩容时保留已标记的实体：新增高 id 不能把本轮已入集的下标标记抹掉。
            bool[] 新标记 = new bool[容量];
            Array.Copy(_标记, 新标记, _标记.Length);
            _标记 = 新标记;
        }
    }

    public SimWorld(long seed = 1)
    {
        Rng = new SimRng(seed);
    }

    /// <summary>
    /// 批量生成实体前一次性预留存活标记与各组件列容量，避免逐实体精确扩容触发整列反复拷贝。
    /// 预留到的槽位全部为未存活/零值，不改变实体计数与校验和；之后新建的组件也会沿用该预留下限。
    /// </summary>
    public void ReserveEntityCapacity(long capacity)
    {
        if (capacity <= 0)
        {
            return;
        }
        int target = capacity > int.MaxValue ? int.MaxValue : (int)capacity;
        _reservedEntityCapacity = Math.Max(_reservedEntityCapacity, target);
        while (_alive.Count < target)
        {
            _alive.Add(false);
        }
        for (int index = 0; index < _stores.Count; index++)
        {
            _stores[index].Reserve(target);
        }
    }

    public long Spawn()
    {
        long id = NextEntity;
        NextEntity += 1;
        while (_alive.Count <= id)
        {
            _alive.Add(false);
        }
        _alive[(int)id] = true;
        _cacheDirty = true;
        return id;
    }

    /// <summary>
    /// 读档专用：把指定 id 直接标记为存活，不递增 <see cref="NextEntity"/>，
    /// 保证恢复后实体 id 分配与原局一致。只应由存档恢复路径调用。
    /// </summary>
    public void RestoreAlive(long id)
    {
        if (id < 0)
        {
            return;
        }
        while (_alive.Count <= id)
        {
            _alive.Add(false);
        }
        _alive[(int)id] = true;
        _cacheDirty = true;
    }

    public void Despawn(long id)
    {
        if (!IsAlive(id))
        {
            return;
        }
        _alive[(int)id] = false;
        _cacheDirty = true;
        _occupancyDirty.Add(id);
        _spatialDirty.Add(id);
        视野脏集.Add(id);
        for (int index = 0; index < _stores.Count; index++)
        {
            _stores[index].Remove(id);
        }
        ForgetPlayerEntity(id);
    }

    /// <summary>
    /// 登记「每玩家一个实体」的派生索引（人口账本、玩家进度等）。索引不进组件存储，
    /// 也不参与校验和，只把按玩家查找从全表扫描降到 O(1)。
    /// </summary>
    public void RegisterPlayerEntity(string component, long team, long id)
    {
        if (!_playerEntities.TryGetValue(component, out Dictionary<long, long>? byTeam))
        {
            byTeam = new Dictionary<long, long>();
            _playerEntities.Add(component, byTeam);
        }
        byTeam[team] = id;
        _playerEntityOwner[id] = (component, team);
    }

    public bool TryGetPlayerEntity(string component, long team, out long id)
    {
        if (_playerEntities.TryGetValue(component, out Dictionary<long, long>? byTeam))
        {
            return byTeam.TryGetValue(team, out id);
        }
        id = -1;
        return false;
    }

    private void ForgetPlayerEntity(long id)
    {
        if (!_playerEntityOwner.TryGetValue(id, out (string Component, long Team) owner))
        {
            return;
        }
        _playerEntityOwner.Remove(id);
        if (_playerEntities.TryGetValue(owner.Component, out Dictionary<long, long>? byTeam)
            && byTeam.TryGetValue(owner.Team, out long registered)
            && registered == id)
        {
            byTeam.Remove(owner.Team);
        }
    }

    public bool IsAlive(long id) => id >= 0 && id < _alive.Count && _alive[(int)id];

    public System.ReadOnlySpan<long> Entities()
    {
        实体全量遍历次数 += 1;
        if (_cacheDirty)
        {
            if (_aliveCache.Length < _alive.Count)
            {
                int 容量 = _aliveCache.Length == 0 ? 64 : _aliveCache.Length;
                while (容量 < _alive.Count)
                {
                    容量 *= 2;
                }
                _aliveCache = new long[容量];
            }
            int 写出 = 0;
            for (int id = 0; id < _alive.Count; id++)
            {
                if (_alive[id])
                {
                    _aliveCache[写出] = id;
                    写出 += 1;
                }
            }
            _aliveCacheCount = 写出;
            _cacheDirty = false;
        }
        return _aliveCache.AsSpan(0, _aliveCacheCount);
    }

    public ComponentStore Store(string name)
    {
        int componentId = ComponentId(name, create: true);
        return _stores[componentId];
    }

    public ComponentStore Store(int componentId) => _stores[componentId];

    /// <summary>
    /// 解析组件名到可复用的整型句柄。系统入口解析一次，循环内统一走 <see cref="ComponentAccess"/>，
    /// 组件名到 id 的查找不再进入每实体的内层循环。
    /// </summary>
    public ComponentAccess Access(string component)
    {
        int componentId = ComponentId(component, create: true);
        return new ComponentAccess(this, componentId, _stores[componentId]);
    }

    public ComponentAccess Access(int componentId) => new(this, componentId, _stores[componentId]);

    public int ComponentId(string component) => ComponentId(component, create: false);

    public int ComponentId(string component, bool create)
    {
        if (_storeCache.TryGet(component, out int cached))
        {
            return cached;
        }
        if (_storeIds.TryGetValue(component, out int componentId))
        {
            _storeCache.Set(component, componentId);
            return componentId;
        }
        if (!create)
        {
            return -1;
        }
        componentId = _stores.Count;
        var store = new ComponentStore();
        _stores.Add(store);
        if (_reservedEntityCapacity > 0)
        {
            store.Reserve(_reservedEntityCapacity);
        }
        _storeIds.Add(component, componentId);
        _storeCache.Set(component, componentId);
        _sortedComponentNames = null;
        if (component == SimComponents.Position)
        {
            _positionStore = store;
        }
        else if (component == SimComponents.Footprint)
        {
            _footprintStore = store;
        }
        else if (component == SimComponents.Team)
        {
            队伍组件存储 = store;
        }
        else if (component == SimComponents.Combat)
        {
            战斗组件存储 = store;
        }
        else if (component == SimComponents.Building)
        {
            建筑组件存储 = store;
        }
        else if (component == SimComponents.Monk)
        {
            僧侣组件存储 = store;
        }
        return componentId;
    }

    public void Attach(long id, string component) => Attach(id, ComponentId(component, create: true));

    public void Attach(long id, int componentId)
    {
        ComponentStore store = _stores[componentId];
        store.Add(id);
        MarkSpatialStructuresDirty(id, store);
    }

    public void Detach(long id, string component) => Detach(id, ComponentId(component, create: true));

    public void Detach(long id, int componentId)
    {
        ComponentStore store = _stores[componentId];
        store.Remove(id);
        MarkSpatialStructuresDirty(id, store);
    }

    public void SetValue(long id, string component, string column, long value)
    {
        ComponentStore store = Store(component);
        store.SetValue(id, column, value);
        MarkSpatialStructuresDirty(id, store);
    }

    public void SetValue(long id, int componentId, int columnId, long value)
    {
        ComponentStore store = Store(componentId);
        store.SetValue(id, columnId, value);
        MarkSpatialStructuresDirty(id, store);
    }

    /// <summary>
    /// 按惰性列句柄写入：列尚未创建时在首次写入时创建，与字符串键 <see cref="SetValue(long,string,string,long)"/>
    /// 的创建时机一致，避免入口预解析句柄而提前建出空列、改变校验和的列集合。
    /// </summary>
    public void SetValue(long id, int componentId, ColumnSlot column, long value)
    {
        ComponentStore store = Store(componentId);
        int columnId = column.Id >= 0 ? column.Id : store.CreateColumn(column.Name);
        store.SetValue(id, columnId, value);
        MarkSpatialStructuresDirty(id, store);
    }

    private void MarkSpatialStructuresDirty(long id, ComponentStore store)
    {
        if (ReferenceEquals(store, _positionStore) || ReferenceEquals(store, _footprintStore))
        {
            _occupancyDirty.Add(id);
            _spatialDirty.Add(id);
        }
        if (ReferenceEquals(store, _positionStore) || ReferenceEquals(store, _footprintStore)
            || ReferenceEquals(store, 队伍组件存储) || ReferenceEquals(store, 战斗组件存储)
            || ReferenceEquals(store, 建筑组件存储) || ReferenceEquals(store, 僧侣组件存储))
        {
            视野脏集.Add(id);
        }
    }

    /// <summary>
    /// 占位层待同步实体，升序保证增量落章顺序与全量重建一致。返回的是常驻缓冲的有效前缀，
    /// 仅在下次同步前有效且不得持有，避免每 tick 新建数组。
    /// </summary>
    public ReadOnlySpan<long> OccupancyDirtySorted()
    {
        return _occupancyDirty.排序快照();
    }

    /// <summary>空间哈希待同步实体，升序保证确定性。返回常驻缓冲前缀，语义同上。</summary>
    public ReadOnlySpan<long> SpatialDirtySorted()
    {
        return _spatialDirty.排序快照();
    }

    /// <summary>视野待重算实体，升序保证增量落章顺序与全量重建一致。返回常驻缓冲前缀，语义同上。</summary>
    public ReadOnlySpan<long> 视野待重算排序快照()
    {
        return 视野脏集.排序快照();
    }

    public long GetValue(long id, string component, string column) =>
        Store(component).GetValue(id, column);

    public long GetValue(long id, int componentId, int columnId) =>
        Store(componentId).GetValue(id, columnId);

    public bool HasComponent(long id, string component)
    {
        int componentId = ComponentId(component, create: false);
        return componentId >= 0 && _stores[componentId].Has(id);
    }

    public bool HasComponent(long id, int componentId) =>
        componentId >= 0 && _stores[componentId].Has(id);

    public List<string> ComponentNamesSorted()
    {
        if (_sortedComponentNames == null)
        {
            var names = new List<string>(_storeIds.Keys);
            names.Sort(StringComparer.Ordinal);
            _sortedComponentNames = names;
            _sortedComponentIds = new int[names.Count];
            for (int index = 0; index < names.Count; index++)
            {
                _sortedComponentIds[index] = _storeIds[names[index]];
            }
        }
        return _sortedComponentNames;
    }

    public long Checksum()
    {
        long hash = FnvOffset;
        hash = HashInt(hash, Tick);
        hash = HashInt(hash, NextEntity);
        hash = HashInt(hash, Rng.State);
        List<string> componentNames = ComponentNamesSorted();
        foreach (long id in Entities())
        {
            hash = HashInt(hash, id);
            for (int componentIndex = 0; componentIndex < componentNames.Count; componentIndex++)
            {
                ComponentStore store = _stores[_sortedComponentIds[componentIndex]];
                if (!store.Has(id))
                {
                    continue;
                }
                hash = HashText(hash, componentNames[componentIndex]);
                hash = store.HashEntity(hash, id);
            }
        }
        return hash;
    }

    public static long HashText(long hash, string text)
    {
        foreach (char character in text)
        {
            hash = (hash ^ character) & Mask32;
            hash = (hash * FnvPrime) & Mask32;
        }
        return hash;
    }

    public static long HashInt(long hash, long value)
    {
        long bytes = value & Mask32;
        for (int shift = 0; shift < 64; shift += 8)
        {
            hash = (hash ^ ((bytes >> shift) & 0xFF)) & Mask32;
            hash = (hash * FnvPrime) & Mask32;
        }
        return hash;
    }
}

/// <summary>
/// 已解析的组件句柄：持有存储引用与整型组件 id，列 id 在系统入口一次性解析。
/// 循环内只做整型访问，不再触发组件名/列名的字符串查找。
/// </summary>
public readonly struct ComponentAccess
{
    private readonly SimWorld _world;

    internal ComponentAccess(SimWorld world, int componentId, ComponentStore store)
    {
        _world = world;
        ComponentId = componentId;
        Store = store;
    }

    public int ComponentId { get; }

    public ComponentStore Store { get; }

    /// <summary>解析列 id；列尚未创建时返回 -1，读取按 0 处理，保持旧语义。</summary>
    public int Column(string column) => Store.ColumnId(column);

    /// <summary>解析列 id，缺失时创建空列；供系统入口为将要写入的列建立句柄。</summary>
    public int ColumnForWrite(string column) => Store.CreateColumn(column);

    /// <summary>
    /// 解析惰性列句柄：读时列缺失返回 -1（读 0），写时首次写入才创建列，
    /// 与字符串键访问的建列时机保持一致，不改变校验和覆盖的列集合。
    /// </summary>
    public ColumnSlot Slot(string column) => new(Store.ColumnId(column), column);

    public long Get(long id, int columnId) => columnId < 0 ? 0 : Store.GetValue(id, columnId);

    public long Get(long id, ColumnSlot column)
    {
        int columnId = column.Id >= 0 ? column.Id : Store.ColumnId(column.Name);
        return columnId < 0 ? 0 : Store.GetValue(id, columnId);
    }

    public void Set(long id, int columnId, long value)
    {
        if (columnId < 0)
        {
            System.Diagnostics.Debug.Fail("ComponentAccess.Set 收到未创建的列 id，写入已忽略；请改用 ColumnForWrite 获取写列句柄。");
            return;
        }
        _world.SetValue(id, ComponentId, columnId, value);
    }

    public void Set(long id, ColumnSlot column, long value) => _world.SetValue(id, ComponentId, column, value);

    public bool Has(long id) => Store.Has(id);

    public void Attach(long id) => _world.Attach(id, ComponentId);

    public void Detach(long id) => _world.Detach(id, ComponentId);
}

/// <summary>
/// 列的惰性句柄：携带已解析的列 id 与列名。读时 id 为 -1 表示列尚未创建（读 0）；
/// 写时 id 为 -1 则由首次写入按名创建，保证建列时机与字符串键访问一致。
/// </summary>
public readonly struct ColumnSlot
{
    internal ColumnSlot(int id, string name)
    {
        Id = id;
        Name = name;
    }

    public int Id { get; }

    public string Name { get; }
}
