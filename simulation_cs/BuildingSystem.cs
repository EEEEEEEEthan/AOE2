using System.Collections.Generic;

namespace AoeSim;

/// <summary>
/// 建筑一期：放置校验、多格占地写入寻路层、村民施工推进、摧毁转废墟并释放占地。
/// 训练/人口/科技/驻军/视野只预留组件与指令接口，由后续任务各自实现。
/// </summary>
public static partial class BuildingSystem
{
    /// <summary>组合共享组件列组，只声明本系统用到的子集。</summary>
    private readonly struct BuildingLayout
    {
        public readonly 建筑列 建筑;
        public readonly 战斗列 战斗;
        public readonly 施工列 施工;
        public readonly 投放点列 投放点;
        public readonly 占地列 占地;
        public readonly 驻军列 驻军;
        public readonly 采集列 采集;
        public readonly 生命列 生命;
        public readonly 移动列 移动;
        public readonly 位置列 位置;
        public readonly 生产列 生产;
        public readonly 修理列 修理;
        public readonly 资源节点列 资源节点;
        public readonly 阵营列 阵营;
        public readonly 速度列 速度;
        public readonly 奇观列 奇观;

        public BuildingLayout(SimWorld world)
        {
            建筑 = new 建筑列(world);
            战斗 = new 战斗列(world);
            施工 = new 施工列(world);
            投放点 = new 投放点列(world);
            占地 = new 占地列(world);
            驻军 = new 驻军列(world);
            采集 = new 采集列(world);
            生命 = new 生命列(world);
            移动 = new 移动列(world);
            位置 = new 位置列(world);
            生产 = new 生产列(world);
            修理 = new 修理列(world);
            资源节点 = new 资源节点列(world);
            阵营 = new 阵营列(world);
            速度 = new 速度列(world);
            奇观 = new 奇观列(world);
        }
    }

    public const long StateFoundation = 0;
    public const long StateComplete = 1;
    public const long StateRuins = 2;

    public const long ConstructActive = 0;
    public const long ConstructDone = 1;

    /// <summary>城门状态：关闭阻挡通行、开启放行、锁定为关闭的强化语义，均纳入快照与校验和。</summary>
    public const long GateClosed = 0;
    public const long GateOpen = 1;
    public const long GateLocked = 2;

}
