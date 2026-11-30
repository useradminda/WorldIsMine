using UnityEngine;

/// <summary>
/// 用于表现单位被击飞、后仰并绕自身竖直轴旋转的死亡效果。
/// </summary>
public class PushDieComponent : DieBaseComponent
{
    [SerializeField] private float totalDuration = 1.1f;
    [SerializeField] private float laybackDuration = 0.18f;
    [SerializeField] private float laybackRotationAngle = -90f;
    [SerializeField] private float spinRotationAngle = 540f;
    [SerializeField] private float backwardDistance = 14f;
    [SerializeField] private float upwardHeight = 2.4f;

    private Vector3 startPosition;
    private Quaternion startRotation;
    private float elapsed;
    private bool finished;

    /// <summary>
    /// 初始化击飞死亡表现的起始位置、旋转和计时状态。
    /// </summary>
    protected override void EnterDieState()
    {
        startPosition = transform.position;
        startRotation = transform.rotation;
        elapsed = 0f;
        finished = false;
        mUnitView.ActionFlowComponent.PlayAction(EActionType.wait);
    }

    /// <summary>
    /// 按帧推进击飞、后仰和自旋效果，结束后回收单位视图。
    /// </summary>
    protected override void UpdateDie(float dt)
    {
        if (finished || mUnitView == null || transform == null) return;
        elapsed += dt;
        float duration = Mathf.Max(0.1f, totalDuration);
        float motionTime = Mathf.Min(elapsed, duration);
        UpdateMovement(motionTime, duration);
        if (elapsed >= duration)
        {
            finished = true;
            CycleUnitView();
        }
    }

    /// <summary>
    /// 根据死亡表现进度计算击飞位移，并让单位绕自身 Up 轴旋转。
    /// </summary>
    private void UpdateMovement(float motionTime, float duration)
    {
        Vector3 backwardDirection = -(startRotation * Vector3.forward);
        backwardDirection.y = 0f;
        backwardDirection.Normalize();
        float t = Mathf.Clamp01(motionTime / Mathf.Max(0.1f, duration));
        // 使用更高的抛物线和更长的后退距离，让击飞效果更明显。
        float flightT = 1f - Mathf.Pow(1f - t, 3f);
        float height = 4f * upwardHeight * t * (1f - t);
        transform.position = startPosition
            + backwardDirection * (backwardDistance * flightT)
            + Vector3.up * height;

        float rotationT = Mathf.Clamp01(motionTime / Mathf.Max(0.01f, laybackDuration));
        rotationT = rotationT * rotationT * (3f - 2f * rotationT);
        float spinT = Mathf.Clamp01(motionTime / Mathf.Max(0.1f, duration));
        transform.rotation = startRotation * Quaternion.Euler(
            laybackRotationAngle * rotationT,
            spinRotationAngle * spinT,
            0f);
    }
}
