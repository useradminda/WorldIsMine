using UnityEngine;

public class TornadoDieComponent : DieBaseComponent
{
    [Header("旋转")]
    public float rotateSpeed = 720f;

    [Header("自身旋转")]
    public Vector3 selfRotateSpeed = new Vector3(0f, 720f, 0f);

    [Header("扩散")]
    public float startRadius = 0.8f;
    public float radiusSpeed = 1.5f;

    [Header("上升")]
    public float riseSpeed = 7.5f;

    [Header("持续时间")]
    public float dieDuration = 2f;

    private Vector3 center;

    private float angle;
    private float height;
    private float radius;

    private bool dieState = false;
    private float dieTime;

    protected override void EnterDieState()
    {

        center = transform.position;

        angle = Random.Range(0f, 360f);
        height = 0f;
        radius = startRadius;
        dieTime = dieDuration;

        dieState = true;
    }

    protected override void UpdateDie(float dt)
    {
        if (!dieState)
            return;

        dieTime -= dt;
        angle += rotateSpeed * dt;
        height += riseSpeed * dt;
        radius += radiusSpeed * dt;
        float rad = angle * Mathf.Deg2Rad;
        Vector3 offset = new Vector3(
            Mathf.Cos(rad) * radius,
            height,
            Mathf.Sin(rad) * radius
        );

        transform.position = center + offset;
        transform.Rotate(
            selfRotateSpeed * dt,
            Space.Self
        );
        if (dieTime <= 0f)
        {
            dieState = false;

            CycleUnitView();
        }
    }
}

