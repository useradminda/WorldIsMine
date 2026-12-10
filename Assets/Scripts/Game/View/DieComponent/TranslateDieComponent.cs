using UnityEngine;

public class TranslateDieComponent : DieBaseComponent
{

    private const float StartHeight = 10f;

    private const float FallDuration = 2f;

    private const float GroundStayDuration = 2f;

    private const float LayRotationAngle = 90f;

    private Vector3 groundPosition;
    private Quaternion layRotation;
    private float elapsed;
    private bool finished;

    protected override void EnterDieState()
    {
        Vector3 currentPosition = transform.position;
        groundPosition = new Vector3(currentPosition.x, 0f, currentPosition.z);
        transform.position = new Vector3(currentPosition.x, StartHeight, currentPosition.z);
        layRotation = transform.rotation * Quaternion.Euler(LayRotationAngle, 0f, 0f);
        transform.rotation = layRotation;
        elapsed = 0f;
        finished = false;
        mUnitView.ActionFlowComponent.SetAnimationSpeed(1f);
        mUnitView.ActionFlowComponent.PlayAction(EActionType.wait);
    }

    protected override void UpdateDie(float dt)
    {
        if (finished || mUnitView == null)
        {
            return;
        }

        elapsed += dt;
        if (elapsed <= FallDuration)
        {
            float progress = Mathf.Clamp01(elapsed / FallDuration);
            float easedProgress = progress * progress * (3f - 2f * progress);
            transform.position = Vector3.Lerp(
                new Vector3(groundPosition.x, StartHeight, groundPosition.z),
                groundPosition,
                easedProgress);
            transform.rotation = layRotation;
            return;
        }

        transform.position = groundPosition;
        transform.rotation = layRotation;
        if (elapsed >= FallDuration + GroundStayDuration)
        {
            finished = true;
            CycleUnitView();
        }
    }
}
