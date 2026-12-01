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
}
