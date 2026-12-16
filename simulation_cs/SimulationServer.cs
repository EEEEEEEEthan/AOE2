using System.Collections.Generic;

namespace AoeSim;

/// <summary>录像录制挂钩：服务器在指令通过校验并进入回合队列后回调，越权/被拒指令不会写入。</summary>
public interface ICommandRecorder
{
    void Record(long turn, LockstepCommand command);
}

/// <summary>待应用的回合指令：读档时把未消费的锁步队列一起恢复。</summary>
public sealed class PendingTurnCommands
{
    public long Turn;
    public int Player;
    public long[] Fields = System.Array.Empty<long>();
}

/// <summary>服务器可落盘状态：回合内 tick 进度、统计与电脑玩家/待应用指令。</summary>
public sealed class SimulationServerState
{
    public int TurnTicks;
    public long AcceptedCommands;
    public long RejectedCommands;
    public List<ComputerPlayerState> ComputerPlayers = new();
    public List<PendingTurnCommands> Pending = new();
}

/// <summary>
/// 权威服务器：每 tick 推进模拟，按 <see cref="CommandFrame.Turn"/> 收集各玩家输入，在回合边界统一应用。
/// 玩家身份由连接层绑定，<see cref="CommandFrame.Player"/> 与指令自报的 Player 都不被信任；
/// 越权/过期/非法指令直接丢弃并计数，不进入模拟。
/// </summary>
public sealed class SimulationServer
{
    private readonly Dictionary<long, List<LockstepCommand>[]> _turns = new();
    private readonly List<ComputerPlayer> _computerPlayers = new();
    private readonly ComputerPlayer.回合世界索引 _ai世界索引;
    private readonly object _gate = new();
    private long _rejectedCommands;
    private long _acceptedCommands;
    private int _turnTicks;

    public GameSim Sim { get; }
    public long ViewTeam { get; set; }

    /// <summary>可选录像录制器：只接收通过归属/回合校验的指令。</summary>
    public ICommandRecorder? Recorder { get; set; }

    public long Turn
    {
        get
        {
            lock (_gate)
            {
                return Sim.Lockstep.Turn;
            }
        }
    }

    /// <summary>运行期间被服务器拒绝的指令数（越权、过期、非法或执行时实体已失效）。</summary>
    public long RejectedCommands
    {
        get
        {
            lock (_gate)
            {
                return _rejectedCommands;
            }
        }
    }

    /// <summary>已通过归属校验并进入回合队列的指令数。</summary>
    public long AcceptedCommands
    {
        get
        {
            lock (_gate)
            {
                return _acceptedCommands;
            }
        }
    }

    public SimulationServer(GameSim sim)
    {
        Sim = sim;
        _ai世界索引 = new ComputerPlayer.回合世界索引(sim);
    }

    /// <summary>导出 ECS 之外的服务器状态：回合内 tick 进度、电脑玩家控制器与未消费的锁步队列。</summary>
    public SimulationServerState CaptureState()
    {
        lock (_gate)
        {
            var state = new SimulationServerState
            {
                TurnTicks = _turnTicks,
                AcceptedCommands = _acceptedCommands,
                RejectedCommands = _rejectedCommands,
            };
            foreach (ComputerPlayer player in _computerPlayers)
            {
                state.ComputerPlayers.Add(player.CaptureState());
            }
            var turns = new List<long>(_turns.Keys);
            turns.Sort();
            foreach (long turn in turns)
            {
                List<LockstepCommand>[] slots = _turns[turn];
                for (int player = 0; player < slots.Length; player++)
                {
                    foreach (LockstepCommand command in slots[player])
                    {
                        state.Pending.Add(new PendingTurnCommands
                        {
                            Turn = turn,
                            Player = player,
                            Fields = command.ToArray(),
                        });
                    }
                }
            }
            return state;
        }
    }

