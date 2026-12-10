using UnityEngine;

public class AttackStopComponent : MonoBehaviour
{
    [SerializeField] private float stopDuration = 0.20f;

    [SerializeField] private float recoveryAcceleration = 8f;

    [SerializeField, Range(0f, 1f)] private float recoveryStartSpeed = 0.7f;

    [SerializeField] private float recoverySlowDuration = 0.2f;

    private UnitLogicBase unitLogic;
    private ActionFlow actionFlow;
    private float attackAnimationLength;
    private float animationElapsedTime;
    private float frozenAnimationTime;
    private float recoveryAnimationTime;
    private float recoveryAnimationSpeed;
    private float recoverySlowRemainTime;
    private float remainStopTime;
    private bool attackAnimationPlaying;
    private bool stopping;
    private bool recovering;

    public bool IsAttackAnimationPlaying => attackAnimationPlaying;

    public void BeginAttackAnimation(UnitLogicBase attacker, float animationLength)
    {
        if (attacker == null || attacker.IsDead || animationLength <= 0f
            || attacker.UnitView == null || attacker.UnitView.ActionFlowComponent == null)
        {
            return;
        }

        unitLogic = attacker;
        actionFlow = attacker.UnitView.ActionFlowComponent;
        attackAnimationLength = animationLength;
        animationElapsedTime = 0f;
        frozenAnimationTime = 0f;
        recoveryAnimationTime = 0f;
        recoveryAnimationSpeed = 0f;
        recoverySlowRemainTime = 0f;
        remainStopTime = 0f;
        stopping = false;
        recovering = false;
        attackAnimationPlaying = true;

        actionFlow.SetAnimationSpeed(attacker.LogicRatio);
    }

    public void TryStart(UnitLogicBase attacker)
    {
        if (!attackAnimationPlaying || stopping || recovering
            || attacker == null || attacker != unitLogic || attacker.IsDead
            || attacker.LogicRatio < 0.999f || actionFlow == null)
        {
            return;
        }

        frozenAnimationTime = Mathf.Clamp(
            animationElapsedTime,
            0f,
            Mathf.Max(0.0001f, attackAnimationLength - 0.001f));
        recoveryAnimationTime = frozenAnimationTime;
        recoveryAnimationSpeed = 0f;
        recoverySlowRemainTime = 0f;
        remainStopTime = Mathf.Max(0f, stopDuration);
        stopping = true;
        actionFlow.FreezeAnimationAt(frozenAnimationTime);
    }

    private void Update()
    {
        if (!attackAnimationPlaying)
        {
            return;
        }

        if (unitLogic == null || unitLogic.IsDead
            || unitLogic.StateMachine == null
            || unitLogic.StateMachine.GetCurrentState() == null
            || unitLogic.StateMachine.GetCurrentState().StateType != EStateTyep.Attack)
        {
            Cancel();
            return;
        }

        if (unitLogic.LogicRatio <= 0f)
        {
            return;
        }

        if (stopping)
        {
            remainStopTime -= Time.deltaTime * unitLogic.LogicRatio;
            actionFlow.FreezeAnimationAt(frozenAnimationTime);
            if (remainStopTime > 0f)
            {
                return;
            }

            stopping = false;
            if (recoveryAnimationTime < attackAnimationLength)
            {
                recoveryAnimationSpeed = Mathf.Clamp01(recoveryStartSpeed);
                recoverySlowRemainTime = Mathf.Max(0f, recoverySlowDuration);
                recovering = true;
                actionFlow.FreezeAnimationAt(recoveryAnimationTime);
            }
            else
            {
                FinishAttackAnimation();
            }
            return;
        }

        if (recovering)
        {
            float logicDeltaTime = Time.deltaTime * unitLogic.LogicRatio;
            if (recoverySlowRemainTime > 0f)
            {
                recoverySlowRemainTime -= logicDeltaTime;
            }
            else
            {
                recoveryAnimationSpeed = Mathf.MoveTowards(
                    recoveryAnimationSpeed,
                    1f,
                    Mathf.Max(0f, recoveryAcceleration) * logicDeltaTime);
            }
            recoveryAnimationTime += logicDeltaTime * recoveryAnimationSpeed;

            if (recoveryAnimationTime >= attackAnimationLength)
            {
                recoveryAnimationTime = attackAnimationLength;
                actionFlow.FreezeAnimationAt(recoveryAnimationTime);
                recovering = false;
                FinishAttackAnimation();
            }
            else
            {

                actionFlow.FreezeAnimationAt(recoveryAnimationTime);
            }
            return;
        }

        animationElapsedTime += Time.deltaTime * unitLogic.LogicRatio;
        if (animationElapsedTime >= attackAnimationLength)
        {
            animationElapsedTime = attackAnimationLength;
            FinishAttackAnimation();
        }
    }

    private void FinishAttackAnimation()
    {
        if (!attackAnimationPlaying)
        {
            return;
        }

        attackAnimationPlaying = false;
        stopping = false;
        recovering = false;
        remainStopTime = 0f;
        recoveryAnimationTime = 0f;
        recoveryAnimationSpeed = 0f;
        recoverySlowRemainTime = 0f;

        actionFlow.ResumeAnimation();
        actionFlow.SetAnimationSpeed(unitLogic != null ? unitLogic.LogicRatio : 1f);

        if (unitLogic != null && !unitLogic.IsDead
            && unitLogic.StateMachine != null
            && unitLogic.StateMachine.GetCurrentState() != null
            && unitLogic.StateMachine.GetCurrentState().StateType == EStateTyep.Attack
            && actionFlow.CurrentActionData != null
            && actionFlow.CurrentActionData.ActionType == EActionType.attack)
        {
            actionFlow.PlayAction(EActionType.wait);
        }

        actionFlow = null;
        unitLogic = null;
    }

    public void Cancel()
    {
        attackAnimationPlaying = false;
        stopping = false;
        recovering = false;
        remainStopTime = 0f;
        recoveryAnimationTime = 0f;
        recoveryAnimationSpeed = 0f;
        recoverySlowRemainTime = 0f;
        if (actionFlow != null && unitLogic != null && !unitLogic.IsDead)
        {
            actionFlow.ResumeAnimation();
            actionFlow.SetAnimationSpeed(unitLogic.LogicRatio);
        }
        actionFlow = null;
        unitLogic = null;
    }
}
