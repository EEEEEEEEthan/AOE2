namespace AoeSim;

public sealed class NavGrid
{
    public const byte CostBlocked = 0xFF;

    public int Width { get; }
    public int Height { get; }
    public byte[] Blocked { get; private set; }
    public byte[] BuildingBlocked { get; private set; }

    /// <summary>建筑占地中可通行的一层：开启的城门写入此层，占地仍算被建筑占用。</summary>
    public byte[] StructurePassable { get; private set; }

    /// <summary>无城门归属格的哨兵值；玩家 id 均 &gt;= 0，故用负值区分普通建筑与城门。</summary>
    public const long 无城门归属 = -2;

    /// <summary>
    /// 城门归属层：城门占格记录其归属玩家 id，普通建筑与空地记为 <see cref="无城门归属"/>。
    /// 通行判定据此区分「敌方永不可过的城门」与「对所有队伍都阻挡的普通建筑」。
    /// </summary>
    public long[] 城门归属 { get; private set; }

    /// <summary>
    /// 资源占格层：树木/金矿/石矿/浆果等仍有存量的陆地资源格写入此层，阻挡通行与建造；
    /// 采空后清除，与地形层、建筑层分离，方便采空解除而不影响其它阻挡。
    /// </summary>
    public byte[] ResourceBlocked { get; private set; }

    public NavGrid(int gridWidth, int gridHeight)
    {
        Width = gridWidth;
        Height = gridHeight;
        Blocked = new byte[Width * Height];
        BuildingBlocked = new byte[Width * Height];
        StructurePassable = new byte[Width * Height];
        城门归属 = new long[Width * Height];
        System.Array.Fill(城门归属, 无城门归属);
        ResourceBlocked = new byte[Width * Height];
    }

    public bool InBounds(int x, int y) => x >= 0 && y >= 0 && x < Width && y < Height;

    public int Index(int x, int y) => y * Width + x;

