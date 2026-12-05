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

    /// <summary>建筑占地是否阻挡通行：占用且未被开启的城门标记为可通行时放行。</summary>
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
        other.ResourceBlocked = (byte[])ResourceBlocked.Clone();
        return other;
    }
}
