using UnityEngine;
using System.Collections.Generic;

[System.Serializable]
[ExecuteInEditMode]
public class ActionFlow : MonoBehaviour
{
    private RenderComponent renderComponenter;
    protected RenderComponent RenderComponenter
    {
        get
        {
            renderComponenter = gameObject.GetOrAddComponentInChild<RenderComponent>();
            return renderComponenter;
        }
    }

    private Animator animator;
    protected Animator AnimatorC
    {
        get
        {
            if(animator == null)
            {
                animator = gameObject.GetComponentInChildren<Animator>();
            }
            return animator;
        }
    }

    public float CurrentAnimTime;

    private float animPlaySpeedValue = 1;

    private float animationTimeReference;

    private bool animationLoop;

    private bool animationPaused;

    private ActionData currentActionData;
    public ActionData CurrentActionData => currentActionData;

    public List<ActionData> ActionDataList = new List<ActionData>();

    public Dictionary<EActionType, ActionData> ActionDataDic = new Dictionary<EActionType, ActionData>();

    void Awake()
    {
        initActionDataDic();
        PlayAction(EActionType.run);
    }

    private void Start()
    {
    }

    public void SetActionData(EActionType actionType, float animLen, Material mat)
    {
        ActionData _data = new ActionData() { ActionType = actionType, AnimLen = animLen, Mat = mat };
        ActionDataList.Add(_data);
    }

    public void ClearActionData()
    {
        ActionDataDic.Clear();
        ActionDataList.Clear();
    }

    public void PlayAction(EActionType _actionType)
    {
        if (currentActionData != null && currentActionData.ActionType == _actionType)
            return;
        if(ActionDataDic != null && ActionDataDic.ContainsKey(_actionType))
        {
            ActionData _actionData = ActionDataDic[_actionType];
            currentActionData = _actionData;
            if (_actionData.Mat == null)
            {
                animatorPlay(_actionType.ToString());
                return;
            }
            else
            {
                RenderComponenter.SetMat(_actionData.Mat);
            }
            setActionAnimLenth(currentActionData);

            animationLoop = _actionType != EActionType.die;
            animationPaused = false;
            animationTimeReference = Time.time;
            RenderComponenter.SetPropertyBlockFloat("_AnimationLoop", animationLoop ? 1f : 0f);
            RenderComponenter.SetPropertyBlockFloat("_AnimationPaused", 0f);
            if (_actionType == EActionType.run)
            {
                CurrentAnimTime = Random.Range(0, 1f);
                RenderComponenter.SetPropertyBlockFloat("_CurrentTime", GetShaderStartTime());
                RenderComponenter.SetPropertyBlockFloat("_TimeSinceLevelLoad", Time.time);
            }
            else
            {
                CurrentAnimTime = 0;
                RenderComponenter.SetPropertyBlockFloat("_CurrentTime", GetShaderStartTime());
                RenderComponenter.SetPropertyBlockFloat("_TimeSinceLevelLoad", Time.time);
            }
        }
    }

    public void PlayAction(string actionType)
    {
        if (!string.IsNullOrWhiteSpace(actionType)
            && System.Enum.TryParse(actionType, true, out EActionType parsedActionType))
        {
            PlayAction(parsedActionType);
            return;
        }

        PlayAction(EActionType.skill);
    }

    public float GetAnimLen(EActionType _actionType)
    {
        if(ActionDataDic != null && ActionDataDic.ContainsKey(_actionType))
        {
            ActionData _actionData = ActionDataDic[_actionType];
            return _actionData.AnimLen;
        }
        return 1;
    }

    public void SetActionAnimationLength(EActionType actionType, float animationLength)
    {
        if (animationLength <= 0f || ActionDataDic == null || !ActionDataDic.ContainsKey(actionType))
        {
            return;
        }

        ActionData actionData = ActionDataDic[actionType];
        actionData.AnimLen = animationLength;
        if (currentActionData != null && currentActionData.ActionType == actionType && !animationPaused)
        {
            setActionAnimLenth(currentActionData);
        }
    }

