using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace AoeSim;

/// <summary>字符串名到整数 id 的单槽直查缓存。命中依赖引用相等，未命中回落到字典。</summary>
internal sealed class NameIdCache
{
    private readonly int _mask;
    private readonly string?[] _keys;
    private readonly int[] _ids;

    public NameIdCache(int capacity)
    {
        _mask = capacity - 1;
        _keys = new string?[capacity];
        _ids = new int[capacity];
    }

    public bool TryGet(string name, out int id)
    {
        int slot = RuntimeHelpers.GetHashCode(name) & _mask;
        if (ReferenceEquals(_keys[slot], name))
        {
            id = _ids[slot];
            return true;
        }
        id = -1;
        return false;
    }

    public void Set(string name, int id)
    {
        int slot = RuntimeHelpers.GetHashCode(name) & _mask;
        _keys[slot] = name;
        _ids[slot] = id;
    }
}

public sealed class ComponentStore
{
    /// <summary>扩容时按该块大小对齐，避免逐实体精确扩容。</summary>
    private const int 容量增长对齐 = 64;

    private readonly List<long[]> _columns = new();
    private readonly Dictionary<string, int> _columnIds = new(StringComparer.Ordinal);
    private readonly NameIdCache _columnCache = new(256);
    private List<bool> _active = new();
    private List<string>? _sortedColumnNames;
    private int[] _sortedColumnIds = Array.Empty<int>();
    private long[] _activeIdsBuffer = Array.Empty<long>();
    private int _activeIdsCount;
    private bool _activeIdsDirty = true;

    public int Count { get; private set; }

    public bool Has(long id) => id >= 0 && id < _active.Count && _active[(int)id];

    /// <summary>
    /// 该组件当前挂载的实体 id 升序快照。Add/Remove 置脏，下次访问重建一次；
    /// 系统遍历候选实体用它代替「全实体扫描 + Has(id)」。脏后重建复用常驻缓冲，
    /// 把每 tick 的 <c>new List</c> + <c>ToArray</c> 分配压掉，只在容量不足时扩容。
    /// </summary>
    public ReadOnlySpan<long> ActiveIds()
    {
        if (_activeIdsDirty)
        {
            EnsureActiveIdsCapacity(Count);
            int write = 0;
            for (int id = 0; id < _active.Count; id++)
            {
                if (_active[id])
                {
                    _activeIdsBuffer[write] = id;
                    write += 1;
                }
            }
            _activeIdsCount = write;
            _activeIdsDirty = false;
        }
        return _activeIdsBuffer.AsSpan(0, _activeIdsCount);
    }

    private void EnsureActiveIdsCapacity(int capacity)
    {
        if (_activeIdsBuffer.Length >= capacity)
        {
            return;
        }
        int next = _activeIdsBuffer.Length == 0 ? 64 : _activeIdsBuffer.Length;
        while (next < capacity)
        {
            next *= 2;
        }
        _activeIdsBuffer = new long[next];
    }

    public void Add(long id)
    {
        EnsureCapacity(id);
        if (id < 0)
        {
            return;
        }
        if (!_active[(int)id])
        {
            _active[(int)id] = true;
            Count += 1;
            _activeIdsDirty = true;
        }
    }

    public void Remove(long id)
    {
        if (Has(id))
        {
            _active[(int)id] = false;
            Count -= 1;
            _activeIdsDirty = true;
        }
    }

    public void SetValue(long id, string column, long value) =>
        SetValue(id, ColumnId(column, create: true), value);

    public void SetValue(long id, int columnId, long value)
    {
        EnsureCapacity(id);
        if (id < 0)
        {
            return;
        }
        long[] values = _columns[columnId];
        if (values.Length <= id)
        {
            Array.Resize(ref values, 下一档容量(values.Length, (int)id + 1));
            _columns[columnId] = values;
        }
        values[(int)id] = value;
    }

    public long GetValue(long id, string column)
    {
        int columnId = ColumnId(column, create: false);
        return columnId < 0 ? 0 : GetValue(id, columnId);
    }