    /// <summary>
    /// 读档时恢复服务器状态；缺失的电脑玩家按存档里的队伍与难度补建，
    /// starts/seed 用于重建 AI 的敌方锚点与随机流派生。必须在挂载电脑玩家后调用。
    /// </summary>
    public void RestoreState(
        SimulationServerState state, IReadOnlyList<PlayerStart>? starts = null, long seed = 1)
    {
        lock (_gate)
        {
            _turnTicks = state.TurnTicks;
            _acceptedCommands = state.AcceptedCommands;
            _rejectedCommands = state.RejectedCommands;
            _ai世界索引.失效();
            foreach (ComputerPlayerState saved in state.ComputerPlayers)
            {
                ComputerPlayer? player = null;
                foreach (ComputerPlayer existing in _computerPlayers)
                {
                    if (existing.Team == saved.Team)
                    {
                        player = existing;
                        break;
                    }
                }
                if (player == null)
                {
                    player = new ComputerPlayer(
                        Sim, saved.Team, (AiDifficulty)saved.Difficulty, starts, seed);
                    AddComputerPlayer(player);
                }
                player.RestoreState(saved);
            }
            foreach (PendingTurnCommands pending in state.Pending)
            {
                if (pending.Player < 0 || pending.Player >= Sim.Lockstep.PlayerCount
                    || pending.Fields.Length != LockstepCommand.FieldCount)
                {
                    continue;
                }
                SlotsFor(pending.Turn)[pending.Player]
                    .Add(LockstepCommand.FromArray(pending.Fields));
            }
        }
    }

    /// <summary>挂载电脑玩家；同队已存在则忽略，按队伍升序在回合边界依次决策。</summary>
    public void AddComputerPlayer(ComputerPlayer player)
    {
        lock (_gate)
        {
            if (player.Team < 0 || player.Team >= Sim.Lockstep.PlayerCount)
            {
                return;
            }
            foreach (ComputerPlayer existing in _computerPlayers)
            {
                if (existing.Team == player.Team)
                {
                    return;
                }
            }
            _computerPlayers.Add(player);
            _computerPlayers.Sort((left, right) => left.Team.CompareTo(right.Team));
        }
    }

    public int ComputerPlayerCount
    {
        get
        {
            lock (_gate)
            {
                return _computerPlayers.Count;
            }
        }
    }

    /// <summary>本地/可信调用：以帧里声明的 Player 作为来源玩家。</summary>
    public void Enqueue(CommandFrame frame) => Enqueue(frame, frame.Player);

    /// <summary>
    /// 连接层入口：来源玩家由服务器按连接分配，帧与指令自报的 Player 一律被覆写。
    /// 当前回合已开始过的帧顺延到下一回合；早于当前回合的帧整帧丢弃。
    /// </summary>
    public void Enqueue(CommandFrame frame, long sourcePlayer)
    {
        lock (_gate)
        {
            if (sourcePlayer < 0 || sourcePlayer >= Sim.Lockstep.PlayerCount)
            {
                _rejectedCommands += frame.Commands.Length;
                return;
            }
            long current = Sim.Lockstep.Turn;
            if (frame.Turn < current || frame.Turn > current + InputTiming.MaxLookaheadTurns)
            {
                _rejectedCommands += frame.Commands.Length;
                return;
            }
            long target = frame.Turn == current && _turnTicks > 0 ? current + 1 : frame.Turn;
            List<LockstepCommand>[] slots = SlotsFor(target);
            foreach (LockstepCommand command in frame.Commands)
            {
                command.Player = sourcePlayer;
                if (Sim.IsCommandAllowed(command))
                {
                    slots[sourcePlayer].Add(command);
                    _acceptedCommands += 1;
                    Recorder?.Record(target, command);
                }
                else
                {
                    _rejectedCommands += 1;
                }
            }
        }
    }

    /// <summary>可信的本地批量入口，玩家取指令自身的 Player。</summary>
    public void Enqueue(IEnumerable<LockstepCommand> commands)
    {
        lock (_gate)
        {
            long current = Sim.Lockstep.Turn;
            long target = _turnTicks > 0 ? current + 1 : current;
            foreach (LockstepCommand command in commands)
            {
                if (command.Player < 0 || command.Player >= Sim.Lockstep.PlayerCount
                    || !Sim.IsCommandAllowed(command))
                {
                    _rejectedCommands += 1;
                    continue;
                }
                SlotsFor(target)[command.Player].Add(command);
                _acceptedCommands += 1;
                Recorder?.Record(target, command);
            }
        }
    }

    /// <summary>回放专用：把录像里已通过校验的指令直接放进指定回合，不再重复校验。</summary>
    public void EnqueueReplay(long turn, LockstepCommand command)
    {
        lock (_gate)
        {
            if (command.Player < 0 || command.Player >= Sim.Lockstep.PlayerCount)
            {
                return;
            }
            SlotsFor(turn)[command.Player].Add(command);
        }
    }

