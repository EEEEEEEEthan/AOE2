using System;
using System.Collections.Generic;

namespace AoeSim;

public sealed partial class ComputerPlayer
{
    internal readonly struct 建筑占地记录
    {
        public readonly long 编号;
        public readonly int 格X;
        public readonly int 格Y;
        public readonly long 建筑类型;

        public 建筑占地记录(long 编号, int 格X, int 格Y, long 建筑类型)
        {
            this.编号 = 编号;
            this.格X = 格X;
            this.格Y = 格Y;
            this.建筑类型 = 建筑类型;
        }
    }

    internal readonly struct 位置占用记录
    {
        public readonly long 编号;
        public readonly int 格X;
        public readonly int 格Y;

        public 位置占用记录(long 编号, int 格X, int 格Y)
        {
            this.编号 = 编号;
            this.格X = 格X;
            this.格Y = 格Y;
        }
    }

    internal readonly struct 资源节点记录
    {
        public readonly long 编号;
        public readonly int 格X;
        public readonly int 格Y;
        public readonly long 节点类型;
        public readonly bool 在水域;

        public 资源节点记录(long 编号, int 格X, int 格Y, long 节点类型, bool 在水域)
        {
            this.编号 = 编号;
            this.格X = 格X;
            this.格Y = 格Y;
            this.节点类型 = 节点类型;
            this.在水域 = 在水域;
        }
    }

    internal readonly struct 圣物记录
    {
        public readonly long 编号;
        public readonly int 格X;
        public readonly int 格Y;

        public 圣物记录(long 编号, int 格X, int 格Y)
        {
            this.编号 = 编号;
            this.格X = 格X;
            this.格Y = 格Y;
        }
    }

    internal readonly struct 受伤单位记录
    {
        public readonly long 编号;
        public readonly long 归属;
        public readonly int 格X;
        public readonly int 格Y;

        public 受伤单位记录(long 编号, long 归属, int 格X, int 格Y)
        {
            this.编号 = 编号;
            this.归属 = 归属;
            this.格X = 格X;
            this.格Y = 格Y;
        }
    }

    internal readonly struct 敌方候选记录
    {
        public readonly long 编号;
        public readonly long 归属;
        public readonly int 格X;
        public readonly int 格Y;
        public readonly bool 是建筑;
        public readonly bool 是战斗单位;

        public 敌方候选记录(long 编号, long 归属, int 格X, int 格Y, bool 是建筑, bool 是战斗单位)
        {
            this.编号 = 编号;
            this.归属 = 归属;
            this.格X = 格X;
            this.格Y = 格Y;
            this.是建筑 = 是建筑;
            this.是战斗单位 = 是战斗单位;
        }
    }

    internal readonly struct 施工记录
    {
        public readonly long 编号;
        public readonly long 施工目标;

        public 施工记录(long 编号, long 施工目标)
        {
            this.编号 = 编号;
            this.施工目标 = 施工目标;
        }
    }

    /// <summary>
    /// 回合边界共享世界索引：同一回合内所有 AI 只遍历一次世界，按队伍派生只读扫描视图，
    /// 并复用全局分类列表；容器常驻、每回合原地重建，不跨回合缓存过期状态。
    /// </summary>
    internal sealed class 回合世界索引
    {
        private readonly GameSim _模拟;
        private readonly Dictionary<long, 世界扫描> _按队伍 = new();
        private long _构建回合 = long.MinValue;
        private int _水域食物节点数;
        private 位置列 _位置;
        private 阵营列 _阵营;
        private 生命列 _生命;
        private 战斗列 _战斗;
        private 资源节点列 _资源节点;
        private 采集列 _采集;
        private 施工列 _施工;
        private 建筑列 _建筑;
        private 僧侣列 _僧侣;
        private 圣物列 _圣物;
        private 贸易列 _贸易;
        private 运输列 _运输;
        private 国王列 _国王;
        private 领域列 _领域;
        private bool _有位置组件;
        private bool _有队伍组件;
        private bool _有生命组件;
        private bool _有战斗组件;
        private bool _有资源节点组件;
        private bool _有采集组件;
        private bool _有施工组件;
        private bool _有建筑组件;
        private bool _有僧侣组件;
        private bool _有圣物组件;
        private bool _有贸易组件;
        private bool _有运输组件;
        private bool _有国王组件;
        private bool _有领域组件;

        internal readonly List<建筑占地记录> 建筑占地列表 = new();
        internal readonly List<位置占用记录> 位置占用列表 = new();
        internal readonly List<资源节点记录> 资源节点列表 = new();
        internal readonly List<圣物记录> 空闲圣物列表 = new();
        internal readonly List<受伤单位记录> 受伤单位列表 = new();
        internal readonly List<敌方候选记录> 敌方候选列表 = new();
        internal readonly List<施工记录> 施工记录列表 = new();

        public 回合世界索引(GameSim 模拟)
        {
            _模拟 = 模拟;
        }

