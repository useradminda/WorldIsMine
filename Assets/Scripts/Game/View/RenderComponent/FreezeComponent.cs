using Nebukam.ORCA;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

public class FreezeComponent : MonoBehaviour
{
    private RenderComponent renderComponenter;
    protected RenderComponent RenderComponenter
    {
        get
        {
            if (renderComponenter == null)
                renderComponenter = gameObject.GetOrAddComponentInChild<RenderComponent>();
            return renderComponenter;
        }
    }
    private ActionFlow actionFlower;
    protected ActionFlow mActionFlow
    {
        get
        {
            if(actionFlower == null)
                actionFlower = gameObject.GetOrAddComponentInChild<ActionFlow>();
            return actionFlower;
        }
    }

    public void SetFreeze(float ratio)
    {
        mActionFlow.SetAnimationSpeed(ratio);
        if (ratio <= 0f)
        {
            mActionFlow.FreezeCurrentAnimation();
        }
        RenderComponenter.SetPropertyBlockFloat("_ICEState", 0.5f);
    }

    public void ExitFreeze(float ratio)
    {
        mActionFlow.SetAnimationSpeed(ratio);

        if (ratio > 0f)
        {
            mActionFlow.ResumeAnimation();
        }
        RenderComponenter.SetPropertyBlockFloat("_ICEState", 0);
    }
}
