public class DieState : StateBase
{
    private float dieActionTime = 0;
    public override EStateTyep StateType { get { return EStateTyep.Die; } }

    public DieState(UnitLogicBase ulb) : base(ulb)
    {

    }

    public override void EnterState(params object[] objects)
    {

        bool wasFrozen = UnitLogic.BuffLogicMachine.HasBuffType(BuffDefine.EBuffType.Freeze);
        UnitLogic.TriggerDie();

        object[] dieObjects = new object[objects.Length + 1];
        objects.CopyTo(dieObjects, 0);
        dieObjects[objects.Length] = wasFrozen;
        UnitLogic.UnitView.EnterState(EStateTyep.Die, dieObjects);
    }

    public override void UpdateState(float dt)
    {

    }

    public override void ExitState()
    {

    }

    public override void LateUpdateState(float dt)
    {

    }
}