        /// <summary>读档等世界状态被外部替换后，丢弃回合标记，下一次决策重新构建索引。</summary>
        public void 失效()
        {
            _构建回合 = long.MinValue;
        }

        public 世界扫描 获取队伍扫描(long team, long turn)
        {
            确保构建(turn);
            if (!_按队伍.TryGetValue(team, out 世界扫描? 扫描))
            {
                扫描 = new 世界扫描();
                扫描.水域食物节点数 = _水域食物节点数;
                _按队伍[team] = 扫描;
            }
            return 扫描;
        }

        private void 确保构建(long turn)
        {
            if (_构建回合 == turn)
            {
                return;
            }
            _构建回合 = turn;
            构建();
        }

        private void 构建()
        {
            SimWorld world = _模拟.World;
            TerrainGrid terrain = _模拟.Terrain;
            解析组件列(world);
            foreach (世界扫描 扫描 in _按队伍.Values)
            {
                扫描.重置();
            }
            建筑占地列表.Clear();
            位置占用列表.Clear();
            资源节点列表.Clear();
            空闲圣物列表.Clear();
            受伤单位列表.Clear();
            敌方候选列表.Clear();
            施工记录列表.Clear();
            int 水域食物节点数 = 0;

            foreach (long id in world.Entities())
            {
                if (!world.IsAlive(id))
                {
                    continue;
                }
                int 格X = 0;
                int 格Y = 0;
                if (_有位置组件)
                {
                    格X = (int)Fixed.ToInt(_位置.组件.Get(id, _位置.X));
                    格Y = (int)Fixed.ToInt(_位置.组件.Get(id, _位置.Y));
                }
                bool 有队伍 = _有队伍组件 && _阵营.组件.Has(id);
                long 归属 = 有队伍 ? _阵营.组件.Get(id, _阵营.TeamId) : 0;
                bool 有建筑 = _有建筑组件 && _建筑.组件.Has(id);
                long 建筑类型 = 0;
                long 建筑状态 = 0;
                if (有建筑)
                {
                    建筑类型 = _建筑.组件.Get(id, _建筑.BuildingType);
                    建筑状态 = _建筑.组件.Get(id, _建筑.State);
                }
                bool 有节点 = _有资源节点组件 && _资源节点.组件.Has(id);
                long 节点类型 = 0;
                long 节点剩余 = 0;
                bool 节点在水域 = false;
                if (有节点)
                {
                    节点类型 = _资源节点.组件.Get(id, _资源节点.NodeType);
                    节点剩余 = _资源节点.组件.Get(id, _资源节点.Remaining);
                    if (节点剩余 > 0)
                    {
                        节点在水域 = terrain.IsWater(格X, 格Y);
                        if (节点类型 == GameSim.ResourceFood && 节点在水域)
                        {
                            水域食物节点数 += 1;
                        }
                    }
                }
                bool 有生命 = _有生命组件 && _生命.组件.Has(id);
                long 生命值 = 0;
                long 最大生命值 = 0;
                if (有生命)
                {
                    生命值 = _生命.组件.Get(id, _生命.Hp);
                    最大生命值 = _生命.组件.Get(id, _生命.MaxHp);
                }

                if (有建筑 && 建筑状态 != 建筑系统.StateRuins)
                {
                    建筑占地列表.Add(new 建筑占地记录(id, 格X, 格Y, 建筑类型));
                }
                if (!有建筑 && _有位置组件 && _位置.组件.Has(id))
                {
                    位置占用列表.Add(new 位置占用记录(id, 格X, 格Y));
                }
                if (有节点 && 节点剩余 > 0)
                {
                    资源节点列表.Add(new 资源节点记录(id, 格X, 格Y, 节点类型, 节点在水域));
                }
                if (_有圣物组件 && _圣物.组件.Has(id))
                {
                    long 携带者 = _圣物.组件.Get(id, _圣物.Carrier);
                    long 存放 = _圣物.组件.Get(id, _圣物.StoredIn);
                    if (携带者 < 0 && 存放 < 0)
                    {
                        空闲圣物列表.Add(new 圣物记录(id, 格X, 格Y));
                    }
                }
                if (有生命 && 有队伍 && !有建筑 && 生命值 < 最大生命值)
                {
                    受伤单位列表.Add(new 受伤单位记录(id, 归属, 格X, 格Y));
                }
                if (有队伍 && _有位置组件 && _位置.组件.Has(id) && 有生命
                    && 归属 != GameSim.GaiaTeam)
                {
                    bool 是战斗单位 = _有战斗组件 && _战斗.组件.Has(id);
                    敌方候选列表.Add(new 敌方候选记录(
                        id, 归属, 格X, 格Y, 有建筑, 是战斗单位));
                }
                if (_有施工组件 && _施工.组件.Has(id))
                {
                    施工记录列表.Add(new 施工记录(
                        id, _施工.组件.Get(id, _施工.TargetBase)));
                }

                if (有节点 || !有队伍)
                {
                    continue;
                }
                if (!_按队伍.TryGetValue(归属, out 世界扫描? 扫描))
                {
                    扫描 = new 世界扫描();
                    _按队伍[归属] = 扫描;
                }
                if (有建筑)
                {
                    写入建筑(扫描, id, 格X, 格Y, 建筑类型, 建筑状态);
                    continue;
                }
                if (_有运输组件 && _运输.组件.Has(id))
                {
                    扫描.运输船.Add(id);
                    continue;
                }
                if (_有贸易组件 && _贸易.组件.Has(id))
                {
                    扫描.贸易单位.Add(id);
                    continue;
                }
                if (_有僧侣组件 && _僧侣.组件.Has(id))
                {
                    扫描.僧侣.Add(id);
                    continue;
                }
                if (_有采集组件 && _采集.组件.Has(id))
                {
                    bool 在水域 = _有领域组件 && _领域.组件.Has(id)
                        && _领域.组件.Get(id, _领域.DomainId) == MovementDomain.Water;
                    if (在水域)
                    {
                        扫描.渔船.Add(id);
                    }
                    else
                    {
                        扫描.村民.Add(id);
                    }
                    continue;
                }
                if (_有国王组件 && _国王.组件.Has(id))
                {
                    continue;
                }
                if (_有战斗组件 && _战斗.组件.Has(id))
                {
                    扫描.军事.Add(id);
                }
            }
            _水域食物节点数 = 水域食物节点数;
            foreach (世界扫描 扫描 in _按队伍.Values)
            {
                扫描.水域食物节点数 = 水域食物节点数;
            }
        }

