using Godot;

namespace AOE2Framework;

/// <summary>存读档职责：门面转发给 <see cref="对局存档服务"/>，公开方法签名保持不变。</summary>
public partial class GameBridge
{
    /// <summary>存档建议名：地图 + 游戏内时间，供暂停菜单预填。</summary>
    public string SuggestedSaveName() => _存档服务.建议存档名(this);

    /// <summary>把当前对局完整保存到磁盘；name 为空时用建议名。返回存档路径，失败返回空并写 LastMatchError。</summary>
    public string SaveMatch(string name) => _存档服务.保存对局(this, name);

    public string QuickSaveMatch(string name = "快速存档") => _存档服务.快速保存(this, name);

    public Godot.Collections.Array<Godot.Collections.Dictionary> ListMatchSaves() =>
        _存档服务.列出存档();

    public bool DeleteMatchSave(string path) => _存档服务.删除存档(path);

    /// <summary>读取存档并直接接管为可继续推进的本地对局；成功返回 true。</summary>
    public bool LoadMatch(string path) => _存档服务.读取对局(this, path);
}
