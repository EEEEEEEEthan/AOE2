namespace AoeSim;

/// <summary>
/// 投石机架设/收起状态机：静止且要开火时先架设，移动前先收起。
/// 状态与剩余计时都落在 Trebuchet 组件的列里，随快照与校验和同步。
/// </summary>
public static class TrebuchetSystem
{
    public const long StatePacked = 0;
    public const long StateUnpacking = 1;
    public const long StateUnpacked = 2;
    public const long StatePacking = 3;

    public const long SetupTicks = 30;
    public const long PackTicks = 20;

    public static long StateOf(SimWorld world, long id) =>
        world.HasComponent(id, SimComponents.Trebuchet)
            ? world.GetValue(id, SimComponents.Trebuchet, SimComponents.State)
            : StatePacked;

    /// <summary>架设只能在收起状态发起；架设完成后才允许开火。</summary>
    public static void BeginUnpack(SimWorld world, long id)
    {
        if (!world.HasComponent(id, SimComponents.Trebuchet)
            || world.GetValue(id, SimComponents.Trebuchet, SimComponents.State) != StatePacked)
        {
            return;
        }
        world.SetValue(id, SimComponents.Trebuchet, SimComponents.State, StateUnpacking);
        world.SetValue(id, SimComponents.Trebuchet, SimComponents.SetupTicksLeft, SetupTicks);
    }

    /// <summary>推进架设/收起计时，并在移动指令出现时把未收起的投石机切回收起流程。</summary>
    public static void Step(SimWorld world)
    {
        int componentId = world.ComponentId(SimComponents.Trebuchet, create: false);
        if (componentId < 0 || world.Store(componentId).Count == 0)
        {
            return;
        }
        ComponentAccess trebuchet = world.Access(componentId);
        int stateColumn = trebuchet.Column(SimComponents.State);
        int timerColumn = trebuchet.ColumnForWrite(SimComponents.SetupTicksLeft);
        int moveComponent = world.ComponentId(SimComponents.Move, create: false);
        ComponentStore? moveStore = moveComponent >= 0 ? world.Store(moveComponent) : null;
        int moveActiveColumn = moveStore?.ColumnId(SimComponents.Active) ?? -1;
        foreach (long id in trebuchet.Store.ActiveIds())
        {
            if (!world.IsAlive(id))
            {
                continue;
            }
            long state = trebuchet.Get(id, stateColumn);
            if (state == StateUnpacking || state == StatePacking)
            {
                long ticksLeft = trebuchet.Get(id, timerColumn) - 1;
                if (ticksLeft <= 0)
                {
                    state = state == StateUnpacking ? StateUnpacked : StatePacked;
                    ticksLeft = 0;
                    trebuchet.Set(id, stateColumn, state);
                }
                trebuchet.Set(id, timerColumn, ticksLeft);
            }
            bool moving = moveStore != null
                && moveActiveColumn >= 0
                && moveStore.Has(id)
                && moveStore.GetValue(id, moveActiveColumn) != 0;
            if (!moving || state == StatePacked || state == StatePacking)
            {
                continue;
            }
            trebuchet.Set(id, stateColumn, StatePacking);
            trebuchet.Set(id, timerColumn, PackTicks);
        }
    }
}
