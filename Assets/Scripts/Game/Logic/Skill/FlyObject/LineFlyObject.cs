using System.Globalization;
using UnityEngine;

/// <summary>沿施法方向直飞，允许在飞行器表中指定角色身前的发射距离。</summary>
public class LineFlyObject : MovingAreaFlyObject
{
    private float remainingTime;

    /// <summary>配置前移距离时从身前直接飞出，未配置的旧特效保留原有平滑跟随。</summary>
    protected override void InitializePath()
    {
        remainingTime = mFlyObjectCfg.liveTime;
        smoothFollow = !float.TryParse(mFlyObjectCfg.flyParam, NumberStyles.Float, CultureInfo.InvariantCulture, out float offset);
        moveForward = smoothFollow ? GetSmoothFlightDirection() : GetLaunchDirection();
        curPos = mOriPos + moveForward * Mathf.Max(0f, offset);
    }

    /// <summary>保留原有直飞轨迹，目标水平位置重合时沿武将当前朝向发射，避免龙卷风停在原地。</summary>
    private Vector3 GetSmoothFlightDirection()
    {
        Vector3 direction = mTarPos - mOriPos;
        if (direction.x * direction.x + direction.z * direction.z >= 0.0001f)
            return direction.normalized;

        if (mAtkUnitLogic.UnitView != null)
        {
            direction = mAtkUnitLogic.UnitView.transform.forward;
            direction.y = 0f;
            if (direction.sqrMagnitude >= 0.0001f)
                return direction.normalized;
        }

        return GetLaunchDirection();
    }

    /// <summary>按配置的线速度推进直线轨迹，达到生命周期后结束。</summary>
    protected override bool AdvancePath(float dt)
    {
        curPos += moveForward * (Mathf.Min(dt, remainingTime) * mFlyObjectCfg.speed);
        remainingTime -= dt;
        return remainingTime < 0f || (!smoothFollow && remainingTime == 0f);
    }
}