    public long GetValue(long id, int columnId)
    {
        long[] values = _columns[columnId];
        if (id < 0 || id >= values.Length)
        {
            return 0;
        }
        return values[(int)id];
    }

    public int ColumnId(string column) => ColumnId(column, create: false);

    /// <summary>解析列 id，缺失时创建空列；用于系统入口为将要写入的列建立句柄。</summary>
    public int CreateColumn(string column) => ColumnId(column, create: true);

    public List<string> ColumnsSorted()
    {
        EnsureSortedColumns();
        return _sortedColumnNames!;
    }

    public long[] ColumnValues(string column)
    {
        int columnId = ColumnId(column, create: false);
        return columnId < 0 ? Array.Empty<long>() : _columns[columnId];
    }

    /// <summary>按缓存好的列排序把单个实体的全部列值混入校验和，循环内不做查找与分配。</summary>
    public long HashEntity(long hash, long id)
    {
        EnsureSortedColumns();
        for (int index = 0; index < _sortedColumnNames!.Count; index++)
        {
            hash = SimWorld.HashText(hash, _sortedColumnNames[index]);
            hash = SimWorld.HashInt(hash, GetValue(id, _sortedColumnIds[index]));
        }
        return hash;
    }

    private int ColumnId(string column, bool create)
    {
        if (_columnCache.TryGet(column, out int cached))
        {
            return cached;
        }
        if (_columnIds.TryGetValue(column, out int columnId))
        {
            _columnCache.Set(column, columnId);
            return columnId;
        }
        if (!create)
        {
#if DEBUG
            if (!SimComponents.KnownNames.Contains(column))
            {
                throw new InvalidOperationException($"读取了未定义的列名 '{column}'。");
            }
#endif
            return -1;
        }
        columnId = _columns.Count;
        _columns.Add(Array.Empty<long>());
        _columnIds.Add(column, columnId);
        _columnCache.Set(column, columnId);
        _sortedColumnNames = null;
        return columnId;
    }

    private void EnsureSortedColumns()
    {
        if (_sortedColumnNames != null)
        {
            return;
        }
        var names = new List<string>(_columnIds.Keys);
        names.Sort(StringComparer.Ordinal);
        _sortedColumnNames = names;
        _sortedColumnIds = new int[names.Count];
        for (int index = 0; index < names.Count; index++)
        {
            _sortedColumnIds[index] = _columnIds[names[index]];
        }
    }

    /// <summary>
    /// 把容量预留到至少指定实体数。批量生成前调用一次，避免逐实体精确扩容导致整列反复拷贝；
    /// 只影响缓冲区大小，不改变存活标记、实体计数与校验和。
    /// </summary>
    public void Reserve(int capacity)
    {
        if (capacity <= 0)
        {
            return;
        }
        EnsureCapacity(capacity - 1);
    }

    private void EnsureCapacity(long id)
    {
        if (id < 0)
        {
            return;
        }
        if (id > int.MaxValue - 1)
        {
            throw new InvalidOperationException($"实体 id {id} 超过数组可寻址上限。");
        }
        int needed = (int)id + 1;
        if (_active.Count >= needed)
        {
            return;
        }
        int newCount = 下一档容量(_active.Count, needed);
        while (_active.Count < newCount)
        {
            _active.Add(false);
        }
        for (int index = 0; index < _columns.Count; index++)
        {
            long[] values = _columns[index];
            if (values.Length < newCount)
            {
                Array.Resize(ref values, newCount);
                _columns[index] = values;
            }
        }
    }

    /// <summary>
    /// 按块对齐并倍增出不小于需求量的新容量：空列先抬到对齐下限，之后每次翻倍，
    /// 把「每新增一个实体就全列精确扩 1」的平方级累计拷贝降为摊还线性。
    /// </summary>
    private static int 下一档容量(int 当前容量, int 需求量)
    {
        int 容量 = 当前容量 > 容量增长对齐 ? 当前容量 : 容量增长对齐;
        while (容量 < 需求量)
        {
            容量 = 容量 > int.MaxValue / 2 ? int.MaxValue : 容量 * 2;
        }
        return 容量;
    }
}