    public void SetAnimationSpeed(float speedRatio)
    {
        if (currentActionData != null && !animationPaused)
        {
            CurrentAnimTime = GetCurrentAnimationTime();
        }

        animPlaySpeedValue = Mathf.Max(0f, speedRatio);
        animationTimeReference = Time.time;
        if (currentActionData != null)
        {
            if (animationPaused)
            {
                setPausedAnimationFrame();
            }
            else
            {
                setActionAnimLenth(currentActionData);
                RenderComponenter.SetPropertyBlockFloat("_CurrentTime", GetShaderStartTime());
                RenderComponenter.SetPropertyBlockFloat("_TimeSinceLevelLoad", animationTimeReference);
            }
        }
    }

    public void FreezeAnimationAt(float animationTime)
    {
        if (currentActionData == null)
        {
            return;
        }

        float animationLength = Mathf.Max(0.0001f, currentActionData.AnimLen);
        CurrentAnimTime = Mathf.Clamp(animationTime, 0f, animationLength);
        animationPaused = true;
        setPausedAnimationFrame();
    }

    /// <summary>返回残影采样用的动画贴图纵坐标，沿用本体的变速、暂停和循环规则。</summary>
    public float GetCurrentPoseUV()
    {
        return Mathf.Clamp(GetCurrentAnimationTime() / Mathf.Max(0.0001f, currentActionData.AnimLen), 0f, 0.9999f);
    }

    private float GetCurrentAnimationTime()
    {
        if (currentActionData == null || animationPaused)
        {
            return CurrentAnimTime;
        }

        float animationLength = Mathf.Max(0.0001f, currentActionData.AnimLen);
        float elapsedTime = Mathf.Max(0f, Time.time - animationTimeReference) * animPlaySpeedValue;
        float animationTime = CurrentAnimTime + elapsedTime;
        return animationLoop ? Mathf.Repeat(animationTime, animationLength) : Mathf.Min(animationTime, animationLength);
    }

    public void FreezeCurrentAnimation()
    {
        if (currentActionData == null)
        {
            return;
        }

        CurrentAnimTime = GetCurrentAnimationTime();
        animationPaused = true;
        setPausedAnimationFrame();
    }

    public void ResumeAnimation()
    {
        if (currentActionData == null || !animationPaused)
        {
            return;
        }

        animationPaused = false;
        animationTimeReference = Time.time;
        setActionAnimLenth(currentActionData);
        RenderComponenter.SetPropertyBlockFloat("_CurrentTime", GetShaderStartTime());
        RenderComponenter.SetPropertyBlockFloat("_TimeSinceLevelLoad", animationTimeReference);
        RenderComponenter.SetPropertyBlockFloat("_AnimationPaused", 0f);
    }

    private void setPausedAnimationFrame()
    {
        float animationLength = Mathf.Max(0.0001f, currentActionData.AnimLen);
        RenderComponenter.SetPropertyBlockFloat("_AnimLen", animationLength);
        RenderComponenter.SetPropertyBlockFloat("_CurrentTime", CurrentAnimTime);
        RenderComponenter.SetPropertyBlockFloat("_TimeSinceLevelLoad", Time.time);
        RenderComponenter.SetPropertyBlockFloat("_AnimationPaused", 1f);
    }

    private float GetShaderStartTime()
    {
        float safeSpeedRatio = animPlaySpeedValue > 0f ? animPlaySpeedValue : 0.0001f;
        return CurrentAnimTime / safeSpeedRatio;
    }

    private void setActionAnimLenth(ActionData _actionData)
    {

        float safeSpeedRatio = animPlaySpeedValue > 0f ? animPlaySpeedValue : 0.0001f;
        float _animLenth = _actionData.AnimLen / safeSpeedRatio;
        RenderComponenter.SetPropertyBlockFloat("_AnimLen", _animLenth);
    }

    private void initActionDataDic()
    {
        for(int i = 0; i < ActionDataList.Count; i++)
        {
            if(!ActionDataDic.ContainsKey(ActionDataList[i].ActionType))
                ActionDataDic.Add(ActionDataList[i].ActionType, ActionDataList[i]);
        }
    }

    private void animatorPlay(string _stateName)
    {
        if(AnimatorC != null)
            AnimatorC.CrossFade(_stateName,0.05f);
    }

}

[System.Serializable]
public class ActionData
{
    public Material Mat;
    public float AnimLen;
    public EActionType ActionType = EActionType.None;
}

[System.Serializable]
public enum EActionType
{
    None,
    run,
    attack,
    die,
    wait,
    skill,
    show,
    victory,
}
