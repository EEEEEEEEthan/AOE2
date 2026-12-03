using System;

namespace AoeSim;

/// <summary>玩家对玩家的外交关系取值；与锁步指令、快照和三方 UI 共用同一套编号。</summary>
public enum PlayerRelation : long
{
    Ally = 0,
    Neutral = 1,
    Enemy = 2,
}

/// <summary>
/// 玩家到队伍的映射层，同时维护玩家对玩家的外交关系矩阵。
/// 实体上的 team 字段依旧是「玩家 id」，本表把玩家换算成队伍用于胜负合并，
/// 战斗索敌与视野共享则读取关系矩阵：默认同队结盟、异队敌对，可在队伍之外单独改关系。
/// </summary>
public sealed class TeamAlliance
{
    /// <summary>中立阵营（Gaia）与越界玩家的队伍值。</summary>
    public const long Neutral = -1;

    private readonly long[] _playerTeam;
    private readonly long[] _relations;
    private long _version;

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
        _relations = new long[PlayerCount * PlayerCount];
        ResetRelationsFromTeams();
    }

    public int PlayerCount { get; }

    /// <summary>关系矩阵版本号；每次实际改动后自增，供视野系统判断是否需要重建。</summary>
    public long Version => _version;

    /// <summary>玩家所属队伍；中立或越界玩家返回 <see cref="Neutral"/>。</summary>
    public long TeamOf(long player) =>
        player >= 0 && player < PlayerCount ? _playerTeam[(int)player] : Neutral;

    /// <summary>两名玩家是否同队；中立不与任何人同队。</summary>
    public bool SameTeam(long first, long second) =>
        first >= 0 && second >= 0 && TeamOf(first) == TeamOf(second);

    /// <summary>两名有效玩家的外交关系；越界或 Gaia 返回中立。</summary>
    public long RelationOf(long first, long second)
    {
        if (first < 0 || first >= PlayerCount || second < 0 || second >= PlayerCount)
        {
            return (long)PlayerRelation.Neutral;
        }
        return _relations[first * PlayerCount + second];
    }

    /// <summary>是否友好：同一玩家或关系为结盟。Gaia 不是玩家，恒不友好。</summary>
    public bool IsFriendly(long first, long second) =>
        first >= 0 && first < PlayerCount && second >= 0 && second < PlayerCount
        && _relations[first * PlayerCount + second] == (long)PlayerRelation.Ally;

    /// <summary>是否敌对：双方都是有效玩家且关系为敌对。中立 Gaia 不自动敌对。</summary>
    public bool AreHostile(long first, long second) =>
        first >= 0 && first < PlayerCount && second >= 0 && second < PlayerCount
        && _relations[first * PlayerCount + second] == (long)PlayerRelation.Enemy;

    /// <summary>
    /// 修改两名玩家之间的外交关系，关系对称写入；越界、指向自己或非法取值均拒绝。
    /// 返回是否发生了实际改动。
    /// </summary>
    public bool SetRelation(long first, long second, long relation)
    {
        if (first < 0 || first >= PlayerCount || second < 0 || second >= PlayerCount
            || first == second)
        {
            return false;
        }
        if (relation != (long)PlayerRelation.Ally
            && relation != (long)PlayerRelation.Neutral
            && relation != (long)PlayerRelation.Enemy)
        {
            return false;
        }
        int forward = (int)(first * PlayerCount + second);
        if (_relations[forward] == relation)
        {
            return false;
        }
        _relations[forward] = relation;
        _relations[(int)(second * PlayerCount + first)] = relation;
        _version += 1;
        return true;
    }

    /// <summary>导出玩家到队伍的映射，供快照、存档与录像保存。</summary>
    public long[] Snapshot() => (long[])_playerTeam.Clone();

    /// <summary>导出玩家关系矩阵（行优先，下标 first * PlayerCount + second）。</summary>
    public long[] SnapshotRelations() => (long[])_relations.Clone();

    /// <summary>读档时恢复关系矩阵；长度不匹配则忽略，沿用当前默认关系。</summary>
    public void RestoreRelations(long[] values)
    {
        if (values.Length != _relations.Length)
        {
            return;
        }
        Array.Copy(values, _relations, values.Length);
        _version += 1;
    }

    private void ResetRelationsFromTeams()
    {
        for (int first = 0; first < PlayerCount; first++)
        {
            for (int second = 0; second < PlayerCount; second++)
            {
                _relations[first * PlayerCount + second] =
                    first == second || _playerTeam[first] == _playerTeam[second]
                        ? (long)PlayerRelation.Ally
                        : (long)PlayerRelation.Enemy;
            }
        }
    }
}
