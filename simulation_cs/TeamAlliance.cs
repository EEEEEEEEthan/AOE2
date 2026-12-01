using System;

namespace AoeSim;

/// <summary>
/// 玩家到队伍的映射层。实体上的 team 字段依旧是「玩家 id」，本表只把玩家换算成队伍：
/// 战斗/索敌按队伍敌对关系判定，视野在同队玩家之间共享，胜负按队伍合并。
/// 默认每位玩家自成一支队伍，行为与引入本层之前完全一致。
/// </summary>
public sealed class TeamAlliance
{
    /// <summary>中立阵营（Gaia）与越界玩家的队伍值。</summary>
    public const long Neutral = -1;

    private readonly long[] _playerTeam;

    public TeamAlliance(int playerCount, long[]? playerTeams = null)
    {
        PlayerCount = Math.Max(1, playerCount);
        _playerTeam = new long[PlayerCount];
        for (int player = 0; player < PlayerCount; player++)
        {
            _playerTeam[player] = playerTeams != null && player < playerTeams.Length
                ? playerTeams[player]
                : player;
        }
    }

    public int PlayerCount { get; }

    /// <summary>玩家所属队伍；中立或越界玩家返回 <see cref="Neutral"/>。</summary>
    public long TeamOf(long player) =>
        player >= 0 && player < PlayerCount ? _playerTeam[(int)player] : Neutral;

    /// <summary>两名玩家是否同队；中立不与任何人同队。</summary>
    public bool SameTeam(long first, long second) =>
        first >= 0 && second >= 0 && TeamOf(first) == TeamOf(second);

    /// <summary>是否敌对：双方都是有效玩家且不在同一队伍。中立 Gaia 不自动敌对。</summary>
    public bool AreHostile(long first, long second) =>
        first >= 0 && second >= 0 && TeamOf(first) != TeamOf(second);

    /// <summary>导出玩家到队伍的映射，供快照、存档与录像保存。</summary>
    public long[] Snapshot() => (long[])_playerTeam.Clone();
}
