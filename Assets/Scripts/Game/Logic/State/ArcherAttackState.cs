public class ArcherAttackState : StateBase
{
    private readonly AttackState commonAttackState;
    private UnitLogicBase target;

    public ArcherAttackState(UnitLogicBase unitLogic) : base(unitLogic)
    {
        commonAttackState = new AttackState(unitLogic);
    }

    public override EStateTyep StateType => EStateTyep.ArcherAttack;

    public override void EnterState(params object[] objects)
    {
        target = UnitLogic.SearchTarget;
        UnitLogic.TriggerMoveStop();
        UnitLogic.Agenter.collisionEnabled = false;
        commonAttackState.EnterState(objects);
    }

    public override void UpdateState(float dt)
    {
        commonAttackState.UpdateState(dt);
    }

    public override void LateUpdateState(float dt)
    {
        commonAttackState.LateUpdateState(dt);
    }

    public override void ExitState()
    {
        commonAttackState.ExitState();
        UnitLogic.Agenter.collisionEnabled = true;
        ActiveArcherPositionRegistry.Release(UnitLogic, target);
        target = null;
    }
}
