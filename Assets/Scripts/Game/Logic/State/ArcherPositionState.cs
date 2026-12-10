public class ArcherPositionState : StateBase
{
    private UnitLogicBase target;
    private int targetUid;

    public ArcherPositionState(UnitLogicBase unitLogic) : base(unitLogic)
    {
    }

    public override EStateTyep StateType => EStateTyep.ArcherPosition;

    public override void EnterState(params object[] objects)
    {
        target = UnitLogic.SearchTarget;
        targetUid = target != null ? target.UId : -1;
        UnitLogic.TriggerMove();
        UnitLogic.Agenter.collisionEnabled = true;
        UnitLogic.UnitView.EnterState(EStateTyep.Move);
    }

    public override void UpdateState(float dt)
    {
        if (target == null || target.IsDead || target.UId != targetUid)
        {
            UnitLogic.StateMachine.ChangeState(EStateTyep.Move);
            return;
        }

        if (!ActiveArcherPositionRegistry.TryRegisterCurrentPosition(UnitLogic, target))
        {
            UnitLogic.AgentMoveForward();
            return;
        }

        UnitLogic.StateMachine.ChangeState(EStateTyep.ArcherAttack);
    }

    public override void LateUpdateState(float dt)
    {
    }

    public override void ExitState()
    {
        target = null;
        targetUid = -1;
    }
}
