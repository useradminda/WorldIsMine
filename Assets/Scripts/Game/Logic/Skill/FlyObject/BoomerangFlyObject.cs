using System.Globalization;
using UnityEngine;

/// <summary>沿释放方向飞出并沿半圆掉头，追到施法者或阵亡后的原起飞点才回收。</summary>
public sealed class BoomerangFlyObject : MovingAreaFlyObject
{
    private Vector3 launchPosition;
    private Vector3 launchForward;
    private Vector3 turnSide;
    private int casterId;
    private bool returnToLaunch;
    private float speed;
    private float straightDistance;
    private float turnRadius;
    private float travelled;

    /// <summary>读取身前偏移、最远前进距离与转弯秒数，将弧线最远点对齐原射程。</summary>
    protected override void InitializePath()
    {
        string[] args = (mFlyObjectCfg.flyParam ?? string.Empty).Split(',');
        float offset = ReadParameter(args, 0, 4f);
        float reach = ReadParameter(args, 1, 72f);
        float turnSeconds = ReadParameter(args, 2, 0.4f);
        speed = mFlyObjectCfg.speed > 0f ? mFlyObjectCfg.speed : 36f;
        turnRadius = Mathf.Min(reach, speed * turnSeconds / Mathf.PI);
        straightDistance = reach - turnRadius;
        travelled = 0f;
        launchForward = moveForward = GetLaunchDirection();
        turnSide = Vector3.Cross(Vector3.up, launchForward);
        launchPosition = curPos = mOriPos + launchForward * offset;
        casterId = mAtkUnitLogic.UId;
        returnToLaunch = false;
    }

    /// <summary>按固定小数点格式读取轨迹参数，允许发射偏移为零。</summary>
    private static float ReadParameter(string[] args, int index, float fallback)
    {
        if (index < args.Length &&
            float.TryParse(args[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float value) &&
            !float.IsInfinity(value) && (value > 0f || (index == 0 && value == 0f)))
            return value;
        return fallback;
    }

    /// <summary>按实际路程连续采样直线和半圆，过弯时用切线确定朝向，余下路程用于追踪。</summary>
    protected override bool AdvancePath(float dt)
    {
        // 去程也记录死亡，防止复活或对象复用改变返程终点。
        if (!returnToLaunch && (mAtkUnitLogic.UId != casterId || mAtkUnitLogic.IsDead))
            returnToLaunch = true;

        float step = speed * dt;
        float turnEnd = straightDistance + Mathf.PI * turnRadius;
        if (travelled < turnEnd)
        {
            travelled += step;
            if (travelled <= straightDistance)
            {
                curPos = launchPosition + launchForward * travelled;
                return false;
            }

            float angle = Mathf.Min(Mathf.PI, (travelled - straightDistance) / turnRadius);
            float sin = Mathf.Sin(angle);
            float cos = Mathf.Cos(angle);
            curPos = launchPosition + launchForward * (straightDistance + turnRadius * sin)
                + turnSide * (turnRadius * (1f - cos));
            moveForward = launchForward * cos + turnSide * sin;
            step = travelled - turnEnd;
            if (step <= 0f)
                return false;
        }

        return ApproachTarget(step);
    }

    /// <summary>出弯后逐步修正航向，接近目标时收紧转弯半径，避免围着目标打转。</summary>
    private bool ApproachTarget(float step)
    {
        Vector3 target = returnToLaunch ? launchPosition : mAtkUnitLogic.CurPos;
        Vector3 delta = target - curPos;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance <= step)
        {
            curPos = target;
            return true;
        }

        Vector3 side = Vector3.Cross(Vector3.up, moveForward);
        float angle = Mathf.Atan2(Vector3.Dot(delta, side), Vector3.Dot(delta, moveForward));
        float maxAngle = step / Mathf.Min(turnRadius, distance * 0.25f);
        angle = Mathf.Clamp(angle, -maxAngle, maxAngle);
        moveForward = (moveForward * Mathf.Cos(angle) + side * Mathf.Sin(angle)).normalized;
        curPos += moveForward * step;
        return false;
    }
}
