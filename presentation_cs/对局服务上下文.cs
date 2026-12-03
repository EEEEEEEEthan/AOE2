namespace AOE2Framework;

/// <summary>
/// 存档/录像/联机三个服务对门面的窄接口：只暴露它们真正需要的对局核心状态与少量回调，
/// 避免服务反向持有整个 <see cref="GameBridge"/> 形成新的上帝对象。
/// 由 <see cref="GameBridge"/> 显式实现，服务按调用逐次注入，不长期持有门面。
/// </summary>
internal interface 对局服务上下文
{
    AoeSim.ILocalSession? 会话 { get; set; }
    AoeSim.MapData? 地图 { get; set; }
    AoeSim.TerrainGrid? 地形 { get; set; }
    AoeSim.NavGrid? 导航网格 { get; set; }
    double 推进累积器 { get; set; }
    long 种子 { get; set; }
    int 玩家数 { get; set; }
    int 电脑难度 { get; set; }
    string 源地图路径 { get; set; }
    string 教程编号 { get; set; }
    bool 处于联机 { get; }
    bool 处于回放 { get; }
    bool 处于教程 { get; }
    void 重置快照缓存();
    void 挂载节点(Godot.Node 节点);
    void 停止回放();
}