    /// <summary>
    /// 推进一个模拟 tick；到回合边界时应用该回合已收到的输入并递增回合号。
    /// 不再顺带计算世界校验和——那是与玩法无关的全量哈希，按需调用 <see cref="Checksum"/>。
    /// </summary>
    public void Step()
    {
        lock (_gate)
        {
            if (_turnTicks == 0)
            {
                RunComputerPlayers(Sim.Lockstep.Turn);
                ApplyTurnCommands(Sim.Lockstep.Turn);
            }
            Sim.SimulateTick();
            _turnTicks += 1;
            if (_turnTicks >= Sim.Lockstep.TicksPerTurn)
            {
                _turnTicks = 0;
                Sim.Lockstep.AdvanceTurn();
                PrunePastTurns(Sim.Lockstep.Turn);
            }
        }
    }

    public SnapshotFrame Snapshot()
    {
        lock (_gate)
        {
            return BuildSnapshotReused(ViewTeam);
        }
    }

    /// <summary>按指定观察方裁剪快照：网络连接各自传自己的 team，互不依赖共享可变状态。</summary>
    public SnapshotFrame Snapshot(long viewerTeam)
    {
        lock (_gate)
        {
            return BuildSnapshot(viewerTeam);
        }
    }

    /// <summary>本地/回放热路径：同一时刻只持有一份快照，构建时复用单观察者实体缓冲，不再每帧新建全量数组。</summary>
    private SnapshotFrame BuildSnapshotReused(long viewerTeam) =>
        SnapshotFrame.BuildReused(Sim.World, Sim.Lockstep.Turn, Sim.Match, Sim.VisionFor(viewerTeam), viewerTeam);

    private SnapshotFrame BuildSnapshot(long viewerTeam) =>
        SnapshotFrame.Build(Sim.World, Sim.Lockstep.Turn, Sim.Match, Sim.VisionFor(viewerTeam), viewerTeam);

    /// <summary>
    /// 同一 tick 为多个观察者产出快照：共享基座只构建一次，再按各队伍视野裁剪，
    /// 避免逐个连接重复全量遍历世界与克隆队伍/历史数据。
    /// </summary>
    public SnapshotFrame[] SnapshotForTeams(IReadOnlyList<long> viewerTeams)
    {
        lock (_gate)
        {
            SnapshotFrame.SnapshotBase shared =
                SnapshotFrame.BuildBase(Sim.World, Sim.Lockstep.Turn, Sim.Match);
            var frames = new SnapshotFrame[viewerTeams.Count];
            for (int index = 0; index < viewerTeams.Count; index++)
            {
                long viewerTeam = viewerTeams[index];
                frames[index] = SnapshotFrame.FromBase(shared, Sim.VisionFor(viewerTeam), viewerTeam);
            }
            return frames;
        }
    }

    public long Checksum()
    {
        lock (_gate)
        {
            return Sim.World.Checksum();
        }
    }

    /// <summary>回合开始时让各电脑玩家决策，指令仍走归属校验与录像录制路径。</summary>
    private void RunComputerPlayers(long turn)
    {
        if (_computerPlayers.Count == 0 || (Sim.Match != null && Sim.Match.Ended))
        {
            return;
        }
        foreach (ComputerPlayer player in _computerPlayers)
        {
            List<LockstepCommand> commands = player.Think(turn, _ai世界索引);
            if (commands.Count == 0)
            {
                continue;
            }
            Enqueue(
                new CommandFrame { Player = player.Team, Turn = turn, Commands = commands.ToArray() },
                player.Team);
        }
    }

    /// <summary>按玩家升序应用本回合输入，保证同一回合内的指令顺序确定。</summary>
    private void ApplyTurnCommands(long turn)
    {
        if (!_turns.Remove(turn, out List<LockstepCommand>[]? slots))
        {
            return;
        }
        foreach (List<LockstepCommand> commands in slots)
        {
            foreach (LockstepCommand command in commands)
            {
                if (!Sim.ApplyCommand(command))
                {
                    _rejectedCommands += 1;
                }
            }
        }
    }

    private List<LockstepCommand>[] SlotsFor(long turn)
    {
        if (!_turns.TryGetValue(turn, out List<LockstepCommand>[]? slots))
        {
            slots = new List<LockstepCommand>[Sim.Lockstep.PlayerCount];
            for (int player = 0; player < slots.Length; player++)
            {
                slots[player] = new List<LockstepCommand>();
            }
            _turns[turn] = slots;
        }
        return slots;
    }

    /// <summary>丢弃在回合号已推进后仍残留的过期队列（正常路径下已由回合边界消费）。</summary>
    private void PrunePastTurns(long currentTurn)
    {
        if (_turns.Count == 0)
        {
            return;
        }
        List<long> stale = new();
        foreach (long turn in _turns.Keys)
        {
            if (turn < currentTurn)
            {
                stale.Add(turn);
            }
        }
        foreach (long turn in stale)
        {
            _turns.Remove(turn);
        }
    }
}