        private void 解析组件列(SimWorld world)
        {
            _有位置组件 = world.ComponentId(SimComponents.Position) >= 0;
            if (_有位置组件)
            {
                _位置 = new 位置列(world);
            }
            _有队伍组件 = world.ComponentId(SimComponents.Team) >= 0;
            if (_有队伍组件)
            {
                _阵营 = new 阵营列(world);
            }
            _有生命组件 = world.ComponentId(SimComponents.Health) >= 0;
            if (_有生命组件)
            {
                _生命 = new 生命列(world);
            }
            _有战斗组件 = world.ComponentId(SimComponents.Combat) >= 0;
            if (_有战斗组件)
            {
                _战斗 = new 战斗列(world);
            }
            _有资源节点组件 = world.ComponentId(SimComponents.ResourceNode) >= 0;
            if (_有资源节点组件)
            {
                _资源节点 = new 资源节点列(world);
            }
            _有采集组件 = world.ComponentId(SimComponents.Gather) >= 0;
            if (_有采集组件)
            {
                _采集 = new 采集列(world);
            }
            _有施工组件 = world.ComponentId(SimComponents.Construct) >= 0;
            if (_有施工组件)
            {
                _施工 = new 施工列(world);
            }
            _有建筑组件 = world.ComponentId(SimComponents.Building) >= 0;
            if (_有建筑组件)
            {
                _建筑 = new 建筑列(world);
            }
            _有僧侣组件 = world.ComponentId(SimComponents.Monk) >= 0;
            if (_有僧侣组件)
            {
                _僧侣 = new 僧侣列(world);
            }
            _有圣物组件 = world.ComponentId(SimComponents.Relic) >= 0;
            if (_有圣物组件)
            {
                _圣物 = new 圣物列(world);
            }
            _有贸易组件 = world.ComponentId(SimComponents.Trade) >= 0;
            if (_有贸易组件)
            {
                _贸易 = new 贸易列(world);
            }
            _有运输组件 = world.ComponentId(SimComponents.Transport) >= 0;
            if (_有运输组件)
            {
                _运输 = new 运输列(world);
            }
            _有国王组件 = world.ComponentId(SimComponents.King) >= 0;
            if (_有国王组件)
            {
                _国王 = new 国王列(world);
            }
            _有领域组件 = world.ComponentId(SimComponents.Domain) >= 0;
            if (_有领域组件)
            {
                _领域 = new 领域列(world);
            }
        }

        private static void 写入建筑(
            世界扫描 扫描, long 编号, int 格X, int 格Y, long 类型, long 状态)
        {
            if (状态 == 建筑系统.StateRuins)
            {
                return;
            }
            if (类型 == BuildingTypes.TownCenter && 状态 == 建筑系统.StateComplete
                && 扫描.城镇中心 < 0)
            {
                扫描.城镇中心 = 编号;
                扫描.城镇中心X = 格X;
                扫描.城镇中心Y = 格Y;
            }
            if (类型 == BuildingTypes.House)
            {
                扫描.房屋数 += 1;
                if (状态 == 建筑系统.StateFoundation)
                {
                    扫描.房屋地基数 += 1;
                }
            }
            if (状态 == 建筑系统.StateComplete)
            {
                扫描.完工列表(类型).Add(编号);
            }
            else if (状态 == 建筑系统.StateFoundation)
            {
                扫描.地基列表.Add(编号);
                扫描.地基计数[类型] = 扫描.地基数量(类型) + 1;
            }
        }
    }
}
