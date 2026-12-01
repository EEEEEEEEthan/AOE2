using Godot;

namespace AOE2Framework;

/// <summary>录像职责：门面转发给 <see cref="录像服务"/>，公开方法签名保持不变。</summary>
public partial class GameBridge
{
    private void StopPlayback() => _录像服务.停止回放();

    public Godot.Collections.Array<Godot.Collections.Dictionary> ListReplays() =>
        _录像服务.列出录像();

    public bool HasRecording => _录像服务.HasRecording;

    /// <summary>读档局不带完整录像基线，禁止保存录像；正常开局的本地对局为 true。</summary>
    public bool CanSaveReplay => _录像服务.CanSaveReplay;

    public bool HasSavedReplay => _录像服务.HasSavedReplay;

    /// <summary>把当前对局（到此为止）保存为录像，返回可读路径；失败时 LastReplayError 给出原因。</summary>
    public string SaveReplay() => _录像服务.SaveReplay();

    public string SaveReplay(string name) => _录像服务.SaveReplay(name);

    /// <summary>结算时自动落盘一次；已保存过则直接复用同一路径。</summary>
    public string SaveReplayIfNeeded() => _录像服务.SaveReplayIfNeeded();

    public bool StartReplay(string path) => _录像服务.开始回放(this, path);

    /// <summary>按目标 tick 重建回放并快进：确定性保证寻址后状态一致。</summary>
    public bool ReplaySeek(long tick) => _录像服务.回放跳转(this, tick);

    public long ReplayTotalTicks => _录像服务.总刻度;

    public long ReplayTick => _录像服务.当前刻度;

    public bool ReplayFinished => _录像服务.回放结束;

    public void SetReplayPaused(bool paused) => _录像服务.设置暂停(paused);

    public void SetReplaySpeed(double speed) => _录像服务.设置速度(speed);

    public string ReplayChecksumStatus() => _录像服务.校验状态();
}
