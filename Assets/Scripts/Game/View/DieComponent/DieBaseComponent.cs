using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class DieBaseComponent : MonoBehaviour
{
    protected UnitView mUnitView;
    private bool recycled;

    public void SetUnitView(UnitView unitView)
    {
        enabled = true;
        mUnitView = unitView;
        recycled = false;

        if (mUnitView != null)
        {
            mUnitView.AttackStopComp.Cancel();
        }
        EnterDieState();
    }

    public void ClearForRecycle()
    {
        mUnitView = null;
        enabled = false;
    }

    protected virtual void EnterDieState()
    {

    }

    protected void PlayDieActionForDuration(float duration)
    {
        float animationLength = mUnitView.ActionFlowComponent.GetAnimLen(EActionType.die);
        float safeDuration = Mathf.Max(0.0001f, duration);
        float speedRatio = animationLength > 0.0001f ? animationLength / safeDuration : 1f;
        mUnitView.ActionFlowComponent.SetAnimationSpeed(speedRatio);
        mUnitView.ActionFlowComponent.PlayAction(EActionType.die);
    }

    void Update()
    {
        UpdateDie(Time.deltaTime);
    }

    protected virtual void UpdateDie(float dt)
    {

    }

    protected void CycleUnitView()
    {
        if (recycled || mUnitView == null)
        {
            return;
        }

        recycled = true;
        mUnitView.NotifyDeathViewFinished();
        UnitViewFactory.RemoveUnitView(mUnitView);
        DieBaseComponent dieComp = GetComponent<DieBaseComponent>();
        GameObject.Destroy(dieComp);
    }
}
