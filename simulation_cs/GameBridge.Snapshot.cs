using Godot;

namespace AOE2Framework;

/// <summary>快照投影职责：把客户端最新快照投影成逐实体字典或按列打包的批量快照。</summary>
public partial class GameBridge
{
    public Godot.Collections.Array<Godot.Collections.Dictionary> Snapshot() =>
        _snapshotProjector.Project(ClientState?.Latest);

    private void ResetBatchCache() => _snapshotProjector.Reset();

    /// <summary>
    /// 批量快照：按列打包实体，前端按下标读取，避免每实体一个 Dictionary。
    /// 同一 tick 复用上次结果，模拟未推进时不重复封装。
    /// </summary>
    public Godot.Collections.Dictionary SnapshotBatch() =>
        _snapshotProjector.ProjectBatch(ClientState?.Latest);

    /// <summary>快照列缓冲累计重建次数，供测试断言连续快照不再按实体数重复分配。</summary>
    public long 快照缓冲分配次数 => _snapshotProjector.分配次数;

    /// <summary>累计被转换成 Godot Packed 数组的列数，供基准测算每 tick 的原生分配。</summary>
    public long 快照列转换次数 => _snapshotProjector.列转换次数;

    /// <summary>累计生成的快照帧数，用于换算每 tick 平均转换列数。</summary>
    public long 快照帧数 => _snapshotProjector.快照次数;

    /// <summary>累计托管堆分配字节数，供测试确认单次快照不再为全部实体分配托管数组。</summary>
    public long 托管累计分配字节 => System.GC.GetTotalAllocatedBytes(false);
}
