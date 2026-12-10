using UnityEngine;

public class ParalysisComponent : MonoBehaviour
{
    private ActionFlow actionFlow;

    private ActionFlow ActionFlowComponent
    {
        get
        {
            if (actionFlow == null)
            {
                actionFlow = gameObject.GetOrAddComponentInChild<ActionFlow>();
            }
            return actionFlow;
        }
    }

    public void SetParalysis(float ratio)
    {
        ActionFlowComponent.SetAnimationSpeed(ratio);
        if (ratio <= 0f)
        {
            ActionFlowComponent.FreezeCurrentAnimation();
        }
    }

    public void ExitParalysis(float ratio)
    {
        ActionFlowComponent.SetAnimationSpeed(ratio);

        if (ratio > 0f)
        {
            ActionFlowComponent.ResumeAnimation();
        }
    }
}