    public bool IsBlocked(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return true;
        }
        return Blocked[Index(x, y)] == CostBlocked
            || IsStructureBlocked(x, y)
            || IsResourceBlocked(x, y);
    }

    public bool IsTerrainBlocked(int x, int y) =>
        InBounds(x, y) && Blocked[Index(x, y)] == CostBlocked;

    public bool IsResourceBlocked(int x, int y) =>
        InBounds(x, y) && ResourceBlocked[Index(x, y)] == CostBlocked;

    public bool IsBuildingBlocked(int x, int y) =>
        InBounds(x, y) && BuildingBlocked[Index(x, y)] == CostBlocked;

    /// <summary>某格当前是否处于「城门开启」状态（仅供友军通行，敌方仍被拒）。</summary>
    public bool 城门是否开启(int x, int y) =>
        InBounds(x, y) && StructurePassable[Index(x, y)] == CostBlocked;

    /// <summary>某格城门归属玩家 id；非城门格返回 <see cref="无城门归属"/>。</summary>
    public long 城门归属于(int x, int y) =>
        InBounds(x, y) ? 城门归属[Index(x, y)] : 无城门归属;

    /// <summary>是否为「已开启且归属某玩家」的城门格：这类格的通行结果依赖观察者与外交关系。</summary>
    public bool 是否为开启城门格(int x, int y)
    {
        if (!InBounds(x, y))
        {
            return false;
        }
        int index = Index(x, y);
        return BuildingBlocked[index] == CostBlocked
            && StructurePassable[index] == CostBlocked
            && 城门归属[index] >= 0;
    }

    /// <summary>
    /// 从观察玩家视角判断建筑占地是否阻挡通行：普通建筑对所有队伍阻挡；
    /// 可通行建筑（如农田）对所有人放行；城门仅在开启且观察者与门主同队/同盟时放行，
    /// 敌方与中立始终不可通过。
    /// </summary>
    public bool 结构是否阻挡队伍(int x, int y, long 观察者, TeamAlliance? 外交)
    {
        if (!InBounds(x, y))
        {
            return true;
        }
        int index = Index(x, y);
        if (BuildingBlocked[index] != CostBlocked)
        {
            return false;
        }
        if (StructurePassable[index] == CostBlocked)
        {
            long owner = 城门归属[index];
            // 非城门（如农田）的结构可通行对所有人放行。
            if (owner < 0)
            {
                return false;
            }
            if (外交 == null)
            {
                // 无外交上下文时退化为「开启即所有队伍可过」的历史语义。
                return false;
            }
            return !(观察者 == owner || 外交.IsFriendly(观察者, owner));
        }
        // 未开启的城门与普通建筑一律阻挡。
        return true;
    }

    /// <summary>建筑占地是否阻挡通行：占用且未被开启的城门标记为可通行时放行（队伍无关的旧语义）。</summary>
    public bool IsStructureBlocked(int x, int y) =>
        InBounds(x, y)
        && BuildingBlocked[Index(x, y)] == CostBlocked
        && StructurePassable[Index(x, y)] != CostBlocked;

    public void SetBlocked(int x, int y, bool value)
    {
        if (InBounds(x, y))
        {
            Blocked[Index(x, y)] = value ? CostBlocked : (byte)0;
        }
    }

    public void SetBlockedRect(int x, int y, int rectWidth, int rectHeight)
    {
        for (int cellY = y; cellY < y + rectHeight; cellY++)
        {
            for (int cellX = x; cellX < x + rectWidth; cellX++)
            {
                SetBlocked(cellX, cellY, true);
            }
        }
    }

    /// <summary>资源占格层置位：仍存有资源的陆地格子阻挡通行与建造，采空后清除。</summary>
    public void SetResourceBlocked(int x, int y, bool value)
    {
        if (InBounds(x, y))
        {
            ResourceBlocked[Index(x, y)] = value ? CostBlocked : (byte)0;
        }
    }

    public void SetBuildingBlockedRect(int x, int y, int rectWidth, int rectHeight, bool value)
    {
        for (int cellY = y; cellY < y + rectHeight; cellY++)
        {
            for (int cellX = x; cellX < x + rectWidth; cellX++)
            {
                if (InBounds(cellX, cellY))
                {
                    BuildingBlocked[Index(cellX, cellY)] = value ? CostBlocked : (byte)0;
                }
            }
        }
    }

    /// <summary>设置城门归属矩形；传 <see cref="无城门归属"/> 表示清除（转为普通建筑或空地）。</summary>
    public void 设置城门归属矩形(int x, int y, int rectWidth, int rectHeight, long owner)
    {
        for (int cellY = y; cellY < y + rectHeight; cellY++)
        {
            for (int cellX = x; cellX < x + rectWidth; cellX++)
            {
                if (InBounds(cellX, cellY))
                {
                    城门归属[Index(cellX, cellY)] = owner;
                }
            }
        }
    }

    public void SetStructurePassableRect(int x, int y, int rectWidth, int rectHeight, bool value)
    {
        for (int cellY = y; cellY < y + rectHeight; cellY++)
        {
            for (int cellX = x; cellX < x + rectWidth; cellX++)
            {
                if (InBounds(cellX, cellY))
                {
                    StructurePassable[Index(cellX, cellY)] = value ? CostBlocked : (byte)0;
                }
            }
        }
    }

    public void ClearBlocked() => System.Array.Fill(Blocked, (byte)0);

    public void ClearResourceBlocked() => System.Array.Fill(ResourceBlocked, (byte)0);

    /// <summary>
    /// 读档专用：一次性覆盖地形阻塞、建筑占地、城门可通行与资源占格四层。
    /// 地图存档只带地形阻塞，对局存档需要各层全部还原才能复现寻路。
    /// </summary>
    public void LoadLayers(byte[] blocked, byte[] buildingBlocked, byte[] structurePassable)
        => LoadLayers(blocked, buildingBlocked, structurePassable, ResourceBlocked);

    public void LoadLayers(
        byte[] blocked, byte[] buildingBlocked, byte[] structurePassable, byte[] resourceBlocked)
    {
        int cells = Width * Height;
        if (blocked.Length == cells)
        {
            blocked.CopyTo(Blocked, 0);
        }
        if (buildingBlocked.Length == cells)
        {
            buildingBlocked.CopyTo(BuildingBlocked, 0);
        }
        if (structurePassable.Length == cells)
        {
            structurePassable.CopyTo(StructurePassable, 0);
        }
        if (resourceBlocked.Length == cells)
        {
            resourceBlocked.CopyTo(ResourceBlocked, 0);
        }
    }

    public NavGrid Clone()
    {
        var other = new NavGrid(Width, Height);
        other.Blocked = (byte[])Blocked.Clone();
        other.BuildingBlocked = (byte[])BuildingBlocked.Clone();
        other.StructurePassable = (byte[])StructurePassable.Clone();
        other.城门归属 = (long[])城门归属.Clone();
        other.ResourceBlocked = (byte[])ResourceBlocked.Clone();
        return other;
    }
}
